namespace Cdemo.AuthClientSdk;

public sealed class AuthorizationClientOptions
{
    public Uri ServerBaseUri { get; init; } = new("https://localhost", UriKind.Absolute);

    public string ClientVersion { get; init; } = "1.0.0";

    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromMinutes(10);

    public TimeSpan MaxHeartbeatOutage { get; init; } = TimeSpan.FromHours(10);

    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public string? StoragePath { get; init; }

    public void Validate()
    {
        if (!ServerBaseUri.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Authorization server URL must be absolute.");
        }

        if (ServerBaseUri.Scheme != Uri.UriSchemeHttps && !IsLocalHttp(ServerBaseUri))
        {
            throw new InvalidOperationException("Authorization server URL must use HTTPS, except localhost development URLs.");
        }

        if (HeartbeatInterval <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Heartbeat interval must be greater than zero.");
        }

        if (MaxHeartbeatOutage <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Max heartbeat outage must be greater than zero.");
        }

        if (RequestTimeout <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Request timeout must be greater than zero.");
        }
    }

    private static bool IsLocalHttp(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttp)
        {
            return false;
        }

        return string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Host, "::1", StringComparison.OrdinalIgnoreCase);
    }
}
