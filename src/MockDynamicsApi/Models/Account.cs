namespace MockDynamicsApi.Models;

public class Account
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime ModifiedOn { get; set; }
    public decimal Revenue { get; set; }
}
