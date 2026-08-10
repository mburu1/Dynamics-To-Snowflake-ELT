using Azure.Core;
using Azure.Identity;
using Extractor.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Extractor.Services;

/// <summary>
/// Acquires OAuth2 client-credentials tokens for the Dynamics Web API via Azure AD.
/// When no app registration is configured, calls proceed unauthenticated (used for local/mock targets).
/// </summary>
public class DynamicsAuthTokenProvider : IDynamicsAuthTokenProvider
{
    private readonly DynamicsApiSettings _settings;
    private readonly ILogger<DynamicsAuthTokenProvider> _logger;
    private readonly Lazy<ClientSecretCredential?> _credential;

    public DynamicsAuthTokenProvider(IOptions<DynamicsApiSettings> options, ILogger<DynamicsAuthTokenProvider> logger)
    {
        _settings = options.Value;
        _logger = logger;
        _credential = new Lazy<ClientSecretCredential?>(CreateCredential);
    }

    public async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        var credential = _credential.Value;
        if (credential is null)
        {
            _logger.LogDebug("No Dynamics OAuth2 app registration configured; calling API without authentication.");
            return null;
        }

        var scope = $"{_settings.BaseUrl.TrimEnd('/')}/.default";
        var token = await credential.GetTokenAsync(new TokenRequestContext([scope]), cancellationToken);

        return token.Token;
    }

    private ClientSecretCredential? CreateCredential()
    {
        if (string.IsNullOrWhiteSpace(_settings.TenantId) ||
            string.IsNullOrWhiteSpace(_settings.ClientId) ||
            string.IsNullOrWhiteSpace(_settings.ClientSecret))
        {
            return null;
        }

        return new ClientSecretCredential(_settings.TenantId, _settings.ClientId, _settings.ClientSecret);
    }
}
