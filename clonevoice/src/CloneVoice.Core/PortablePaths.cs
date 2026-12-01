namespace CloneVoice.Core;

public sealed class PortablePaths
{
    public string Root { get; }
    public string Data => Path.Combine(Root, "data");
    public string Voices => Path.Combine(Data, "voices");
    public string Outputs => Path.Combine(Data, "outputs");
    public string Logs => Path.Combine(Data, "logs");
    public string Temp => Path.Combine(Data, "temp");
    /// <summary>Persistent engine scratch (GGUF sidecars). Kept on the portable drive, never in %TEMP% on C:.</summary>
    public string EngineCache => Path.Combine(Data, "cache", "engine");

    public PortablePaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
    }

    public void Initialize()
    {
        foreach (var path in new[] { Data, Voices, Outputs, Logs, Temp, EngineCache })
        {
            EnsureOwned(path);
            Directory.CreateDirectory(path);
        }
    }

    public string Resolve(string relative)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relative);
        if (Path.IsPathRooted(relative)) throw new InvalidDataException("Đường dẫn dữ liệu phải tương đối với thư mục app.");
        var path = Path.GetFullPath(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));
        EnsureOwned(path);
        return path;
    }

    public string Relative(string absolute)
    {
        var full = Path.GetFullPath(absolute);
        EnsureOwned(full);
        return Path.GetRelativePath(Root, full).Replace('\\', '/');
    }

    /// <summary>Check before every owned-file write/removal; junctions must not redirect app data.</summary>
    public void EnsureOwned(string path)
    {
        var full = Path.GetFullPath(path);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!full.StartsWith(Root + Path.DirectorySeparatorChar, comparison))
            throw new InvalidDataException("Đường dẫn nằm ngoài thư mục app.");
        for (string? current = full; current is not null && !current.Equals(Root, comparison); current = Path.GetDirectoryName(current))
        {
            if ((File.Exists(current) || Directory.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Thư mục dữ liệu có liên kết tới vị trí khác. Hãy dùng thư mục portable thông thường.");
        }
    }

    public static void ValidateId(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new ArgumentException("Mã giọng hoặc kết quả không hợp lệ.", nameof(id));
    }
}
