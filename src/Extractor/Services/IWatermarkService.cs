namespace Extractor.Services;

public interface IWatermarkService
{
    Task<DateTime> GetLastWatermarkAsync(string entityName, CancellationToken cancellationToken = default);

    Task SetWatermarkAsync(string entityName, DateTime watermark, CancellationToken cancellationToken = default);
}
