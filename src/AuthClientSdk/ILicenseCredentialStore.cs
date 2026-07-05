namespace Cdemo.AuthClientSdk;

public interface ILicenseCredentialStore
{
    Task<StoredLicenseCredential?> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(StoredLicenseCredential credential, CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);
}
