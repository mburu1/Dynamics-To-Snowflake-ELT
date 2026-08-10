using MockDynamicsApi.Dtos;

namespace MockDynamicsApi.Services;

public interface IAccountService
{
    Task<PagedResult<AccountDto>> GetAccountsAsync(
        DateTime? modifiedSince,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AccountDto> GetAccountByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AccountDto> CreateAccountAsync(CreateAccountRequest request, CancellationToken cancellationToken = default);

    Task<AccountDto> UpdateAccountAsync(Guid id, UpdateAccountRequest request, CancellationToken cancellationToken = default);

    Task DeleteAccountAsync(Guid id, CancellationToken cancellationToken = default);
}
