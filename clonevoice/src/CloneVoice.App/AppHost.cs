using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CloneVoice.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CloneVoice.App;

public interface IDesktopDialogs
{
    Task<string?> PickAudioAsync();
    Task<string?> SaveWavAsync(string suggestedName);
}

public sealed class AppHost : IAsyncDisposable
{
    private readonly ApplicationService service;
    private readonly ScriptQueue scriptQueue;
    private readonly PortablePaths paths;
    private readonly IDesktopDialogs? dialogs;
    private readonly Func<string, byte[]?> resources;
    private readonly Action? onExit;
    private readonly string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly CancellationTokenSource lifetime = new();
    private WebApplication? app;
    private int activeOperation;
    private Task? operationTask;
    private readonly object draftLock = new();
    private readonly object referenceLock = new();
    private readonly Dictionary<string, PendingReference> references = [];
    public string BaseUrl { get; private set; } = "";
    public string LaunchUrl => BaseUrl + "/#token=" + token;
    public bool IsBusy => Volatile.Read(ref activeOperation) != 0;
    public void CancelOperation() { runQueueWhenIdle = false; scriptQueue.Cancel(); }
    // "Chạy kế hoạch" pressed while a single generation is running: start the plan as soon as the app is free.
    private volatile bool runQueueWhenIdle;

    /// <summary>"started" now, "running" (already running; new items are picked up), or "waiting" for the current job.</summary>
    private string RequestQueueRun()
    {
        if (scriptQueue.Snapshot.Running) return "running";
        try { StartOperation(() => scriptQueue.RunAsync(lifetime.Token)); return "started"; }
        catch (InvalidOperationException)
        {
            runQueueWhenIdle = true;
            // The job may have finished between the attempt and setting the flag.
            if (!IsBusy) StartWaitingQueue();
            return scriptQueue.Snapshot.Running ? "started" : "waiting";
        }
    }

    private readonly object voiceInstallLock = new();
    private VoiceInstallState voiceInstall = new("idle", "");
    private sealed record VoiceInstallState(string State, string Message);

    /// <summary>
    /// Installs the Windows "Language.TextToSpeech vi-VN" capability (Microsoft An). Windows shows its own UAC prompt;
    /// nothing happens unless the person approves it there.
    /// </summary>
    private async Task InstallVietnameseVoiceAsync()
    {
        var log = paths.Resolve("data/logs/install-vietnamese-voice.log");
        var script = "$ErrorActionPreference='Stop'; try { " +
            "$cap = Get-WindowsCapability -Online | Where-Object { $_.Name -like 'Language.TextToSpeech~~~vi-VN~*' } | Select-Object -First 1; " +
            "if (-not $cap) { throw 'Windows không có gói giọng tiếng Việt cho phiên bản này.' }; " +
            "if ($cap.State -ne 'Installed') { Add-WindowsCapability -Online -Name $cap.Name | Out-Null }; " +
            "'OK ' + $cap.Name | Out-File -LiteralPath '" + log.Replace("'", "''") + "' -Encoding utf8; exit 0 } " +
            "catch { $_ | Out-File -LiteralPath '" + log.Replace("'", "''") + "' -Encoding utf8; exit 1 }";
        void Set(string state, string message) { lock (voiceInstallLock) voiceInstall = new(state, message); }
        try
        {
            using var process = Process.Start(new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
                ArgumentList = { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-Command", script }
            }) ?? throw new InvalidOperationException("Không mở được trình cài đặt của Windows.");
            await process.WaitForExitAsync(lifetime.Token);
            service.RefreshSystemVoices();
            if (process.ExitCode != 0)
            {
                var detail = File.Exists(log) ? File.ReadAllText(log).Trim() : "";
                Set("error", "Windows chưa cài được giọng tiếng Việt. " + (detail.Length > 300 ? detail[..300] : detail) +
                    " Có thể thử lại hoặc cài bằng Cài đặt Windows → Giọng nói → Thêm giọng.");
                return;
            }
            Set(service.SystemVoices.Any(voice => voice.Language.StartsWith("vi", StringComparison.OrdinalIgnoreCase)) ? "done" : "restart",
                service.SystemVoices.Any(voice => voice.Language.StartsWith("vi", StringComparison.OrdinalIgnoreCase))
                    ? "Đã cài giọng tiếng Việt Microsoft An."
                    : "Đã cài xong. Hãy đóng và mở lại CloneVoice để thấy giọng tiếng Việt.");
        }
        catch (System.ComponentModel.Win32Exception exception) when (exception.NativeErrorCode == 1223)
        { Set("cancelled", "Bạn đã không cho phép quyền quản trị nên chưa cài giọng tiếng Việt."); }
        catch (OperationCanceledException) { Set("idle", ""); }
        catch (Exception exception) { Log(exception); Set("error", "Chưa cài được giọng tiếng Việt: " + exception.Message); }
    }

