using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace CloneVoice.App.Licensing;

internal sealed record LicensePayload(
    [property: JsonPropertyName("v")] int Version, [property: JsonPropertyName("lid")] string LicenseId,
    [property: JsonPropertyName("hint")] string Hint, [property: JsonPropertyName("customer")] string Customer,
    [property: JsonPropertyName("fp")] string[] Fingerprint, [property: JsonPropertyName("rel")] string Release,
    [property: JsonPropertyName("iat")] long IssuedAt, [property: JsonPropertyName("refresh")] long RefreshAt,
    [property: JsonPropertyName("exp")] long ExpiresAt);

/// <summary>Result of loading or activating: either a usable license with the engine key, or a reason.</summary>
internal sealed record LicenseState(bool Ok, string? Error = null, LicensePayload? Payload = null, byte[]? PayloadBytes = null,
    byte[]? Signature = null, byte[]? EngineKey = null, bool Revoked = false, bool Offline = false)
{
    public bool NeedsRefresh => Payload is not null && DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() >= Payload.RefreshAt;
}

/// <summary>
/// Client side of the license protocol. Trust comes only from the server's ECDSA signature (public key built in):
/// a fake server or an edited file cannot produce a license. The engine key arrives wrapped for this key and
/// machine, and is stored with Windows DPAPI (machine scope) so the license file is useless elsewhere.
/// </summary>
internal sealed class LicenseClient
{
    // Public half of the server signing key (SPKI, base64); must equal CloneVoice.Core.LicenseGate.PublicKey.
    public const string PublicKey =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAESUDGrAZKDOY7s1VIgtc1WWksbj9OVvifOC7R9AQ582iq3Co1/vNVvgwsjEFW1PlHhRpX4pfjGK4Tqt5VcrFczQ==";
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("CloneVoice license store v1");
    private const string SeenKey = @"Software\CloneVoice";
    private const long ClockTolerance = 10 * 60 * 1000;
    private readonly string _file;
    private readonly HttpClient _http;
    public string ReleaseId { get; }
    public string ServerUrl { get; }
    public string[] Fingerprint { get; }

    private sealed class StoredLicense
    {
        public string Key { get; set; } = "";
        public string License { get; set; } = "";
        public string Signature { get; set; } = "";
        public string WrapNonce { get; set; } = "";
        public string WrapData { get; set; } = "";
        public long LastSeen { get; set; }
    }

    public LicenseClient(string dataDirectory, string releaseId)
    {
        _file = Path.Combine(dataDirectory, "license.bin");
        ReleaseId = releaseId;
        ServerUrl = (Environment.GetEnvironmentVariable("CLONEVOICE_LICENSE_SERVER") ?? Metadata("LicenseServer") ?? "").TrimEnd('/');
        Fingerprint = MachineFingerprint.Current();
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("CloneVoice/" + Version);
    }

    public static string Version => typeof(LicenseClient).Assembly.GetName().Version?.ToString(3) ?? "0";

