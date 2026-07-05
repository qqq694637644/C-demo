using System.Text.Json;
using Cdemo.AuthClientSdk;

namespace Cdemo.Desktop;

internal sealed class AuthSettings
{
    public string ServerBaseUrl { get; init; } = "https://your-auth-server.example.com";

    public string ClientVersion { get; init; } = "1.0.0";

    public double HeartbeatIntervalMinutes { get; init; } = 10;

    public double MaxHeartbeatOutageHours { get; init; } = 10;

    public double RequestTimeoutSeconds { get; init; } = 10;

    public static AuthSettings Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "authsettings.json");
        if (!File.Exists(path))
        {
            path = Path.Combine(AppContext.BaseDirectory, "authsettings.example.json");
        }

        if (!File.Exists(path))
        {
            return new AuthSettings();
        }

        using FileStream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty("authorization", out JsonElement section))
        {
            return new AuthSettings();
        }

        return new AuthSettings
        {
            ServerBaseUrl = ReadString(section, "serverBaseUrl", "https://your-auth-server.example.com"),
            ClientVersion = ReadString(section, "clientVersion", "1.0.0"),
            HeartbeatIntervalMinutes = ReadDouble(section, "heartbeatIntervalMinutes", 10),
            MaxHeartbeatOutageHours = ReadDouble(section, "maxHeartbeatOutageHours", 10),
            RequestTimeoutSeconds = ReadDouble(section, "requestTimeoutSeconds", 10),
        };
    }

    public AuthorizationClientOptions ToOptions()
    {
        return new AuthorizationClientOptions
        {
            ServerBaseUri = new Uri(ServerBaseUrl, UriKind.Absolute),
            ClientVersion = ClientVersion,
            HeartbeatInterval = TimeSpan.FromMinutes(HeartbeatIntervalMinutes),
            MaxHeartbeatOutage = TimeSpan.FromHours(MaxHeartbeatOutageHours),
            RequestTimeout = TimeSpan.FromSeconds(RequestTimeoutSeconds),
        };
    }

    private static string ReadString(JsonElement section, string name, string fallback)
    {
        return section.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? fallback
            : fallback;
    }

    private static double ReadDouble(JsonElement section, string name, double fallback)
    {
        return section.TryGetProperty(name, out JsonElement value) && value.TryGetDouble(out double parsed)
            ? parsed
            : fallback;
    }
}
