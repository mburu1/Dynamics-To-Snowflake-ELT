using System.ComponentModel.DataAnnotations;

namespace MockDynamicsApi.Dtos;

public record OrderDto(Guid Id, Guid AccountId, DateTime ModifiedOn, decimal Amount);

public class CreateOrderRequest
{
    [Required]
    public Guid AccountId { get; set; }

    [Range(0, double.MaxValue)]
    public decimal Amount { get; set; }
}

public class UpdateOrderRequest
{
    [Required]
    public Guid AccountId { get; set; }

    [Range(0, double.MaxValue)]
    public decimal Amount { get; set; }
}
