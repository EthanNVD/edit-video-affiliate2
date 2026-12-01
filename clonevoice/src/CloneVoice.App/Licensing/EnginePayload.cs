using System.IO.Compression;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;

namespace CloneVoice.App.Licensing;

/// <summary>
/// The engine (CloneVoice.Core.dll) and the app's resources (ui, legal, presets) ship as one AES-256-GCM encrypted
/// archive embedded in the exe. Its key exists only on the license server and reaches this machine wrapped for a
/// valid, activated key. The archive is decrypted in memory; the engine assembly is loaded from that memory and is
/// never written to disk. Development builds (no embedded archive) read the plain files instead.
/// </summary>
internal static class EnginePayload
{
    private const string ResourceName = "CloneVoice.engine.bin";
    private static readonly byte[] Magic = "CVPK1"u8.ToArray();
    private static Dictionary<string, byte[]>? _entries;

    /// <summary>True for release builds: the engine is encrypted and a license is mandatory.</summary>
    public static bool Encrypted => typeof(EnginePayload).Assembly.GetManifestResourceInfo(ResourceName) is not null;

    public static string ReleaseId => LicenseClient.Metadata("ReleaseId") ?? "development";

    public static void Unlock(byte[] key)
    {
        using var resource = typeof(EnginePayload).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Thiếu gói phần mềm.");
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        var data = buffer.ToArray();
        if (data.Length < Magic.Length + 28 || !data.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new InvalidDataException("Gói phần mềm bị hỏng.");
        var nonce = data.AsSpan(Magic.Length, 12);
        var tag = data.AsSpan(Magic.Length + 12, 16);
        var cipher = data.AsSpan(Magic.Length + 28);
        var clear = new byte[cipher.Length];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(nonce, cipher, tag, clear, Encoding.UTF8.GetBytes(ReleaseId));
        }
        catch (CryptographicException) { throw new InvalidDataException("Không mở được gói phần mềm với giấy phép này. Hãy kích hoạt lại."); }
        var entries = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        using (var zip = new ZipArchive(new MemoryStream(clear), ZipArchiveMode.Read))
            foreach (var entry in zip.Entries)
            {
                if (entry.FullName.EndsWith('/')) continue;
                using var stream = entry.Open();
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                entries[entry.FullName.Replace('\\', '/')] = copy.ToArray();
            }
        CryptographicOperations.ZeroMemory(clear);
        _entries = entries;
        var engine = entries.GetValueOrDefault("CloneVoice.Core.dll") ?? throw new InvalidDataException("Gói phần mềm thiếu phần lõi.");
        AssemblyLoadContext.Default.Resolving += (context, name) =>
            name.Name == "CloneVoice.Core" ? context.LoadFromStream(new MemoryStream(engine, writable: false)) : null;
    }

    /// <summary>A resource by relative path ("ui/app.js"): from the decrypted archive, or the plain file in dev builds.</summary>
    public static byte[]? Read(string path)
    {
        path = path.Replace('\\', '/');
        if (_entries is not null) return _entries.GetValueOrDefault(path);
        var file = Path.Combine(AppContext.BaseDirectory, path.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(file) ? File.ReadAllBytes(file) : null;
    }

    public static string? ReadText(string path) => Read(path) is { } bytes ? Encoding.UTF8.GetString(bytes).TrimStart('﻿') : null;

    /// <summary>Writes the entries under a prefix to a folder (preset voices end up in the library anyway).</summary>
    public static string Materialize(string prefix, string target)
    {
        if (_entries is null) return Path.Combine(AppContext.BaseDirectory, prefix);
        if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
        foreach (var (name, bytes) in _entries.Where(pair => pair.Key.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase)))
        {
            var file = Path.GetFullPath(Path.Combine(target, name[(prefix.Length + 1)..]));
            if (!file.StartsWith(Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
        }
        return target;
    }
}
