using Extractor.Models;
using Extractor.Services;
using Extractor.Tests.TestUtilities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Extractor.Tests.Services;

public class WatermarkServiceTests
{
    private static WatermarkService CreateSut(out Data.WatermarkDbContext dbContext)
    {
        dbContext = InMemoryWatermarkDbContextFactory.Create();
        return new WatermarkService(dbContext, NullLogger<WatermarkService>.Instance);
    }

    [Fact]
    public async Task GetLastWatermarkAsync_ReturnsEpochDefault_WhenNoRecordExists()
    {
        var sut = CreateSut(out _);

        var watermark = await sut.GetLastWatermarkAsync("Accounts");

        watermark.Should().Be(new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task GetLastWatermarkAsync_ReturnsStoredValue_WhenRecordExists()
    {
        var sut = CreateSut(out var dbContext);
        var stored = new DateTime(2026, 6, 15, 8, 30, 0, DateTimeKind.Utc);
        dbContext.Watermarks.Add(new WatermarkRecord { EntityName = "Accounts", LastWatermarkUtc = stored, UpdatedAtUtc = DateTime.UtcNow });
        await dbContext.SaveChangesAsync();

        var watermark = await sut.GetLastWatermarkAsync("Accounts");

        watermark.Should().Be(stored);
    }

    [Fact]
    public async Task SetWatermarkAsync_CreatesNewRecord_WhenNoneExists()
    {
        var sut = CreateSut(out var dbContext);
        var watermark = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc);

        await sut.SetWatermarkAsync("Orders", watermark);

        var record = dbContext.Watermarks.Single(w => w.EntityName == "Orders");
        record.LastWatermarkUtc.Should().Be(watermark);
    }

    [Fact]
    public async Task SetWatermarkAsync_UpdatesExistingRecord_WhenPresent()
    {
        var sut = CreateSut(out var dbContext);
        dbContext.Watermarks.Add(new WatermarkRecord
        {
            EntityName = "Accounts",
            LastWatermarkUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            UpdatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
        await dbContext.SaveChangesAsync();
        var newWatermark = new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc);

        await sut.SetWatermarkAsync("Accounts", newWatermark);

        var records = await dbContext.Watermarks.Where(w => w.EntityName == "Accounts").ToListAsync();
        records.Should().ContainSingle().Which.LastWatermarkUtc.Should().Be(newWatermark);
    }

    [Fact]
    public async Task SetWatermarkAsync_TracksEntitiesIndependently()
    {
        var sut = CreateSut(out _);
        var accountsWatermark = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var ordersWatermark = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);

        await sut.SetWatermarkAsync("Accounts", accountsWatermark);
        await sut.SetWatermarkAsync("Orders", ordersWatermark);

        (await sut.GetLastWatermarkAsync("Accounts")).Should().Be(accountsWatermark);
        (await sut.GetLastWatermarkAsync("Orders")).Should().Be(ordersWatermark);
    }
}
