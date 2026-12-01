namespace CloneVoice.Core;

public sealed class ApplicationService : IAsyncDisposable
{
    private readonly PortablePaths _paths;
    private readonly IRuntimeProvisioner _provisioner;
    private readonly ISpeechEngine _speech;
    private readonly object _sync = new();
    private readonly List<VoiceRecord> _voices = [];
    private readonly List<OutputRecord> _outputs = [];
    private readonly Dictionary<string, VoiceConsent> _consents = [];
    private readonly ConsentLedger _ledger;
    public const string Version = "0.5.0";
    /// <summary>The commitment shown in the clone form. Required to sign consent.</summary>
    public Commitment? Commitment { get; init; }
    /// <summary>When true, a voice cannot be used for generation until its owner signed the commitment.</summary>
    public bool RequireVoiceConsent { get; init; } = true;
    public ConsentLedger Ledger => _ledger;
    /// <summary>Microsoft voices installed in Windows. Optional: null on hosts without them.</summary>
    public ISystemSpeech? SystemSpeech { get; init; }
    private IReadOnlyList<SystemVoice>? _systemVoices;

    public IReadOnlyList<SystemVoice> SystemVoices
    {
        get
        {
            if (_systemVoices is not null || SystemSpeech is null) return _systemVoices ?? [];
            try { _systemVoices = SystemSpeech.Voices(); }
            catch (Exception exception) { WriteDiagnostic("Windows voices: " + exception.Message); _systemVoices = []; }
            return _systemVoices;
        }
    }

    /// <summary>Re-reads the Windows voice list, e.g. after a voice pack was installed.</summary>
    public void RefreshSystemVoices() => _systemVoices = null;

    public SystemVoice? FindSystemVoice(string id) => SystemVoices.FirstOrDefault(voice => voice.Id == id);

    /// <summary>Display name of a library voice or a Windows voice; throws when neither exists.</summary>
    public string ResolveVoiceName(string id)
    {
        PortablePaths.ValidateId(id);
        lock (_sync)
        {
            var voice = _voices.FirstOrDefault(item => item.Id == id);
            if (voice is not null) return voice.Name;
        }
        return FindSystemVoice(id)?.Name ?? throw new KeyNotFoundException("Không tìm thấy giọng đã chọn.");
    }
    private AppSettings _settings;
    private JobState _job = new("idle", "Chọn giọng và nhập nội dung để bắt đầu.");
    private SetupState _setup = new("idle", "Chưa chuẩn bị engine và model.");
    private EngineState _engine = new("idle", null, "Chưa khởi động engine.", false);
    private RuntimeSelection? _runtime;
    private string? _preparedBackend;
    private int _preparedThreads;
    private int _preparedWorkers;
    private CancellationTokenSource? _operation;
    private TaskCompletionSource? _operationFinished;
    private bool _disposed;

    public event Action? Changed;
    public ApplicationSnapshot Snapshot
    {
        get { lock (_sync) return new(_settings, _voices.ToArray(), _outputs.ToArray(), _job, _setup,
            _engine with { Running = _speech.IsRunning, ParallelWorkers = _speech.IsRunning ? WorkerCount : 0 }); }
    }

    public ApplicationService(PortablePaths paths, IRuntimeProvisioner provisioner)
        : this(paths, provisioner, new SpeechWorkerPool(paths)) { }

    public ApplicationService(PortablePaths paths, IRuntimeProvisioner provisioner, ISpeechEngine speechEngine)
    {
        _paths = paths;
        _provisioner = provisioner;
        _speech = speechEngine;
        paths.Initialize();
        _ledger = new ConsentLedger(paths, Version);
        _settings = ValidateSettings(JsonStorage.Read(Path.Combine(paths.Data, "settings.json"), new AppSettings()));
        LoadLibrary();
        _engine = _engine with { RequestedBackend = _settings.Backend };
    }

    public VoiceRecord ImportVoice(string sourcePath, string? name = null, string? transcript = null,
        VoiceConsentInput? consent = null, string? originalFileName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        if (consent is not null) ValidateConsent(consent);
        lock (_sync)
        {
            EnsureIdle();
            var id = Guid.NewGuid().ToString("N");
            var directory = Path.Combine(_paths.Voices, id);
            _paths.EnsureOwned(directory);
            Directory.CreateDirectory(directory);
            try
            {
                var file = Path.Combine(directory, "reference.wav");
                var info = ReferenceAudio.Normalize(sourcePath, file);
                var voice = new VoiceRecord(id, ValidateName(string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(sourcePath) : name),
                    ValidateTranscript(transcript ?? ""), _paths.Relative(file), info.DurationSeconds, DateTimeOffset.Now);
                JsonStorage.Write(Path.Combine(directory, "voice.json"), voice);
                if (consent is not null) WriteConsent(voice, consent, originalFileName ?? Path.GetFileName(sourcePath));
                _voices.Insert(0, voice);
                Notify();
                return voice;
            }
            catch { CleanupDirectory(directory); throw; }
        }
    }

    public VoiceRecord UpdateVoice(string id, string name, string transcript)
    {
        PortablePaths.ValidateId(id);
        lock (_sync)
        {
            EnsureIdle();
            var index = _voices.FindIndex(voice => voice.Id == id);
            if (index < 0) throw new KeyNotFoundException("Không tìm thấy giọng đã chọn.");
            var voice = _voices[index] with { Name = ValidateName(name), Transcript = ValidateTranscript(transcript) };
            var metadata = Path.Combine(_paths.Voices, id, "voice.json");
            _paths.EnsureOwned(metadata);
            JsonStorage.Write(metadata, voice);
            _voices[index] = voice;
            Notify();
            return voice;
        }
    }

