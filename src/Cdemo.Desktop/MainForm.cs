using Cdemo.AuthClientSdk;

namespace Cdemo.Desktop;

internal sealed class MainForm : Form
{
    private readonly AuthorizationManager _authorizationManager;
    private readonly CancellationTokenSource _heartbeatCancellation = new();
    private readonly Label _statusLabel = new();
    private readonly Label _licenseLabel = new();
    private readonly Label _heartbeatLabel = new();

    public MainForm(AuthorizationManager authorizationManager, LicenseCheckResponse? startupResponse)
    {
        _authorizationManager = authorizationManager;
        Text = "C-demo 授权客户端示例";
        StartPosition = FormStartPosition.CenterScreen;
        Width = 680;
        Height = 380;

        var header = new Label
        {
            AutoSize = false,
            Left = 24,
            Top = 24,
            Width = 610,
            Height = 36,
            Font = new Font(Font.FontFamily, 14, FontStyle.Bold),
            Text = "主程序已通过在线授权验证",
        };

        _statusLabel.AutoSize = false;
        _statusLabel.Left = 24;
        _statusLabel.Top = 74;
        _statusLabel.Width = 610;
        _statusLabel.Height = 32;
        _statusLabel.Text = "启动验证成功，后台心跳将每 10 分钟验证一次。";

        _licenseLabel.AutoSize = false;
        _licenseLabel.Left = 24;
        _licenseLabel.Top = 118;
        _licenseLabel.Width = 610;
        _licenseLabel.Height = 90;
        _licenseLabel.Text = FormatLicense(startupResponse);

        _heartbeatLabel.AutoSize = false;
        _heartbeatLabel.Left = 24;
        _heartbeatLabel.Top = 220;
        _heartbeatLabel.Width = 610;
        _heartbeatLabel.Height = 58;
        _heartbeatLabel.Text = "心跳状态：等待下一次心跳。";

        var clearButton = new Button
        {
            Left = 24,
            Top = 292,
            Width = 140,
            Text = "清除本机授权",
        };
        clearButton.Click += ClearButtonOnClick;

        Controls.Add(header);
        Controls.Add(_statusLabel);
        Controls.Add(_licenseLabel);
        Controls.Add(_heartbeatLabel);
        Controls.Add(clearButton);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _ = Task.Run(() => _authorizationManager.RunHeartbeatLoopAsync(OnHeartbeatStatusAsync, _heartbeatCancellation.Token));
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _heartbeatCancellation.Cancel();
        _heartbeatCancellation.Dispose();
        _authorizationManager.Dispose();
        base.OnFormClosed(e);
    }

    private async void ClearButtonOnClick(object? sender, EventArgs e)
    {
        DialogResult confirm = MessageBox.Show("清除后下次启动需要重新输入卡密激活。确定继续？", "清除授权", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes)
        {
            return;
        }

        await _authorizationManager.ClearLocalLicenseAsync().ConfigureAwait(true);
        MessageBox.Show("本机授权信息已清除，程序将退出。", "清除授权", MessageBoxButtons.OK, MessageBoxIcon.Information);
        Close();
    }

    private Task OnHeartbeatStatusAsync(HeartbeatStatus status)
    {
        if (!IsHandleCreated || IsDisposed)
        {
            return Task.CompletedTask;
        }

        BeginInvoke((MethodInvoker)(() =>
        {
            _heartbeatLabel.Text = "心跳状态：" + status.Message;
            if (status.Result.Response is not null)
            {
                _licenseLabel.Text = FormatLicense(status.Result.Response);
            }

            if (!status.Fatal)
            {
                return;
            }

            MessageBox.Show(status.Message, "授权已失效", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }));

        return Task.CompletedTask;
    }

    private static string FormatLicense(LicenseCheckResponse? response)
    {
        if (response is null)
        {
            return "授权信息：等待服务器响应。";
        }

        string expire = response.IsPermanent
            ? "永久"
            : response.ExpireAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-";
        string remaining = response.IsPermanent
            ? "永久"
            : response.RemainingDays?.ToString() ?? "-";

        return $"授权 ID：{response.LicenseId?.ToString() ?? "-"}{Environment.NewLine}"
            + $"状态：{response.Status ?? "-"}{Environment.NewLine}"
            + $"到期时间：{expire}{Environment.NewLine}"
            + $"剩余天数：{remaining}";
    }
}
