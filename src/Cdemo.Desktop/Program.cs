using Cdemo.AuthClientSdk;

namespace Cdemo.Desktop;

internal static class Program
{
    [STAThread]
    private static async Task Main()
    {
        ApplicationConfiguration.Initialize();

        AuthorizationManager? authorizationManager = null;
        try
        {
            AuthSettings settings = AuthSettings.Load();
            AuthorizationClientOptions options = settings.ToOptions();
            options.Validate();
            authorizationManager = new AuthorizationManager(options);

            StartupAuthorizationResult startup = await authorizationManager.VerifyStartupAsync().ConfigureAwait(true);
            LicenseCheckResponse? startupResponse = startup.ApiResult?.Response;

            if (startup.RequiresActivation)
            {
                using var activationForm = new ActivationForm(authorizationManager);
                if (activationForm.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                startupResponse = activationForm.LastResponse;
            }
            else if (!startup.Allowed)
            {
                MessageBox.Show(startup.Message, "授权验证失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Application.Run(new MainForm(authorizationManager, startupResponse));
        }
        catch (Exception ex)
        {
            authorizationManager?.Dispose();
            MessageBox.Show(ex.Message, "授权客户端启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