    public void DeleteVoice(string id)
    {
        PortablePaths.ValidateId(id);
        lock (_sync)
        {
            EnsureIdle();
            var voice = _voices.FirstOrDefault(voice => voice.Id == id) ?? throw new KeyNotFoundException("Không tìm thấy giọng.");
            var directory = Path.Combine(_paths.Voices, id);
            _paths.EnsureOwned(directory);
            // Remove exactly the files created for this voice; keep unknown files for recovery.
            foreach (var file in new[] { "reference.wav", "voice.json" })
            {
                var path = Path.Combine(directory, file);
                _paths.EnsureOwned(path);
                File.Delete(path);
            }
            if (!Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
            _voices.Remove(voice);
            Notify();
        }
    }

    public void UpdateSettings(AppSettings settings)
    {
        settings = ValidateSettings(settings);
        lock (_sync)
        {
            EnsureIdle();
            var path = Path.Combine(_paths.Data, "settings.json");
            _paths.EnsureOwned(path);
            JsonStorage.Write(path, settings);
            var requiresRestart = settings.Backend != _settings.Backend || settings.Threads != _settings.Threads ||
                settings.Parallelism != _settings.Parallelism;
            _settings = settings;
            if (requiresRestart)
                _engine = new("idle", _engine.Backend, "Chế độ mới sẽ áp dụng khi chuẩn bị hoặc tạo âm thanh.", _speech.IsRunning, settings.Backend);
            Notify();
        }
    }

    private sealed record PresetVoice(string Id, string File, string Name, string Description, string Transcript);

    /// <summary>
    /// Adds the synthetic voices shipped in <paramref name="presetDirectory"/> to the library once, and refreshes an
    /// added preset when a newer app ships a different sample. A preset the user deletes is remembered in
    /// data/preset-voices.json and not added back. Returns how many presets were added or refreshed.
    /// </summary>
    public int SeedPresetVoices(string presetDirectory)
    {
        var manifest = Path.Combine(presetDirectory, "presets.json");
        if (!File.Exists(manifest)) return 0;
        var presets = System.Text.Json.JsonSerializer.Deserialize<List<PresetVoice>>(File.ReadAllText(manifest),
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? [];
        var ledger = Path.Combine(_paths.Data, "preset-voices.json");
        _paths.EnsureOwned(ledger);
        var seeded = JsonStorage.Read(ledger, new List<string>());
        var added = 0;
        lock (_sync)
        {
            for (var order = 0; order < presets.Count; order++)
            {
                var preset = presets[order];
                PortablePaths.ValidateId(preset.Id);
                // Fixed early dates keep presets below the user's own voices, in manifest order.
                var listedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(-order);
                var source = Path.GetFullPath(Path.Combine(presetDirectory, preset.File));
                if (!source.StartsWith(Path.GetFullPath(presetDirectory), StringComparison.OrdinalIgnoreCase) || !File.Exists(source)) continue;
                var sourceHash = ConsentLedger.HashFile(source);
                var directory = Path.Combine(_paths.Voices, preset.Id);
                var reference = Path.Combine(directory, "reference.wav");
                var stamp = Path.Combine(directory, "preset-source.sha256");
                var existingIndex = _voices.FindIndex(voice => voice.Id == preset.Id);
                if (existingIndex >= 0)
                {
                    // A newer app version may ship a better sample: refresh it, keeping a name the user chose.
                    var existing = _voices[existingIndex];
                    if (!existing.Preset || (File.Exists(stamp) && File.ReadAllText(stamp).Trim() == sourceHash)) continue;
                    _paths.EnsureOwned(reference);
                    File.Delete(reference);
                    var refreshed = ReferenceAudio.Normalize(source, reference);
                    var updated = existing with { Transcript = preset.Transcript, DurationSeconds = refreshed.DurationSeconds,
                        Description = preset.Description, CreatedAt = listedAt };
                    JsonStorage.Write(Path.Combine(directory, "voice.json"), updated);
                    _paths.EnsureOwned(stamp);
                    File.WriteAllText(stamp, sourceHash);
                    _voices[existingIndex] = updated;
                    added++;
                    continue;
                }
                if (seeded.Contains(preset.Id)) continue;
                _paths.EnsureOwned(directory);
                Directory.CreateDirectory(directory);
                if (File.Exists(reference)) File.Delete(reference);
                var info = ReferenceAudio.Normalize(source, reference);
                var voice = new VoiceRecord(preset.Id, preset.Name, preset.Transcript, _paths.Relative(reference), info.DurationSeconds,
                    listedAt, Preset: true, Description: preset.Description);
                JsonStorage.Write(Path.Combine(directory, "voice.json"), voice);
                _paths.EnsureOwned(stamp);
                File.WriteAllText(stamp, sourceHash);
                _voices.Add(voice);
                seeded.Add(preset.Id);
                added++;
            }
            _voices.Sort((left, right) => right.CreatedAt.CompareTo(left.CreatedAt));
        }
        if (added > 0) { JsonStorage.Write(ledger, seeded); Notify(); }
        return added;
    }

    public VoiceConsent? GetConsent(string voiceId)
    {
        lock (_sync) return _consents.GetValueOrDefault(voiceId);
    }

    /// <summary>Signs the commitment for a voice saved before consent existed (or re-signs after a new version).</summary>
    public VoiceConsent SignConsent(string voiceId, VoiceConsentInput input)
    {
        PortablePaths.ValidateId(voiceId);
        ValidateConsent(input);
        lock (_sync)
        {
            EnsureIdle();
            var voice = _voices.FirstOrDefault(item => item.Id == voiceId) ?? throw new KeyNotFoundException("Không tìm thấy giọng.");
            var consent = WriteConsent(voice, input, null);
            Notify();
            return consent;
        }
    }

    private void ValidateConsent(VoiceConsentInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var commitment = Commitment ?? throw new InvalidOperationException("Thiếu nội dung bản cam kết. Hãy cài lại app.");
        if (!input.Accepted) throw new ArgumentException("Hãy đọc và tích chọn đồng ý bản cam kết trước khi lưu giọng.");
        if (!string.Equals(input.CommitmentSha256, commitment.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Bản cam kết đã thay đổi. Hãy mở lại và đọc bản mới trước khi đồng ý.");
    }

    private VoiceConsent WriteConsent(VoiceRecord voice, VoiceConsentInput input, string? originalFileName)
    {
        var commitment = Commitment!;
        var reference = _paths.Resolve(voice.FilePath);
        var consent = new VoiceConsent(Guid.NewGuid().ToString("N"), voice.Id, voice.Name, DateTimeOffset.Now, commitment.Version, commitment.Sha256,
            ConsentLedger.HashFile(reference), voice.DurationSeconds, Environment.MachineName, Environment.UserName,
            _ledger.InstallationId, Version, LicenseId: LicenseGate.LicenseId);
        var entry = _ledger.Append("voice-consent", new { consent, originalFileName });
        consent = consent with { LedgerSequence = entry.Seq, LedgerHash = entry.Hash };
        var directory = Path.Combine(_paths.Voices, voice.Id);
        var json = Path.Combine(directory, "consent.json");
        var printable = Path.Combine(directory, "cam-ket.txt");
        _paths.EnsureOwned(json);
        _paths.EnsureOwned(printable);
        JsonStorage.Write(json, consent);
        // A printable copy of exactly what was accepted (Luật Bảo vệ dữ liệu cá nhân, Điều 9 khoản 3).
        File.WriteAllText(printable, string.Join(Environment.NewLine,
            "BẢN XÁC NHẬN CAM KẾT ĐIỆN TỬ",
            "Người dùng đã tích chọn \"Tôi đã đọc và đồng ý\" bản cam kết dưới đây trước khi lưu giọng.",
            $"Tên giọng trong phần mềm: {voice.Name} (mã {voice.Id})",
            $"Thời điểm xác nhận: {consent.AcceptedAt:dd/MM/yyyy HH:mm:ss zzz}",
            $"Bản thu mẫu: {originalFileName ?? "(không rõ)"}, {consent.ReferenceSeconds:0.0} giây, SHA-256 {consent.ReferenceSha256}",
            $"Máy tính: {consent.MachineName} · Tài khoản Windows: {consent.WindowsUser} · Mã cài đặt: {consent.InstallationId}" +
                (consent.LicenseId is null ? "" : $" · Mã bản quyền: {consent.LicenseId}"),
            $"Phần mềm: CloneVoice {consent.ApplicationVersion} · Bản cam kết {consent.CommitmentVersion}, SHA-256 {consent.CommitmentSha256}",
            $"Mã cam kết: {consent.Id} · Bản ghi số {consent.LedgerSequence} trong sổ bằng chứng, mã băm {consent.LedgerHash}",
            "", "──────── NỘI DUNG ĐÃ ĐỒNG Ý ────────", "", commitment.Text), new System.Text.UTF8Encoding(true));
        _consents[voice.Id] = consent;
        return consent;
    }

    public string GetVoicePath(string id)
    {
        PortablePaths.ValidateId(id);
        lock (_sync) return _paths.Resolve((_voices.FirstOrDefault(voice => voice.Id == id)
            ?? throw new KeyNotFoundException("Không tìm thấy giọng.")).FilePath);
    }

    public string GetOutputPath(string id)
    {
        PortablePaths.ValidateId(id);
        lock (_sync) return _paths.Resolve((_outputs.FirstOrDefault(output => output.Id == id)
            ?? throw new KeyNotFoundException("Không tìm thấy kết quả.")).FilePath);
    }

    public async Task PrepareAsync(CancellationToken cancellationToken = default)
    {
        var operation = BeginOperation(cancellationToken);
        try
        {
            SetJob(new("preparing", "Đang chuẩn bị engine và model.", StartedAt: DateTimeOffset.Now));
            await PrepareInternalAsync(operation, force: true);
            SetJob(new("idle", "Engine sẵn sàng. Chọn giọng và nhập nội dung.", EffectiveBackend: _runtime?.EffectiveBackend));
        }
        catch (Exception) when (operation.IsCancellationRequested)
        {
            await _speech.StopAsync();
            SetCancelled("Đã dừng chuẩn bị. Phần tải đã hoàn tất được giữ lại.");
            throw new OperationCanceledException(operation.Token);
        }
        catch (Exception exception)
        {
            await _speech.StopAsync();
            SetFailure(exception);
            throw;
        }
        finally { EndOperation(operation); }
    }

    public Task<OutputRecord> GenerateAsync(GenerationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return GenerateCoreAsync(request, "đoạn", "Đang ghép và kiểm tra WAV hoàn chỉnh.", job =>
        {
            var chunks = TextChunker.Split(request.Text, job.Settings.ChunkSize);
            if (chunks.Count == 0) throw new ArgumentException("Nội dung không có văn bản để đọc.");
            if (job.System is { } system)
                return new JobPlan(chunks.Count,
                    (_, index, destination, token) => SystemSpeech!.SynthesizeAsync(system, chunks[index], job.Speed, destination, token),
                    (files, merged, token) => WavFile.MergeAsync(files, merged, token), "microsoft");
            return new JobPlan(chunks.Count,
                (worker, index, destination, token) => worker.SynthesizeAsync(chunks[index], job.VoicePath, job.Voice.Transcript,
                    job.Speed, job.Settings.Steps, job.Settings.ChunkSize, destination, token),
                (files, merged, token) => WavFile.MergeAsync(files, merged, token));
        }, cancellationToken);
    }

    /// <summary>
    /// Dubs an SRT file: every cue starts exactly at its timestamp. A cue may run into the silence before the next
    /// cue; when it would not fit even then, the model is asked for that exact duration, and any remaining overrun
    /// is cut with a short fade. The WAV lasts until the end of the last cue.
    /// </summary>
    public Task<OutputRecord> GenerateSrtAsync(GenerationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return GenerateCoreAsync(request, "câu", "Đang đặt các câu vào đúng mốc thời gian.", job =>
        {
            var all = SrtParser.Parse(request.Text);
            var windows = SrtParser.Windows(all);
            var spoken = Enumerable.Range(0, all.Count).Where(index => all[index].Text.Length > 0).ToArray();
            var wordsPerSecond = SpeakingRate(job.Voice);
            Task Speak(ISpeechEngine worker, string text, string destination, CancellationToken token, double? target) =>
                job.System is { } system
                    ? SystemSpeech!.SynthesizeAsync(system, text, job.Speed, destination, token, target)
                    : worker.SynthesizeAsync(text, job.VoicePath, job.Voice.Transcript, job.Speed, job.Settings.Steps,
                        job.Settings.ChunkSize, destination, token, target);
            return new JobPlan(spoken.Length,
                async (worker, index, destination, token) =>
                {
                    var cue = all[spoken[index]];
                    var window = windows[spoken[index]];
                    // The model returns ~0.1-0.2 s more than requested; aim slightly short of the window.
                    var target = Math.Max(0.3, window > 1 ? window - 0.1 : window * 0.9);
                    var estimate = Words(cue.Text) / (wordsPerSecond * job.Speed);
                    if (estimate > window * 0.9)
                    {
                        await Speak(worker, cue.Text, destination, token, target);
                        return;
                    }
                    await Speak(worker, cue.Text, destination, token, null);
                    if (WavFile.Inspect(destination).DurationSeconds <= window + 0.05) return;
                    // Natural reading overran even the borrowed silence: regenerate it to fit.
                    var fitted = Path.ChangeExtension(destination, ".fit.wav");
                    _paths.EnsureOwned(fitted);
                    if (File.Exists(fitted)) File.Delete(fitted);
                    await Speak(worker, cue.Text, fitted, token, target);
                    _ = WavFile.Inspect(fitted);
                    File.Move(fitted, destination, overwrite: true);
                },
                (files, merged, token) => WavFile.ComposeTimelineAsync(
                    files.Select((file, index) => new TimelineClip(file, all[spoken[index]].Start, windows[spoken[index]])).ToArray(),
                    all.Max(cue => cue.End), merged, token),
                job.System is null ? null : "microsoft");
        }, cancellationToken);
    }

    private sealed record JobContext(VoiceRecord Voice, string VoicePath, AppSettings Settings, double Speed, SystemVoice? System);
    /// <summary>Backend null = the audio.cpp engine; otherwise a fixed label (e.g. "microsoft") and no engine is loaded.</summary>
    private sealed record JobPlan(int Count,
        Func<ISpeechEngine, int, string, CancellationToken, Task> Synthesize,
        Func<IReadOnlyList<string>, string, CancellationToken, Task<WavInfo>> Assemble,
        string? Backend = null);

    /// <summary>Words per second of the saved voice, from its transcript; 3.5 when unknown.</summary>
    private static double SpeakingRate(VoiceRecord voice)
    {
        var words = Words(voice.Transcript);
        return words >= 5 && voice.DurationSeconds > 1 ? Math.Clamp(words / voice.DurationSeconds, 2, 6) : 3.5;
    }

    private static int Words(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Count(word => word.Any(char.IsLetterOrDigit));

    private async Task<OutputRecord> GenerateCoreAsync(GenerationRequest request, string unit, string assembleMessage,
        Func<JobContext, JobPlan> createPlan, CancellationToken cancellationToken)
    {
        PortablePaths.ValidateId(request.VoiceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Text);
        LicenseGate.EnsureAllowed();
        var operation = BeginOperation(cancellationToken);
        string? jobDirectory = null;
        string? outputDirectory = null;
        var committed = false;
        try
        {
            VoiceRecord? library;
            AppSettings settings;
            lock (_sync)
            {
                library = _voices.FirstOrDefault(v => v.Id == request.VoiceId);
                settings = _settings;
            }
            // A Windows voice reads the text itself: nothing is cloned, so no commitment is needed.
            var system = library is null ? FindSystemVoice(request.VoiceId) ?? throw new KeyNotFoundException("Không tìm thấy giọng đã chọn.") : null;
            var voice = library ?? new VoiceRecord(system!.Id, system.Name, "", "", 0, DateTimeOffset.Now);
            var speed = request.Speed ?? settings.Speed;
            if (!double.IsFinite(speed) || speed is < 0.5 or > 2) throw new ArgumentException("Tốc độ đọc phải từ 0,5 đến 2.");
            var consent = system is null ? GetConsent(voice.Id) : null;
            if (system is null && !voice.Preset && RequireVoiceConsent && consent is null)
                throw new InvalidOperationException($"Giọng \"{voice.Name}\" chưa có cam kết sử dụng. Mở Thư viện giọng và bấm \"Ký cam kết\" trước khi tạo.");
            var voicePath = system is null ? _paths.Resolve(voice.FilePath) : "";
            if (system is null) _ = WavFile.Inspect(voicePath);
            var plan = createPlan(new JobContext(voice, voicePath, settings, speed, system));
            string Backend() => plan.Backend ?? _runtime!.EffectiveBackend;
            var total = plan.Count;
            var id = Guid.NewGuid().ToString("N");
            jobDirectory = Path.Combine(_paths.Temp, "job-" + id);
            _paths.EnsureOwned(jobDirectory);
            Directory.CreateDirectory(jobDirectory);
            var started = DateTimeOffset.Now;
            SetJob(new("preparing", "Đang chuẩn bị đọc văn bản.", TotalChunks: total, StartedAt: started));
            if (plan.Backend is null) await PrepareInternalAsync(operation, force: false, workerCount: Math.Min(settings.Parallelism, total));
            var fallbackUsed = false;
            var serialRetryUsed = false;
            var gpuRestarts = 0;
            var lastDone = -1;
            var stalled = 0;
            while (true)
            {
                var attemptWorkers = WorkerCount;
                try
                {
                    var files = await GenerateChunksAsync(plan, unit, jobDirectory, started, operation.Token);
                    operation.Token.ThrowIfCancellationRequested();
                    SetJob(new("generating", assembleMessage, total, total,
                        EffectiveBackend: Backend(), Progress: 1, StartedAt: started, ParallelWorkers: WorkerCount));
                    var merged = Path.Combine(jobDirectory, "merged.wav");
                    var info = await plan.Assemble(files, merged, operation.Token);
                    // Machine-readable AI marking and provenance (Luật Trí tuệ nhân tạo, Điều 11 khoản 2).
                    WavFile.AppendProvenance(merged,
                        system is null
                            ? voice.Preset
                                ? $"Âm thanh tạo bởi trí tuệ nhân tạo (CloneVoice), giọng tổng hợp có sẵn \"{voice.Name}\". Không phải giọng người thật."
                                : $"Âm thanh tạo bởi trí tuệ nhân tạo (CloneVoice), mô phỏng giọng \"{voice.Name}\". Không phải giọng thật."
                            : $"Âm thanh tổng hợp bằng giọng đọc máy {voice.Name} của Windows (CloneVoice). Không phải giọng người thật.",
                        "CloneVoice " + Version,
                        System.Text.Json.JsonSerializer.Serialize(new
                        {
                            ai_generated = true, generator = "CloneVoice", version = Version, installation_id = _ledger.InstallationId,
                            output_id = id, license_id = LicenseGate.LicenseId, voice_id = voice.Id,
                            voice_kind = system is not null ? "windows" : voice.Preset ? "preset" : "clone",
                            consent_id = consent?.Id,
                            consent_ledger_hash = consent?.LedgerHash,
                            created_at = DateTimeOffset.Now
                        }));
                    _ = WavFile.Inspect(merged);
                    var outputName = ValidateName(request.Name ?? $"{voice.Name} — {DateTimeOffset.Now:dd-MM HH-mm}");
                    outputDirectory = Path.Combine(_paths.Outputs, id);
                    _paths.EnsureOwned(outputDirectory);
                    var final = Path.Combine(outputDirectory, "audio.wav");
                    var output = new OutputRecord(id, outputName, voice.Id, voice.Name, request.Text,
                        _paths.Relative(final), info.DurationSeconds, Backend(), DateTimeOffset.Now);
                    lock (_sync)
                    {
                        // Publication and cancellation share the same lock: a cancelled job never publishes a partial result.
                        operation.Token.ThrowIfCancellationRequested();
                        Directory.CreateDirectory(outputDirectory);
                        File.Move(merged, final);
                        JsonStorage.Write(Path.Combine(outputDirectory, "output.json"), output);
                        _outputs.Insert(0, output);
                        committed = true;
                        _ledger.Append("output", new
                        {
                            outputId = id, licenseId = LicenseGate.LicenseId, voiceId = voice.Id, consentId = consent?.Id, name = outputName,
                            audioSha256 = ConsentLedger.HashFile(final), textSha256 = ConsentLedger.HashText(request.Text),
                            durationSeconds = info.DurationSeconds, backend = Backend()
                        });
                        _job = new("completed", "Đã tạo xong âm thanh.", total, total, id,
                            Backend(), 1, StartedAt: started, ParallelWorkers: WorkerCount);
                    }
                    Notify();
                    return output;
                }
                catch (Exception exception) when (plan.Backend is null && !operation.IsCancellationRequested && !serialRetryUsed &&
                    attemptWorkers > 1 && RecoverableEngineError(exception))
                {
                    serialRetryUsed = true;
                    await _speech.StopAsync();
                    // Finished pieces are kept; the next attempt resumes with the missing ones.
                    SetJob(new("preparing", "Nhiều luồng chưa chạy ổn. Đang tiếp tục bằng 1 luồng.",
                        TotalChunks: total, EffectiveBackend: _runtime!.EffectiveBackend, StartedAt: started));
                    WriteDiagnostic("Parallel retry at one worker: " + exception.Message);
                    try
                    {
                        await StartSelectionAsync(_runtime!, settings, operation.Token, workerCount: 1);
                        SetEngineNotice("Đang dùng 1 luồng sau lỗi xử lý nhiều đoạn; số luồng đã chọn được giữ cho lượt sau.");
                    }
                    catch (Exception startupError) when (!operation.IsCancellationRequested && !fallbackUsed &&
                        _runtime?.EffectiveBackend is "cuda" or "vulkan" && RecoverableEngineError(startupError))
                    {
                        fallbackUsed = true;
                        await _speech.StopAsync();
                        await PrepareCpuFallbackAsync(operation, startupError.Message);
                    }
                }
                catch (Exception exception) when (plan.Backend is null && !operation.IsCancellationRequested && !fallbackUsed &&
                    _runtime?.EffectiveBackend is "cuda" or "vulkan" && RecoverableEngineError(exception))
                {
                    // audio.cpp's Vulkan server can abort (0xC0000409) after many requests in one process while
                    // the same request succeeds in a fresh process. Restart the GPU engine and resume; only a GPU
                    // that fails repeatedly without finishing another piece is abandoned for the (far slower) CPU.
                    await _speech.StopAsync();
                    var done = CountFinishedChunks(jobDirectory, total);
                    stalled = done > lastDone ? 0 : stalled + 1;
                    lastDone = done;
                    var error = exception;
                    if (stalled < 2 && gpuRestarts < MaxGpuRestarts)
                    {
                        gpuRestarts++;
                        WriteDiagnostic($"GPU engine restart {gpuRestarts} at {done}/{total} {unit}: {exception.Message}");
                        SetJob(new("preparing", $"Engine GPU dừng đột ngột. Đang khởi động lại và tiếp tục từ {unit} {done + 1}/{total}.",
                            done, total, EffectiveBackend: _runtime!.EffectiveBackend, Progress: (double)done / total, StartedAt: started));
                        try
                        {
                            await StartSelectionAsync(_runtime!, settings, operation.Token, Math.Max(1, attemptWorkers));
                            continue;
                        }
                        catch (Exception startupError) when (!operation.IsCancellationRequested && RecoverableEngineError(startupError))
                        {
                            await _speech.StopAsync();
                            error = startupError;
                        }
                    }
                    fallbackUsed = true;
                    SetJob(new("preparing", $"GPU lỗi lặp lại. Đang chuyển sang CPU và tiếp tục từ {unit} {done + 1}/{total}.",
                        done, total, EffectiveBackend: "cpu", Progress: (double)done / total, StartedAt: started));
                    await PrepareCpuFallbackAsync(operation, error.Message);
                }
            }
        }
        catch (Exception) when (operation.IsCancellationRequested)
        {
            await _speech.StopAsync();
            SetCancelled("Đã dừng tạo âm thanh. Không lưu kết quả chưa hoàn chỉnh.");
            throw new OperationCanceledException(operation.Token);
        }
        catch (Exception exception)
        {
            await _speech.StopAsync();
            SetFailure(exception);
            throw;
        }
        finally
        {
            if (jobDirectory is not null) CleanupDirectory(jobDirectory);
            if (!committed && outputDirectory is not null) CleanupDirectory(outputDirectory);
            EndOperation(operation);
        }
    }

    private int WorkerCount => _speech is IParallelSpeechEngine pool ? Math.Max(1, pool.WorkerCount) : 1;

    private static bool RecoverableEngineError(Exception error) => error is
        SpeechEngineException { AllowCpuFallback: true } or System.Net.Http.HttpRequestException;

    private const int MaxGpuRestarts = 50;

    private static string ChunkPath(string directory, int index) => Path.Combine(directory, $"chunk-{index:D5}.wav");

    /// <summary>A chunk file counts only when it is a complete WAV; a partial write from a crash is removed.</summary>
    private bool IsFinishedChunk(string file)
    {
        if (!File.Exists(file)) return false;
        try { _ = WavFile.Inspect(file); return true; }
        catch (Exception exception) when (exception is InvalidDataException or IOException or EndOfStreamException)
        {
            _paths.EnsureOwned(file);
            try { File.Delete(file); } catch (IOException) { }
            return false;
        }
    }

    private int CountFinishedChunks(string directory, int total) =>
        Enumerable.Range(0, total).Count(index => IsFinishedChunk(ChunkPath(directory, index)));

    private void SetEngineNotice(string message)
    {
        lock (_sync) _engine = _engine with { Message = message };
        Notify();
    }

    private async Task<IReadOnlyList<string>> GenerateChunksAsync(JobPlan plan, string unit, string directory,
        DateTimeOffset started, CancellationToken token)
    {
        var total = plan.Count;
        var files = Enumerable.Range(0, total).Select(index => ChunkPath(directory, index)).ToArray();
        // Resume: pieces finished by an earlier attempt of this job (before an engine restart) are kept.
        var pending = Enumerable.Range(0, total).Where(index => !IsFinishedChunk(files[index])).ToArray();
        if (pending.Length == 0) return files;
        // Windows voices run one request at a time and need no audio.cpp worker.
        var count = plan.Backend is null ? Math.Min(WorkerCount, pending.Length) : 1;
        var workers = plan.Backend is not null ? [_speech] : Enumerable.Range(0, count).Select(index => _speech is IParallelSpeechEngine pool
            ? pool.GetWorker(index) : _speech).ToArray();
        var backend = plan.Backend ?? _runtime!.EffectiveBackend;
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(token);
        var nextIndex = -1;
        var completed = total - pending.Length;
        Exception? failure = null;
        SetJob(new("generating", $"Đang tạo bằng {count} luồng; {completed}/{total} {unit} hoàn tất.",
            completed, total, EffectiveBackend: backend, Progress: (double)completed / total,
            StartedAt: started, ParallelWorkers: count));

        async Task RunWorkerAsync(ISpeechEngine worker)
        {
            try
            {
                while (true)
                {
                    attempt.Token.ThrowIfCancellationRequested();
                    var slot = Interlocked.Increment(ref nextIndex);
                    if (slot >= pending.Length) return;
                    var index = pending[slot];
                    if (index % 8 == 0) LicenseGate.EnsureAllowed();
                    await plan.Synthesize(worker, index, files[index], attempt.Token);
                    _ = WavFile.Inspect(files[index]);
                    lock (_sync)
                    {
                        attempt.Token.ThrowIfCancellationRequested();
                        completed++;
                        _job = new("generating", $"Đã tạo {completed}/{total} {unit} bằng {count} luồng.",
                            completed, total, EffectiveBackend: backend,
                            Progress: (double)completed / total, StartedAt: started, ParallelWorkers: count);
                    }
                    Notify();
                }
            }
            catch (Exception error)
            {
                // Preserve the first real error; cancellation/errors caused by stopping peers must not hide it.
                if (!attempt.IsCancellationRequested && Interlocked.CompareExchange(ref failure, error, null) is null)
                {
                    attempt.Cancel();
                    try { await _speech.StopAsync(); }
                    catch (Exception stopError) { WriteDiagnostic("Worker shutdown: " + stopError.Message); }
                }
                throw;
            }
        }

        var tasks = workers.Select(RunWorkerAsync).ToArray();
        try { await Task.WhenAll(tasks); }
        catch
        {
            token.ThrowIfCancellationRequested();
            if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            throw;
        }
        token.ThrowIfCancellationRequested();
        // Slots are indexed before dispatch; completion order cannot reorder speech in the result.
        return files;
    }

    public void Cancel()
    {
        lock (_sync)
        {
            if (_operation is null || _job.State == "completed") return;
            _operation.Cancel();
            _job = _job with { State = "cancelling", Message = "Đang dừng engine…" };
        }
        // Native StopAsync kills before its first await, interrupting actual inference rather than only HTTP waiting.
        _ = StopForCancelAsync();
        Notify();
    }

    private async Task StopForCancelAsync()
    {
        try { await _speech.StopAsync(); }
        catch (Exception exception) { WriteDiagnostic("Dừng engine: " + exception.Message); }
    }

    private async Task PrepareInternalAsync(CancellationTokenSource operation, bool force, int? workerCount = null)
    {
        AppSettings settings;
        lock (_sync) settings = _settings;
        var requestedWorkers = workerCount ?? settings.Parallelism;
        if (!force && _runtime is not null && _speech.IsRunning && _preparedBackend == settings.Backend &&
            _preparedThreads == settings.Threads && _preparedWorkers == requestedWorkers)
            return;
        SetSetup(new("preparing", "Đang kiểm tra thành phần portable."));
        var progress = new InlineProgress<SetupProgress>(value =>
        {
            if (!operation.IsCancellationRequested)
                SetSetup(new("preparing", value.Message, value.Percent, value.DownloadedBytes, value.TotalBytes, value.Stage));
        });
        var selected = await _provisioner.PrepareAsync(settings.Backend, progress, operation.Token);
        operation.Token.ThrowIfCancellationRequested();
        try { await StartSelectionAsync(selected, settings, operation.Token, requestedWorkers); }
        catch (Exception exception) when (!operation.IsCancellationRequested && selected.EffectiveBackend is "cuda" or "vulkan")
        {
            await _speech.StopAsync();
            await PrepareCpuFallbackAsync(operation, exception.Message, requestedWorkers);
        }
    }

    private async Task PrepareCpuFallbackAsync(CancellationTokenSource operation, string error, int workerCount = 1)
    {
        AppSettings settings;
        lock (_sync) settings = _settings;
        WriteDiagnostic("GPU fallback: " + error);
        SetSetup(new("preparing", "GPU chưa chạy được; đang chuẩn bị CPU.", Component: "cpu"));
        var runtime = await _provisioner.PrepareAsync("cpu", new InlineProgress<SetupProgress>(p =>
            SetSetup(new("preparing", p.Message, p.Percent, p.DownloadedBytes, p.TotalBytes, p.Stage))), operation.Token);
        await StartSelectionAsync(runtime with { Notice = "GPU chưa chạy được. Đang dùng CPU; chi tiết trong data/logs/app.log." },
            settings, operation.Token, workerCount);
    }

    private async Task StartSelectionAsync(RuntimeSelection selected, AppSettings settings, CancellationToken token, int workerCount = 1)
    {
        lock (_sync) _engine = new("loading", selected.EffectiveBackend, "Đang nạp model; lần đầu có thể lâu hơn.", false, settings.Backend);
        SetSetup(new("loading", $"Đang chuẩn bị tối đa {workerCount} luồng và nạp OmniVoice.", Component: "model"));
        if (_speech is IParallelSpeechEngine pool)
            await pool.StartWorkersAsync(selected, settings.Threads, workerCount, token);
        else await _speech.StartAsync(selected, settings.Threads, token);
        token.ThrowIfCancellationRequested();
        lock (_sync)
        {
            _runtime = selected;
            _preparedBackend = settings.Backend;
            _preparedThreads = settings.Threads;
            _preparedWorkers = workerCount;
            var capacity = (_speech as IParallelSpeechEngine)?.CapacityNotice;
            var message = string.Join(" ", new[] { selected.Notice, capacity }.Where(value => !string.IsNullOrWhiteSpace(value)));
            if (message.Length == 0) message = $"Engine sẵn sàng với {WorkerCount} luồng; model được giữ để dùng lại.";
            _engine = new("ready", selected.EffectiveBackend, message, true, settings.Backend, ParallelWorkers: WorkerCount);
            _setup = new("ready", message, 100);
        }
        Notify();
    }

    private CancellationTokenSource BeginOperation(CancellationToken token)
    {
        lock (_sync)
        {
            EnsureIdle();
            _operation = CancellationTokenSource.CreateLinkedTokenSource(token);
            _operationFinished = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return _operation;
        }
    }

    private void EndOperation(CancellationTokenSource operation)
    {
        lock (_sync)
        {
            if (ReferenceEquals(_operation, operation))
            {
                _operation = null;
                _operationFinished?.TrySetResult();
            }
            operation.Dispose();
        }
        Notify();
    }

    private void EnsureIdle()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_operation is not null) throw new InvalidOperationException("Đang có tác vụ chạy. Hãy chờ hoàn tất hoặc bấm Dừng.");
    }

    private void SetJob(JobState job) { lock (_sync) _job = job; Notify(); }
    private void SetSetup(SetupState setup) { lock (_sync) _setup = setup; Notify(); }
    private void SetCancelled(string message)
    {
        lock (_sync)
        {
            _job = _job with { State = "cancelled", Message = message, OutputId = null };
            _setup = new("cancelled", message);
            _engine = _engine with { State = "idle", Running = false, ParallelWorkers = 0,
                Message = "Engine đã dừng. Lượt kế tiếp sẽ nạp lại model." };
        }
        Notify();
    }

    private void SetFailure(Exception exception)
    {
        WriteDiagnostic(exception.ToString());
        lock (_sync)
        {
            _job = _job with { State = "error", Message = exception.Message, Error = exception.Message, OutputId = null };
            _setup = new("error", exception.Message);
            _engine = _engine with { State = "error", Running = _speech.IsRunning, Message = "Engine gặp lỗi. Có thể chuẩn bị lại." };
        }
        Notify();
    }

    private void Notify()
    {
        foreach (var handler in Changed?.GetInvocationList() ?? [])
        {
            try { ((Action)handler)(); }
            catch (Exception exception) { WriteDiagnostic("State listener: " + exception.Message); }
        }
    }

    private void LoadLibrary()
    {
        foreach (var directory in Directory.EnumerateDirectories(_paths.Voices))
        {
            var path = Path.Combine(directory, "voice.json");
            if (!File.Exists(path)) continue;
            try
            {
                _paths.EnsureOwned(path);
                var voice = JsonStorage.Read<VoiceRecord?>(path, null) ?? throw new InvalidDataException("Thông tin giọng trống.");
                PortablePaths.ValidateId(voice.Id);
                var expected = _paths.Relative(Path.Combine(_paths.Voices, voice.Id, "reference.wav"));
                if (voice.FilePath != expected || Path.GetFileName(directory) != voice.Id) throw new InvalidDataException("Đường dẫn giọng sai.");
                ValidateName(voice.Name);
                ValidateTranscript(voice.Transcript);
                _voices.Add(voice with { DurationSeconds = WavFile.Inspect(_paths.Resolve(voice.FilePath)).DurationSeconds });
                var consentPath = Path.Combine(directory, "consent.json");
                if (File.Exists(consentPath) && JsonStorage.Read<VoiceConsent?>(consentPath, null) is { } signed && signed.VoiceId == voice.Id)
                    _consents[voice.Id] = signed;
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
            { WriteDiagnostic("Không đọc hồ sơ giọng " + Path.GetFileName(directory) + ": " + exception.Message); }
        }
        foreach (var directory in Directory.EnumerateDirectories(_paths.Outputs))
        {
            var path = Path.Combine(directory, "output.json");
            if (!File.Exists(path)) continue;
            try
            {
                _paths.EnsureOwned(path);
                var output = JsonStorage.Read<OutputRecord?>(path, null, maxBytes: null) ?? throw new InvalidDataException("Thông tin kết quả trống.");
                PortablePaths.ValidateId(output.Id);
                var expected = _paths.Relative(Path.Combine(_paths.Outputs, output.Id, "audio.wav"));
                if (output.FilePath != expected || Path.GetFileName(directory) != output.Id) throw new InvalidDataException("Đường dẫn kết quả sai.");
                _outputs.Add(output with { DurationSeconds = WavFile.Inspect(_paths.Resolve(output.FilePath)).DurationSeconds });
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
            { WriteDiagnostic("Không đọc kết quả " + Path.GetFileName(directory) + ": " + exception.Message); }
        }
        _voices.Sort((left, right) => right.CreatedAt.CompareTo(left.CreatedAt));
        _outputs.Sort((left, right) => right.CreatedAt.CompareTo(left.CreatedAt));
    }

    private void CleanupDirectory(string directory)
    {
        try
        {
            _paths.EnsureOwned(directory);
            if (!Directory.Exists(directory)) return;
            foreach (var file in Directory.EnumerateFiles(directory)) { _paths.EnsureOwned(file); File.Delete(file); }
            if (!Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        { WriteDiagnostic("Giữ tệp tạm vì không thể dọn: " + exception.Message); }
    }

    private void WriteDiagnostic(string text)
    {
        try
        {
            var path = Path.Combine(_paths.Logs, "app.log");
            _paths.EnsureOwned(path);
            if (File.Exists(path) && new FileInfo(path).Length > 2L * 1024 * 1024)
            {
                var previous = path + ".previous";
                _paths.EnsureOwned(previous);
                File.Move(path, previous, overwrite: true);
            }
            File.AppendAllText(path, $"[{DateTimeOffset.Now:O}] {text}{Environment.NewLine}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
    }

    private static string ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        if (name.Length > 150 || name.Any(char.IsControl)) throw new ArgumentException("Tên phải dài tối đa 150 ký tự và không chứa ký tự điều khiển.");
        return name;
    }

    private static string ValidateTranscript(string transcript)
    {
        ArgumentNullException.ThrowIfNull(transcript);
        if (transcript.Length > 10000) throw new ArgumentException("Lời nói trong mẫu dài tối đa 10.000 ký tự.");
        return transcript.Trim();
    }

    internal static AppSettings ValidateSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var backend = settings.Backend?.ToLowerInvariant() ?? "";
        backend = backend switch { "nvidia" => "cuda", "amd" => "vulkan", _ => backend };
        if (backend is not ("auto" or "cpu" or "cuda" or "vulkan")) throw new ArgumentException("Chế độ phải là Tự động, CPU, NVIDIA hoặc AMD.");
        if (!double.IsFinite(settings.Speed) || settings.Speed is < 0.5 or > 2) throw new ArgumentException("Tốc độ từ 0,5 đến 2.");
        if (settings.Steps is < 1 or > 128) throw new ArgumentException("Số bước tạo âm thanh từ 1 đến 128.");
        if (settings.ChunkSize is < 40 or > 2000) throw new ArgumentException("Độ dài đoạn từ 40 đến 2.000 ký tự.");
        if (settings.Threads is < 1 or > 256) throw new ArgumentException("Số luồng CPU từ 1 đến 256.");
        if (settings.Parallelism is < 1 or > 20) throw new ArgumentException("Số luồng chạy đồng thời từ 1 đến 20.");
        return settings with { Backend = backend };
    }

    public async ValueTask DisposeAsync()
    {
        Task? pending;
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _operation?.Cancel();
            pending = _operationFinished?.Task;
        }
        await _speech.StopAsync();
        if (pending is not null) await pending;
        await _speech.DisposeAsync();
    }

    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
