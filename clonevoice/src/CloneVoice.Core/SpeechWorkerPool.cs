namespace CloneVoice.Core;

/// <summary>Reusable, isolated native servers. The application assigns one text chunk per worker.</summary>
public sealed class SpeechWorkerPool : IParallelSpeechEngine
{
    private readonly PortablePaths _paths;
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly object _sync = new();
    private readonly List<NativeSpeechEngine> _workers = [];
    private CancellationTokenSource? _startupCancellation;
    private RuntimeSelection? _runtime;
    private int _threadBudget;
    private int _requestedWorkerCount = 1;
    private string? _capacityNotice;
    private bool _readyConfiguration;
    private bool _disposed;
    private long _stopVersion;
    private Task? _disposeTask;

    public SpeechWorkerPool(PortablePaths paths) => _paths = paths;

    public int WorkerCount { get { lock (_sync) return _workers.Count(worker => worker.IsRunning); } }
    public int RequestedWorkerCount { get { lock (_sync) return _requestedWorkerCount; } }
    public string? CapacityNotice { get { lock (_sync) return _capacityNotice; } }
    public bool IsRunning
    {
        get { lock (_sync) return _workers.Count > 0 && _workers.All(worker => worker.IsRunning); }
    }

    public Task StartAsync(RuntimeSelection runtime, int threads, CancellationToken cancellationToken) =>
        StartWorkersAsync(runtime, threads, 1, cancellationToken);

