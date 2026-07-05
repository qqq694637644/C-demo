namespace Cdemo.AuthClientSdk;

public sealed class AuthorizationManager : IDisposable
{
    private readonly AuthorizationClientOptions _options;
    private readonly AuthorizationApiClient _apiClient;
    private readonly ILicenseCredentialStore _credentialStore;
    private readonly Func<string> _hardwareIdProvider;
    private readonly IAuthorizationClock _clock;

    private StoredLicenseCredential? _credential;
    private DateTimeOffset? _lastSuccessfulServerCheckUtc;
    private bool _disposed;

    public AuthorizationManager(
        AuthorizationClientOptions options,
        AuthorizationApiClient? apiClient = null,
        ILicenseCredentialStore? credentialStore = null,
        Func<string>? hardwareIdProvider = null,
        IAuthorizationClock? clock = null)
    {
        _options = options;
        _options.Validate();
        _apiClient = apiClient ?? new AuthorizationApiClient(options);
        _credentialStore = credentialStore ?? new JsonFileLicenseCredentialStore(options.StoragePath);
        _hardwareIdProvider = hardwareIdProvider ?? MachineFingerprint.GetHardwareId;
        _clock = clock ?? new SystemAuthorizationClock();
    }

    public string HardwareId => _hardwareIdProvider();

    public DateTimeOffset? LastSuccessfulServerCheckUtc => _lastSuccessfulServerCheckUtc;

    public async Task<StartupAuthorizationResult> VerifyStartupAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        _credential = await _credentialStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (_credential is null || !_credential.HasUsableIdentifier)
        {
            return StartupAuthorizationResult.ActivationRequired("未找到本机授权信息，请先输入卡密激活。");
        }

        AuthorizationApiResult result = await _apiClient.VerifyAsync(_credential, HardwareId, cancellationToken).ConfigureAwait(false);
        if (!result.IsAuthorized)
        {
            string message = result.NetworkError
                ? "启动时必须连接授权服务器完成在线验证。" + result.Message
                : result.Message;
            return StartupAuthorizationResult.Denied(result, message);
        }

        await RememberSuccessfulCheckAsync(result, cancellationToken).ConfigureAwait(false);
        return StartupAuthorizationResult.Verified(result);
    }

    public async Task<AuthorizationApiResult> ActivateAsync(string licenseKey, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (string.IsNullOrWhiteSpace(licenseKey))
        {
            return AuthorizationApiResult.FromHttpError(null, "卡密不能为空。");
        }

        AuthorizationApiResult result = await _apiClient.ActivateAsync(licenseKey, HardwareId, cancellationToken).ConfigureAwait(false);
        if (!result.IsAuthorized)
        {
            return result;
        }

        _credential = new StoredLicenseCredential
        {
            LicenseKey = licenseKey.Trim(),
            LicenseId = result.Response?.LicenseId,
            LastServerSuccessUtc = _clock.UtcNow,
        };
        _lastSuccessfulServerCheckUtc = _credential.LastServerSuccessUtc;
        await _credentialStore.SaveAsync(_credential, cancellationToken).ConfigureAwait(false);
        return result;
    }

    public async Task<HeartbeatStatus> HeartbeatOnceAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        _credential ??= await _credentialStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (_credential is null || !_credential.HasUsableIdentifier)
        {
            var result = AuthorizationApiResult.FromHttpError(null, "未找到本机授权信息。");
            return HeartbeatStatus.Fatal(result, result.Message);
        }

        AuthorizationApiResult apiResult = await _apiClient.HeartbeatAsync(_credential, HardwareId, cancellationToken).ConfigureAwait(false);
        if (apiResult.IsAuthorized)
        {
            await RememberSuccessfulCheckAsync(apiResult, cancellationToken).ConfigureAwait(false);
            return HeartbeatStatus.Ok(apiResult);
        }

        if (!apiResult.NetworkError)
        {
            return HeartbeatStatus.Fatal(apiResult, apiResult.Message);
        }

        DateTimeOffset now = _clock.UtcNow;
        DateTimeOffset lastSuccess = _lastSuccessfulServerCheckUtc ?? _credential.LastServerSuccessUtc ?? DateTimeOffset.MinValue;
        TimeSpan outage = now - lastSuccess;
        if (outage >= _options.MaxHeartbeatOutage)
        {
            return HeartbeatStatus.Fatal(apiResult, $"连续无法完成授权心跳超过 {_options.MaxHeartbeatOutage.TotalHours:0.#} 小时，软件将退出。");
        }

        return HeartbeatStatus.TemporaryNetworkFailure(apiResult, _options.MaxHeartbeatOutage - outage);
    }

    public async Task RunHeartbeatLoopAsync(Func<HeartbeatStatus, Task>? onStatus, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(_options.HeartbeatInterval, cancellationToken).ConfigureAwait(false);
            HeartbeatStatus status = await HeartbeatOnceAsync(cancellationToken).ConfigureAwait(false);
            if (onStatus is not null)
            {
                await onStatus(status).ConfigureAwait(false);
            }

            if (status.Fatal)
            {
                return;
            }
        }
    }

    public async Task ClearLocalLicenseAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        _credential = null;
        _lastSuccessfulServerCheckUtc = null;
        await _credentialStore.ClearAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _apiClient.Dispose();
        _disposed = true;
    }

    private async Task RememberSuccessfulCheckAsync(AuthorizationApiResult result, CancellationToken cancellationToken)
    {
        if (_credential is null)
        {
            return;
        }

        _credential = _credential.WithServerSuccess(result.Response, _clock.UtcNow);
        _lastSuccessfulServerCheckUtc = _credential.LastServerSuccessUtc;
        await _credentialStore.SaveAsync(_credential, cancellationToken).ConfigureAwait(false);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
