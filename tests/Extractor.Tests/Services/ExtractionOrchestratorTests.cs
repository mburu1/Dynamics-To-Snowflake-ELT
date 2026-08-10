using Extractor.Models;
using Extractor.Services;
using FluentAssertions;
using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Extractor.Tests.Services;

public class ExtractionOrchestratorTests
{
    private readonly Mock<IDynamicsService> _dynamicsServiceMock = new();
    private readonly Mock<IParquetSerializer> _parquetSerializerMock = new();
    private readonly Mock<IStorageService> _storageServiceMock = new();
    private readonly Mock<IWatermarkService> _watermarkServiceMock = new();

    // A syntactically valid but fake connection string: TelemetryConfiguration.Build() throws
    // during construction with none at all (the modern SDK builds an OpenTelemetry pipeline
    // eagerly). Production only ever constructs a TelemetryClient when a real connection string
    // is configured (see Program.cs) - the null-telemetryClient tests below cover the unconfigured
    // path, which is what actually runs by default and is what production hits without one.
    private readonly TelemetryClient _telemetryClient = new(new TelemetryConfiguration
    {
        ConnectionString = "InstrumentationKey=00000000-0000-0000-0000-000000000000"
    });

    private ExtractionOrchestrator CreateSut(TelemetryClient? telemetryClient = null) => new(
        _dynamicsServiceMock.Object,
        _parquetSerializerMock.Object,
        _storageServiceMock.Object,
        _watermarkServiceMock.Object,
        NullLogger<ExtractionOrchestrator>.Instance,
        telemetryClient);

    private static DynamicsAccount Account(decimal revenue, DateTime modifiedOn) =>
        new(Guid.NewGuid(), "Test Account", modifiedOn, revenue);

    private static DynamicsOrder Order(DateTime modifiedOn) =>
        new(Guid.NewGuid(), Guid.NewGuid(), modifiedOn, 100m);

    public ExtractionOrchestratorTests()
    {
        // Sensible defaults so every test doesn't have to stub both entity fetches.
        _dynamicsServiceMock.Setup(s => s.GetAccountsSinceAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<DynamicsAccount>());
        _dynamicsServiceMock.Setup(s => s.GetOrdersSinceAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<DynamicsOrder>());
    }