    private void StartWaitingQueue()
    {
        if (!runQueueWhenIdle || lifetime.IsCancellationRequested) return;
        runQueueWhenIdle = false;
        if (!scriptQueue.Snapshot.Items.Any(item => item.State == "pending")) return;
        try { StartOperation(() => scriptQueue.RunAsync(lifetime.Token)); }
        catch (InvalidOperationException) { runQueueWhenIdle = true; }
    }

    /// <param name="resources">Reads "ui/…" from the decrypted engine archive (release) or the plain files (development).</param>
    public AppHost(ApplicationService service, PortablePaths paths, Func<string, byte[]?> resources, IDesktopDialogs? dialogs = null, Action? onExit = null)
    {
        this.service = service; this.paths = paths; this.resources = resources; this.dialogs = dialogs; this.onExit = onExit;
        scriptQueue = new ScriptQueue(service, paths);
    }

    public async Task StartAsync(int port = 0)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        { ContentRootPath = AppContext.BaseDirectory, Args = [] });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, port);
            options.Limits.MaxRequestBodySize = 1024 * 1024;
        });
        app = builder.Build();
        app.Use(async (context, next) =>
        {
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; media-src 'self' blob:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; object-src 'none'";
            if (context.Request.Host.Host is not ("127.0.0.1" or "localhost"))
            { context.Response.StatusCode = 403; return; }
            if (context.Request.Path.StartsWithSegments("/api") && context.Request.Path != "/api/health")
            {
                var supplied = context.Request.Headers["X-CloneVoice-Token"].ToString();
                var audioRequest = context.Request.Method == "GET" && context.Request.Path.Value?.EndsWith("/audio") == true;
                if (audioRequest && supplied.Length == 0) supplied = context.Request.Query["token"].ToString();
                var origin = context.Request.Headers.Origin.ToString();
                if (!MatchesToken(supplied) || (origin.Length != 0 && origin != BaseUrl))
                { context.Response.StatusCode = 403; await context.Response.WriteAsJsonAsync(new { error = "Phiên làm việc không hợp lệ. Hãy mở lại app." }); return; }
                if (context.Request.Method is "POST" or "PUT" or "PATCH" &&
                    context.Request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) != true)
                { context.Response.StatusCode = 415; await context.Response.WriteAsJsonAsync(new { error = "Nội dung yêu cầu không hợp lệ." }); return; }
            }
            try { await next(context); }
            catch (Exception error)
            {
                Log(error);
                if (context.Response.HasStarted) return;
                context.Response.StatusCode = error is FileNotFoundException or KeyNotFoundException ? 404 :
                    error is ArgumentException or InvalidDataException or JsonException ? 400 :
                    error is InvalidOperationException ? 409 : 500;
                await context.Response.WriteAsJsonAsync(new { error = error is ArgumentException or InvalidDataException or InvalidOperationException
                    ? error.Message : "App không hoàn thành được thao tác. Xem nhật ký trong Thiết lập hoặc thử lại." });
            }
        });

        app.MapGet("/api/health", () => Results.Json(new { ok = true, application = "CloneVoice" }));
        app.MapGet("/api/state", () => Results.Json(State()));
        app.MapGet("/api/queue/{id}", (string id) => Results.Json(scriptQueue.Get(id)));
        app.MapPost("/api/queue", async (HttpContext context) =>
        {
            var body = await BodyAsync(context);
            var settings = Settings(body) with { Speed = Number(body, "speed", service.Snapshot.Settings.Speed) };
            scriptQueue.Put(null, String(body, "name", ""), String(body, "voiceId", ""), String(body, "text", ""), settings);
            return Results.Json(new { saved = true });
        });
        app.MapPut("/api/queue/{id}", async (string id, HttpContext context) =>
        {
            PortablePaths.ValidateId(id);
            var body = await BodyAsync(context);
            var settings = Settings(body) with { Speed = Number(body, "speed", service.Snapshot.Settings.Speed) };
            scriptQueue.Put(id, String(body, "name", ""), String(body, "voiceId", ""), String(body, "text", ""), settings);
            return Results.Json(new { saved = true });
        });
        app.MapMethods("/api/queue/{id}", ["PATCH"], async (string id, HttpContext context) =>
        {
            var body = await BodyAsync(context);
            double? speed = body.TryGetProperty("speed", out _) ? Number(body, "speed", 1) : null;
            scriptQueue.Update(id, OptionalString(body, "name"), OptionalString(body, "voiceId"), OptionalString(body, "text"), speed);
            return Results.Json(new { saved = true });
        });
        app.MapPost("/api/queue/bulk", async (HttpContext context) =>
        {
            var body = await BodyAsync(context);
            if (!body.TryGetProperty("items", out var list) || list.ValueKind != JsonValueKind.Array)
                throw new ArgumentException("Danh sách kịch bản không hợp lệ.");
            var defaultSpeed = Number(body, "speed", service.Snapshot.Settings.Speed);
            var defaultVoice = String(body, "voiceId", "");
            var drafts = new List<ScriptDraft>();
            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException("Danh sách kịch bản không hợp lệ.");
                var voiceId = String(item, "voiceId", "");
                drafts.Add(new ScriptDraft(String(item, "name", ""), voiceId.Length > 0 ? voiceId : defaultVoice,
                    String(item, "text", ""), Number(item, "speed", defaultSpeed), String(item, "kind", "text")));
            }
            var added = scriptQueue.AddMany(drafts, service.Snapshot.Settings);
            // "Thêm và chạy ngay": start the plan in the same request so nothing can slip in between.
            var run = body.TryGetProperty("run", out var runValue) && runValue.ValueKind == JsonValueKind.True;
            var status = run ? RequestQueueRun() : "added";
            return Results.Json(new { added, started = status is "started" or "running", status });
        });
        app.MapPost("/api/queue/clear", async (HttpContext context) =>
        {
            var body = await BodyAsync(context);
            return Results.Json(new { removed = scriptQueue.Clear(String(body, "scope", "completed")) });
        });
        app.MapPost("/api/queue/{id}/action", async (string id, HttpContext context) =>
        {
            var body = await BodyAsync(context);
            scriptQueue.Change(id, String(body, "action", ""));
            return Results.Json(new { saved = true });
        });
        app.MapPost("/api/queue/run", async (HttpContext context) =>
        {
            _ = await BodyAsync(context);
            if (!scriptQueue.Snapshot.Items.Any(item => item.State == "pending"))
                throw new InvalidOperationException("Chưa có kịch bản chờ chạy.");
            var status = RequestQueueRun();
            if (status != "started") return Results.Json(new { started = status == "running", status });
            return Results.Json(new { started = true }, statusCode: 202);
        });
        app.MapGet("/api/draft", () => Results.Json(ReadDraft()));
        app.MapPut("/api/draft", async (HttpContext context) =>
        {
            var body = await BodyAsync(context);
            var text = String(body, "text", "");
            var voiceId = String(body, "voiceId", "");
            if (voiceId.Length > 0) PortablePaths.ValidateId(voiceId);
            var draft = new Draft(text, voiceId, Number(body, "speed", 1));
            if (draft.Speed is < 0.5 or > 2) throw new ArgumentException("Tốc độ đọc không hợp lệ.");
            lock (draftLock)
            {
                var file = paths.Resolve("data/draft.json");
                File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(draft, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
                File.Move(file + ".tmp", file, true);
            }
            return Results.Json(new { saved = true });
        });
        app.MapPost("/api/settings", async (HttpContext context) =>
        {
            EnsureIdle();
            var body = await BodyAsync(context);
            service.UpdateSettings(Settings(body));
            return Results.Json(new { saved = true });
        });
        app.MapPost("/api/voices/import", async (HttpContext context) =>
        {
            EnsureIdle();
            var body = await BodyAsync(context);
            if (dialogs is null) throw new InvalidOperationException("Hãy mở CloneVoice.exe để chọn file giọng mẫu.");
            var file = await dialogs.PickAudioAsync();
            if (file is null) return Results.Json(new { cancelled = true });
            EnsureIdle();
            var name = String(body, "name", "");
            var voice = service.ImportVoice(file, string.IsNullOrWhiteSpace(name) ? null : name, String(body, "transcript", ""),
                ConsentFromBody(body), Path.GetFileName(file));
            return Results.Json(new { voice = Voice(voice) });
        });
        app.MapPost("/api/reference/select", async (HttpContext context) =>
        {
            EnsureIdle();
            _ = await BodyAsync(context);
            if (dialogs is null) throw new InvalidOperationException("Hãy mở CloneVoice.exe để chọn mẫu giọng.");
            var source = await dialogs.PickAudioAsync();
            if (source is null) return Results.Json(new { cancelled = true });
            EnsureIdle();
            var id = Guid.NewGuid().ToString("N");
            var file = paths.Resolve("data/temp/reference-" + id + ".wav");
            try
            {
                var information = ReferenceAudio.Normalize(source, file, lifetime.Token);
                var reference = new PendingReference(id, file, Path.GetFileName(source), information.DurationSeconds);
                lock (referenceLock)
                {
                    foreach (var previous in references.Values)
                    {
                        paths.EnsureOwned(previous.Path);
                        try { File.Delete(previous.Path); } catch (IOException) { }
                    }
                    references.Clear();
                    references.Add(id, reference);
                }
                return Results.Json(new { reference = new { reference.Id, reference.FileName,
                    reference.DurationSeconds, bytes = new FileInfo(file).Length } });
            }
            catch
            {
                paths.EnsureOwned(file);
                if (File.Exists(file)) File.Delete(file);
                throw;
            }
        });
        app.MapGet("/api/reference/{id}/audio", (string id) =>
        {
            PortablePaths.ValidateId(id);
            lock (referenceLock)
            {
                if (!references.TryGetValue(id, out var reference)) throw new KeyNotFoundException("Chọn lại mẫu giọng để nghe.");
                return Results.File(reference.Path, "audio/wav", enableRangeProcessing: true);
            }
        });
        app.MapPost("/api/voices/clone", async (HttpContext context) =>
        {
            EnsureIdle();
            var body = await BodyAsync(context);
            var consent = ConsentFromBody(body);
            var id = String(body, "referenceId", "");
            PortablePaths.ValidateId(id);
            var name = String(body, "name", "");
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Đặt tên cho giọng để lưu vào thư viện.");
            if (String(body, "transcript", "").Trim().Length < 5)
                throw new ArgumentException("Hãy chép lời nói trong bản thu: engine cần lời chép khớp với bản thu để clone giọng.");
            lock (referenceLock)
            {
                if (!references.TryGetValue(id, out var reference)) throw new KeyNotFoundException("Chọn mẫu giọng trước khi clone.");
                // OmniVoice zero-shot profiles persist reference conditioning, without synthesizing a dummy text.
                var voice = service.ImportVoice(reference.Path, name, String(body, "transcript", ""), consent, reference.FileName);
                references.Remove(id);
                paths.EnsureOwned(reference.Path);
                try { File.Delete(reference.Path); } catch (IOException) { }
                return Results.Json(new { voice = Voice(voice) });
            }
        });
        app.MapMethods("/api/voices/{id}", ["PATCH"], async (string id, HttpContext context) =>
        {
            EnsureIdle();
            var body = await BodyAsync(context);
            service.UpdateVoice(id, String(body, "name", ""), String(body, "transcript", ""));
            return Results.Json(new { saved = true });
        });
        app.MapGet("/api/system-voices/{id}/audio", async (string id, HttpContext context) =>
        {
            PortablePaths.ValidateId(id);
            var voice = service.FindSystemVoice(id) ?? throw new KeyNotFoundException("Không tìm thấy giọng Microsoft này.");
            var file = paths.Resolve("data/temp/system-preview-" + id + ".wav");
            if (!File.Exists(file))
            {
                var sample = voice.Language.StartsWith("vi", StringComparison.OrdinalIgnoreCase)
                    ? "Xin chào, đây là giọng đọc Microsoft có sẵn trong Windows."
                    : "Hello, this is a Microsoft voice that comes with Windows.";
                await service.SystemSpeech!.SynthesizeAsync(voice, sample, 1, file, context.RequestAborted);
            }
            return Results.File(file, "audio/wav", enableRangeProcessing: true);
        });
        app.MapPost("/api/system-voices/install-vietnamese", async (HttpContext context) =>
        {
            _ = await BodyAsync(context);
            lock (voiceInstallLock)
            {
                if (voiceInstall.State == "running") throw new InvalidOperationException("Đang cài giọng tiếng Việt. Hãy chờ một chút.");
                voiceInstall = new("running", "Đang chờ bạn đồng ý quyền quản trị, sau đó Windows tải và cài giọng Microsoft An…");
            }
            _ = Task.Run(InstallVietnameseVoiceAsync);
            return Results.Json(new { started = true }, statusCode: 202);
        });
        app.MapPost("/api/open-speech-settings", async (HttpContext context) =>
        {
            _ = await BodyAsync(context);
            Process.Start(new ProcessStartInfo("ms-settings:speech") { UseShellExecute = true });
            return Results.Json(new { opened = true });
        });
        app.MapGet("/api/legal/commitment", () =>
        {
            var commitment = service.Commitment ?? throw new InvalidOperationException("Thiếu nội dung bản cam kết. Hãy cài lại app.");
            return Results.Json(new { commitment.Version, commitment.Sha256, commitment.Text });
        });
        app.MapPost("/api/voices/consent-all", async (HttpContext context) =>
        {
            EnsureIdle();
            var body = await BodyAsync(context);
            var consent = ConsentFromBody(body);
            // One tick covers every listed voice, but each voice gets its own record in the evidence log.
            var unsigned = service.Snapshot.Voices.Where(voice => !voice.Preset && service.GetConsent(voice.Id) is null).ToArray();
            foreach (var voice in unsigned) service.SignConsent(voice.Id, consent);
            return Results.Json(new { signed = unsigned.Length });
        });
        app.MapPost("/api/voices/{id}/consent", async (string id, HttpContext context) =>
        {
            EnsureIdle();
            var body = await BodyAsync(context);
            var consent = service.SignConsent(id, ConsentFromBody(body));
            return Results.Json(new { signed = true, consent.Id });
        });
        app.MapPost("/api/voices/{id}/commitment/open", async (string id, HttpContext context) =>
        {
            _ = await BodyAsync(context);
            PortablePaths.ValidateId(id);
            if (service.GetConsent(id) is null) throw new InvalidOperationException("Giọng này chưa có cam kết.");
            var file = paths.Resolve("data/voices/" + id + "/cam-ket.txt");
            if (!File.Exists(file)) throw new FileNotFoundException("Không tìm thấy bản cam kết đã lưu.");
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            return Results.Json(new { opened = true });
        });
        app.MapGet("/api/voices/{id}/audio", (string id) => Results.File(service.GetVoicePath(id), "audio/wav", enableRangeProcessing: true));
        app.MapGet("/api/outputs/{id}/audio", (string id) => Results.File(service.GetOutputPath(id), "audio/wav", enableRangeProcessing: true));
        app.MapPost("/api/outputs/{id}/save", async (string id, HttpContext context) =>
        {
            _ = await BodyAsync(context);
            var source = service.GetOutputPath(id);
            if (dialogs is null) throw new InvalidOperationException("Hãy mở CloneVoice.exe để chọn nơi lưu âm thanh.");
            var destination = await dialogs.SaveWavAsync(Path.GetFileName(source));
            if (destination is null) return Results.Json(new { cancelled = true });
            if (!source.Equals(Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase)) File.Copy(source, destination, true);
            return Results.Json(new { saved = true });
        });
        app.MapPost("/api/open-outputs", async (HttpContext context) =>
        {
            _ = await BodyAsync(context);
            Process.Start(new ProcessStartInfo(paths.Outputs) { UseShellExecute = true });
            return Results.Json(new { opened = true });
        });
        app.MapPost("/api/setup", async (HttpContext context) =>
        {
            EnsureIdle();
            var body = await BodyAsync(context);
            service.UpdateSettings(Settings(body));
            StartOperation(() => service.PrepareAsync(lifetime.Token));
            return Results.Json(new { started = true }, statusCode: 202);
        });
        app.MapPost("/api/generate", async (HttpContext context) =>
        {
            EnsureIdle();
            var body = await BodyAsync(context);
            var text = String(body, "text", "");
            var voiceId = String(body, "voiceId", "");
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Nhập nội dung muốn tạo giọng đọc.");
            _ = service.ResolveVoiceName(voiceId);
            var settings = Settings(body);
            var speed = Number(body, "speed", settings.Speed);
            if (speed is < 0.5 or > 2 || !double.IsFinite(speed)) throw new ArgumentException("Tốc độ đọc không hợp lệ.");
            service.UpdateSettings(settings with { Speed = speed });
            var request = new GenerationRequest(voiceId, text, null, speed);
            StartOperation(() => service.GenerateAsync(request, lifetime.Token));
            return Results.Json(new { started = true }, statusCode: 202);
        });
        app.MapPost("/api/cancel", async (HttpContext context) =>
        { _ = await BodyAsync(context); runQueueWhenIdle = false; scriptQueue.Cancel(); return Results.Json(new { stopping = true }); });
        if (onExit is not null)
            app.MapPost("/api/shutdown", async (HttpContext context) =>
            {
                _ = await BodyAsync(context);
                context.Response.OnCompleted(() => { onExit(); return Task.CompletedTask; });
                return Results.Json(new { closing = true });
            });
        IResult Asset(string path, string type) => resources(path) is { } bytes ? Results.Bytes(bytes, type) : Results.NotFound();
        app.MapGet("/", () => Asset("ui/index.html", "text/html; charset=utf-8"));
        app.MapGet("/app.css", () => Asset("ui/app.css", "text/css; charset=utf-8"));
        app.MapGet("/app.js", () => Asset("ui/app.js", "text/javascript; charset=utf-8"));
        await app.StartAsync(lifetime.Token);
        BaseUrl = app.Urls.Single().TrimEnd('/');
        File.WriteAllText(paths.Resolve("data/local-session.json"), JsonSerializer.Serialize(new { url = LaunchUrl,
            pid = Environment.ProcessId }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    public void PrepareInBackground() => StartOperation(() => service.PrepareAsync(lifetime.Token));

    private void StartOperation(Func<Task> work)
    {
        if (Interlocked.CompareExchange(ref activeOperation, 1, 0) != 0) throw new InvalidOperationException("App đang xử lý. Hãy đợi hoặc dừng tác vụ hiện tại.");
        operationTask = Task.Run(async () =>
        {
            try { await work(); }
            catch (OperationCanceledException) { }
            catch (Exception error) { Log(error); }
            finally
            {
                Interlocked.Exchange(ref activeOperation, 0);
                StartWaitingQueue();
            }
        });
    }

    private void EnsureIdle()
    { if (IsBusy) throw new InvalidOperationException("App đang xử lý. Hãy đợi hoặc dừng tác vụ hiện tại."); }

    private object State()
    {
        var snapshot = service.Snapshot;
        var queue = scriptQueue.Snapshot;
        return new
        {
            settings = new { snapshot.Settings.Backend, snapshot.Settings.Speed, inferenceSteps = snapshot.Settings.Steps,
                textChunkSize = snapshot.Settings.ChunkSize, snapshot.Settings.Threads, snapshot.Settings.Parallelism },
            voices = snapshot.Voices.Select(Voice), outputs = snapshot.Outputs.Select(Output),
            systemVoices = service.SystemVoices.Select(voice => new { voice.Id, voice.Name, voice.Language, voice.Gender }),
            voiceInstall,
            license = Licensing.LicenseSession.Current?.Describe(),
            snapshot.Job, snapshot.Setup, snapshot.Engine, busy = IsBusy,
            queue = new { queue.Running, queue.State, queue.Message, queue.CurrentId, waiting = runQueueWhenIdle,
                items = queue.Items.Select(item => new { item.Id, item.Name, item.VoiceId, item.VoiceName,
                    item.State, item.OutputId, item.Error, textLength = item.Text.Length,
                    preview = item.Text.Length > 180 ? item.Text[..180] + "…" : item.Text,
                    speed = item.Settings.Speed, item.StartedAt, item.FinishedAt, item.Kind, item.CueCount, item.MediaSeconds }) },
            hardware = new { gpuVendor = RuntimeProvisioner.DetectGpuVendor(), logicalProcessors = Environment.ProcessorCount,
                // Engines that fit in free RAM now (already-loaded engines are counted back in).
                maxParallel = MemoryBudget.WorkerCapacity(paths.Resolve("models/OmniVoice-GGUF/omnivoice-q8.gguf"),
                    snapshot.Engine.Running ? snapshot.Engine.ParallelWorkers : 0) },
            portable = new { engineVersion = "v0.9.1", applicationVersion = ApplicationService.Version, model = "OmniVoice Q8", modelLicense = "CC-BY-NC" }
        };
    }

    private object Voice(VoiceRecord voice)
    {
        var consent = service.GetConsent(voice.Id);
        return new { voice.Id, voice.Name, voice.Transcript, voice.DurationSeconds, voice.Preset, voice.Description,
            createdUtc = voice.CreatedAt, bytes = Size(service.GetVoicePath(voice.Id)),
            consent = consent is null ? null : new { consent.AcceptedAt, consent.CommitmentVersion } };
    }

    /// <summary>The consent the form sends with a clone: never pre-filled server side; silence is not consent.</summary>
    private static VoiceConsentInput ConsentFromBody(JsonElement body)
    {
        if (!body.TryGetProperty("consent", out var consent) || consent.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Hãy đọc và đồng ý bản cam kết sử dụng giọng nói trước khi lưu giọng.");
        var accepted = consent.TryGetProperty("accepted", out var value) && value.ValueKind == JsonValueKind.True;
        return new VoiceConsentInput(accepted, String(consent, "commitmentSha256", ""));
    }
    private object Output(OutputRecord output) => new { output.Id, fileName = output.Name + ".wav", output.Name,
        output.VoiceId, output.VoiceName, text = output.Text.Length > 1000 ? output.Text[..1000] + "…" : output.Text,
        textLength = output.Text.Length, output.DurationSeconds, output.Backend,
        createdUtc = output.CreatedAt, bytes = Size(service.GetOutputPath(output.Id)) };
    private static long Size(string file) => File.Exists(file) ? new FileInfo(file).Length : 0;

    private AppSettings Settings(JsonElement body)
    {
        var previous = service.Snapshot.Settings;
        var backend = String(body, "backend", previous.Backend);
        if (!new[] { "auto", "cpu", "cuda", "vulkan" }.Contains(backend)) throw new ArgumentException("Chế độ xử lý không hợp lệ.");
        var threads = (int)Number(body, "threads", previous.Threads);
        if (threads == 0) threads = Math.Max(1, Environment.ProcessorCount);
        var parallelism = Number(body, "parallelism", previous.Parallelism);
        if (parallelism is < 1 or > 20 || parallelism != Math.Truncate(parallelism))
            throw new ArgumentException("Số luồng chạy đồng thời phải là số nguyên từ 1 đến 20.");
        return previous with { Backend = backend, Threads = threads, Parallelism = (int)parallelism,
            Steps = (int)Number(body, "inferenceSteps", previous.Steps),
            ChunkSize = (int)Number(body, "textChunkSize", previous.ChunkSize) };
    }

    private Draft ReadDraft()
    {
        lock (draftLock)
        {
            try
            {
                var file = paths.Resolve("data/draft.json");
                return File.Exists(file) ? JsonSerializer.Deserialize<Draft>(File.ReadAllText(file),
                    new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new("", "", 1) : new("", "", 1);
            }
            catch (Exception error) when (error is JsonException or IOException) { return new("", "", 1); }
        }
    }

    private bool MatchesToken(string supplied) => supplied.Length == token.Length &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(token));
    private static async Task<JsonElement> BodyAsync(HttpContext context)
    {
        // Long scripts and drafts must not inherit the small control-API body limit.
        if (context.Request.Path == "/api/generate" || context.Request.Path == "/api/draft" ||
            context.Request.Path.StartsWithSegments("/api/queue"))
        {
            var size = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (size is { IsReadOnly: false }) size.MaxRequestBodySize = null;
            var rate = context.Features.Get<IHttpMinRequestBodyDataRateFeature>();
            if (rate is not null) rate.MinDataRate = null;
        }
        using var document = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
        if (document.RootElement.ValueKind != JsonValueKind.Object) throw new ArgumentException("Nội dung yêu cầu không hợp lệ.");
        return document.RootElement.Clone();
    }
    private static string String(JsonElement body, string name, string fallback) => body.TryGetProperty(name, out var value)
        ? value.ValueKind == JsonValueKind.String ? value.GetString() ?? fallback : throw new ArgumentException("Trường " + name + " không hợp lệ.") : fallback;
    private static string? OptionalString(JsonElement body, string name) =>
        body.TryGetProperty(name, out _) ? String(body, name, "") : null;
    private static double Number(JsonElement body, string name, double fallback) => body.TryGetProperty(name, out var value)
        ? value.TryGetDouble(out var number) && double.IsFinite(number) ? number : throw new ArgumentException("Trường " + name + " không hợp lệ.") : fallback;
    private void Log(Exception error)
    {
        try
        {
            var file = paths.Resolve("data/logs/app.log");
            if (File.Exists(file) && new FileInfo(file).Length > 2 * 1024 * 1024) File.Move(file, file + ".old", true);
            File.AppendAllText(file, DateTimeOffset.Now.ToString("O") + " " + error + Environment.NewLine);
        }
        catch (IOException) { }
    }
    private sealed record Draft(string Text, string VoiceId, double Speed);
    private sealed record PendingReference(string Id, string Path, string FileName, double DurationSeconds);

    public async ValueTask DisposeAsync()
    {
        lifetime.Cancel();
        scriptQueue.Cancel();
        if (app is not null) await app.DisposeAsync();
        if (operationTask is not null) await operationTask;
        lock (referenceLock)
        {
            foreach (var reference in references.Values)
            {
                paths.EnsureOwned(reference.Path);
                if (File.Exists(reference.Path)) File.Delete(reference.Path);
            }
            references.Clear();
        }
        var file = paths.Resolve("data/local-session.json");
        if (File.Exists(file)) File.Delete(file);
        lifetime.Dispose();
    }
}
