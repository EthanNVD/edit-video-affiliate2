using System.Runtime.InteropServices;

namespace CloneVoice.Core;

/// <summary>Conservative host RAM allowance for independent copies of the inference model.</summary>
public static class MemoryBudget
{
    private const long GiB = 1024L * 1024 * 1024;

    public static int WorkerCapacity(string modelPath, int runningWorkers)
    {
        var memory = ReadPhysicalMemory();
        if (memory is null) return Math.Clamp(runningWorkers, 1, 20);

        long modelBytes;
        try { modelBytes = new FileInfo(modelPath).Length; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        { modelBytes = 0; }
        // Measured with OmniVoice Q8 (1.35 GB file) on CPU: peak commit ~3.2 GB per engine including the
        // reference/compute buffers. Twice the weights plus 1 GiB keeps a margin without the old 3x
        // estimate, which refused a second engine on 16 GB machines with normal background apps.
        var estimatedBytes = modelBytes > (long.MaxValue - GiB) / 2
            ? long.MaxValue : Math.Max(2 * GiB, modelBytes * 2 + GiB);
        var reserve = Math.Max(GiB, memory.Value.TotalBytes / 10);
        // Existing resident models are already charged against available memory. Count them back in
        // before deciding whether a changed setting can keep or add workers.
        var additionalCapacity = Math.Floor((double)(memory.Value.AvailableBytes - reserve) / estimatedBytes);
        return (int)Math.Clamp(runningWorkers + additionalCapacity, 1, 20);
    }

    /// <summary>Engines that fit in RAM right now, assuming none is loaded yet.</summary>
    public static int EstimateCapacity(string modelPath) => WorkerCapacity(modelPath, 0);

    public static (long AvailableBytes, long TotalBytes)? ReadPhysicalMemory()
    {
        if (OperatingSystem.IsWindows())
        {
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (GlobalMemoryStatusEx(ref status))
                return ((long)Math.Min(status.AvailablePhysical, (ulong)long.MaxValue),
                    (long)Math.Min(status.TotalPhysical, (ulong)long.MaxValue));
            return null;
        }

        // This application ships on Windows; the fallback keeps the core usable on other hosts.
        var available = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        return available > 0 ? (available, available) : null;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
