namespace Extractor.Models;

public record DynamicsOrder(
    Guid OrderId,
    Guid AccountId,
    DateTime ModifiedOn,
    decimal Amount);
