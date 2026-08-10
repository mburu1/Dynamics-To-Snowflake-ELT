using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Extractor.Contracts;
using Extractor.Models;
using Microsoft.Extensions.Logging;

namespace Extractor.Services;

/// <summary>
/// Extracts Accounts and Orders from the Dynamics Web API (or a mock implementing the same
/// contract), handling OAuth2 authentication and pagination.
/// </summary>
public class DynamicsService : IDynamicsService
{
    private const int PageSize = 100;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly IDynamicsAuthTokenProvider _tokenProvider;
    private readonly ILogger<DynamicsService> _logger;

    public DynamicsService(HttpClient httpClient, IDynamicsAuthTokenProvider tokenProvider, ILogger<DynamicsService> logger)
    {
        _httpClient = httpClient;
        _tokenProvider = tokenProvider;
        _logger = logger;
    }

    public async Task<IReadOnlyList<DynamicsAccount>> GetAccountsSinceAsync(DateTime watermark, CancellationToken cancellationToken = default)
    {
        var responses = await FetchAllPagesAsync<DynamicsAccountResponse>("api/accounts", watermark, cancellationToken);

        var accounts = responses
            .Select(r => new DynamicsAccount(r.Id, r.Name, r.ModifiedOn, r.Revenue))
            .ToList();

        _logger.LogInformation("Retrieved {Count} accounts modified since {Watermark:o}", accounts.Count, watermark);

        return accounts;
    }

    public async Task<IReadOnlyList<DynamicsOrder>> GetOrdersSinceAsync(DateTime watermark, CancellationToken cancellationToken = default)
    {
        var responses = await FetchAllPagesAsync<DynamicsOrderResponse>("api/orders", watermark, cancellationToken);

        var orders = responses
            .Select(r => new DynamicsOrder(r.Id, r.AccountId, r.ModifiedOn, r.Amount))
            .ToList();

        _logger.LogInformation("Retrieved {Count} orders modified since {Watermark:o}", orders.Count, watermark);

        return orders;
    }

    private async Task<IReadOnlyList<T>> FetchAllPagesAsync<T>(string relativePath, DateTime watermark, CancellationToken cancellationToken)
    {
        var results = new List<T>();
        var pageNumber = 1;

        while (true)
        {
            var requestUri = $"{relativePath}?modifiedSince={Uri.EscapeDataString(watermark.ToString("o"))}&pageNumber={pageNumber}&pageSize={PageSize}";

            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);

            var accessToken = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
            if (accessToken is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            }

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var page = await response.Content.ReadFromJsonAsync<PagedApiResponse<T>>(JsonOptions, cancellationToken)
                ?? throw new InvalidOperationException($"Received an empty response body from '{requestUri}'.");

            results.AddRange(page.Items);

            _logger.LogDebug(
                "Fetched page {PageNumber}/{TotalPages} from {RelativePath} ({Count} items, {TotalCount} total)",
                pageNumber, page.TotalPages, relativePath, page.Items.Count, page.TotalCount);

            if (page.Items.Count == 0 || pageNumber >= page.TotalPages)
            {
                break;
            }

            pageNumber++;
        }

        return results;
    }
}
