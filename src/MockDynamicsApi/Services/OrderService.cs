using Microsoft.EntityFrameworkCore;
using MockDynamicsApi.Data;
using MockDynamicsApi.Dtos;
using MockDynamicsApi.Exceptions;
using MockDynamicsApi.Extensions;
using MockDynamicsApi.Models;

namespace MockDynamicsApi.Services;

public class OrderService : IOrderService
{
    private const int MaxPageSize = 200;

    private readonly AppDbContext _dbContext;
    private readonly ILogger<OrderService> _logger;

    public OrderService(AppDbContext dbContext, ILogger<OrderService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<PagedResult<OrderDto>> GetOrdersAsync(
        Guid? accountId,
        DateTime? modifiedSince,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(pageNumber, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = _dbContext.Orders.AsNoTracking().AsQueryable();

        if (accountId is not null)
        {
            query = query.Where(o => o.AccountId == accountId.Value);
        }

        if (modifiedSince is not null)
        {
            query = query.Where(o => o.ModifiedOn >= modifiedSince.Value);
        }

        query = query.OrderBy(o => o.ModifiedOn).ThenBy(o => o.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var orders = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        _logger.LogInformation(
            "Retrieved {Count} of {TotalCount} orders (page {PageNumber}, size {PageSize}, accountId {AccountId}, modifiedSince {ModifiedSince})",
            orders.Count, totalCount, pageNumber, pageSize, accountId, modifiedSince);

        return new PagedResult<OrderDto>
        {
            Items = orders.Select(o => o.ToDto()).ToList(),
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<OrderDto> GetOrderByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var order = await _dbContext.Orders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (order is null)
        {
            throw new NotFoundException(nameof(Order), id);
        }

        return order.ToDto();
    }

    public async Task<OrderDto> CreateOrderAsync(CreateOrderRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureAccountExistsAsync(request.AccountId, cancellationToken);

        var order = new Order
        {
            AccountId = request.AccountId,
            Amount = request.Amount,
            ModifiedOn = DateTime.UtcNow
        };

        _dbContext.Orders.Add(order);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created order {OrderId} for account {AccountId}", order.Id, order.AccountId);

        return order.ToDto();
    }

    public async Task<OrderDto> UpdateOrderAsync(Guid id, UpdateOrderRequest request, CancellationToken cancellationToken = default)
    {
        var order = await _dbContext.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (order is null)
        {
            throw new NotFoundException(nameof(Order), id);
        }

        await EnsureAccountExistsAsync(request.AccountId, cancellationToken);

        order.AccountId = request.AccountId;
        order.Amount = request.Amount;
        order.ModifiedOn = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Updated order {OrderId} for account {AccountId}", order.Id, order.AccountId);

        return order.ToDto();
    }

    public async Task DeleteOrderAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var order = await _dbContext.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (order is null)
        {
            throw new NotFoundException(nameof(Order), id);
        }

        _dbContext.Orders.Remove(order);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Deleted order {OrderId}", id);
    }

    private async Task EnsureAccountExistsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Accounts.AsNoTracking()
            .AnyAsync(a => a.Id == accountId, cancellationToken);

        if (!exists)
        {
            throw new NotFoundException(nameof(Account), accountId);
        }
    }
}
