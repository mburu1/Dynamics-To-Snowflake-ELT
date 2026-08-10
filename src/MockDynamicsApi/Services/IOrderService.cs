using MockDynamicsApi.Dtos;

namespace MockDynamicsApi.Services;

public interface IOrderService
{
    Task<PagedResult<OrderDto>> GetOrdersAsync(
        Guid? accountId,
        DateTime? modifiedSince,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<OrderDto> GetOrderByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<OrderDto> CreateOrderAsync(CreateOrderRequest request, CancellationToken cancellationToken = default);

    Task<OrderDto> UpdateOrderAsync(Guid id, UpdateOrderRequest request, CancellationToken cancellationToken = default);

    Task DeleteOrderAsync(Guid id, CancellationToken cancellationToken = default);
}
