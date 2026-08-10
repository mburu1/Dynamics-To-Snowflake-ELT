using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Extractor.Services;
using Extractor.Tests.TestUtilities;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Extractor.Tests.Services;

public class DynamicsServiceTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static HttpResponseMessage JsonResponse(object body) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(body, options: JsonOptions)
    };

    private static object EmptyPage() => new { items = Array.Empty<object>(), pageNumber = 1, pageSize = 100, totalCount = 0, totalPages = 0 };

    private static DynamicsService CreateSut(StubHttpMessageHandler handler, string? bearerToken = null)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://test-dynamics/") };

        var tokenProviderMock = new Mock<IDynamicsAuthTokenProvider>();
        tokenProviderMock
            .Setup(p => p.GetAccessTokenAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(bearerToken);

        return new DynamicsService(httpClient, tokenProviderMock.Object, NullLogger<DynamicsService>.Instance);
    }

    [Fact]
    public async Task GetAccountsSinceAsync_SinglePage_ReturnsMappedAccounts()
    {
        var accountId = Guid.NewGuid();
        var handler = new StubHttpMessageHandler(_ => JsonResponse(new
        {
            items = new[] { new { id = accountId, name = "Contoso", modifiedOn = DateTime.UtcNow, revenue = 1234.56m } },
            pageNumber = 1,
            pageSize = 100,
            totalCount = 1,
            totalPages = 1
        }));
        var sut = CreateSut(handler);

        var result = await sut.GetAccountsSinceAsync(DateTime.UtcNow);

        result.Should().ContainSingle();
        result[0].AccountId.Should().Be(accountId);
        result[0].Name.Should().Be("Contoso");
        result[0].Revenue.Should().Be(1234.56m);
    }

    [Fact]
    public async Task GetAccountsSinceAsync_MultiplePages_AggregatesAllPages()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            var isFirstPage = request.RequestUri!.Query.Contains("pageNumber=1");
            var body = isFirstPage
                ? new { items = new[] { new { id = Guid.NewGuid(), name = "First", modifiedOn = DateTime.UtcNow, revenue = 1m } }, pageNumber = 1, pageSize = 1, totalCount = 2, totalPages = 2 }
                : new { items = new[] { new { id = Guid.NewGuid(), name = "Second", modifiedOn = DateTime.UtcNow, revenue = 2m } }, pageNumber = 2, pageSize = 1, totalCount = 2, totalPages = 2 };
            return JsonResponse(body);
        });
        var sut = CreateSut(handler);

        var result = await sut.GetAccountsSinceAsync(DateTime.UtcNow);

        result.Should().HaveCount(2);
        result.Select(a => a.Name).Should().BeEquivalentTo("First", "Second");
        handler.Requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetAccountsSinceAsync_StopsPaging_WhenPageIsEmpty()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(EmptyPage()));
        var sut = CreateSut(handler);

        var result = await sut.GetAccountsSinceAsync(DateTime.UtcNow);

        result.Should().BeEmpty();
        handler.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task GetAccountsSinceAsync_AttachesBearerToken_WhenTokenProviderReturnsToken()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(EmptyPage()));
        var sut = CreateSut(handler, bearerToken: "test-token");

        await sut.GetAccountsSinceAsync(DateTime.UtcNow);

        var authHeader = handler.Requests[0].Headers.Authorization;
        authHeader.Should().NotBeNull();
        authHeader!.Scheme.Should().Be("Bearer");
        authHeader.Parameter.Should().Be("test-token");
    }

    [Fact]
    public async Task GetAccountsSinceAsync_OmitsAuthorizationHeader_WhenTokenProviderReturnsNull()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(EmptyPage()));
        var sut = CreateSut(handler, bearerToken: null);

        await sut.GetAccountsSinceAsync(DateTime.UtcNow);

        handler.Requests[0].Headers.Authorization.Should().BeNull();
    }

    [Fact]
    public async Task GetAccountsSinceAsync_BuildsRequestUri_WithModifiedSinceAndPagingParameters()
    {
        var watermark = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var handler = new StubHttpMessageHandler(_ => JsonResponse(EmptyPage()));
        var sut = CreateSut(handler);

        await sut.GetAccountsSinceAsync(watermark);

        var requestUri = handler.Requests[0].RequestUri!.ToString();
        requestUri.Should().Contain("api/accounts");
        requestUri.Should().Contain("pageNumber=1");
        requestUri.Should().Contain("pageSize=100");
        requestUri.Should().Contain(Uri.EscapeDataString(watermark.ToString("o")));
    }

    [Fact]
    public async Task GetOrdersSinceAsync_ReturnsMappedOrders()
    {
        var orderId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var handler = new StubHttpMessageHandler(_ => JsonResponse(new
        {
            items = new[] { new { id = orderId, accountId, modifiedOn = DateTime.UtcNow, amount = 55.5m } },
            pageNumber = 1,
            pageSize = 100,
            totalCount = 1,
            totalPages = 1
        }));
        var sut = CreateSut(handler);

        var result = await sut.GetOrdersSinceAsync(DateTime.UtcNow);

        result.Should().ContainSingle();
        result[0].OrderId.Should().Be(orderId);
        result[0].AccountId.Should().Be(accountId);
        result[0].Amount.Should().Be(55.5m);
    }

    [Fact]
    public async Task GetOrdersSinceAsync_RequestsOrdersEndpoint()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(EmptyPage()));
        var sut = CreateSut(handler);

        await sut.GetOrdersSinceAsync(DateTime.UtcNow);

        handler.Requests[0].RequestUri!.ToString().Should().Contain("api/orders");
    }
}
