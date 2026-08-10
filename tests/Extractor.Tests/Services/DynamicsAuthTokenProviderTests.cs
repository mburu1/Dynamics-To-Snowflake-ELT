using Extractor.Configuration;
using Extractor.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Extractor.Tests.Services;

public class DynamicsAuthTokenProviderTests
{
    private static DynamicsAuthTokenProvider CreateSut(DynamicsApiSettings settings) =>
        new(Options.Create(settings), NullLogger<DynamicsAuthTokenProvider>.Instance);

    [Fact]
    public async Task GetAccessTokenAsync_ReturnsNull_WhenNoAppRegistrationConfigured()
    {
        var sut = CreateSut(new DynamicsApiSettings { BaseUrl = "http://localhost:5289" });

        var token = await sut.GetAccessTokenAsync();

        token.Should().BeNull();
    }

    [Theory]
    [InlineData("tenant", "", "secret")]
    [InlineData("tenant", "client", "")]
    [InlineData("", "client", "secret")]
    public async Task GetAccessTokenAsync_ReturnsNull_WhenAppRegistrationIsPartiallyConfigured(string tenantId, string clientId, string clientSecret)
    {
        var sut = CreateSut(new DynamicsApiSettings
        {
            BaseUrl = "http://localhost:5289",
            TenantId = tenantId,
            ClientId = clientId,
            ClientSecret = clientSecret
        });

        var token = await sut.GetAccessTokenAsync();

        token.Should().BeNull();
    }
}
