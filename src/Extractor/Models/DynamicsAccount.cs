namespace Extractor.Models;

public record DynamicsAccount(
    Guid AccountId,
    string Name,
    DateTime ModifiedOn,
    decimal Revenue);
