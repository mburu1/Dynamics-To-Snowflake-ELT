using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using MockDynamicsApi.Dtos;
using Xunit;

namespace MockDynamicsApi.Tests.Integration;

public class AccountsEndpointsTests
{
    [Fact]
    public async Task CreateAccount_ThenGetById_ReturnsSameAccount()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest { Name = "Contoso", Revenue = 100 });
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResponse.Content.ReadFromJsonAsync<AccountDto>();

        var getResponse = await client.GetAsync($"/api/accounts/{created!.Id}");

        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var fetched = await getResponse.Content.ReadFromJsonAsync<AccountDto>();
        fetched.Should().BeEquivalentTo(created);
    }

    [Fact]
    public async Task GetAccountById_ReturnsNotFoundProblemDetails_WhenMissing()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/accounts/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Title.Should().Be("Resource not found");
    }

    [Fact]
    public async Task CreateAccount_ReturnsBadRequest_WhenNameMissing()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest { Name = "", Revenue = 10 });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateAccount_PersistsChanges()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();
        var created = (await (await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest { Name = "Original", Revenue = 1 }))
            .Content.ReadFromJsonAsync<AccountDto>())!;

        var updateResponse = await client.PutAsJsonAsync($"/api/accounts/{created.Id}", new UpdateAccountRequest { Name = "Updated", Revenue = 999 });

        updateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await updateResponse.Content.ReadFromJsonAsync<AccountDto>();
        updated!.Name.Should().Be("Updated");
        updated.Revenue.Should().Be(999);
    }

    [Fact]
    public async Task DeleteAccount_RemovesAccount()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();
        var created = (await (await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest { Name = "ToDelete", Revenue = 1 }))
            .Content.ReadFromJsonAsync<AccountDto>())!;

        var deleteResponse = await client.DeleteAsync($"/api/accounts/{created.Id}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var getResponse = await client.GetAsync($"/api/accounts/{created.Id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetAccounts_FiltersByModifiedSince()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();
        var beforeCreate = DateTime.UtcNow;
        var created = (await (await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest { Name = "Recent", Revenue = 1 }))
            .Content.ReadFromJsonAsync<AccountDto>())!;

        var response = await client.GetAsync($"/api/accounts?modifiedSince={Uri.EscapeDataString(beforeCreate.ToString("o"))}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<AccountDto>>();
        page!.Items.Should().Contain(a => a.Id == created.Id);
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthy()
    {
        using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
