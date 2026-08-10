using Microsoft.ApplicationInsights;
using Microsoft.Extensions.Logging;

namespace Extractor.Services;

/// <summary>
/// Coordinates one incremental ELT pass per Dynamics entity: read watermark, fetch changes,
/// transform, stage to Parquet, upload to ADLS, advance watermark.
/// </summary>
public class ExtractionOrchestrator : IExtractionOrchestrator
{
    private const string AccountsEntityName = "Accounts";
    private const string OrdersEntityName = "Orders";

    private readonly IDynamicsService _dynamicsService;
    private readonly IParquetSerializer _parquetSerializer;
    private readonly IStorageService _storageService;
    private readonly IWatermarkService _watermarkService;
    private readonly TelemetryClient? _telemetryClient;
    private readonly ILogger<ExtractionOrchestrator> _logger;

    public ExtractionOrchestrator(
        IDynamicsService dynamicsService,
        IParquetSerializer parquetSerializer,
        IStorageService storageService,
        IWatermarkService watermarkService,
        ILogger<ExtractionOrchestrator> logger,
        TelemetryClient? telemetryClient = null)
    {
        _dynamicsService = dynamicsService;
        _parquetSerializer = parquetSerializer;
        _storageService = storageService;
        _watermarkService = watermarkService;
        _logger = logger;
        _telemetryClient = telemetryClient;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var runStartedAt = DateTime.UtcNow;
        _logger.LogInformation("Extraction run started at {RunStartedAt:o}", runStartedAt);

        var accountsExtracted = await ExtractAccountsAsync(cancellationToken);
        var ordersExtracted = await ExtractOrdersAsync(cancellationToken);

        var elapsed = DateTime.UtcNow - runStartedAt;

        TrackRunTelemetry(accountsExtracted, ordersExtracted, elapsed);

        _logger.LogInformation(
            "Extraction run completed in {ElapsedMs:F0}ms. Accounts: {AccountsExtracted}, Orders: {OrdersExtracted}",
            elapsed.TotalMilliseconds, accountsExtracted, ordersExtracted);
    }

    private async Task<int> ExtractAccountsAsync(CancellationToken cancellationToken)
    {
        var watermark = await _watermarkService.GetLastWatermarkAsync(AccountsEntityName, cancellationToken);
        var accounts = await _dynamicsService.GetAccountsSinceAsync(watermark, cancellationToken);

        if (accounts.Count == 0)
        {
            _logger.LogInformation("No account changes since {Watermark:o}", watermark);
            return 0;
        }

        // Only stage accounts that are still commercially active, mirroring downstream reporting needs.
        var activeAccounts = accounts.Where(a => a.Revenue > 0).ToList();

        var stream = await _parquetSerializer.SerializeAccountsAsync(activeAccounts, cancellationToken);
        await using (stream)
        {
            await _storageService.UploadParquetAsync(BuildStagingPath("accounts"), stream, cancellationToken);
        }

        // The API's modifiedSince filter is inclusive (>=), so advance one tick past the max
        // seen value - otherwise the boundary record gets re-extracted on every future run.
        var newWatermark = accounts.Max(a => a.ModifiedOn).AddTicks(1);
        await _watermarkService.SetWatermarkAsync(AccountsEntityName, newWatermark, cancellationToken);

        _logger.LogInformation(
            "Staged {StagedCount} of {FetchedCount} accounts (filtered to Revenue > 0)",
            activeAccounts.Count, accounts.Count);

        return accounts.Count;
    }

    private async Task<int> ExtractOrdersAsync(CancellationToken cancellationToken)
    {
        var watermark = await _watermarkService.GetLastWatermarkAsync(OrdersEntityName, cancellationToken);
        var orders = await _dynamicsService.GetOrdersSinceAsync(watermark, cancellationToken);

        if (orders.Count == 0)
        {
            _logger.LogInformation("No order changes since {Watermark:o}", watermark);
            return 0;
        }

        var stream = await _parquetSerializer.SerializeOrdersAsync(orders, cancellationToken);
        await using (stream)
        {
            await _storageService.UploadParquetAsync(BuildStagingPath("orders"), stream, cancellationToken);
        }

        // Same inclusive-boundary reasoning as accounts: advance one tick past the max seen value.
        var newWatermark = orders.Max(o => o.ModifiedOn).AddTicks(1);
        await _watermarkService.SetWatermarkAsync(OrdersEntityName, newWatermark, cancellationToken);

        _logger.LogInformation("Staged {Count} orders", orders.Count);

        return orders.Count;
    }

    /// <summary>
    /// No-ops when Application Insights isn't configured (see Program.cs - the client is only
    /// registered when a real connection string is present). When it is configured, telemetry is
    /// still observability, not a pipeline dependency: any failure here must never fail an
    /// otherwise-successful extraction run.
    /// </summary>
    private void TrackRunTelemetry(int accountsExtracted, int ordersExtracted, TimeSpan elapsed)
    {
        if (_telemetryClient is null)
        {
            return;
        }

        try
        {
            _telemetryClient.TrackEvent("ExtractionRunCompleted", new Dictionary<string, string>
            {
                ["AccountsExtracted"] = accountsExtracted.ToString(),
                ["OrdersExtracted"] = ordersExtracted.ToString()
            });
            _telemetryClient.TrackMetric("ExtractionRunDurationMs", elapsed.TotalMilliseconds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send extraction run telemetry to Application Insights");
        }
    }

    private static string BuildStagingPath(string entityFolder)
    {
        var now = DateTime.UtcNow;
        // Note: "/" in a DateTime format string is a culture-specific date-separator placeholder,
        // not a literal slash, so the path segments are escaped with '/' to force literal slashes.
        return $"{entityFolder}/{now:yyyy'/'MM'/'dd}/{entityFolder}-{now:yyyyMMddHHmmss}.parquet";
    }
}
