using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using CloneVoice.App.Licensing;
using CloneVoice.Core;

namespace CloneVoice.App;

/// <summary>Everything that touches the engine. Runs only after Program has unlocked it (release builds).</summary>
internal static class Launcher
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int Run(string[] args, LicenseSession? license)
    {
        if (license is not null)
        {
            LicenseGate.Install(license.State.PayloadBytes!, license.State.Signature!);
            license.StartBackgroundRefresh(state => LicenseGate.Install(state.PayloadBytes!, state.Signature!), LicenseGate.Revoke);
        }
        var root = Get(args, "--root") ?? AppContext.BaseDirectory;
        var paths = new PortablePaths(root);
        var headless = args.Contains("--headless");
        var noSetup = args.Contains("--no-setup");
        var port = int.TryParse(Get(args, "--port"), out var number) ? number : 0;
        if (port is < 0 or > 65535) return 2;
        try
        {
            paths.Initialize();
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(paths.Root.ToLowerInvariant())))[..20];
            using var mutex = new Mutex(true, "Local\\CloneVoice-" + key, out var firstInstance);
            if (!firstInstance)
            {
                if (!headless) MessageBox.Show("CloneVoice đang mở cho thư mục này.", "CloneVoice");
                return 3;
            }
            using var provisioner = new RuntimeProvisioner(paths, Path.Combine(AppContext.BaseDirectory, "assets/runtime-manifest.json"));
            var commitmentText = EnginePayload.ReadText("legal/cam-ket-su-dung-giong-v1.txt");
            var service = new ApplicationService(paths, provisioner)
            {
                Commitment = commitmentText is null ? null : new Commitment("1.0", commitmentText),
                SystemSpeech = new WindowsSpeech()
            };
            try { service.SeedPresetVoices(EnginePayload.Materialize("presets", paths.Resolve("data/cache/presets"))); }
            catch (Exception error) when (error is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
            { File.AppendAllText(paths.Resolve("data/logs/startup.log"), "Preset voices: " + error + Environment.NewLine); }
            try
            {
                var importFile = Get(args, "--import-audio") ?? Get(args, "--import-wav");
                var transcriptFile = Get(args, "--transcript-file");
                if (importFile is not null) service.ImportVoice(importFile, Get(args, "--voice-name"),
                    transcriptFile is null ? Get(args, "--transcript") : File.ReadAllText(transcriptFile));
                if (headless)
                {
                    using var exit = new ManualResetEventSlim();
                    var host = new AppHost(service, paths, EnginePayload.Read, onExit: exit.Set);
                    try
                    {
                        host.StartAsync(port).GetAwaiter().GetResult();
                        if (!noSetup) host.PrepareInBackground();
                        Console.CancelKeyPress += (_, eventArgs) => { eventArgs.Cancel = true; exit.Set(); };
                        exit.Wait();
                    }
                    finally { host.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
                }
                else
                {
                    // Cloning a voice profile does not require a speech-generation job.
                    // Model preparation starts when the user creates text content or requests it in Settings.
                    using var window = new MainForm(service, paths, provisioner, autoSetup: false, port: port);
                    Application.Run(window);
                    // The WinForms message pump has ended; asynchronous shutdown must not await that context.
                    SynchronizationContext.SetSynchronizationContext(null);
                    if (window.Host is not null) window.Host.DisposeAsync().AsTask().GetAwaiter().GetResult();
                }
            }
            finally { service.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
            return 0;
        }
        catch (Exception error)
        {
            try { File.AppendAllText(paths.Resolve("data/logs/startup.log"), error + Environment.NewLine); } catch { }
            if (!headless) MessageBox.Show("Chưa mở được CloneVoice. Hãy đặt app trong thư mục có quyền ghi.\n\n" + error.Message,
                "CloneVoice", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 1;
        }
    }
    private static string? Get(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
