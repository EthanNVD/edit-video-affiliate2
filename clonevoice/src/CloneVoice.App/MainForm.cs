using CloneVoice.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace CloneVoice.App;

public sealed class MainForm : Form, IDesktopDialogs
{
    private readonly ApplicationService service;
    private readonly PortablePaths paths;
    private readonly RuntimeProvisioner provisioner;
    private readonly bool autoSetup;
    private readonly int port;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Label title = new() { Text = "CloneVoice", Font = new Font("Segoe UI", 25, FontStyle.Bold),
        ForeColor = Color.FromArgb(71, 46, 114), AutoSize = true, Location = new Point(45, 45) };
    private readonly Label status = new() { Text = "Đang mở ứng dụng…", Font = new Font("Segoe UI", 13),
        ForeColor = Color.FromArgb(70, 65, 80), AutoSize = false, Location = new Point(48, 108), Size = new Size(680, 150) };
    private readonly Button retry = new() { Text = "Thử lại", Location = new Point(48, 275), Size = new Size(110, 40), Visible = false };
    private WebView2? view;
    public AppHost? Host { get; private set; }

    public MainForm(ApplicationService service, PortablePaths paths, RuntimeProvisioner provisioner, bool autoSetup = true, int port = 0)
    {
        this.service = service; this.paths = paths; this.provisioner = provisioner; this.autoSetup = autoSetup; this.port = port;
        Text = "CloneVoice v0.3.0 • Giọng của bạn, nội dung của bạn";
        Size = new Size(1340, 900); MinimumSize = new Size(760, 620);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(247, 245, 251);
        Controls.AddRange([title, status, retry]);
        Shown += async (_, _) => await InitializeAsync();
        retry.Click += async (_, _) => await InitializeAsync();
        FormClosing += (_, _) => { lifetime.Cancel(); if (Host is not null) Host.CancelOperation(); else service.Cancel(); };
    }

    private async Task InitializeAsync()
    {
        retry.Visible = false;
        try
        {
            string? fixedBrowser = provisioner.FindFixedBrowser();
            if (fixedBrowser is not null)
                fixedBrowser = await provisioner.EnsureBrowserAsync(new Progress<SetupProgress>(progress => status.Text = progress.Message), lifetime.Token);
            if (fixedBrowser is null)
            {
                try { _ = CoreWebView2Environment.GetAvailableBrowserVersionString(); }
                catch (WebView2RuntimeNotFoundException)
                {
                    status.Text = "Đang chuẩn bị bộ chạy giao diện. Lần đầu có thể cần tải dữ liệu…";
                    fixedBrowser = await provisioner.EnsureBrowserAsync(new Progress<SetupProgress>(progress =>
                    {
                        status.Text = progress.Message + (progress.DownloadedBytes is > 0 && progress.TotalBytes is > 0
                            ? $"\n{progress.DownloadedBytes / 1048576.0:F0} / {progress.TotalBytes / 1048576.0:F0} MB" : "");
                    }), lifetime.Token);
                }
            }
            Host ??= new AppHost(service, paths, Licensing.EnginePayload.Read, this);
            if (Host.BaseUrl.Length == 0) await Host.StartAsync(port);
            view ??= new WebView2 { Dock = DockStyle.Fill };
            if (!Controls.Contains(view)) Controls.Add(view);
            var environment = await CoreWebView2Environment.CreateAsync(fixedBrowser, paths.Resolve("data/browser"));
            await view.EnsureCoreWebView2Async(environment);
            view.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            view.CoreWebView2.Settings.AreDevToolsEnabled = false;
            view.CoreWebView2.Settings.IsPasswordAutosaveEnabled = false;
            view.CoreWebView2.Settings.IsGeneralAutofillEnabled = false;
            view.CoreWebView2.NewWindowRequested += (_, args) => args.Handled = true;
            view.CoreWebView2.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
            view.CoreWebView2.NavigationCompleted += (_, args) =>
            {
                try { File.AppendAllText(paths.Resolve("data/logs/desktop.log"),
                    $"{DateTimeOffset.Now:O} Desktop renderer navigation success={args.IsSuccess}; status={args.WebErrorStatus}\n"); }
                catch (IOException) { }
            };
            view.CoreWebView2.NavigationStarting += (_, args) =>
            {
                if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var target) || target.GetLeftPart(UriPartial.Authority) != Host.BaseUrl)
                    args.Cancel = true;
            };
            view.CoreWebView2.Navigate(Host.LaunchUrl);
            view.Show();
            view.BringToFront();
            if (autoSetup && !Host.IsBusy) Host.PrepareInBackground();
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            view?.Hide();
            status.Text = "Chưa mở được app. Kiểm tra kết nối mạng và quyền ghi của thư mục, rồi bấm Thử lại.\n\n" + error.Message;
            retry.Visible = true;
            try { File.AppendAllText(paths.Resolve("data/logs/startup.log"), DateTimeOffset.Now + " " + error + Environment.NewLine); }
            catch (IOException) { }
        }
    }

    public Task<string?> PickAudioAsync() => InUiAsync(() =>
    {
        using var dialog = new OpenFileDialog { Title = "Chọn bản thu giọng mẫu WAV hoặc MP3",
            Filter = "Âm thanh WAV hoặc MP3 (*.wav;*.mp3)|*.wav;*.mp3|Âm thanh WAV (*.wav)|*.wav|Âm thanh MP3 (*.mp3)|*.mp3",
            CheckFileExists = true, Multiselect = false };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    });

    public Task<string?> SaveWavAsync(string suggestedName) => InUiAsync(() =>
    {
        foreach (var character in Path.GetInvalidFileNameChars()) suggestedName = suggestedName.Replace(character, '_');
        using var dialog = new SaveFileDialog { Title = "Lưu giọng đọc", Filter = "Âm thanh WAV (*.wav)|*.wav",
            DefaultExt = "wav", AddExtension = true, FileName = suggestedName, OverwritePrompt = true };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    });

    private Task<string?> InUiAsync(Func<string?> action)
    {
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (IsDisposed || !IsHandleCreated) return Task.FromResult<string?>(null);
        BeginInvoke(() =>
        {
            try { completion.SetResult(action()); }
            catch (Exception error) { completion.SetException(error); }
        });
        return completion.Task;
    }
}
