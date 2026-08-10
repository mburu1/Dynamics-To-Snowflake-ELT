using Extractor.Models;

namespace Extractor.Services;

public interface IDynamicsService
{
    Task<IReadOnlyList<DynamicsAccount>> GetAccountsSinceAsync(DateTime watermark, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DynamicsOrder>> GetOrdersSinceAsync(DateTime watermark, CancellationToken cancellationToken = default);
}