    public async Task StartWorkersAsync(RuntimeSelection runtime, int threads, int workerCount,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(threads, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(threads, 256);
        ArgumentOutOfRangeException.ThrowIfLessThan(workerCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(workerCount, 20);
        long version;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            version = _stopVersion;
        }

        await _lifecycle.WaitAsync(cancellationToken);
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (version != _stopVersion) throw new OperationCanceledException("Đã dừng việc nạp các luồng tạo giọng.");
                _startupCancellation = startup;
                if (_readyConfiguration && runtime == _runtime && threads == _threadBudget &&
                    workerCount == _requestedWorkerCount && _workers.Count > 0 && _workers.All(worker => worker.IsRunning))
                    return;
                _readyConfiguration = false;
            }

            // A changed model/backend or a terminated process invalidates the entire configuration.
            bool replace;
            lock (_sync) replace = runtime != _runtime || _workers.Any(worker => !worker.IsRunning);
            if (replace) await RemoveWorkersAsync(0);
            startup.Token.ThrowIfCancellationRequested();

            int running;
            lock (_sync)
            {
                _runtime = runtime;
                _threadBudget = threads;
                _requestedWorkerCount = workerCount;
                _capacityNotice = null;
                running = _workers.Count;
            }
            var cpuCapacity = runtime.EffectiveBackend == "cpu" ? threads : 20;
            var ramCapacity = MemoryBudget.WorkerCapacity(runtime.ModelPath, running);
            var targetCount = Math.Min(workerCount, Math.Min(cpuCapacity, ramCapacity));
            var limitedByCpu = cpuCapacity < workerCount;
            var limitedByRam = ramCapacity < Math.Min(workerCount, cpuCapacity);
            var startupLimited = false;
            await RemoveWorkersAsync(targetCount);

            // Load in order so cancellation can stop the current load and GPU RAM failures do not
            // leave twenty models competing for allocation at once.
            for (var index = 0; index < targetCount; index++)
            {
                startup.Token.ThrowIfCancellationRequested();
                NativeSpeechEngine worker;
                lock (_sync)
                {
                    startup.Token.ThrowIfCancellationRequested();
                    if (index == _workers.Count)
                        _workers.Add(new NativeSpeechEngine(_paths, $"worker-{index + 1:00}"));
                    worker = _workers[index];
                }
                try
                {
                    var workerThreads = Math.Max(1, threads / targetCount + (index < threads % targetCount ? 1 : 0));
                    await worker.StartAsync(runtime, workerThreads, startup.Token);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception exception) when (index > 0 &&
                    exception is SpeechEngineException or IOException or UnauthorizedAccessException)
                {
                    startup.Token.ThrowIfCancellationRequested();
                    // Keep the successful prefix, dispose every failed/excess process, then repeat
                    // only that prefix to redistribute CPU threads. The target strictly decreases.
                    await RemoveWorkersAsync(index);
                    targetCount = index;
                    startupLimited = true;
                    index = -1;
                }
            }

            startup.Token.ThrowIfCancellationRequested();
            var reasons = new List<string>();
            if (limitedByCpu) reasons.Add("giới hạn tổng luồng CPU");
            if (limitedByRam) reasons.Add("giới hạn RAM khả dụng");
            if (startupLimited) reasons.Add("engine không nạp thêm được model; đã giữ các luồng nạp thành công");
            lock (_sync)
            {
                startup.Token.ThrowIfCancellationRequested();
                _capacityNotice = targetCount < workerCount
                    ? $"Đã chọn {workerCount} luồng, sử dụng {targetCount} luồng ({string.Join("; ", reasons)})."
                    : null;
                _readyConfiguration = true;
            }
        }
        catch
        {
            startup.Cancel();
            await RemoveWorkersAsync(0);
            lock (_sync) { _runtime = null; _readyConfiguration = false; }
            throw;
        }
        finally
        {
            lock (_sync)
                if (ReferenceEquals(_startupCancellation, startup)) _startupCancellation = null;
            _lifecycle.Release();
        }
    }

    public ISpeechEngine GetWorker(int index)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (index < 0 || index >= _workers.Count || !_workers[index].IsRunning)
                throw new SpeechEngineException("Luồng tạo giọng đã dừng. Hãy chuẩn bị lại.");
            return _workers[index];
        }
    }

    public Task SynthesizeAsync(string text, string voicePath, string referenceText, double speed,
        int steps, int chunkSize, string destination, CancellationToken cancellationToken, double? durationSeconds = null) =>
        GetWorker(0).SynthesizeAsync(text, voicePath, referenceText, speed, steps, chunkSize, destination, cancellationToken, durationSeconds);

    public Task StopAsync()
    {
        Task[] stops;
        lock (_sync)
        {
            _stopVersion++;
            _readyConfiguration = false;
            _startupCancellation?.Cancel();
            // Invoke every StopAsync before awaiting anything: all child processes receive a kill
            // immediately even when another worker is still inside startup.
            stops = _workers.Select(worker => worker.StopAsync()).ToArray();
        }
        return StopWithGateAsync(stops);
    }

    private async Task StopWithGateAsync(Task[] stops)
    {
        await _lifecycle.WaitAsync();
        try
        {
            try { await Task.WhenAll(stops); }
            finally
            {
                await RemoveWorkersAsync(0);
                lock (_sync) _runtime = null;
            }
        }
        finally { _lifecycle.Release(); }
    }

    private async Task RemoveWorkersAsync(int fromIndex)
    {
        NativeSpeechEngine[] removed;
        lock (_sync)
        {
            if (fromIndex >= _workers.Count) return;
            removed = _workers.Skip(fromIndex).ToArray();
            _workers.RemoveRange(fromIndex, _workers.Count - fromIndex);
        }
        var stops = removed.Select(worker => worker.StopAsync()).ToArray();
        try { await Task.WhenAll(stops); }
        finally { await Task.WhenAll(removed.Select(worker => worker.DisposeAsync().AsTask())); }
    }

    public ValueTask DisposeAsync()
    {
        lock (_sync)
        {
            if (_disposeTask is not null) return new ValueTask(_disposeTask);
            _disposed = true;
            _disposeTask = StopAsync();
            // Leave the managed semaphore available to concurrent stop callers.
            return new ValueTask(_disposeTask);
        }
    }
}
