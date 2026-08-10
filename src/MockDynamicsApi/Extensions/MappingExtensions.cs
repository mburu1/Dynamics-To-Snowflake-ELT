using MockDynamicsApi.Dtos;
using MockDynamicsApi.Models;

namespace MockDynamicsApi.Extensions;

public static class MappingExtensions
{
    public static AccountDto ToDto(this Account account) =>
        new(account.Id, account.Name, account.ModifiedOn, account.Revenue);

    public static OrderDto ToDto(this Order order) =>
        new(order.Id, order.AccountId, order.ModifiedOn, order.Amount);
}
