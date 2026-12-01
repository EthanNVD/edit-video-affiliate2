using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;

namespace CloneVoice.Core;

public sealed class SpeechEngineException(string message, bool allowCpuFallback = true, Exception? innerException = null)
    : Exception(message, innerException)
{
    public bool AllowCpuFallback { get; } = allowCpuFallback;
}

/// <summary>Owns one native process. It is reused between jobs and killed on cancellation.</summary>
public sealed class NativeSpeechEngine : ISpeechEngine
{
    private readonly PortablePaths _paths;
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly object _sync = new();
    private readonly object _logSync = new();
    private readonly Queue<string> _tail = new();
    private Process? _process;
    private HttpClient? _client;
    private RuntimeSelection? _runtime;
    private int _threads;
    private string? _configPath;
    private string _modelId = "omnivoice";
    private readonly string _logPath;
    private readonly string _workerLabel;
    private volatile bool _disposed;
    private int _requestsSinceStart;
    /// <summary>
    /// audio.cpp v0.9.1's Vulkan server aborted (0xC0000409) after ~15-25 long requests in one process on an
    /// RX 580, while the same request succeeded in a fresh process. A planned reload (~10 s) every few
    /// chunks costs far less than a crash.
    /// </summary>
    private const int VulkanRecycleAfter = 10;

