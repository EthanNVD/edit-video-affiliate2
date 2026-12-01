namespace CloneVoice.App.Licensing;

/// <summary>Key entry shown before the engine is unlocked. Uses only shell types (no engine code).</summary>
internal sealed class ActivationForm : Form
{
    private readonly LicenseClient _client;
    private readonly TextBox _key = new() { Font = new Font("Consolas", 14f), Width = 420, MaxLength = 40, CharacterCasing = CharacterCasing.Upper };
    private readonly Button _activate = new() { Text = "Kích hoạt", AutoSize = true, Padding = new Padding(16, 6, 16, 6) };
    private readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = Color.FromArgb(180, 35, 74) };
    public LicenseState? Result { get; private set; }

    public ActivationForm(LicenseClient client, string? reason)
    {
        _client = client;
        Text = "Kích hoạt CloneVoice";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Segoe UI", 10f);
        var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(24), WrapContents = false };
        layout.Controls.Add(new Label { Text = "Nhập key bản quyền", AutoSize = true, Font = new Font("Segoe UI Semibold", 14f) });
        layout.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(440, 0), Margin = new Padding(0, 6, 0, 12),
            Text = "Mỗi key dùng cho một máy tính. Cần kết nối mạng khi kích hoạt; sau đó app tự kiểm tra lại mỗi 3 ngày và chạy offline tối đa 14 ngày."
        });
        _key.PlaceholderText = "CV-XXXXX-XXXXX-XXXXX-XXXXX";
        layout.Controls.Add(_key);
        layout.Controls.Add(new Label
        {
            AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(0, 8, 0, 8),
            Text = "Mã máy (gửi người bán khi cần hỗ trợ): " + MachineFingerprint.DisplayCode(client.Fingerprint)
        });
        if (!string.IsNullOrEmpty(reason)) _status.Text = reason;
        layout.Controls.Add(_status);
        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) };
        var cancel = new Button { Text = "Thoát", AutoSize = true, Padding = new Padding(12, 6, 12, 6), DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(_activate);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons);
        Controls.Add(layout);
        AcceptButton = _activate;
        CancelButton = cancel;
        _activate.Click += async (_, _) => await ActivateAsync();
    }

    private async Task ActivateAsync()
    {
        _activate.Enabled = _key.Enabled = false;
        _status.ForeColor = Color.DimGray;
        _status.Text = "Đang kích hoạt…";
        var result = await _client.ActivateAsync(_key.Text, CancellationToken.None);
        if (result.Ok)
        {
            Result = result;
            DialogResult = DialogResult.OK;
            Close();
            return;
        }
        _status.ForeColor = Color.FromArgb(180, 35, 74);
        _status.Text = result.Error;
        _activate.Enabled = _key.Enabled = true;
        _key.Focus();
    }
}
