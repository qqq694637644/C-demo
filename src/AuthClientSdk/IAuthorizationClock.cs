namespace Cdemo.AuthClientSdk;

public interface IAuthorizationClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemAuthorizationClock : IAuthorizationClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
