using Microsoft.EntityFrameworkCore;
using MockDynamicsApi.Data;
using MockDynamicsApi.Dtos;
using MockDynamicsApi.Exceptions;
using MockDynamicsApi.Extensions;
using MockDynamicsApi.Models;

namespace MockDynamicsApi.Services;

public class AccountService : IAccountService
{
    private const int MaxPageSize = 200;

    private readonly AppDbContext _dbContext;
    private readonly ILogger<AccountService> _logger;

    public AccountService(AppDbContext dbContext, ILogger<AccountService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<PagedResult<AccountDto>> GetAccountsAsync(
        DateTime? modifiedSince,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(pageNumber, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = _dbContext.Accounts.AsNoTracking().AsQueryable();

        if (modifiedSince is not null)
        {
            query = query.Where(a => a.ModifiedOn >= modifiedSince.Value);
        }

        query = query.OrderBy(a => a.ModifiedOn).ThenBy(a => a.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var accounts = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        _logger.LogInformation(
            "Retrieved {Count} of {TotalCount} accounts (page {PageNumber}, size {PageSize}, modifiedSince {ModifiedSince})",
            accounts.Count, totalCount, pageNumber, pageSize, modifiedSince);

        return new PagedResult<AccountDto>
        {
            Items = accounts.Select(a => a.ToDto()).ToList(),
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<AccountDto> GetAccountByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var account = await _dbContext.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (account is null)
        {
            throw new NotFoundException(nameof(Account), id);
        }

        return account.ToDto();
    }

    public async Task<AccountDto> CreateAccountAsync(CreateAccountRequest request, CancellationToken cancellationToken = default)
    {
        var account = new Account
        {
            Name = request.Name,
            Revenue = request.Revenue,
            ModifiedOn = DateTime.UtcNow
        };

        _dbContext.Accounts.Add(account);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created account {AccountId} ({Name})", account.Id, account.Name);

        return account.ToDto();
    }

    public async Task<AccountDto> UpdateAccountAsync(Guid id, UpdateAccountRequest request, CancellationToken cancellationToken = default)
    {
        var account = await _dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (account is null)
        {
            throw new NotFoundException(nameof(Account), id);
        }

        account.Name = request.Name;
        account.Revenue = request.Revenue;
        account.ModifiedOn = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Updated account {AccountId} ({Name})", account.Id, account.Name);

        return account.ToDto();
    }

    public async Task DeleteAccountAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var account = await _dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (account is null)
        {
            throw new NotFoundException(nameof(Account), id);
        }

        _dbContext.Accounts.Remove(account);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Deleted account {AccountId}", id);
    }
}
