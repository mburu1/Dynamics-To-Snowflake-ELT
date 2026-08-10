using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using MockDynamicsApi.Dtos;
using MockDynamicsApi.Exceptions;
using MockDynamicsApi.Models;
using MockDynamicsApi.Services;
using MockDynamicsApi.Tests.TestUtilities;
using Xunit;

namespace MockDynamicsApi.Tests.Services;

public class AccountServiceTests
{
    private static AccountService CreateSut(out Data.AppDbContext dbContext)
    {
        dbContext = InMemoryDbContextFactory.Create();
        return new AccountService(dbContext, NullLogger<AccountService>.Instance);
    }

    [Fact]
    public async Task GetAccountsAsync_ReturnsEmptyResult_WhenNoAccountsExist()
    {
        var sut = CreateSut(out _);

        var result = await sut.GetAccountsAsync(modifiedSince: null, pageNumber: 1, pageSize: 50);

        result.Items.Should().BeEmpty();
        result.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task GetAccountsAsync_FiltersByModifiedSince_Inclusively()
    {
        var sut = CreateSut(out var dbContext);
        var cutoff = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        dbContext.Accounts.AddRange(
            new Account { Id = Guid.NewGuid(), Name = "Before", ModifiedOn = cutoff.AddSeconds(-1), Revenue = 100 },
            new Account { Id = Guid.NewGuid(), Name = "AtCutoff", ModifiedOn = cutoff, Revenue = 100 },
            new Account { Id = Guid.NewGuid(), Name = "After", ModifiedOn = cutoff.AddSeconds(1), Revenue = 100 });
        await dbContext.SaveChangesAsync();

        var result = await sut.GetAccountsAsync(modifiedSince: cutoff, pageNumber: 1, pageSize: 50);

        result.Items.Select(a => a.Name).Should().BeEquivalentTo("AtCutoff", "After");
    }

    [Fact]
    public async Task GetAccountsAsync_OrdersByModifiedOnAscending()
    {
        var sut = CreateSut(out var dbContext);
        var now = DateTime.UtcNow;

        dbContext.Accounts.AddRange(
            new Account { Id = Guid.NewGuid(), Name = "Third", ModifiedOn = now.AddMinutes(2), Revenue = 1 },
            new Account { Id = Guid.NewGuid(), Name = "First", ModifiedOn = now, Revenue = 1 },
            new Account { Id = Guid.NewGuid(), Name = "Second", ModifiedOn = now.AddMinutes(1), Revenue = 1 });
        await dbContext.SaveChangesAsync();

        var result = await sut.GetAccountsAsync(modifiedSince: null, pageNumber: 1, pageSize: 50);

        result.Items.Select(a => a.Name).Should().ContainInOrder("First", "Second", "Third");
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(1, 1)]
    public async Task GetAccountsAsync_ClampsPageNumberToAtLeastOne(int requestedPageNumber, int expectedPageNumber)
    {
        var sut = CreateSut(out _);

        var result = await sut.GetAccountsAsync(modifiedSince: null, pageNumber: requestedPageNumber, pageSize: 10);

        result.PageNumber.Should().Be(expectedPageNumber);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(500, 200)]
    [InlineData(50, 50)]
    public async Task GetAccountsAsync_ClampsPageSizeBetweenOneAndTwoHundred(int requestedPageSize, int expectedPageSize)
    {
        var sut = CreateSut(out _);

        var result = await sut.GetAccountsAsync(modifiedSince: null, pageNumber: 1, pageSize: requestedPageSize);

        result.PageSize.Should().Be(expectedPageSize);
    }

    [Fact]
    public async Task GetAccountsAsync_ReturnsCorrectPage_AndTotalCountAcrossAllPages()
    {
        var sut = CreateSut(out var dbContext);
        var now = DateTime.UtcNow;

        for (var i = 0; i < 5; i++)
        {
            dbContext.Accounts.Add(new Account { Id = Guid.NewGuid(), Name = $"Account{i}", ModifiedOn = now.AddMinutes(i), Revenue = 1 });
        }
        await dbContext.SaveChangesAsync();

        var result = await sut.GetAccountsAsync(modifiedSince: null, pageNumber: 2, pageSize: 2);

        result.Items.Should().HaveCount(2);
        result.Items.Select(a => a.Name).Should().ContainInOrder("Account2", "Account3");
        result.TotalCount.Should().Be(5);
        result.TotalPages.Should().Be(3);
    }

    [Fact]
    public async Task GetAccountByIdAsync_ReturnsMappedAccount_WhenExists()
    {
        var sut = CreateSut(out var dbContext);
        var account = new Account { Id = Guid.NewGuid(), Name = "Contoso", ModifiedOn = DateTime.UtcNow, Revenue = 42.5m };
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();

        var result = await sut.GetAccountByIdAsync(account.Id);

        result.Should().BeEquivalentTo(new AccountDto(account.Id, account.Name, account.ModifiedOn, account.Revenue));
    }

    [Fact]
    public async Task GetAccountByIdAsync_ThrowsNotFoundException_WhenMissing()
    {
        var sut = CreateSut(out _);
        var missingId = Guid.NewGuid();

        var act = async () => await sut.GetAccountByIdAsync(missingId);

        (await act.Should().ThrowAsync<NotFoundException>())
            .WithMessage($"*{missingId}*");
    }

    [Fact]
    public async Task CreateAccountAsync_PersistsAccount_WithServerAssignedModifiedOn()
    {
        var sut = CreateSut(out var dbContext);
        var before = DateTime.UtcNow;
        var request = new CreateAccountRequest { Name = "Fabrikam", Revenue = 1000m };

        var result = await sut.CreateAccountAsync(request);

        result.Name.Should().Be("Fabrikam");
        result.Revenue.Should().Be(1000m);
        result.ModifiedOn.Should().BeOnOrAfter(before);

        var persisted = await dbContext.Accounts.FindAsync(result.Id);
        persisted.Should().NotBeNull();
        persisted!.Name.Should().Be("Fabrikam");
    }

    [Fact]
    public async Task UpdateAccountAsync_UpdatesFieldsAndModifiedOn_WhenExists()
    {
        var sut = CreateSut(out var dbContext);
        var account = new Account { Id = Guid.NewGuid(), Name = "Old Name", ModifiedOn = DateTime.UtcNow.AddDays(-1), Revenue = 1 };
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();
        var originalModifiedOn = account.ModifiedOn;

        var result = await sut.UpdateAccountAsync(account.Id, new UpdateAccountRequest { Name = "New Name", Revenue = 999 });

        result.Name.Should().Be("New Name");
        result.Revenue.Should().Be(999);
        result.ModifiedOn.Should().BeAfter(originalModifiedOn);
    }

    [Fact]
    public async Task UpdateAccountAsync_ThrowsNotFoundException_WhenMissing()
    {
        var sut = CreateSut(out _);

        var act = async () => await sut.UpdateAccountAsync(Guid.NewGuid(), new UpdateAccountRequest { Name = "X", Revenue = 1 });

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task DeleteAccountAsync_RemovesAccount_WhenExists()
    {
        var sut = CreateSut(out var dbContext);
        var account = new Account { Id = Guid.NewGuid(), Name = "ToDelete", ModifiedOn = DateTime.UtcNow, Revenue = 1 };
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();

        await sut.DeleteAccountAsync(account.Id);

        (await dbContext.Accounts.FindAsync(account.Id)).Should().BeNull();
    }

    [Fact]
    public async Task DeleteAccountAsync_ThrowsNotFoundException_WhenMissing()
    {
        var sut = CreateSut(out _);

        var act = async () => await sut.DeleteAccountAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }
}