    [Fact]
    public async Task RunAsync_WhenNothingChanged_DoesNotUploadOrUpdateWatermarks()
    {
        var sut = CreateSut();

        await sut.RunAsync();

        _storageServiceMock.Verify(s => s.UploadParquetAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never);
        _watermarkServiceMock.Verify(s => s.SetWatermarkAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunAsync_ReadsWatermarksPerEntity_BeforeFetching()
    {
        var sut = CreateSut();

        await sut.RunAsync();

        _watermarkServiceMock.Verify(s => s.GetLastWatermarkAsync("Accounts", It.IsAny<CancellationToken>()), Times.Once);
        _watermarkServiceMock.Verify(s => s.GetLastWatermarkAsync("Orders", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_FiltersAccountsToRevenueGreaterThanZero_BeforeStaging()
    {
        var activeAccount = Account(revenue: 100, modifiedOn: DateTime.UtcNow);
        var inactiveAccount = Account(revenue: 0, modifiedOn: DateTime.UtcNow);
        _dynamicsServiceMock.Setup(s => s.GetAccountsSinceAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([activeAccount, inactiveAccount]);

        IReadOnlyList<DynamicsAccount>? capturedAccounts = null;
        _parquetSerializerMock
            .Setup(s => s.SerializeAccountsAsync(It.IsAny<IReadOnlyList<DynamicsAccount>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<DynamicsAccount>, CancellationToken>((accounts, _) => capturedAccounts = accounts)
            .ReturnsAsync(new MemoryStream());

        var sut = CreateSut();

        await sut.RunAsync();

        capturedAccounts.Should().ContainSingle().Which.Should().BeEquivalentTo(activeAccount);
    }

    [Fact]
    public async Task RunAsync_AdvancesAccountsWatermark_OneTickPastMaxModifiedOnAcrossAllFetchedRecords()
    {
        var earlierModifiedOn = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var latestModifiedOn = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

        // The record with the latest ModifiedOn is filtered OUT by the active-accounts rule, but
        // must still count toward the watermark - otherwise it would never be re-checked again,
        // and every future run would re-fetch it forever (the boundary-duplication bug).
        var activeButEarlier = Account(revenue: 100, modifiedOn: earlierModifiedOn);
        var inactiveButLatest = Account(revenue: 0, modifiedOn: latestModifiedOn);
        _dynamicsServiceMock.Setup(s => s.GetAccountsSinceAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([activeButEarlier, inactiveButLatest]);
        _parquetSerializerMock
            .Setup(s => s.SerializeAccountsAsync(It.IsAny<IReadOnlyList<DynamicsAccount>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream());

        var sut = CreateSut();

        await sut.RunAsync();

        _watermarkServiceMock.Verify(
            s => s.SetWatermarkAsync("Accounts", latestModifiedOn.AddTicks(1), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RunAsync_UploadsAccountsParquet_ToAccountsFolder()
    {
        _dynamicsServiceMock.Setup(s => s.GetAccountsSinceAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Account(100, DateTime.UtcNow)]);
        _parquetSerializerMock
            .Setup(s => s.SerializeAccountsAsync(It.IsAny<IReadOnlyList<DynamicsAccount>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream());

        string? uploadedPath = null;
        _storageServiceMock
            .Setup(s => s.UploadParquetAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Callback<string, Stream, CancellationToken>((path, _, _) => uploadedPath = path)
            .Returns(Task.CompletedTask);

        var sut = CreateSut();

        await sut.RunAsync();

        uploadedPath.Should().StartWith("accounts/");
        uploadedPath.Should().EndWith(".parquet");
    }

    [Fact]
    public async Task RunAsync_StagesOrdersWithoutFiltering_AndAdvancesWatermarkOneTickPastMax()
    {
        var order = Order(new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc));
        _dynamicsServiceMock.Setup(s => s.GetOrdersSinceAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([order]);

        IReadOnlyList<DynamicsOrder>? capturedOrders = null;
        _parquetSerializerMock
            .Setup(s => s.SerializeOrdersAsync(It.IsAny<IReadOnlyList<DynamicsOrder>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<DynamicsOrder>, CancellationToken>((orders, _) => capturedOrders = orders)
            .ReturnsAsync(new MemoryStream());

        var sut = CreateSut();

        await sut.RunAsync();

        capturedOrders.Should().ContainSingle().Which.Should().BeEquivalentTo(order);
        _watermarkServiceMock.Verify(
            s => s.SetWatermarkAsync("Orders", order.ModifiedOn.AddTicks(1), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RunAsync_UploadsOrdersParquet_ToOrdersFolder()
    {
        _dynamicsServiceMock.Setup(s => s.GetOrdersSinceAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Order(DateTime.UtcNow)]);
        _parquetSerializerMock
            .Setup(s => s.SerializeOrdersAsync(It.IsAny<IReadOnlyList<DynamicsOrder>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream());

        string? uploadedPath = null;
        _storageServiceMock
            .Setup(s => s.UploadParquetAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Callback<string, Stream, CancellationToken>((path, _, _) => uploadedPath = path)
            .Returns(Task.CompletedTask);

        var sut = CreateSut();

        await sut.RunAsync();

        uploadedPath.Should().StartWith("orders/");
        uploadedPath.Should().EndWith(".parquet");
    }

    [Fact]
    public async Task RunAsync_CompletesSuccessfully_WhenTelemetryClientIsNotConfigured()
    {
        // Regression test: this is the actual default (Program.cs only constructs a TelemetryClient
        // when a real Application Insights connection string is configured), and the SDK's
        // TelemetryClient throws NullReferenceException on every Track* call when constructed
        // without one - so a null telemetryClient must be skipped entirely, not merely caught.
        var sut = CreateSut(telemetryClient: null);

        var act = async () => await sut.RunAsync();

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task RunAsync_CompletesSuccessfully_WhenTelemetryClientIsConfigured()
    {
        var sut = CreateSut(_telemetryClient);

        var act = async () => await sut.RunAsync();

        await act.Should().NotThrowAsync();
    }
}
