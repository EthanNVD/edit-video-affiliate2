namespace CloneVoice.App.Licensing;

/// <summary>
/// Startup and lifetime of the license: offline load, refresh when due (every 3 days), activation dialog when
/// needed, engine unlock, then a background check every few hours. Engine code is never referenced here.
/// </summary>
internal sealed class LicenseSession
{
    public static LicenseSession? Current { get; private set; }
    private readonly LicenseClient _client;
    private readonly string _log;
    private readonly object _sync = new();
    private System.Threading.Timer? _timer;
    public LicenseState State { get; private set; }
    public string? Message { get; private set; }

    private LicenseSession(LicenseClient client, LicenseState state, string log)
    {
        _client = client;
        State = state;
        _log = log;
    }

    public string MachineCode => MachineFingerprint.DisplayCode(_client.Fingerprint);
    public string ServerUrl => _client.ServerUrl;

    public static LicenseSession? Start(string dataDirectory, bool headless, string? keyFromArguments)
    {
        var log = Path.Combine(dataDirectory, "logs", "license.log");
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        var client = new LicenseClient(dataDirectory, EnginePayload.ReleaseId);
        var state = client.LoadOffline();
        if (state.Ok && state.NeedsRefresh || !state.Ok && client.StoredKeyHint() is not null)
        {
            // Due for the 3-day check, or stored license unusable (new app version, clock, 14 days): ask the server.
            var refreshed = Run(() => client.RefreshAsync(CancellationToken.None), TimeSpan.FromSeconds(state.Ok ? 8 : 25));
            if (refreshed is { Ok: true }) state = refreshed;
            else if (!state.Ok || refreshed is { Revoked: true }) state = refreshed ?? state;
        }
        if (!state.Ok && keyFromArguments is not null)
            state = Run(() => client.ActivateAsync(keyFromArguments, CancellationToken.None), TimeSpan.FromSeconds(30)) ?? state;
        if (!state.Ok)
        {
            Write(log, "Not licensed: " + state.Error);
            if (headless) { Console.Error.WriteLine("CloneVoice: " + state.Error); return null; }
            using var form = new ActivationForm(client, client.StoredKeyHint() is null ? null : state.Error);
            if (form.ShowDialog() != DialogResult.OK || form.Result is not { Ok: true } activated) return null;
            state = activated;
        }
        try { EnginePayload.Unlock(state.EngineKey!); }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException)
        {
            Write(log, "Unlock failed: " + error.Message);
            if (!headless) MessageBox.Show(error.Message, "CloneVoice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else Console.Error.WriteLine("CloneVoice: " + error.Message);
            return null;
        }
        Write(log, $"Licensed …{state.Payload!.Hint} ({(state.Offline ? "offline" : "online")}), next check {Local(state.Payload.RefreshAt)}");
        return Current = new LicenseSession(client, state, log);
    }

    /// <summary>Checks with the server when due; installs the new license or revokes on a "revoked" answer.</summary>
    public void StartBackgroundRefresh(Action<LicenseState> install, Action revoke)
    {
        _timer = new System.Threading.Timer(async _ =>
        {
            if (!State.NeedsRefresh) return;
            var result = await _client.RefreshAsync(CancellationToken.None);
            lock (_sync)
            {
                if (result.Ok) { State = result; Message = null; install(result); Write(_log, "Refreshed, next check " + Local(result.Payload!.RefreshAt)); }
                else if (result.Revoked) { Message = result.Error; revoke(); Write(_log, "Revoked: " + result.Error); }
                else { Message = "Chưa kiểm tra được bản quyền: " + result.Error; Write(_log, "Refresh failed: " + result.Error); }
            }
        }, null, TimeSpan.FromMinutes(1), TimeSpan.FromHours(6));
    }

    /// <summary>Summary for the Setup page.</summary>
    public object Describe()
    {
        var payload = State.Payload!;
        return new
        {
            customer = payload.Customer, keyHint = payload.Hint, machineCode = MachineCode,
            nextCheck = DateTimeOffset.FromUnixTimeMilliseconds(payload.RefreshAt), offlineUntil = DateTimeOffset.FromUnixTimeMilliseconds(payload.ExpiresAt),
            message = Message
        };
    }

    private static LicenseState? Run(Func<Task<LicenseState>> work, TimeSpan timeout)
    {
        try
        {
            var task = Task.Run(work);
            return task.Wait(timeout) ? task.Result : null;
        }
        catch (AggregateException) { return null; }
    }

    private static string Local(long milliseconds) => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).ToLocalTime().ToString("dd/MM/yyyy HH:mm");

    private static void Write(string log, string line)
    {
        try { File.AppendAllText(log, $"[{DateTimeOffset.Now:O}] {line}{Environment.NewLine}"); } catch (IOException) { }
    }
}
