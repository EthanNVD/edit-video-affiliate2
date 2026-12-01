using CloneVoice.App.Licensing;

namespace CloneVoice.App;

/// <summary>
/// Entry point. Uses shell types only: in release builds the engine (CloneVoice.Core) is still encrypted here and
/// becomes loadable after a valid license unwraps its key. Engine code starts in <see cref="Launcher"/>.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        LicenseSession? license = null;
        if (EnginePayload.Encrypted)
        {
            var root = Path.GetFullPath(Arg(args, "--root") ?? AppContext.BaseDirectory);
            var data = Path.Combine(root, "data");
            try { Directory.CreateDirectory(data); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show("Chưa mở được CloneVoice. Hãy đặt app trong thư mục có quyền ghi.\n\n" + error.Message, "CloneVoice");
                return 1;
            }
            license = LicenseSession.Start(data, args.Contains("--headless"),
                Arg(args, "--activate") ?? Environment.GetEnvironmentVariable("CLONEVOICE_LICENSE_KEY"));
            if (license is null) return 4;
        }
        return Launcher.Run(args, license);
    }

    internal static string? Arg(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
