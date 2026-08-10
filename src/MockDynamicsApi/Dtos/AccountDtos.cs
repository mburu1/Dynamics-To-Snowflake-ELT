using System.ComponentModel.DataAnnotations;

namespace MockDynamicsApi.Dtos;

public record AccountDto(Guid Id, string Name, DateTime ModifiedOn, decimal Revenue);

public class CreateAccountRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [Range(0, double.MaxValue)]
    public decimal Revenue { get; set; }
}

public class UpdateAccountRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [Range(0, double.MaxValue)]
    public decimal Revenue { get; set; }
}
