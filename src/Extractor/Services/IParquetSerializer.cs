using Extractor.Models;

namespace Extractor.Services;

public interface IParquetSerializer
{
    Task<MemoryStream> SerializeAccountsAsync(IReadOnlyList<DynamicsAccount> accounts, CancellationToken cancellationToken = default);

    Task<MemoryStream> SerializeOrdersAsync(IReadOnlyList<DynamicsOrder> orders, CancellationToken cancellationToken = default);
}