    public static string? Metadata(string key) => typeof(LicenseClient).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == key)?.Value;

    /// <summary>Normalises like the server: upper case, Crockford look-alikes, CV-XXXXX-XXXXX-XXXXX-XXXXX.</summary>
    public static string? NormalizeKey(string? key)
    {
        var clean = new string((key ?? "").ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray()).Replace('O', '0').Replace('I', '1').Replace('L', '1');
        if (clean.Length != 22 || !clean.StartsWith("CV") || clean[2..].Any(c => !"0123456789ABCDEFGHJKMNPQRSTVWXYZ".Contains(c))) return null;
        return "CV-" + string.Join("-", Enumerable.Range(0, 4).Select(index => clean.Substring(2 + index * 5, 5)));
    }

    /// <summary>Loads the stored license without network. Ok also when a refresh is due but not yet overdue.</summary>
    public LicenseState LoadOffline()
    {
        var stored = Read();
        if (stored is null) return new(false, "Chưa kích hoạt bản quyền trên máy này.");
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var lastSeen = Math.Max(stored.LastSeen, ReadSeen());
        if (now < lastSeen - ClockTolerance)
            return new(false, "Đồng hồ máy tính đang chậm hơn lần dùng trước. Hãy chỉnh lại giờ và kết nối mạng để kiểm tra bản quyền.");
        var state = Open(stored);
        if (!state.Ok) return state;
        if (now > state.Payload!.ExpiresAt)
            return state with { Ok = false, Error = "Đã quá 14 ngày chưa kiểm tra bản quyền. Hãy kết nối mạng để tiếp tục.", EngineKey = null };
        stored.LastSeen = Math.Max(lastSeen, now);
        Write(stored);
        return state with { Offline = true };
    }

    public Task<LicenseState> ActivateAsync(string key, CancellationToken token) => RequestAsync(key, token);

    public async Task<LicenseState> RefreshAsync(CancellationToken token)
    {
        var stored = Read();
        return stored is null ? new(false, "Chưa kích hoạt bản quyền trên máy này.") : await RequestAsync(stored.Key, token);
    }

    public string? StoredKeyHint() => Read() is { } stored ? stored.Key[^5..] : null;

    private async Task<LicenseState> RequestAsync(string rawKey, CancellationToken token)
    {
        var key = NormalizeKey(rawKey);
        if (key is null) return new(false, "Key không đúng định dạng. Key có dạng CV-XXXXX-XXXXX-XXXXX-XXXXX.");
        if (ServerUrl.Length == 0) return new(false, "Bản build này chưa có địa chỉ máy chủ bản quyền.");
        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsJsonAsync(ServerUrl + "/v1/activate",
                new { key, fp = Fingerprint, release = ReleaseId, app = Version }, token);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        { return new(false, "Không kết nối được máy chủ bản quyền. Hãy kiểm tra mạng rồi thử lại."); }
        using (response)
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
            var root = body.RootElement;
            if (!response.IsSuccessStatusCode)
            {
                var message = root.TryGetProperty("error", out var error) ? error.GetString() : null;
                var revoked = root.TryGetProperty("revoked", out var flag) && flag.ValueKind == JsonValueKind.True;
                if (revoked) Delete();
                return new(false, message ?? "Máy chủ bản quyền từ chối (" + (int)response.StatusCode + ").", Revoked: revoked);
            }
            var stored = new StoredLicense
            {
                Key = key, License = root.GetProperty("license").GetString()!, Signature = root.GetProperty("signature").GetString()!,
                WrapNonce = root.GetProperty("wrap").GetProperty("nonce").GetString()!, WrapData = root.GetProperty("wrap").GetProperty("data").GetString()!,
                LastSeen = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            var state = Open(stored);
            if (!state.Ok) return state;
            stored.LastSeen = Math.Max(stored.LastSeen, state.Payload!.IssuedAt);
            Write(stored);
            return state;
        }
    }

    /// <summary>Verifies signature, release and machine, then unwraps the engine key.</summary>
    private LicenseState Open(StoredLicense stored)
    {
        byte[] payloadBytes, signature;
        LicensePayload? payload;
        try
        {
            payloadBytes = Convert.FromBase64String(stored.License);
            signature = Convert.FromBase64String(stored.Signature);
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey), out _);
            if (!ecdsa.VerifyData(payloadBytes, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
                return new(false, "Giấy phép không hợp lệ (sai chữ ký).");
            payload = JsonSerializer.Deserialize<LicensePayload>(payloadBytes);
        }
        catch (Exception exception) when (exception is FormatException or JsonException or CryptographicException)
        { return new(false, "Giấy phép bị hỏng. Hãy kích hoạt lại."); }
        if (payload is null || payload.Version != 1) return new(false, "Giấy phép không hợp lệ.");
        if (payload.Release != ReleaseId) return new(false, "Giấy phép thuộc phiên bản khác. Cần kết nối mạng để cập nhật.", payload);
        if (!MachineFingerprint.SameMachine(payload.Fingerprint, Fingerprint))
            return new(false, "Giấy phép này thuộc một máy khác.");
        try
        {
            var nonce = Convert.FromBase64String(stored.WrapNonce);
            var wrapped = Convert.FromBase64String(stored.WrapData);
            var kek = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(stored.Key + "|" + string.Join("|", payload.Fingerprint)),
                32, nonce, Encoding.UTF8.GetBytes("clonevoice-engine-v1"));
            var engineKey = new byte[wrapped.Length - 16];
            using var aes = new AesGcm(kek, 16);
            aes.Decrypt(nonce, wrapped.AsSpan(0, wrapped.Length - 16), wrapped.AsSpan(wrapped.Length - 16), engineKey, Encoding.UTF8.GetBytes(payload.Release));
            return new(true, null, payload, payloadBytes, signature, engineKey);
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException or ArgumentException)
        { return new(false, "Không mở được khóa phần mềm cho máy này. Hãy kích hoạt lại."); }
    }

    private StoredLicense? Read()
    {
        try
        {
            if (!File.Exists(_file)) return null;
            var clear = ProtectedData.Unprotect(File.ReadAllBytes(_file), Entropy, DataProtectionScope.LocalMachine);
            return JsonSerializer.Deserialize<StoredLicense>(clear);
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or IOException) { return null; }
    }

    private void Write(StoredLicense stored)
    {
        var data = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(stored), Entropy, DataProtectionScope.LocalMachine);
        var temporary = _file + ".tmp";
        File.WriteAllBytes(temporary, data);
        File.Move(temporary, _file, overwrite: true);
        WriteSeen(stored.LastSeen);
    }

    private void Delete() { try { if (File.Exists(_file)) File.Delete(_file); } catch (IOException) { } }

    // A second copy of "last seen" outside the app folder: restoring an old license.bin does not rewind the clock check.
    private static long ReadSeen()
    {
        try { using var key = Registry.CurrentUser.OpenSubKey(SeenKey); return key?.GetValue("LicenseSeen") is long value ? value : 0; }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return 0; }
    }

    private static void WriteSeen(long value)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(SeenKey);
            if (key.GetValue("LicenseSeen") is long current && current >= value) return;
            key.SetValue("LicenseSeen", value, RegistryValueKind.QWord);
        }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
    }
}
