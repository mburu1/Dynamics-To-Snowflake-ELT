using FluentAssertions;
using MockDynamicsApi.Extensions;
using MockDynamicsApi.Models;
using Xunit;

namespace MockDynamicsApi.Tests.Extensions;

public class MappingExtensionsTests
{
    [Fact]
    public void ToDto_MapsAllAccountFields()
    {
        var account = new Account
        {
            Id = Guid.NewGuid(),
            Name = "Contoso",
            ModifiedOn = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc),
            Revenue = 12345.67m
        };

        var dto = account.ToDto();

        dto.Id.Should().Be(account.Id);
        dto.Name.Should().Be(account.Name);
        dto.ModifiedOn.Should().Be(account.ModifiedOn);
        dto.Revenue.Should().Be(account.Revenue);
    }

    [Fact]
    public void ToDto_MapsAllOrderFields()
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            AccountId = Guid.NewGuid(),
            ModifiedOn = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc),
            Amount = 500.25m
        };

        var dto = order.ToDto();

        dto.Id.Should().Be(order.Id);
        dto.AccountId.Should().Be(order.AccountId);
        dto.ModifiedOn.Should().Be(order.ModifiedOn);
        dto.Amount.Should().Be(order.Amount);
    }
}
