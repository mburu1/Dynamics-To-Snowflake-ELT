using Extractor.Models;
using Microsoft.Extensions.Logging;
using Parquet;
using Parquet.Schema;

namespace Extractor.Services;

public class ParquetSerializer : IParquetSerializer
{
    private readonly ILogger<ParquetSerializer> _logger;

    public ParquetSerializer(ILogger<ParquetSerializer> logger)
    {
        _logger = logger;
    }

    public async Task<MemoryStream> SerializeAccountsAsync(IReadOnlyList<DynamicsAccount> accounts, CancellationToken cancellationToken = default)
    {
        var schema = new ParquetSchema(
            new DataField<string>("AccountId"),
            new DataField<string>("Name"),
            new DataField<DateTime>("ModifiedOn"),
            new DecimalDataField("Revenue", precision: 18, scale: 2));

        var stream = new MemoryStream();

        await using (var writer = await ParquetWriter.CreateAsync(schema, stream, cancellationToken: cancellationToken))
        {
            using var rowGroupWriter = writer.CreateRowGroup();

            await rowGroupWriter.WriteAsync(schema.DataFields[0], (IReadOnlyCollection<string>)accounts.Select(a => a.AccountId.ToString()).ToList());
            await rowGroupWriter.WriteAsync(schema.DataFields[1], (IReadOnlyCollection<string>)accounts.Select(a => a.Name).ToList());
            await rowGroupWriter.WriteAsync<DateTime>(schema.DataFields[2], accounts.Select(a => a.ModifiedOn).ToArray(), null, null, cancellationToken);
            await rowGroupWriter.WriteAsync<decimal>(schema.DataFields[3], accounts.Select(a => a.Revenue).ToArray(), null, null, cancellationToken);
        }

        stream.Position = 0;

        _logger.LogDebug("Serialized {Count} accounts to Parquet ({SizeBytes} bytes)", accounts.Count, stream.Length);

        return stream;
    }

    public async Task<MemoryStream> SerializeOrdersAsync(IReadOnlyList<DynamicsOrder> orders, CancellationToken cancellationToken = default)
    {
        var schema = new ParquetSchema(
            new DataField<string>("OrderId"),
            new DataField<string>("AccountId"),
            new DataField<DateTime>("ModifiedOn"),
            new DecimalDataField("Amount", precision: 18, scale: 2));

        var stream = new MemoryStream();

        await using (var writer = await ParquetWriter.CreateAsync(schema, stream, cancellationToken: cancellationToken))
        {
            using var rowGroupWriter = writer.CreateRowGroup();

            await rowGroupWriter.WriteAsync(schema.DataFields[0], (IReadOnlyCollection<string>)orders.Select(o => o.OrderId.ToString()).ToList());
            await rowGroupWriter.WriteAsync(schema.DataFields[1], (IReadOnlyCollection<string>)orders.Select(o => o.AccountId.ToString()).ToList());
            await rowGroupWriter.WriteAsync<DateTime>(schema.DataFields[2], orders.Select(o => o.ModifiedOn).ToArray(), null, null, cancellationToken);
            await rowGroupWriter.WriteAsync<decimal>(schema.DataFields[3], orders.Select(o => o.Amount).ToArray(), null, null, cancellationToken);
        }

        stream.Position = 0;

        _logger.LogDebug("Serialized {Count} orders to Parquet ({SizeBytes} bytes)", orders.Count, stream.Length);

        return stream;
    }
}