    public NativeSpeechEngine(PortablePaths paths, string? workerLabel = null)
    {
        if (workerLabel is not null && (workerLabel.Length is < 1 or > 40 ||
            workerLabel.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_'))))
            throw new ArgumentException("Tên worker không hợp lệ.", nameof(workerLabel));
        _paths = paths;
        paths.Initialize();
        _workerLabel = workerLabel ?? "";
        _logPath = Path.Combine(paths.Logs, workerLabel is null ? "engine.log" : $"engine-{workerLabel}.log");
    }

    public bool IsRunning
    {
        get { lock (_sync) return _process is { HasExited: false } && _client is not null; }
    }

    public async Task StartAsync(RuntimeSelection runtime, int threads, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _lifecycle.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (IsRunning && runtime == _runtime && threads == _threads) return;
            await StopCoreAsync();
            if (!File.Exists(runtime.ServerExe) || !File.Exists(runtime.ModelPath))
                throw new SpeechEngineException("Thiếu engine hoặc model đã chuẩn bị. Hãy chạy Chuẩn bị lại.", false);
            if (runtime.EffectiveBackend is not ("cpu" or "cuda" or "vulkan"))
                throw new SpeechEngineException("Backend engine không hợp lệ.", false);
            // audio.cpp unpacks GGUF sidecars (tokenizer.json ~11 MB) into %TEMP%. When the system
            // drive is full the model load fails, so the engine gets its own folder beside the app.
            var engineTemp = _paths.EngineCache;
            _paths.EnsureOwned(engineTemp);
            Directory.CreateDirectory(engineTemp);
            EnsureFreeSpace(engineTemp);
            _runtime = runtime;
            _threads = threads;
            // A random configured model id prevents accepting an unrelated server after a port-selection race.
            _modelId = "omnivoice-" + (_workerLabel.Length == 0 ? "" : _workerLabel + "-") + Guid.NewGuid().ToString("N");
            Exception? lastError = null;
            for (var attempt = 0; attempt < 3; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var port = FreePort();
                _configPath = Path.Combine(_paths.Temp, "server-" + (_workerLabel.Length == 0 ? "" : _workerLabel + "-") + Guid.NewGuid().ToString("N") + ".json");
                _paths.EnsureOwned(_configPath);
                JsonStorage.Write(_configPath, new
                {
                    host = "127.0.0.1", port, backend = runtime.EffectiveBackend, device = 0, threads,
                    lazy_load = false, ui_enabled = false, ui_management = false,
                    max_loaded_models = 1, idle_unload_ms = 0, max_request_body_bytes = 1024 * 1024,
                    busy_timeout_ms = 0,
                    models = new[] { new { id = _modelId, family = "omnivoice", path = Path.GetFullPath(runtime.ModelPath), task = "tts", mode = "offline" } }
                });
                var info = new ProcessStartInfo
                {
                    FileName = Path.GetFullPath(runtime.ServerExe), WorkingDirectory = Path.GetFullPath(runtime.EngineDirectory),
                    UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                info.Environment["TEMP"] = engineTemp;
                info.Environment["TMP"] = engineTemp;
                info.Environment["TMPDIR"] = engineTemp;
                if (runtime.EffectiveBackend == "cpu")
                {
                    // One OpenMP team per process, pinned to the budget: avoids oversubscription when
                    // several workers run and keeps spinning threads from stealing time between ops.
                    info.Environment["OMP_NUM_THREADS"] = threads.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    info.Environment["OMP_DYNAMIC"] = "FALSE";
                }
                info.ArgumentList.Add("--config");
                info.ArgumentList.Add(_configPath);
                info.ArgumentList.Add("--no-ui");
                try
                {
                    var process = new Process { StartInfo = info };
                    lock (_sync)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        _process = process;
                        if (!process.Start()) throw new SpeechEngineException("Không khởi động được engine audio.cpp.");
                        _client = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false })
                        {
                            BaseAddress = new Uri($"http://127.0.0.1:{port}/"), Timeout = Timeout.InfiniteTimeSpan
                        };
                    }
                    _ = DrainLogAsync(process.StandardOutput);
                    _ = DrainLogAsync(process.StandardError);
                    AppendLog($"[{DateTimeOffset.Now:O}] Start {runtime.EffectiveBackend}, process {process.Id}.");
                    await WaitReadyAsync(process, cancellationToken);
                    _requestsSinceStart = 0;
                    return;
                }
                catch (OperationCanceledException) { await StopCoreAsync(); throw; }
                catch (Exception exception)
                {
                    lastError = exception;
                    var bindFailure = Tail().Contains("bind", StringComparison.OrdinalIgnoreCase) ||
                        Tail().Contains("address already", StringComparison.OrdinalIgnoreCase);
                    await StopCoreAsync();
                    if (!bindFailure) break;
                }
            }
            var tail = Tail();
            if (tail.Contains("failed to write", StringComparison.OrdinalIgnoreCase))
                throw new SpeechEngineException("Engine không ghi được file tạm khi nạp model. Hãy giải phóng dung lượng ổ chứa thư mục app.", false, lastError);
            throw new SpeechEngineException("Engine không sẵn sàng. " + (lastError?.Message ?? "Không có phản hồi.") + $" Xem data/logs/{Path.GetFileName(_logPath)}.", true, lastError);
        }
        finally { _lifecycle.Release(); }
    }

    private async Task WaitReadyAsync(Process process, CancellationToken token)
    {
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(token);
        try
        {
            while (true)
            {
                startup.Token.ThrowIfCancellationRequested();
                if (process.HasExited) throw new SpeechEngineException($"Engine đã thoát (mã {process.ExitCode}). {Tail()}");
                using var ping = CancellationTokenSource.CreateLinkedTokenSource(startup.Token);
                ping.CancelAfter(TimeSpan.FromSeconds(2));
                try
                {
                    var client = _client ?? throw new OperationCanceledException(startup.Token);
                    using var health = await client.GetAsync("health", ping.Token);
                    if (health.IsSuccessStatusCode)
                    {
                        using var healthJson = JsonDocument.Parse(await health.Content.ReadAsStringAsync(ping.Token));
                        if (healthJson.RootElement.ValueKind != JsonValueKind.Object)
                            throw new SpeechEngineException("Phản hồi kiểm tra engine không hợp lệ.");
                        using var models = await client.GetAsync("v1/models", ping.Token);
                        if (models.IsSuccessStatusCode)
                        {
                            using var json = JsonDocument.Parse(await models.Content.ReadAsStringAsync(ping.Token));
                            if (json.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array &&
                                data.EnumerateArray().Any(m => m.TryGetProperty("id", out var id) && id.GetString() == _modelId))
                            {
                                if (process.HasExited) throw new SpeechEngineException("Engine đã thoát sau khi mở cổng.");
                                return;
                            }
                        }
                    }
                }
                catch (Exception exception) when (exception is HttpRequestException or JsonException ||
                    exception is OperationCanceledException && !startup.IsCancellationRequested) { }
                await Task.Delay(300, startup.Token);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new SpeechEngineException("Việc nạp model bị gián đoạn. Hãy kiểm tra nhật ký engine.");
        }
    }

    public async Task SynthesizeAsync(string text, string voicePath, string referenceText, double speed,
        int steps, int chunkSize, string destination, CancellationToken cancellationToken, double? durationSeconds = null)
    {
        _paths.EnsureOwned(destination);
        // audio.cpp's OmniVoice clone refuses reference audio without its transcript; say so before loading anything.
        if (string.IsNullOrWhiteSpace(referenceText))
            throw new SpeechEngineException("Giọng này chưa có lời chép của bản thu mẫu nên chưa clone được. Mở Thư viện giọng → " +
                "\"Chỉnh sửa tên giọng & lời chép\" và chép đúng những gì người nói đọc trong bản thu.", false);
        if (_runtime is { EffectiveBackend: "vulkan" } runtime && _requestsSinceStart >= VulkanRecycleAfter && IsRunning)
        {
            AppendLog($"[{DateTimeOffset.Now:O}] Planned restart of the vulkan engine after {_requestsSinceStart} requests.");
            await StopAsync();
            await StartAsync(runtime, _threads, cancellationToken);
        }
        if (!IsRunning) throw new SpeechEngineException("Engine đã dừng. Hãy chuẩn bị lại.");
        var client = _client ?? throw new SpeechEngineException("Engine chưa mở kết nối.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "v1/audio/speech")
            {
                Content = JsonContent.Create(new
                {
                    model = _modelId, input = text, voice_ref = Path.GetFullPath(voicePath),
                    reference_text = referenceText, response_format = "wav", speed,
                    // duration_sec makes OmniVoice fit the speech into a subtitle window (±0.2 s measured).
                    options = durationSeconds is double requested
                        ? (object)new { language = "vi", num_inference_steps = steps, text_chunk_size = chunkSize, duration_sec = Math.Round(requested, 2) }
                        : new { language = "vi", num_inference_steps = steps, text_chunk_size = chunkSize }
                })
            };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode)
            {
                var detail = await ReadLimitedAsync(response.Content, 4096, deadline.Token);
                AppendLog($"Request HTTP {(int)response.StatusCode}: {detail}");
                throw new SpeechEngineException($"Engine không tạo được âm thanh (HTTP {(int)response.StatusCode}). {ReadableError(detail)}",
                    (int)response.StatusCode >= 500);
            }
            if (response.Content.Headers.ContentLength > 256L * 1024 * 1024)
                throw new SpeechEngineException("Đoạn âm thanh trả về quá lớn.", false);
            using var source = await response.Content.ReadAsStreamAsync(deadline.Token);
            using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous);
            var buffer = new byte[65536];
            long length = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, deadline.Token)) > 0)
            {
                length += read;
                if (length > 256L * 1024 * 1024) throw new SpeechEngineException("Đoạn âm thanh trả về quá lớn.", false);
                await target.WriteAsync(buffer.AsMemory(0, read), deadline.Token);
            }
            await target.FlushAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            await StopAsync();
            if (cancellationToken.IsCancellationRequested) throw;
            throw new SpeechEngineException("Kết nối tạo giọng bị gián đoạn. Xem nhật ký engine.");
        }
        catch (HttpRequestException exception)
        {
            var exit = ExitDescription();
            AppendLog($"[{DateTimeOffset.Now:O}] Request lost: {exception.Message} {exit}");
            throw new SpeechEngineException($"Mất kết nối với engine{(exit.Length > 0 ? " (" + exit + ")" : "")}. Xem data/logs/{Path.GetFileName(_logPath)}.", true, exception);
        }
        Interlocked.Increment(ref _requestsSinceStart);
        try { _ = WavFile.Inspect(destination); }
        catch (InvalidDataException exception)
        { throw new SpeechEngineException("Engine trả về WAV không hợp lệ. " + exception.Message, true, exception); }
    }

    public Task StopAsync()
    {
        // Kill immediately, before waiting for a concurrent startup's lifecycle gate.
        KillOwnedProcess();
        return StopWithGateAsync();
    }

    private async Task StopWithGateAsync()
    {
        await _lifecycle.WaitAsync();
        try { await StopCoreAsync(); }
        finally { _lifecycle.Release(); }
    }

    private void KillOwnedProcess()
    {
        lock (_sync)
        {
            try { if (_process is { HasExited: false }) _process.Kill(entireProcessTree: true); }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            { AppendLog("Stop: " + exception.Message); }
        }
    }

    private async Task StopCoreAsync()
    {
        KillOwnedProcess();
        Process? process;
        lock (_sync) { process = _process; _process = null; _client?.Dispose(); _client = null; }
        if (process is not null)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
            { AppendLog("Stop wait: " + exception.Message); }
            process.Dispose();
        }
        if (_configPath is not null)
        {
            _paths.EnsureOwned(_configPath);
            try { File.Delete(_configPath); } catch (IOException exception) { AppendLog("Config cleanup: " + exception.Message); }
            _configPath = null;
        }
    }

    private async Task DrainLogAsync(StreamReader reader)
    {
        try { string? line; while ((line = await reader.ReadLineAsync()) is not null) AppendLog(line); }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException) { }
    }

    private void AppendLog(string line)
    {
        lock (_logSync)
        {
            if (line.Length > 8192) line = line[..8192];
            _tail.Enqueue(line);
            while (_tail.Count > 20) _tail.Dequeue();
            try
            {
                _paths.EnsureOwned(_logPath);
                if (File.Exists(_logPath) && new FileInfo(_logPath).Length > 2L * 1024 * 1024)
                {
                    var previous = _logPath + ".previous";
                    _paths.EnsureOwned(previous);
                    File.Move(_logPath, previous, overwrite: true);
                }
                File.AppendAllText(_logPath, line + Environment.NewLine);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }

    private string Tail()
    {
        lock (_logSync)
        {
            var text = string.Join(" ", _tail.TakeLast(5));
            return text.Length <= 1000 ? text : text[^1000..];
        }
    }

    private string ExitDescription()
    {
        lock (_sync)
        {
            try
            {
                if (_process is null || !_process.WaitForExit(2000)) return "";
                var code = unchecked((uint)_process.ExitCode);
                var meaning = code switch
                {
                    0xC0000005 => "truy cập bộ nhớ lỗi",
                    0xC000001D => "CPU không hỗ trợ lệnh của engine",
                    0xC0000409 => "engine tự hủy do lỗi nội bộ",
                    0xC0000017 or 0xC000012D => "hết bộ nhớ",
                    0xC00000FD => "tràn stack",
                    _ => ""
                };
                return $"engine thoát mã 0x{code:X8}{(meaning.Length > 0 ? ": " + meaning : "")}";
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception) { return ""; }
        }
    }

    private static void EnsureFreeSpace(string directory)
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(directory))!);
            // Sidecars need ~12 MB once; chunk WAVs and the merged result need more for long scripts.
            if (drive.IsReady && drive.AvailableFreeSpace < 200L * 1024 * 1024)
                throw new SpeechEngineException($"Ổ {drive.Name} chỉ còn {drive.AvailableFreeSpace / (1024 * 1024)} MB trống. " +
                    "Hãy giải phóng ít nhất 200 MB rồi tạo lại.", false);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException) { }
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try { return ((IPEndPoint)listener.LocalEndpoint).Port; }
        finally { listener.Stop(); }
    }

    private static async Task<string> ReadLimitedAsync(HttpContent content, int maximum, CancellationToken token)
    {
        using var source = await content.ReadAsStreamAsync(token);
        var bytes = new byte[maximum];
        var length = 0;
        while (length < maximum)
        {
            var read = await source.ReadAsync(bytes.AsMemory(length), token);
            if (read == 0) break;
            length += read;
        }
        return System.Text.Encoding.UTF8.GetString(bytes, 0, length);
    }

    private static string ReadableError(string detail)
    {
        try
        {
            using var json = JsonDocument.Parse(detail);
            if (json.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object &&
                error.TryGetProperty("message", out var message)) return message.GetString() ?? "";
        }
        catch (JsonException) { }
        return "Chi tiết đã lưu trong nhật ký.";
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await StopAsync();
        // A concurrent StopAsync may still be waiting on this gate. No unmanaged wait handle is allocated.
    }
}
