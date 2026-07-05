using System.Net;
using System.Text.Json.Serialization;

namespace Cdemo.AuthClientSdk;

public sealed class ActivateLicenseRequest
{
    [JsonPropertyName("license_key")]
    public string LicenseKey { get; init; } = string.Empty;

    [JsonPropertyName("hardware_id")]
    public string HardwareId { get; init; } = string.Empty;

    [JsonPropertyName("client_version")]
    public string? ClientVersion { get; init; }
}

public sealed class CheckLicenseRequest
{
    [JsonPropertyName("license_key")]
    public string? LicenseKey { get; init; }

    [JsonPropertyName("license_id")]
    public int? LicenseId { get; init; }

    [JsonPropertyName("hardware_id")]
    public string HardwareId { get; init; } = string.Empty;

    [JsonPropertyName("client_version")]
    public string? ClientVersion { get; init; }
}

public sealed class LicenseCheckResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; init; }

    [JsonPropertyName("valid")]
    public bool Valid { get; init; }

    [JsonPropertyName("message")]
    public string Message { get; init; } = string.Empty;

    [JsonPropertyName("license_id")]
    public int? LicenseId { get; init; }

    [JsonPropertyName("status")]
    public string? Status { get; init; }

    [JsonPropertyName("expire_at")]
    public DateTime? ExpireAt { get; init; }

    [JsonPropertyName("is_permanent")]
    public bool IsPermanent { get; init; }

    [JsonPropertyName("remaining_days")]
    public int? RemainingDays { get; init; }

    [JsonPropertyName("server_time")]
    public DateTime? ServerTime { get; init; }
}

public sealed class AuthorizationApiResult
{
    private AuthorizationApiResult(
        bool transportSucceeded,
        bool networkError,
        HttpStatusCode? statusCode,
        LicenseCheckResponse? response,
        string message)
    {
        TransportSucceeded = transportSucceeded;
        NetworkError = networkError;
        StatusCode = statusCode;
        Response = response;
        Message = message;
    }

    public bool TransportSucceeded { get; }

    public bool NetworkError { get; }

    public HttpStatusCode? StatusCode { get; }

    public LicenseCheckResponse? Response { get; }

    public string Message { get; }

    public bool IsAuthorized => TransportSucceeded && Response is { Success: true, Valid: true };

    public bool IsServerDenial => TransportSucceeded && !IsAuthorized;

    public static AuthorizationApiResult FromResponse(HttpStatusCode statusCode, LicenseCheckResponse response)
    {
        return new AuthorizationApiResult(true, false, statusCode, response, response.Message);
    }

    public static AuthorizationApiResult FromHttpError(HttpStatusCode? statusCode, string message)
    {
        return new AuthorizationApiResult(true, false, statusCode, null, message);
    }

    public static AuthorizationApiResult FromNetworkError(string message)
    {
        return new AuthorizationApiResult(false, true, null, null, message);
    }
}

public sealed class StoredLicenseCredential
{
    public string? LicenseKey { get; init; }

    public int? LicenseId { get; init; }

    public DateTimeOffset? LastServerSuccessUtc { get; init; }

    public bool HasUsableIdentifier => !string.IsNullOrWhiteSpace(LicenseKey) || LicenseId.HasValue;

    public StoredLicenseCredential WithServerSuccess(LicenseCheckResponse? response, DateTimeOffset utcNow)
    {
        return new StoredLicenseCredential
        {
            LicenseKey = LicenseKey,
            LicenseId = response?.LicenseId ?? LicenseId,
            LastServerSuccessUtc = utcNow,
        };
    }
}

public sealed class StartupAuthorizationResult
{
    private StartupAuthorizationResult(bool allowed, bool requiresActivation, AuthorizationApiResult? apiResult, string message)
    {
        Allowed = allowed;
        RequiresActivation = requiresActivation;
        ApiResult = apiResult;
        Message = message;
    }

    public bool Allowed { get; }

    public bool RequiresActivation { get; }

    public AuthorizationApiResult? ApiResult { get; }

    public string Message { get; }

    public static StartupAuthorizationResult ActivationRequired(string message)
    {
        return new StartupAuthorizationResult(false, true, null, message);
    }

    public static StartupAuthorizationResult Verified(AuthorizationApiResult result)
    {
        return new StartupAuthorizationResult(true, false, result, result.Message);
    }

    public static StartupAuthorizationResult Denied(AuthorizationApiResult result, string message)
    {
        return new StartupAuthorizationResult(false, false, result, message);
    }
}

public sealed class HeartbeatStatus
{
    private HeartbeatStatus(bool authorized, bool fatal, AuthorizationApiResult result, string message)
    {
        Authorized = authorized;
        Fatal = fatal;
        Result = result;
        Message = message;
    }

    public bool Authorized { get; }

    public bool Fatal { get; }

    public AuthorizationApiResult Result { get; }

    public string Message { get; }

    public static HeartbeatStatus Ok(AuthorizationApiResult result)
    {
        return new HeartbeatStatus(true, false, result, result.Message);
    }

    public static HeartbeatStatus TemporaryNetworkFailure(AuthorizationApiResult result, TimeSpan remaining)
    {
        return new HeartbeatStatus(false, false, result, $"授权服务器暂时不可用，剩余容忍时间约 {Math.Max(0, remaining.TotalMinutes):0} 分钟。");
    }

    public static HeartbeatStatus Fatal(AuthorizationApiResult result, string message)
    {
        return new HeartbeatStatus(false, true, result, message);
    }
}
