using System.Net.Http.Json;
using System.Text.Json;

namespace Cdemo.AuthClientSdk;

public sealed class AuthorizationApiClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AuthorizationClientOptions _options;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    public AuthorizationApiClient(AuthorizationClientOptions options, HttpClient? httpClient = null)
    {
        _options = options;
        _options.Validate();
        _httpClient = httpClient ?? new HttpClient();
        _ownsHttpClient = httpClient is null;
        _httpClient.BaseAddress = EnsureTrailingSlash(_options.ServerBaseUri);
        _httpClient.Timeout = _options.RequestTimeout;
    }

    public Task<AuthorizationApiResult> ActivateAsync(string licenseKey, string hardwareId, CancellationToken cancellationToken = default)
    {
        var request = new ActivateLicenseRequest
        {
            LicenseKey = licenseKey.Trim(),
            HardwareId = hardwareId,
            ClientVersion = _options.ClientVersion,
        };

        return PostAsync("api/v1/activate", request, cancellationToken);
    }

    public Task<AuthorizationApiResult> VerifyAsync(StoredLicenseCredential credential, string hardwareId, CancellationToken cancellationToken = default)
    {
        return CheckAsync("api/v1/verify", credential, hardwareId, cancellationToken);
    }

    public Task<AuthorizationApiResult> HeartbeatAsync(StoredLicenseCredential credential, string hardwareId, CancellationToken cancellationToken = default)
    {
        return CheckAsync("api/v1/heartbeat", credential, hardwareId, cancellationToken);
    }

    private Task<AuthorizationApiResult> CheckAsync(string relativeUrl, StoredLicenseCredential credential, string hardwareId, CancellationToken cancellationToken)
    {
        var request = new CheckLicenseRequest
        {
            LicenseKey = string.IsNullOrWhiteSpace(credential.LicenseKey) ? null : credential.LicenseKey,
            LicenseId = credential.LicenseId,
            HardwareId = hardwareId,
            ClientVersion = _options.ClientVersion,
        };

        return PostAsync(relativeUrl, request, cancellationToken);
    }

    private async Task<AuthorizationApiResult> PostAsync<TRequest>(string relativeUrl, TRequest request, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient.PostAsJsonAsync(relativeUrl, request, JsonOptions, cancellationToken).ConfigureAwait(false);
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return AuthorizationApiResult.FromHttpError(response.StatusCode, $"授权服务器返回 HTTP {(int)response.StatusCode}: {body}");
            }

            LicenseCheckResponse? payload = JsonSerializer.Deserialize<LicenseCheckResponse>(body, JsonOptions);
            if (payload is null)
            {
                return AuthorizationApiResult.FromHttpError(response.StatusCode, "授权服务器返回空响应。");
            }

            return AuthorizationApiResult.FromResponse(response.StatusCode, payload);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AuthorizationApiResult.FromNetworkError("连接授权服务器超时。");
        }
        catch (HttpRequestException ex)
        {
            return AuthorizationApiResult.FromNetworkError("无法连接授权服务器：" + ex.Message);
        }
        catch (JsonException ex)
        {
            return AuthorizationApiResult.FromHttpError(null, "授权服务器返回无法解析的数据：" + ex.Message);
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private static Uri EnsureTrailingSlash(Uri uri)
    {
        string text = uri.ToString();
        return text.EndsWith("/", StringComparison.Ordinal) ? uri : new Uri(text + "/", UriKind.Absolute);
    }
}
