using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CloneVoice.Core;

/// <summary>The single "I have read and agree" tick, bound to the exact wording that was shown.</summary>
public sealed record VoiceConsentInput(bool Accepted, string CommitmentSha256);

/// <summary>The commitment text exactly as shown to the user; its hash proves which wording was accepted.</summary>
public sealed record Commitment(string Version, string Text)
{
    public string Sha256 { get; } = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Text))).ToLowerInvariant();
}

public sealed record VoiceConsent(string Id, string VoiceId, string VoiceName, DateTimeOffset AcceptedAt,
    string CommitmentVersion, string CommitmentSha256,
    string ReferenceSha256, double ReferenceSeconds, string MachineName, string WindowsUser, string InstallationId,
    string ApplicationVersion, long LedgerSequence = 0, string LedgerHash = "", string? LicenseId = null);

public sealed record LedgerEntry(long Seq, string Type, DateTimeOffset At, JsonElement Data, string Prev, string Hash);

/// <summary>
/// Append-only evidence log. Each line carries the SHA-256 of the previous line, so editing or removing any
/// record breaks every later hash (Luật Giao dịch điện tử 2023, Điều 11: integrity and originator).
/// </summary>
public sealed class ConsentLedger
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = JsonIgnoreCondition.Never };
    private readonly PortablePaths _paths;
    private readonly object _sync = new();
    public string ApplicationVersion { get; }
    public string LedgerPath => Path.Combine(_paths.Data, "legal", "ledger.jsonl");
    public string InstallationId { get; }

    public ConsentLedger(PortablePaths paths, string applicationVersion)
    {
        _paths = paths;
        ApplicationVersion = applicationVersion;
        var directory = Path.Combine(paths.Data, "legal");
        _paths.EnsureOwned(directory);
        Directory.CreateDirectory(directory);
        var installation = Path.Combine(directory, "installation.json");
        _paths.EnsureOwned(installation);
        var existing = JsonStorage.Read<Dictionary<string, string>?>(installation, null);
        if (existing is not null && existing.TryGetValue("installationId", out var id) && Guid.TryParseExact(id, "N", out _))
            InstallationId = id;
        else
        {
            InstallationId = Guid.NewGuid().ToString("N");
            JsonStorage.Write(installation, new Dictionary<string, string>
            { ["installationId"] = InstallationId, ["createdAt"] = DateTimeOffset.Now.ToString("O") });
        }
    }

    public static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static string HashText(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    public LedgerEntry Append(string type, object data)
    {
        lock (_sync)
        {
            _paths.EnsureOwned(LedgerPath);
            var (seq, prev) = Tail();
            var at = DateTimeOffset.Now;
            var element = JsonSerializer.SerializeToElement(data, data.GetType(), Json);
            var hash = Compute(seq + 1, type, at, element, prev);
            var entry = new LedgerEntry(seq + 1, type, at, element, prev, hash);
            File.AppendAllText(LedgerPath, JsonSerializer.Serialize(entry, Json) + "\n", new UTF8Encoding(false));
            return entry;
        }
    }

    /// <summary>Returns null when every line is intact, otherwise a description of the first broken record.</summary>
    public string? Verify()
    {
        lock (_sync)
        {
            if (!File.Exists(LedgerPath)) return null;
            var prev = Genesis;
            long expected = 1;
            foreach (var line in File.ReadLines(LedgerPath))
            {
                if (line.Length == 0) continue;
                LedgerEntry? entry;
                try { entry = JsonSerializer.Deserialize<LedgerEntry>(line, Json); }
                catch (JsonException) { return $"Bản ghi {expected} không đọc được."; }
                if (entry is null || entry.Seq != expected) return $"Thiếu hoặc sai thứ tự bản ghi {expected}.";
                if (entry.Prev != prev || entry.Hash != Compute(entry.Seq, entry.Type, entry.At, entry.Data, entry.Prev))
                    return $"Bản ghi {expected} đã bị sửa.";
                prev = entry.Hash;
                expected++;
            }
            return null;
        }
    }

    private const string Genesis = "0000000000000000000000000000000000000000000000000000000000000000";

    private (long Seq, string Hash) Tail()
    {
        if (!File.Exists(LedgerPath)) return (0, Genesis);
        string? last = null;
        foreach (var line in File.ReadLines(LedgerPath)) if (line.Length > 0) last = line;
        if (last is null) return (0, Genesis);
        var entry = JsonSerializer.Deserialize<LedgerEntry>(last, Json) ?? throw new InvalidDataException("Sổ bằng chứng bị hỏng.");
        return (entry.Seq, entry.Hash);
    }

    private static string Compute(long seq, string type, DateTimeOffset at, JsonElement data, string prev) =>
        HashText($"{prev}\n{seq}\n{type}\n{at:O}\n{data.GetRawText()}");
}
