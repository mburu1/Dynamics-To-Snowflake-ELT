using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MockDynamicsApi.Dtos;
using MockDynamicsApi.Exceptions;
using MockDynamicsApi.Models;
using MockDynamicsApi.Services;
using MockDynamicsApi.Tests.TestUtilities;
using Xunit;

namespace MockDynamicsApi.Tests.Services;

public class OrderServiceTests
{
    private static OrderService CreateSut(out Data.AppDbContext dbContext)
    {
        dbContext = InMemoryDbContextFactory.Create();
        return new OrderService(dbContext, NullLogger<OrderService>.Instance);
    }

    private static Account AddAccount(Data.AppDbContext dbContext, string name = "Contoso")
    {
        var account = new Account { Id = Guid.NewGuid(), Name = name, ModifiedOn = DateTime.UtcNow, Revenue = 100 };
        dbContext.Accounts.Add(account);
        return account;
    }

    [Fact]
    public async Task GetOrdersAsync_ReturnsEmptyResult_WhenNoOrdersExist()
    {
        var sut = CreateSut(out _);

        var result = await sut.GetOrdersAsync(accountId: null, modifiedSince: null, pageNumber: 1, pageSize: 50);

        result.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task GetOrdersAsync_FiltersByAccountId()
    {
        var sut = CreateSut(out var dbContext);
        var account1 = AddAccount(dbContext, "Account1");
        var account2 = AddAccount(dbContext, "Account2");
        dbContext.Orders.AddRange(
            new Order { Id = Guid.NewGuid(), AccountId = account1.Id, ModifiedOn = DateTime.UtcNow, Amount = 10 },
            new Order { Id = Guid.NewGuid(), AccountId = account2.Id, ModifiedOn = DateTime.UtcNow, Amount = 20 });
        await dbContext.SaveChangesAsync();

        var result = await sut.GetOrdersAsync(accountId: account1.Id, modifiedSince: null, pageNumber: 1, pageSize: 50);

        result.Items.Should().ContainSingle().Which.AccountId.Should().Be(account1.Id);
    }

    [Fact]
    public async Task GetOrdersAsync_FiltersByModifiedSince_Inclusively()
    {
        var sut = CreateSut(out var dbContext);
        var account = AddAccount(dbContext);
        var cutoff = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        dbContext.Orders.AddRange(
            new Order { Id = Guid.NewGuid(), AccountId = account.Id, ModifiedOn = cutoff.AddSeconds(-1), Amount = 1 },
            new Order { Id = Guid.NewGuid(), AccountId = account.Id, ModifiedOn = cutoff, Amount = 2 });
        await dbContext.SaveChangesAsync();

        var result = await sut.GetOrdersAsync(accountId: null, modifiedSince: cutoff, pageNumber: 1, pageSize: 50);

        result.Items.Should().ContainSingle().Which.Amount.Should().Be(2);
    }

    [Fact]
    public async Task GetOrderByIdAsync_ReturnsMappedOrder_WhenExists()
    {
        var sut = CreateSut(out var dbContext);
        var account = AddAccount(dbContext);
        var order = new Order { Id = Guid.NewGuid(), AccountId = account.Id, ModifiedOn = DateTime.UtcNow, Amount = 55.5m };
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();

        var result = await sut.GetOrderByIdAsync(order.Id);

        result.Should().BeEquivalentTo(new OrderDto(order.Id, order.AccountId, order.ModifiedOn, order.Amount));
    }

    [Fact]
    public async Task GetOrderByIdAsync_ThrowsNotFoundException_WhenMissing()
    {
        var sut = CreateSut(out _);

        var act = async () => await sut.GetOrderByIdAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreateOrderAsync_PersistsOrder_WhenAccountExists()
    {
        var sut = CreateSut(out var dbContext);
        var account = AddAccount(dbContext);
        await dbContext.SaveChangesAsync();

        var result = await sut.CreateOrderAsync(new CreateOrderRequest { AccountId = account.Id, Amount = 250 });

        result.AccountId.Should().Be(account.Id);
        result.Amount.Should().Be(250);
        (await dbContext.Orders.FindAsync(result.Id)).Should().NotBeNull();
    }

    [Fact]
    public async Task CreateOrderAsync_ThrowsNotFoundException_WhenAccountDoesNotExist()
    {
        var sut = CreateSut(out _);
        var missingAccountId = Guid.NewGuid();

        var act = async () => await sut.CreateOrderAsync(new CreateOrderRequest { AccountId = missingAccountId, Amount = 1 });

        (await act.Should().ThrowAsync<NotFoundException>())
            .WithMessage($"*{missingAccountId}*");
    }

    [Fact]
    public async Task UpdateOrderAsync_UpdatesFields_WhenOrderAndAccountExist()
    {
        var sut = CreateSut(out var dbContext);
        var originalAccount = AddAccount(dbContext, "Original");
        var newAccount = AddAccount(dbContext, "New");
        var order = new Order { Id = Guid.NewGuid(), AccountId = originalAccount.Id, ModifiedOn = DateTime.UtcNow.AddDays(-1), Amount = 1 };
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();
        var originalModifiedOn = order.ModifiedOn;

        var result = await sut.UpdateOrderAsync(order.Id, new UpdateOrderRequest { AccountId = newAccount.Id, Amount = 500 });

        result.AccountId.Should().Be(newAccount.Id);
        result.Amount.Should().Be(500);
        result.ModifiedOn.Should().BeAfter(originalModifiedOn);
    }

    [Fact]
    public async Task UpdateOrderAsync_ThrowsNotFoundException_WhenOrderMissing()
    {
        var sut = CreateSut(out var dbContext);
        var account = AddAccount(dbContext);
        await dbContext.SaveChangesAsync();

        var act = async () => await sut.UpdateOrderAsync(Guid.NewGuid(), new UpdateOrderRequest { AccountId = account.Id, Amount = 1 });

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task UpdateOrderAsync_ThrowsNotFoundException_WhenReassignedAccountMissing()
    {
        var sut = CreateSut(out var dbContext);
        var account = AddAccount(dbContext);
        var order = new Order { Id = Guid.NewGuid(), AccountId = account.Id, ModifiedOn = DateTime.UtcNow, Amount = 1 };
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();

        var act = async () => await sut.UpdateOrderAsync(order.Id, new UpdateOrderRequest { AccountId = Guid.NewGuid(), Amount = 1 });

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task DeleteOrderAsync_RemovesOrder_WhenExists()
    {
        var sut = CreateSut(out var dbContext);
        var account = AddAccount(dbContext);
        var order = new Order { Id = Guid.NewGuid(), AccountId = account.Id, ModifiedOn = DateTime.UtcNow, Amount = 1 };
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync();

        await sut.DeleteOrderAsync(order.Id);

        (await dbContext.Orders.FindAsync(order.Id)).Should().BeNull();
    }

    [Fact]
    public async Task DeleteOrderAsync_ThrowsNotFoundException_WhenMissing()
    {
        var sut = CreateSut(out _);

        var act = async () => await sut.DeleteOrderAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }
}
