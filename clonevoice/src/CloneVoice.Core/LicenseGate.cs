using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace CloneVoice.Core;

/// <summary>
/// Second, independent license check inside the (encrypted) engine. The shell activates and unlocks the engine;
/// the engine still verifies the signed license itself before every generation, so patching the shell alone does
/// not enable generation. Builds made with -p:EnforceLicense=true always require it.
/// </summary>
public static class LicenseGate
{
    // Public half of the server's ECDSA P-256 signing key (SPKI, base64). Must match server SIGNING_KEY.
    public const string PublicKey =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAESUDGrAZKDOY7s1VIgtc1WWksbj9OVvifOC7R9AQ582iq3Co1/vNVvgwsjEFW1PlHhRpX4pfjGK4Tqt5VcrFczQ==";

    private static readonly object Sync = new();
    private static byte[]? _payload;
    private static byte[]? _signature;
    private static string? _licenseId;
    private static string? _keyHint;
    private static long _expires;
    private static bool _revoked;

    public static bool Enforced { get; } = typeof(LicenseGate).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Any(attribute => attribute.Key == "EnforceLicense" && attribute.Value == "true");

    public static string? LicenseId { get { lock (Sync) return _licenseId; } }
    public static string? KeyHint { get { lock (Sync) return _keyHint; } }

    /// <summary>Installs a server-signed license (raw payload bytes + IEEE P1363 signature).</summary>
    public static void Install(byte[] payload, byte[] signature)
    {
        var (licenseId, hint, expires) = Verify(payload, signature);
        lock (Sync)
        {
            _payload = payload; _signature = signature; _licenseId = licenseId; _keyHint = hint; _expires = expires; _revoked = false;
        }
    }

    public static void Revoke() { lock (Sync) _revoked = true; }

    /// <summary>Throws unless generation is allowed right now.</summary>
    public static void EnsureAllowed()
    {
        byte[]? payload, signature;
        bool revoked;
        long expires;
        lock (Sync) { payload = _payload; signature = _signature; revoked = _revoked; expires = _expires; }
        if (payload is null || signature is null)
        {
            if (!Enforced) return;
            throw new InvalidOperationException("CloneVoice chưa được kích hoạt bản quyền.");
        }
        if (revoked) throw new InvalidOperationException("Key bản quyền đã bị thu hồi. Hãy liên hệ người bán.");
        // Re-verify each time: a patched field elsewhere does not survive the signature check.
        _ = Verify(payload, signature);
        if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() > expires)
            throw new InvalidOperationException("Đã quá 14 ngày chưa kiểm tra bản quyền. Hãy kết nối mạng và mở lại CloneVoice.");
    }

    private static (string LicenseId, string Hint, long Expires) Verify(byte[] payload, byte[] signature)
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey), out _);
        if (!key.VerifyData(payload, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new InvalidOperationException("Giấy phép CloneVoice không hợp lệ.");
        using var json = JsonDocument.Parse(payload);
        var root = json.RootElement;
        return (root.GetProperty("lid").GetString() ?? "", root.GetProperty("hint").GetString() ?? "", root.GetProperty("exp").GetInt64());
    }
}
