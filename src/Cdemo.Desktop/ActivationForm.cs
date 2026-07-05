using Cdemo.AuthClientSdk;

namespace Cdemo.Desktop;

internal sealed class ActivationForm : Form
{
    private readonly AuthorizationManager _authorizationManager;
    private readonly TextBox _licenseKeyTextBox = new();
    private readonly Button _activateButton = new();
    private readonly Label _statusLabel = new();

    public ActivationForm(AuthorizationManager authorizationManager)
    {
        _authorizationManager = authorizationManager;
        Text = "软件授权激活";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 520;
        Height = 250;

        var title = new Label
        {
            AutoSize = false,
            Text = "请输入授权卡密完成首次在线激活。",
            Left = 20,
            Top = 20,
            Width = 460,
            Height = 30,
        };

        var hardwareLabel = new Label
        {
            AutoSize = false,
            Text = "本机机器码：" + _authorizationManager.HardwareId[..Math.Min(16, _authorizationManager.HardwareId.Length)] + "...",
            Left = 20,
            Top = 52,
            Width = 460,
            Height = 24,
        };

        _licenseKeyTextBox.Left = 20;
        _licenseKeyTextBox.Top = 88;
        _licenseKeyTextBox.Width = 460;
        _licenseKeyTextBox.PlaceholderText = "XXXX-XXXX-XXXX-XXXX";

        _activateButton.Left = 300;
        _activateButton.Top = 130;
        _activateButton.Width = 85;
        _activateButton.Text = "激活";
        _activateButton.Click += ActivateButtonOnClick;

        var cancelButton = new Button
        {
            Left = 395,
            Top = 130,
            Width = 85,
            Text = "取消",
            DialogResult = DialogResult.Cancel,
        };

        _statusLabel.AutoSize = false;
        _statusLabel.Left = 20;
        _statusLabel.Top = 170;
        _statusLabel.Width = 460;
        _statusLabel.Height = 36;

        Controls.Add(title);
        Controls.Add(hardwareLabel);
        Controls.Add(_licenseKeyTextBox);
        Controls.Add(_activateButton);
        Controls.Add(cancelButton);
        Controls.Add(_statusLabel);

        AcceptButton = _activateButton;
        CancelButton = cancelButton;
    }

    public LicenseCheckResponse? LastResponse { get; private set; }

    private async void ActivateButtonOnClick(object? sender, EventArgs e)
    {
        _activateButton.Enabled = false;
        _statusLabel.Text = "正在连接授权服务器...";

        try
        {
            AuthorizationApiResult result = await _authorizationManager.ActivateAsync(_licenseKeyTextBox.Text).ConfigureAwait(true);
            if (!result.IsAuthorized)
            {
                _statusLabel.Text = result.Message;
                MessageBox.Show(result.Message, "激活失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            LastResponse = result.Response;
            DialogResult = DialogResult.OK;
            Close();
        }
        finally
        {
            if (!IsDisposed)
            {
                _activateButton.Enabled = true;
            }
        }
    }
}
