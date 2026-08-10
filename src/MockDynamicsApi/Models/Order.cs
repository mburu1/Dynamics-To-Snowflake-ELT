namespace MockDynamicsApi.Models;

public class Order
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public DateTime ModifiedOn { get; set; }
    public decimal Amount { get; set; }
}
