using Extractor.Models;

namespace Extractor.Contracts;

/// <summary>Wire shape returned by the Dynamics (or mock) API for an account. Decoupled from <see cref="Models.DynamicsAccount"/>.</summary>
internal sealed record DynamicsAccountResponse(Guid Id, string Name, DateTime ModifiedOn, decimal Revenue);

/// <summary>Wire shape returned by the Dynamics (or mock) API for an order. Decoupled from <see cref="Models.DynamicsOrder"/>.</summary>
internal sealed record DynamicsOrderResponse(Guid Id, Guid AccountId, DateTime ModifiedOn, decimal Amount);

internal sealed record PagedApiResponse<T>(
    IReadOnlyList<T> Items,
    int PageNumber,
    int PageSize,
    int TotalCount,
    int TotalPages);
