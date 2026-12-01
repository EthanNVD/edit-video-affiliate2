using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using CloneVoice.Core;

if (args.Length >= 2 && args[0] == "--config")
{
    await Fixtures.RunServerAsync(args[1]);
    return;
}
if (args.Length >= 3 && args[0] == "--real-smoke")
{
    var repository = Path.GetFullPath(args[1]);
    var smokeRoot = Path.GetFullPath(args[2]);
    if (!smokeRoot.StartsWith(repository + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("Smoke output must stay inside the specified repository.");
    var runtimeDirectory = Path.Combine(repository, "work", "runtime", "cpu");
    var runtime = new RuntimeSelection(Path.Combine(runtimeDirectory, "audiocpp_server.exe"),
        Path.Combine(repository, "work", "downloads", "omnivoice-q8_0.gguf"), "cpu", runtimeDirectory);
    await using var application = new ApplicationService(new(smokeRoot), new FixedProvisioner(runtime)) { RequireVoiceConsent = false };
    application.UpdateSettings(new() { Backend = "cpu", Steps = 4, Threads = 4, ChunkSize = 40 });
    var voice = application.ImportVoice(Path.Combine(repository, "work", "downloads", "b.wav"),
        "Official audio.cpp test reference", File.ReadAllText(Path.Combine(repository, "work", "downloads", "b-transcript.txt")));
    var watch = Stopwatch.StartNew();
    await application.PrepareAsync();
    var prepareSeconds = watch.Elapsed.TotalSeconds;
    watch.Restart();
    var output = await application.GenerateAsync(new(voice.Id,
        "Xin chào, đây là giọng mẫu.\nChúc bạn một ngày vui vẻ.", "Core real CPU smoke"));
    var outputPath = application.GetOutputPath(output.Id);
    var info = WavFile.Inspect(outputPath);
    if (application.Snapshot.Job.TotalChunks != 2 || info.DurationSeconds <= 0 || info.DataLength <= 0)
        throw new InvalidDataException("Native smoke did not produce two complete chunks.");
    Console.WriteLine(JsonSerializer.Serialize(new { success = true, prepareSeconds,
        generationSeconds = watch.Elapsed.TotalSeconds, chunks = application.Snapshot.Job.TotalChunks,
        outputPath, info.DurationSeconds, info.SampleRate, info.BitsPerSample,
        output.Backend, bytes = new FileInfo(outputPath).Length }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    return;
}

var workspace = Path.Combine(Path.GetTempPath(), "clonevoice-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(workspace);
var tests = new (string Name, Func<Task> Run)[]
{
    ("portable path validation", TestPaths),
    ("WAV chunks, format compatibility and reference conversion", TestWav),
    ("Vietnamese Unicode sentence chunking", TestChunking),
    ("portable voice and output persistence after folder relocation", TestRelocation),
    ("single operation and cancellation never publishes a partial result", TestCancel),
    ("GPU synthesis failure retries once on CPU", TestFallback),
    ("GPU engine crash restarts GPU and resumes finished chunks", TestGpuResume),
    ("SRT parsing: BOM, CRLF, tags, multi-line, errors", TestSrtParse),
    ("SRT dubbing places every cue on its timestamp", TestSrtDub),
    ("voice consent: required, printable, ledger chain, WAV provenance", TestConsent),
    ("plan accepts additions and edits while it runs", TestLiveQueue),
    ("Microsoft (Windows) voices: text, SRT and plan without cloning", TestSystemVoices),
    ("shipped synthetic voices: seeded once, no commitment, stay deleted", TestPresetVoices),
    ("native process cancellation and startup failure", TestNativeLifecycle)
};
var failed = 0;
try
{
    foreach (var test in tests)
    {
        try { await test.Run(); Console.WriteLine("PASS " + test.Name); }
        catch (Exception exception) { failed++; Console.Error.WriteLine("FAIL " + test.Name + ": " + exception); }
    }
    Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed");
    Environment.ExitCode = failed == 0 ? 0 : 1;
}
finally
{
    // Every path below was created by this test run beneath its checked random temporary root.
    var full = Path.GetFullPath(workspace);
    if (full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) &&
        Path.GetFileName(full).StartsWith("clonevoice-tests-", StringComparison.Ordinal)) Directory.Delete(full, true);
}

Task TestPaths()
{
    var paths = new PortablePaths(Path.Combine(workspace, "paths"));
    paths.Initialize();
    Assert(paths.Resolve("data/voices/a.wav") == Path.Combine(paths.Voices, "a.wav"), "relative resolution");
    Assert(paths.Relative(Path.Combine(paths.Outputs, "a.wav")) == "data/outputs/a.wav", "portable separators");
    Throws<InvalidDataException>(() => paths.Resolve("../outside.wav"));
    Throws<InvalidDataException>(() => paths.Resolve(Path.Combine(workspace, "outside.wav")));
    Throws<InvalidDataException>(() => paths.Relative(Path.Combine(workspace, "outside.wav")));
    Throws<ArgumentException>(() => PortablePaths.ValidateId(".."));
    return Task.CompletedTask;
}

async Task TestWav()
{
    var directory = Path.Combine(workspace, "wav"); Directory.CreateDirectory(directory);
    var one = Path.Combine(directory, "one.wav");
    var two = Path.Combine(directory, "two.wav");
    Fixtures.WriteWav(one, 16000, 1, true);
    Fixtures.WriteWav(two, 16000, 2);
    var info = WavFile.Inspect(one);
    Assert(Math.Abs(info.DurationSeconds - 1) < 0.001 && info.Segments[0].Offset > 44, "variable header parsing");
    var merged = Path.Combine(directory, "merged.wav");
    await WavFile.MergeAsync([one, two], merged);
    Assert(Math.Abs(WavFile.Inspect(merged).DurationSeconds - 3) < 0.001, "merged exact duration");
    var incompatible = Path.Combine(directory, "incompatible.wav");
    Fixtures.WriteWav(incompatible, 24000, 1);
    await ThrowsAsync<InvalidDataException>(() => WavFile.MergeAsync([one, incompatible], Path.Combine(directory, "badmerge.wav")));
    Assert(!File.Exists(Path.Combine(directory, "badmerge.wav")), "incompatible merge writes nothing");
    var truncated = Path.Combine(directory, "truncated.wav");
    var bytes = File.ReadAllBytes(one); File.WriteAllBytes(truncated, bytes[..^1]);
    Throws<InvalidDataException>(() => WavFile.Inspect(truncated));
    var stereo = Path.Combine(directory, "stereo.wav");
    Fixtures.WriteWav(stereo, 44100, 1, stereo: true);
    var normalized = Path.Combine(directory, "normalized.wav");
    WavFile.NormalizeReference(stereo, normalized);
    var normalizedInfo = WavFile.Inspect(normalized);
    Assert(normalizedInfo is { Channels: 1, BitsPerSample: 16, Format: 1 } && normalizedInfo.DurationSeconds == 1,
        "reference normalization to mono PCM16");
    using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
    await ThrowsAsync<OperationCanceledException>(() => WavFile.MergeAsync([one, two], Path.Combine(directory, "cancel.wav"), cancelled.Token));
}

Task TestChunking()
{
    var text = "TS. Nguyễn ở TP. Hồ Chí Minh, giá 1.350 đồng. Anh ấy nói: ‘Tôi rất vui!’ 👨‍👩‍👧‍👦\n" +
        "Tiếng Việt có dấu a\u0301 và những từ dài. " + new string('x', 100) + "😀 kết thúc.";
    var chunks = TextChunker.Split(text, 80);
    Assert(chunks.Count > 2 && chunks.All(chunk => TextChunker.Count(chunk) <= 80), "maximum graphemes");
    Assert(chunks.Any(chunk => chunk.Contains("1.350")) && chunks.Any(chunk => chunk.Contains("TP. Hồ")), "numbers and abbreviations preserved");
    Assert(chunks.Any(chunk => chunk.Contains("👨‍👩‍👧‍👦")), "emoji family not cut");
    var joined = string.Concat(chunks).Replace(" ", "");
    var source = text.Normalize(NormalizationForm.FormC).Replace(" ", "").Replace("\n", "");
    Assert(joined == source, "all content retained in order");
    Assert(TextChunker.Split("  \r\n ", 80).Count == 0, "empty input");
    Throws<ArgumentOutOfRangeException>(() => TextChunker.Split("abc", 1));
    return Task.CompletedTask;
}

async Task TestRelocation()
{
    var original = Path.Combine(workspace, "Tiếng Việt original");
    var sample = Path.Combine(workspace, "sample.wav"); Fixtures.WriteWav(sample, 16000, 1);
    string voiceId; string outputId;
    await using (var app = new ApplicationService(new(original), new FakeProvisioner(), new FakeSpeechEngine()) { RequireVoiceConsent = false })
    {
        var voice = app.ImportVoice(sample, "Giọng của tôi", "Xin chào, đây là mẫu giọng.");
        voiceId = voice.Id;
        var output = await app.GenerateAsync(new(voice.Id, "Xin chào thế giới. Đây là bản kiểm tra."));
        outputId = output.Id;
        Assert(!Path.IsPathRooted(output.FilePath) && !Path.IsPathRooted(voice.FilePath), "no drive-letter metadata");
        Assert(app.Snapshot.Job.State == "completed" && app.Snapshot.Outputs.Count == 1, "completed output");
    }
    var moved = Path.Combine(workspace, "Moved folder khác máy");
    CopyDirectory(original, moved);
    await using var reopened = new ApplicationService(new(moved), new FakeProvisioner(), new FakeSpeechEngine());
    Assert(reopened.GetVoicePath(voiceId).StartsWith(moved, StringComparison.Ordinal), "relocated voice path");
    Assert(File.Exists(reopened.GetOutputPath(outputId)) && reopened.Snapshot.Voices[0].Name == "Giọng của tôi", "relocated library");
}

async Task TestCancel()
{
    var directory = Path.Combine(workspace, "cancel");
    var sample = Path.Combine(workspace, "cancel-sample.wav"); Fixtures.WriteWav(sample, 16000, 1);
    var engine = new FakeSpeechEngine { Block = true };
    await using var app = new ApplicationService(new(directory), new FakeProvisioner(), engine) { RequireVoiceConsent = false };
    var voice = app.ImportVoice(sample, "");
    Assert(voice.Name == "cancel-sample", "blank optional import name defaults to source filename");
    var job = app.GenerateAsync(new(voice.Id, "Một đoạn đang chạy."));
    await engine.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    await ThrowsAsync<InvalidOperationException>(() => app.GenerateAsync(new(voice.Id, "Tác vụ thứ hai.")));
    Throws<InvalidOperationException>(() => app.UpdateSettings(new()));
    app.Cancel();
    await ThrowsAsync<OperationCanceledException>(() => job);
    Assert(app.Snapshot.Job.State == "cancelled" && app.Snapshot.Outputs.Count == 0 && engine.Stops > 0, "cancel state and real stop");
    Assert(!Directory.EnumerateFiles(Path.Combine(directory, "data", "outputs"), "*.wav", SearchOption.AllDirectories).Any(), "no partial final WAV");
    Assert(!Directory.EnumerateFiles(Path.Combine(directory, "data", "temp"), "*.wav", SearchOption.AllDirectories).Any(), "temporary chunk cleanup");
    engine.Block = false;
    await app.GenerateAsync(new(voice.Id, "Lượt mới sau khi dừng."));
    Assert(app.Snapshot.Outputs.Count == 1, "recover after cancel");
}

async Task TestFallback()
{
    var sample = Path.Combine(workspace, "fallback-sample.wav"); Fixtures.WriteWav(sample, 16000, 1);
    var provisioner = new FakeProvisioner { AutoBackend = "vulkan" };
    var engine = new FakeSpeechEngine { FailGpu = true };
    await using var app = new ApplicationService(new(Path.Combine(workspace, "fallback")), provisioner, engine) { RequireVoiceConsent = false };
    var voice = app.ImportVoice(sample);
    var output = await app.GenerateAsync(new(voice.Id, "Thử GPU và chuyển về CPU."));
    Assert(output.Backend == "cpu" && provisioner.Requests.SequenceEqual(["auto", "cpu"]), "one CPU fallback");
    Assert(app.Snapshot.Engine.Message.Contains("CPU") && app.Snapshot.Job.EffectiveBackend == "cpu", "explicit actual backend");
    // A GPU that never finishes a chunk is restarted twice, then abandoned for CPU.
    Assert(engine.Starts == 4, "two GPU restarts before CPU, got " + engine.Starts);
    await app.GenerateAsync(new(voice.Id, "Tái dùng CPU đang nạp."));
    Assert(engine.Starts == 4 && provisioner.Requests.Count == 2, "loaded model reused between jobs");
}

Task TestSrtParse()
{
    var srt = "﻿1\r\n00:00:01,000 --> 00:00:02,500\r\n<i>Xin chào</i>\r\nbạn {\\an8}nhé\r\n\r\n" +
        "2\r\n00:00:04.2 --> 00:00:06,000 X1:10\r\nCâu hai\r\n3\r\n00:00:07,000 --> 00:00:08,000\r\n♪\r\n";
    var cues = SrtParser.Parse(srt);
    Assert(cues.Count == 3, "three cues, got " + cues.Count);
    Assert(cues[0].Text == "Xin chào bạn nhé" && cues[0].Start == 1 && cues[0].End == 2.5, "tags stripped, lines joined: " + cues[0].Text);
    Assert(cues[1].Start == 4.2 && cues[1].Text == "Câu hai", "dot milliseconds and missing blank line: " + cues[1].Text);
    var windows = SrtParser.Windows(cues);
    Assert(Math.Abs(windows[0] - 3.1) < 1e-9 && Math.Abs(windows[2] - 1) < 1e-9, "window borrows silence until the next cue");
    Throws<ArgumentException>(() => SrtParser.Parse("Chỉ là văn bản"));
    Throws<ArgumentException>(() => SrtParser.Parse("1\n00:00:03,000 --> 00:00:02,000\nNgược\n"));
    return Task.CompletedTask;
}

async Task TestSrtDub()
{
    var sample = Path.Combine(workspace, "srt-sample.wav"); Fixtures.WriteWav(sample, 16000, 1);
    // Natural reading takes 1.5 s per cue in this fake engine.
    var engine = new FakeSpeechEngine { SecondsPerCall = 1.5 };
    await using var app = new ApplicationService(new(Path.Combine(workspace, "srt")), new FakeProvisioner(), engine) { RequireVoiceConsent = false };
    var voice = app.ImportVoice(sample, "Giọng SRT", "một hai ba bốn năm sáu bảy tám");
    // Cue 1 has room (2 s until cue 2). Cue 2 has 0.6 s, so it must be fitted. Cue 3 has no speech.
    var srt = "1\n00:00:00,500 --> 00:00:01,500\nMột câu ngắn.\n\n2\n00:00:02,600 --> 00:00:03,200\nCâu thứ hai khá là dài so với khung thời gian rất ngắn này.\n\n" +
        "3\n00:00:03,300 --> 00:00:05,000\n<i></i>\n\n4\n00:00:05,000 --> 00:00:06,000\nHết.\n";
    var output = await app.GenerateSrtAsync(new(voice.Id, srt, "Lồng tiếng"));
    Assert(Math.Abs(output.DurationSeconds - 6) < 0.001, "WAV lasts until the last cue end: " + output.DurationSeconds);
    Assert(engine.Durations.Any(d => d is not null), "the long cue is fitted with duration_sec");
    Assert(engine.Durations.Count is 3 or 4, "empty cue is not synthesized: " + engine.Durations.Count);
    var path = app.GetOutputPath(output.Id);
    var info = WavFile.Inspect(path);
    using var stream = File.OpenRead(path);
    short SampleAt(double seconds)
    {
        stream.Position = info.Segments[0].Offset + (long)(seconds * info.SampleRate) * 2;
        var buffer = new byte[2]; stream.ReadExactly(buffer); return BitConverter.ToInt16(buffer);
    }
    bool Speech(double from) => Enumerable.Range(0, 40).Any(i => SampleAt(from + i / 1000.0) != 0);
    Assert(SampleAt(0.2) == 0 && SampleAt(2.55) == 0 && SampleAt(4.0) == 0, "silence before and between cues");
    Assert(Speech(0.5) && Speech(2.6) && Speech(5.0), "speech starts at each cue timestamp");
}

async Task TestConsent()
{
    var sample = Path.Combine(workspace, "consent-sample.wav"); Fixtures.WriteWav(sample, 16000, 2);
    var commitment = new Commitment("1.0", "CAM KẾT THỬ\nKhông dùng để lừa đảo.");
    var root = Path.Combine(workspace, "consent");
    await using var app = new ApplicationService(new(root), new FakeProvisioner(), new FakeSpeechEngine()) { Commitment = commitment };
    var unsigned = app.ImportVoice(sample, "Chưa ký");
    await ThrowsAsync<InvalidOperationException>(() => app.GenerateAsync(new(unsigned.Id, "Không được tạo.")));
    // Consent must be explicit and match the wording shown.
    Throws<ArgumentException>(() => app.SignConsent(unsigned.Id, new(false, commitment.Sha256)));
    Throws<ArgumentException>(() => app.SignConsent(unsigned.Id, new(true, "khac")));
    var consent = app.SignConsent(unsigned.Id, new(true, commitment.Sha256));
    Assert(consent.ReferenceSha256 == ConsentLedger.HashFile(app.GetVoicePath(unsigned.Id)), "reference audio hash recorded");
    var printable = File.ReadAllText(Path.Combine(root, "data", "voices", unsigned.Id, "cam-ket.txt"));
    Assert(printable.Contains("Không dùng để lừa đảo.") && printable.Contains(commitment.Sha256) && printable.Contains(consent.Id), "printable commitment");
    var signedOnImport = app.ImportVoice(sample, "Ký khi clone", "", new(true, commitment.Sha256), "mau.wav");
    Assert(app.GetConsent(signedOnImport.Id) is { VoiceName: "Ký khi clone" }, "consent stored with the clone");
    var output = await app.GenerateAsync(new(unsigned.Id, "Đã ký nên được tạo."));
    var provenance = WavFile.ReadProvenance(app.GetOutputPath(output.Id)) ?? throw new InvalidOperationException("No provenance chunk.");
    using (var json = JsonDocument.Parse(provenance))
    {
        Assert(json.RootElement.GetProperty("ai_generated").GetBoolean() && json.RootElement.GetProperty("consent_id").GetString() == consent.Id,
            "WAV carries AI marking and consent id");
        Assert(json.RootElement.GetProperty("installation_id").GetString() == app.Ledger.InstallationId, "installation id in WAV");
    }
    Assert(Math.Abs(WavFile.Inspect(app.GetOutputPath(output.Id)).DurationSeconds - 1) < 0.001, "marking leaves audio untouched");
    Assert(app.Ledger.Verify() is null, "ledger chain intact");
    var lines = File.ReadAllLines(app.Ledger.LedgerPath);
    Assert(lines.Length == 3 && lines[2].Contains(ConsentLedger.HashFile(app.GetOutputPath(output.Id))), "consents and output hash logged");
    File.WriteAllLines(app.Ledger.LedgerPath, [lines[0], lines[1].Replace("Ký khi clone", "Tên Khác"), lines[2]]);
    Assert(app.Ledger.Verify() is { } broken && broken.Contains('2'), "editing a record is detected");
    File.WriteAllLines(app.Ledger.LedgerPath, [lines[0], lines[2]]);
    Assert(app.Ledger.Verify() is not null, "removing a record is detected");
}

async Task TestLiveQueue()
{
    var sample = Path.Combine(workspace, "live-sample.wav"); Fixtures.WriteWav(sample, 16000, 1);
    var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var engine = new FakeSpeechEngine { Gate = gate };
    var paths = new PortablePaths(Path.Combine(workspace, "live"));
    await using var app = new ApplicationService(paths, new FakeProvisioner(), engine) { RequireVoiceConsent = false };
    var voice = app.ImportVoice(sample, "Giọng");
    var queue = new ScriptQueue(app, paths);
    queue.AddMany([new("Một", voice.Id, "Kịch bản một.", 1)], app.Snapshot.Settings);
    var run = queue.RunAsync(CancellationToken.None);
    await engine.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
    // While the first script is generating, more can be added and pending ones edited.
    queue.AddMany([new("Hai", voice.Id, "Kịch bản hai.", 1), new("Ba", voice.Id, "Kịch bản ba.", 1)], app.Snapshot.Settings);
    var running = queue.Snapshot.Items.Single(item => item.State == "running");
    Throws<InvalidOperationException>(() => queue.Change(running.Id, "remove"));
    var three = queue.Snapshot.Items.Single(item => item.Name == "Ba");
    queue.Change(three.Id, "remove");
    queue.Update(queue.Snapshot.Items.Single(item => item.Name == "Hai").Id, "Hai (sửa)", null, null, null);
    Assert(queue.Clear("all") == 1 && queue.Snapshot.Items.Single().Id == running.Id, "clear keeps the running script");
    queue.AddMany([new("Bốn", voice.Id, "Kịch bản bốn.", 1)], app.Snapshot.Settings);
    gate.SetResult();
    await run.WaitAsync(TimeSpan.FromSeconds(20));
    var items = queue.Snapshot.Items;
    Assert(items.Count == 2 && items.All(item => item.State == "completed"), "script added during the run was generated: " +
        string.Join(", ", items.Select(item => item.Name + "=" + item.State)));
}

async Task TestSystemVoices()
{
    var engine = new FakeSpeechEngine();
    var speech = new FakeSystemSpeech();
    var paths = new PortablePaths(Path.Combine(workspace, "system"));
    await using var app = new ApplicationService(paths, new FakeProvisioner(), engine) { SystemSpeech = speech };
    var voice = app.SystemVoices.Single();
    Assert(app.ResolveVoiceName(voice.Id) == "Microsoft An", "Windows voice resolvable by stable id");
    var output = await app.GenerateAsync(new(voice.Id, "Đây là giọng Microsoft. Không cần cam kết."));
    Assert(output.Backend == "microsoft" && engine.Starts == 0 && engine.Calls == 0, "Windows voice does not load audio.cpp");
    using (var json = JsonDocument.Parse(WavFile.ReadProvenance(app.GetOutputPath(output.Id))!))
        Assert(json.RootElement.GetProperty("voice_kind").GetString() == "windows", "provenance marks Windows voice");
    var srt = "1\n00:00:00,500 --> 00:00:01,000\nCâu này dài hơn khung nửa giây.\n\n2\n00:00:02,000 --> 00:00:03,000\nHết.\n";
    var dub = await app.GenerateSrtAsync(new(voice.Id, srt, "SRT Microsoft"));
    Assert(Math.Abs(dub.DurationSeconds - 3) < 0.001 && speech.Targets.Any(target => target is not null), "SRT with Windows voice fits windows");
    var queue = new ScriptQueue(app, paths);
    queue.AddMany([new("Kế hoạch", voice.Id, "Giọng Windows trong kế hoạch.", 1)], app.Snapshot.Settings);
    Assert(queue.Snapshot.Items.Single().VoiceName == "Microsoft An", "plan accepts Windows voices");
}

async Task TestPresetVoices()
{
    var presets = Path.Combine(workspace, "presets"); Directory.CreateDirectory(Path.Combine(presets, "voices"));
    Fixtures.WriteWav(Path.Combine(presets, "voices", "mau.wav"), 24000, 2);
    var id = Guid.NewGuid().ToString("N");
    File.WriteAllText(Path.Combine(presets, "presets.json"), JsonSerializer.Serialize(new[]
    { new { id, file = "voices/mau.wav", name = "Giọng Mẫu", description = "Nữ · trẻ", transcript = "Câu mẫu." } }));
    var root = Path.Combine(workspace, "preset-app");
    await using (var app = new ApplicationService(new(root), new FakeProvisioner(), new FakeSpeechEngine()))
    {
        Assert(app.SeedPresetVoices(presets) == 1 && app.SeedPresetVoices(presets) == 0, "preset added once");
        // A newer app ships a different sample: the library copy is refreshed once, keeping a user's rename.
        app.UpdateVoice(id, "Tên tôi đặt", "Câu mẫu.");
        File.Delete(Path.Combine(presets, "voices", "mau.wav")); Fixtures.WriteWav(Path.Combine(presets, "voices", "mau.wav"), 24000, 3);
        Assert(app.SeedPresetVoices(presets) == 1 && app.SeedPresetVoices(presets) == 0, "preset refreshed once");
        Assert(app.Snapshot.Voices.Single(item => item.Id == id) is { Name: "Tên tôi đặt", DurationSeconds: 3 }, "refresh keeps rename");
        var voice = app.Snapshot.Voices.Single(item => item.Id == id);
        Assert(voice.Preset && voice.Description == "Nữ · trẻ", "preset flagged");
        var output = await app.GenerateAsync(new(id, "Giọng có sẵn không cần cam kết."));
        using (var json = JsonDocument.Parse(WavFile.ReadProvenance(app.GetOutputPath(output.Id))!))
            Assert(json.RootElement.GetProperty("voice_kind").GetString() == "preset", "provenance marks preset");
        app.DeleteVoice(id);
    }
    await using (var reopened = new ApplicationService(new(root), new FakeProvisioner(), new FakeSpeechEngine()))
    {
        Assert(reopened.SeedPresetVoices(presets) == 0 && reopened.Snapshot.Voices.All(item => item.Id != id), "deleted preset is not re-added");
    }
}

async Task TestGpuResume()
{
    var sample = Path.Combine(workspace, "resume-sample.wav"); Fixtures.WriteWav(sample, 16000, 1);
    var provisioner = new FakeProvisioner { AutoBackend = "vulkan" };
    // Calls 3 and 4 crash: the engine dies twice in a row on chunk 3 and once more later on chunk 5.
    var engine = new FakeSpeechEngine { FailCalls = [3, 4, 7] };
    await using var app = new ApplicationService(new(Path.Combine(workspace, "resume")), provisioner, engine) { RequireVoiceConsent = false };
    var voice = app.ImportVoice(sample);
    var sentence = "Đây là một câu văn khá dài dùng để kiểm tra việc chia đoạn và tiếp tục sau khi engine dừng đột ngột. ";
    var text = string.Concat(Enumerable.Repeat(sentence, 12));
    var chunks = TextChunker.Split(text, 250).Count;
    Assert(chunks >= 5, "fixture has several chunks: " + chunks);
    var output = await app.GenerateAsync(new(voice.Id, text));
    Assert(output.Backend == "vulkan" && provisioner.Requests.SequenceEqual(["auto"]), "stays on GPU, no CPU fallback");
    Assert(engine.Calls == chunks + 3, $"each finished chunk generated once: {engine.Calls} calls for {chunks} chunks");
    Assert(engine.Starts == 4, "initial start plus three restarts, got " + engine.Starts);
    Assert(Math.Abs(output.DurationSeconds - chunks) < 0.01, "all chunks merged in order");
}

async Task TestNativeLifecycle()
{
    var root = Path.Combine(workspace, "native"); var paths = new PortablePaths(root); paths.Initialize();
    var model = Path.Combine(root, "mock-model.gguf"); File.WriteAllText(model, "mock");
    var exe = Environment.ProcessPath ?? throw new InvalidOperationException("No test apphost.");
    await using var engine = new NativeSpeechEngine(paths);
    await engine.StartAsync(new(exe, model, "cpu", Path.GetDirectoryName(exe)!), 1, CancellationToken.None);
    Assert(engine.IsRunning, "native-like server health and models readiness");
    var pidFile = Directory.EnumerateFiles(paths.Temp, "*.pid").Single();
    var pid = int.Parse(File.ReadAllText(pidFile));
    var voice = Path.Combine(paths.Voices, "sample.wav"); Fixtures.WriteWav(voice, 16000, 1);
    using var cancel = new CancellationTokenSource();
    var speech = engine.SynthesizeAsync("delayed request", voice, "sample", 1, 32, 250, Path.Combine(paths.Temp, "result.wav"), cancel.Token);
    await Task.Delay(250); cancel.Cancel();
    await ThrowsAsync<OperationCanceledException>(() => speech);
    Assert(!engine.IsRunning, "server killed after HTTP cancellation");
    try { using var process = Process.GetProcessById(pid); Assert(process.HasExited, "owned process exits"); }
    catch (ArgumentException) { }
    var badModel = Path.Combine(root, "exit-model.gguf"); File.WriteAllText(badModel, "mock");
    await ThrowsAsync<SpeechEngineException>(() => engine.StartAsync(new(exe, badModel, "cpu", Path.GetDirectoryName(exe)!), 1, CancellationToken.None));
    Assert(!engine.IsRunning, "failed process not reported ready");
}

static void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
static void Throws<T>(Action action) where T : Exception
{
    try { action(); } catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name);
}
static async Task ThrowsAsync<T>(Func<Task> action) where T : Exception
{
    try { await action(); } catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name);
}
static void CopyDirectory(string source, string destination)
{
    Directory.CreateDirectory(destination);
    foreach (var file in Directory.EnumerateFiles(source)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
    foreach (var directory in Directory.EnumerateDirectories(source)) CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
}

sealed class FakeProvisioner : IRuntimeProvisioner
{
    public string AutoBackend { get; init; } = "cpu";
    public List<string> Requests { get; } = [];
    public Task<RuntimeSelection> PrepareAsync(string requestedBackend, IProgress<SetupProgress> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested(); Requests.Add(requestedBackend);
        progress.Report(new("model", "Model ready", 100));
        return Task.FromResult(new RuntimeSelection("mock.exe", "mock.gguf", requestedBackend == "auto" ? AutoBackend : requestedBackend, "mock"));
    }
}

sealed class FixedProvisioner(RuntimeSelection runtime) : IRuntimeProvisioner
{
    public Task<RuntimeSelection> PrepareAsync(string requestedBackend, IProgress<SetupProgress> progress, CancellationToken token)
    { token.ThrowIfCancellationRequested(); return Task.FromResult(runtime); }
}

sealed class FakeSystemSpeech : ISystemSpeech
{
    public List<double?> Targets { get; } = [];
    public IReadOnlyList<SystemVoice> Voices() => [new(SystemVoice.StableId("MSTTS_V110_viVN_An"), "Microsoft An", "vi-VN", "male", "MSTTS_V110_viVN_An")];
    public Task SynthesizeAsync(SystemVoice voice, string text, double speed, string destination, CancellationToken token, double? targetSeconds = null)
    {
        Targets.Add(targetSeconds);
        token.ThrowIfCancellationRequested();
        Fixtures.WriteWav(destination, 22050, Math.Min(targetSeconds ?? 1.2, 1.2));
        return Task.CompletedTask;
    }
}

sealed class FakeSpeechEngine : ISpeechEngine
{
    public bool IsRunning { get; private set; }
    public bool Block { get; set; }
    public bool FailGpu { get; init; }
    public HashSet<int> FailCalls { get; init; } = [];
    public int Calls { get; private set; }
    public List<double?> Durations { get; } = [];
    public TaskCompletionSource? Gate { get; set; }
    public double SecondsPerCall { get; init; } = 1;
    public int Starts { get; private set; }
    public int Stops { get; private set; }
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private string _backend = "cpu";
    public Task StartAsync(RuntimeSelection runtime, int threads, CancellationToken token)
    { token.ThrowIfCancellationRequested(); _backend = runtime.EffectiveBackend; IsRunning = true; Starts++; return Task.CompletedTask; }
    public async Task SynthesizeAsync(string text, string voicePath, string referenceText, double speed, int steps,
        int chunkSize, string destination, CancellationToken token, double? durationSeconds = null)
    {
        Entered.TrySetResult();
        Durations.Add(durationSeconds);
        if (Gate is { } gate) await gate.Task.WaitAsync(token);
        Calls++;
        if (FailCalls.Contains(Calls)) { IsRunning = false; throw new SpeechEngineException("Mất kết nối với engine."); }
        if (FailGpu && _backend != "cpu") throw new SpeechEngineException("GPU memory failure");
        if (Block) await Task.Delay(Timeout.Infinite, token);
        token.ThrowIfCancellationRequested(); Fixtures.WriteWav(destination, 16000, durationSeconds ?? SecondsPerCall, true);
    }
    public Task StopAsync() { IsRunning = false; Stops++; return Task.CompletedTask; }
    public ValueTask DisposeAsync() { IsRunning = false; return ValueTask.CompletedTask; }
}

static class Fixtures
{
    public static void WriteWav(string path, int sampleRate, double seconds, bool extraHeader = false, bool stereo = false)
    {
        var channels = stereo ? 2 : 1;
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        using var writer = new BinaryWriter(stream, Encoding.ASCII);
        var frames = (int)Math.Round(sampleRate * seconds);
        var dataLength = frames * channels * 2;
        writer.Write("RIFF"u8); writer.Write((uint)(36 + dataLength + (extraHeader ? 12 : 0))); writer.Write("WAVE"u8);
        if (extraHeader) { writer.Write("JUNK"u8); writer.Write(3u); writer.Write(new byte[] { 1, 2, 3, 0 }); }
        writer.Write("fmt "u8); writer.Write(16u); writer.Write((ushort)1); writer.Write((ushort)channels);
        writer.Write(sampleRate); writer.Write(sampleRate * channels * 2); writer.Write((ushort)(channels * 2)); writer.Write((ushort)16);
        writer.Write("data"u8); writer.Write((uint)dataLength);
        for (var i = 0; i < frames; i++) for (var channel = 0; channel < channels; channel++)
            writer.Write((short)(Math.Sin(i * 2 * Math.PI * 220 / sampleRate) * 1200));
    }

    public static async Task RunServerAsync(string configPath)
    {
        using var config = JsonDocument.Parse(File.ReadAllText(configPath));
        var model = config.RootElement.GetProperty("models")[0];
        if (model.GetProperty("path").GetString()!.Contains("exit-model")) { Environment.ExitCode = 42; return; }
        var id = model.GetProperty("id").GetString();
        File.WriteAllText(Path.ChangeExtension(configPath, ".pid"), Environment.ProcessId.ToString());
        var listener = new TcpListener(IPAddress.Loopback, config.RootElement.GetProperty("port").GetInt32());
        listener.Start();
        while (true)
        {
            var client = await listener.AcceptTcpClientAsync();
            _ = HandleClientAsync(client, id);
        }
    }

    private static async Task HandleClientAsync(TcpClient client, string? modelId)
    {
        using (client)
        {
            var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            var request = await reader.ReadLineAsync() ?? "";
            while (!string.IsNullOrEmpty(await reader.ReadLineAsync())) { }
            string body;
            if (request.StartsWith("GET /health ", StringComparison.Ordinal)) body = "{\"status\":\"ok\",\"models\":1}";
            else if (request.StartsWith("GET /v1/models ", StringComparison.Ordinal)) body = JsonSerializer.Serialize(new { data = new[] { new { id = modelId } } });
            else { await Task.Delay(TimeSpan.FromMinutes(1)); body = "{}"; }
            var bytes = Encoding.UTF8.GetBytes(body);
            var header = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(header); await stream.WriteAsync(bytes);
        }
    }
}
