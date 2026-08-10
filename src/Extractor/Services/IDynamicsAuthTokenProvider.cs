namespace Extractor.Services;

public interface IDynamicsAuthTokenProvider
{
    /// <summary>
    /// Returns an OAuth2 bearer token for calling the Dynamics API, or <c>null</c> when no
    /// Azure AD app registration is configured (e.g. when targeting an unauthenticated mock API).
    /// </summary>
    Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default);
}
