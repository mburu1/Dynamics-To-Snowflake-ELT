using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MockDynamicsApi.Controllers;
using MockDynamicsApi.Dtos;
using MockDynamicsApi.Services;
using Xunit;

namespace MockDynamicsApi.Tests.Controllers;

public class OrdersControllerTests
{
    private readonly Mock<IOrderService> _orderServiceMock = new();

    private OrdersController CreateSut() => new(_orderServiceMock.Object, NullLogger<OrdersController>.Instance);

    [Fact]
    public async Task GetOrders_ReturnsOkWithServiceResult()
    {
        var expected = new PagedResult<OrderDto> { Items = [], PageNumber = 1, PageSize = 50, TotalCount = 0 };
        _orderServiceMock
            .Setup(s => s.GetOrdersAsync(null, null, 1, 50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);
        var sut = CreateSut();

        var result = await sut.GetOrders(accountId: null, modifiedSince: null, pageNumber: 1, pageSize: 50);

        result.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task GetOrderById_ReturnsOkWithOrder()
    {
        var order = new OrderDto(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, 100);
        _orderServiceMock
            .Setup(s => s.GetOrderByIdAsync(order.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(order);
        var sut = CreateSut();

        var result = await sut.GetOrderById(order.Id, CancellationToken.None);

        result.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeSameAs(order);
    }

    [Fact]
    public async Task CreateOrder_ReturnsCreatedAtActionPointingToGetOrderById()
    {
        var request = new CreateOrderRequest { AccountId = Guid.NewGuid(), Amount = 300 };
        var created = new OrderDto(Guid.NewGuid(), request.AccountId, DateTime.UtcNow, 300);
        _orderServiceMock
            .Setup(s => s.CreateOrderAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(created);
        var sut = CreateSut();

        var result = await sut.CreateOrder(request, CancellationToken.None);

        var createdResult = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        createdResult.ActionName.Should().Be(nameof(OrdersController.GetOrderById));
        createdResult.RouteValues.Should().ContainKey("id").WhoseValue.Should().Be(created.Id);
        createdResult.Value.Should().BeSameAs(created);
    }

    [Fact]
    public async Task UpdateOrder_ReturnsOkWithUpdatedOrder()
    {
        var id = Guid.NewGuid();
        var request = new UpdateOrderRequest { AccountId = Guid.NewGuid(), Amount = 750 };
        var updated = new OrderDto(id, request.AccountId, DateTime.UtcNow, 750);
        _orderServiceMock
            .Setup(s => s.UpdateOrderAsync(id, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(updated);
        var sut = CreateSut();

        var result = await sut.UpdateOrder(id, request, CancellationToken.None);

        result.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeSameAs(updated);
    }

    [Fact]
    public async Task DeleteOrder_ReturnsNoContent_AndCallsService()
    {
        var id = Guid.NewGuid();
        _orderServiceMock
            .Setup(s => s.DeleteOrderAsync(id, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var sut = CreateSut();

        var result = await sut.DeleteOrder(id, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
        _orderServiceMock.Verify(s => s.DeleteOrderAsync(id, It.IsAny<CancellationToken>()), Times.Once);
    }
}
