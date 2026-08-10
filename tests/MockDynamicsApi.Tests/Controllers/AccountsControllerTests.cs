using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MockDynamicsApi.Controllers;
using MockDynamicsApi.Dtos;
using MockDynamicsApi.Services;
using Xunit;

namespace MockDynamicsApi.Tests.Controllers;

public class AccountsControllerTests
{
    private readonly Mock<IAccountService> _accountServiceMock = new();

    private AccountsController CreateSut() => new(_accountServiceMock.Object, NullLogger<AccountsController>.Instance);

    [Fact]
    public async Task GetAccounts_ReturnsOkWithServiceResult()
    {
        var expected = new PagedResult<AccountDto> { Items = [], PageNumber = 1, PageSize = 50, TotalCount = 0 };
        _accountServiceMock
            .Setup(s => s.GetAccountsAsync(null, 1, 50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);
        var sut = CreateSut();

        var result = await sut.GetAccounts(modifiedSince: null, pageNumber: 1, pageSize: 50);

        result.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task GetAccountById_ReturnsOkWithAccount()
    {
        var account = new AccountDto(Guid.NewGuid(), "Contoso", DateTime.UtcNow, 100);
        _accountServiceMock
            .Setup(s => s.GetAccountByIdAsync(account.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);
        var sut = CreateSut();

        var result = await sut.GetAccountById(account.Id, CancellationToken.None);

        result.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeSameAs(account);
    }

    [Fact]
    public async Task CreateAccount_ReturnsCreatedAtActionPointingToGetAccountById()
    {
        var request = new CreateAccountRequest { Name = "Fabrikam", Revenue = 500 };
        var created = new AccountDto(Guid.NewGuid(), "Fabrikam", DateTime.UtcNow, 500);
        _accountServiceMock
            .Setup(s => s.CreateAccountAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(created);
        var sut = CreateSut();

        var result = await sut.CreateAccount(request, CancellationToken.None);

        var createdResult = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        createdResult.ActionName.Should().Be(nameof(AccountsController.GetAccountById));
        createdResult.RouteValues.Should().ContainKey("id").WhoseValue.Should().Be(created.Id);
        createdResult.Value.Should().BeSameAs(created);
    }

    [Fact]
    public async Task UpdateAccount_ReturnsOkWithUpdatedAccount()
    {
        var id = Guid.NewGuid();
        var request = new UpdateAccountRequest { Name = "Renamed", Revenue = 250 };
        var updated = new AccountDto(id, "Renamed", DateTime.UtcNow, 250);
        _accountServiceMock
            .Setup(s => s.UpdateAccountAsync(id, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(updated);
        var sut = CreateSut();

        var result = await sut.UpdateAccount(id, request, CancellationToken.None);

        result.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeSameAs(updated);
    }

    [Fact]
    public async Task DeleteAccount_ReturnsNoContent_AndCallsService()
    {
        var id = Guid.NewGuid();
        _accountServiceMock
            .Setup(s => s.DeleteAccountAsync(id, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var sut = CreateSut();

        var result = await sut.DeleteAccount(id, CancellationToken.None);

        result.Should().BeOfType<NoContentResult>();
        _accountServiceMock.Verify(s => s.DeleteAccountAsync(id, It.IsAny<CancellationToken>()), Times.Once);
    }
}
