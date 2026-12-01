namespace CloneVoice.Core;

public sealed record AppSettings
{
    public string Backend { get; init; } = "auto";
    public double Speed { get; init; } = 1;
    public int Steps { get; init; } = 32;
    public int ChunkSize { get; init; } = 250;
    public int Threads { get; init; } = Math.Max(1, Environment.ProcessorCount);
    public int Parallelism { get; init; } = 1;
}

/// <summary>Preset = a synthetic voice shipped with the app (no real person), so no commitment is needed.</summary>
public sealed record VoiceRecord(string Id, string Name, string Transcript, string FilePath,
    double DurationSeconds, DateTimeOffset CreatedAt, bool Preset = false, string? Description = null);
public sealed record OutputRecord(string Id, string Name, string VoiceId, string VoiceName,
    string Text, string FilePath, double DurationSeconds, string Backend, DateTimeOffset CreatedAt);
public sealed record GenerationRequest(string VoiceId, string Text, string? Name = null, double? Speed = null);
public sealed record SetupProgress(string Stage, string Message, double? Percent = null,
    long? DownloadedBytes = null, long? TotalBytes = null);
public sealed record SetupState(string State, string Message, double? Percent = null,
    long? BytesReceived = null, long? TotalBytes = null, string? Component = null);
public sealed record JobState(string State, string Message, int CompletedChunks = 0, int TotalChunks = 0,
    string? OutputId = null, string? EffectiveBackend = null, double Progress = 0, string? Error = null,
    DateTimeOffset? StartedAt = null, int ParallelWorkers = 0);
public sealed record EngineState(string State, string? Backend, string Message, bool Running,
    string RequestedBackend = "auto", string ModelName = "OmniVoice Q8", int ParallelWorkers = 0);
public sealed record ApplicationSnapshot(AppSettings Settings, IReadOnlyList<VoiceRecord> Voices,
    IReadOnlyList<OutputRecord> Outputs, JobState Job, SetupState Setup, EngineState Engine);
public sealed record RuntimeSelection(string ServerExe, string ModelPath, string EffectiveBackend,
    string EngineDirectory, string? Notice = null);

public interface IRuntimeProvisioner
{
    Task<RuntimeSelection> PrepareAsync(string requestedBackend, IProgress<SetupProgress> progress,
        CancellationToken cancellationToken);
}

/// <summary>Transport seam used by the actual native server and by deterministic lifecycle tests.</summary>
public interface ISpeechEngine : IAsyncDisposable
{
    bool IsRunning { get; }
    Task StartAsync(RuntimeSelection runtime, int threads, CancellationToken cancellationToken);
    Task SynthesizeAsync(string text, string voicePath, string referenceText, double speed, int steps,
        int chunkSize, string destination, CancellationToken cancellationToken, double? durationSeconds = null);
    Task StopAsync();
}

/// <summary>Isolated native engines; each worker handles at most one chunk at a time.</summary>
public interface IParallelSpeechEngine : ISpeechEngine
{
    int WorkerCount { get; }
    int RequestedWorkerCount { get; }
    string? CapacityNotice { get; }
    Task StartWorkersAsync(RuntimeSelection runtime, int threads, int workerCount, CancellationToken token);
    ISpeechEngine GetWorker(int index);
}
