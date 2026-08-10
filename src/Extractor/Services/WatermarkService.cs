using Extractor.Data;
using Extractor.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Extractor.Services;

public class WatermarkService : IWatermarkService
{
    private static readonly DateTime DefaultWatermark = new(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly WatermarkDbContext _dbContext;
    private readonly ILogger<WatermarkService> _logger;

    public WatermarkService(WatermarkDbContext dbContext, ILogger<WatermarkService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<DateTime> GetLastWatermarkAsync(string entityName, CancellationToken cancellationToken = default)
    {
        var record = await _dbContext.Watermarks.AsNoTracking()
            .FirstOrDefaultAsync(w => w.EntityName == entityName, cancellationToken);

        var watermark = record is null
            ? DefaultWatermark
            : DateTime.SpecifyKind(record.LastWatermarkUtc, DateTimeKind.Utc);

        _logger.LogDebug("Watermark for '{EntityName}' is {Watermark:o}", entityName, watermark);

        return watermark;
    }

    public async Task SetWatermarkAsync(string entityName, DateTime watermark, CancellationToken cancellationToken = default)
    {
        var record = await _dbContext.Watermarks.FirstOrDefaultAsync(w => w.EntityName == entityName, cancellationToken);

        if (record is null)
        {
            record = new WatermarkRecord { EntityName = entityName };
            _dbContext.Watermarks.Add(record);
        }

        record.LastWatermarkUtc = watermark;
        record.UpdatedAtUtc = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Updated watermark for '{EntityName}' to {Watermark:o}", entityName, watermark);
    }
}
