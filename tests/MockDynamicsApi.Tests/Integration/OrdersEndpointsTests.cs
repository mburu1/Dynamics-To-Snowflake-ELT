using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using MockDynamicsApi.Dtos;
using Xunit;

namespace MockDynamicsApi.Tests.Integration;

public class OrdersEndpointsTests
{
    private static async Task<AccountDto> CreateAccountAsync(HttpClient client, string name = "Contoso")
    {
        var response = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest { Name = name, Revenue = 100 });
        return (await response.Content.ReadFromJsonAsync<AccountDto>())!;
    }

    [Fact]
    public async Task CreateOrder_ThenGetById_ReturnsSameOrder()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();
        var account = await CreateAccountAsync(client);

        var createResponse = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest { AccountId = account.Id, Amount = 250 });
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResponse.Content.ReadFromJsonAsync<OrderDto>();

        var getResponse = await client.GetAsync($"/api/orders/{created!.Id}");

        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var fetched = await getResponse.Content.ReadFromJsonAsync<OrderDto>();
        fetched.Should().BeEquivalentTo(created);
    }

    [Fact]
    public async Task CreateOrder_ReturnsNotFoundProblemDetails_WhenAccountDoesNotExist()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest { AccountId = Guid.NewGuid(), Amount = 10 });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Title.Should().Be("Resource not found");
    }

    [Fact]
    public async Task GetOrderById_ReturnsNotFoundProblemDetails_WhenMissing()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/orders/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetOrders_FiltersByAccountId()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();
        var account1 = await CreateAccountAsync(client, "Account1");
        var account2 = await CreateAccountAsync(client, "Account2");
        await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest { AccountId = account1.Id, Amount = 10 });
        await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest { AccountId = account2.Id, Amount = 20 });

        var response = await client.GetAsync($"/api/orders?accountId={account1.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<OrderDto>>();
        page!.Items.Should().OnlyContain(o => o.AccountId == account1.Id);
    }

    [Fact]
    public async Task UpdateOrder_ReturnsNotFoundProblemDetails_WhenReassignedAccountMissing()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();
        var account = await CreateAccountAsync(client);
        var created = (await (await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest { AccountId = account.Id, Amount = 10 }))
            .Content.ReadFromJsonAsync<OrderDto>())!;

        var response = await client.PutAsJsonAsync($"/api/orders/{created.Id}", new UpdateOrderRequest { AccountId = Guid.NewGuid(), Amount = 20 });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteOrder_RemovesOrder()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();
        var account = await CreateAccountAsync(client);
        var created = (await (await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest { AccountId = account.Id, Amount = 10 }))
            .Content.ReadFromJsonAsync<OrderDto>())!;

        var deleteResponse = await client.DeleteAsync($"/api/orders/{created.Id}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var getResponse = await client.GetAsync($"/api/orders/{created.Id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
