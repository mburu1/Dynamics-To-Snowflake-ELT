using Extractor.Models;
using Extractor.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Parquet;
using Xunit;

namespace Extractor.Tests.Services;

public class ParquetSerializerTests
{
    private readonly ParquetSerializer _sut = new(NullLogger<ParquetSerializer>.Instance);

    [Fact]
    public async Task SerializeAccountsAsync_RoundTrips_AllFieldValues()
    {
        var accounts = new List<DynamicsAccount>
        {
            new(Guid.NewGuid(), "Contoso", new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc), 1000.50m),
            new(Guid.NewGuid(), "Fabrikam", new DateTime(2026, 2, 1, 11, 30, 0, DateTimeKind.Utc), 2500.75m)
        };

        await using var stream = await _sut.SerializeAccountsAsync(accounts);

        await using var reader = await ParquetReader.CreateAsync(stream);
        using var rowGroupReader = reader.OpenRowGroupReader(0);

        var accountIds = new string[accounts.Count];
        var names = new string[accounts.Count];
        var modifiedOns = new DateTime[accounts.Count];
        var revenues = new decimal[accounts.Count];

        await rowGroupReader.ReadAsync(reader.Schema.DataFields[0], accountIds);
        await rowGroupReader.ReadAsync(reader.Schema.DataFields[1], names);
        await rowGroupReader.ReadAsync<DateTime>(reader.Schema.DataFields[2], modifiedOns);
        await rowGroupReader.ReadAsync<decimal>(reader.Schema.DataFields[3], revenues);

        accountIds.Should().BeEquivalentTo(accounts.Select(a => a.AccountId.ToString()));
        names.Should().BeEquivalentTo(accounts.Select(a => a.Name));
        modifiedOns.Should().BeEquivalentTo(accounts.Select(a => a.ModifiedOn));
        revenues.Should().BeEquivalentTo(accounts.Select(a => a.Revenue));
    }

    [Fact]
    public async Task SerializeAccountsAsync_ProducesFileWithExpectedSchema()
    {
        var accounts = new List<DynamicsAccount> { new(Guid.NewGuid(), "Contoso", DateTime.UtcNow, 1m) };

        await using var stream = await _sut.SerializeAccountsAsync(accounts);
        await using var reader = await ParquetReader.CreateAsync(stream);

        reader.Schema.DataFields.Select(f => f.Name).Should().Equal("AccountId", "Name", "ModifiedOn", "Revenue");
    }

    [Fact]
    public async Task SerializeOrdersAsync_RoundTrips_AllFieldValues()
    {
        var orders = new List<DynamicsOrder>
        {
            new(Guid.NewGuid(), Guid.NewGuid(), new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc), 99.99m),
            new(Guid.NewGuid(), Guid.NewGuid(), new DateTime(2026, 2, 1, 11, 30, 0, DateTimeKind.Utc), 250.00m)
        };

        await using var stream = await _sut.SerializeOrdersAsync(orders);

        await using var reader = await ParquetReader.CreateAsync(stream);
        using var rowGroupReader = reader.OpenRowGroupReader(0);

        var orderIds = new string[orders.Count];
        var accountIds = new string[orders.Count];
        var modifiedOns = new DateTime[orders.Count];
        var amounts = new decimal[orders.Count];

        await rowGroupReader.ReadAsync(reader.Schema.DataFields[0], orderIds);
        await rowGroupReader.ReadAsync(reader.Schema.DataFields[1], accountIds);
        await rowGroupReader.ReadAsync<DateTime>(reader.Schema.DataFields[2], modifiedOns);
        await rowGroupReader.ReadAsync<decimal>(reader.Schema.DataFields[3], amounts);

        orderIds.Should().BeEquivalentTo(orders.Select(o => o.OrderId.ToString()));
        accountIds.Should().BeEquivalentTo(orders.Select(o => o.AccountId.ToString()));
        modifiedOns.Should().BeEquivalentTo(orders.Select(o => o.ModifiedOn));
        amounts.Should().BeEquivalentTo(orders.Select(o => o.Amount));
    }
}
