using BankCore.Api.Contracts;
using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Errors;
using BankCore.Api.Domain.Services;
using BankCore.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Controllers;

[ApiController]
[Route("accounts")]
public class AccountsController : ControllerBase
{
    private readonly BankCoreDbContext _db;
    private readonly BalanceService _balances;

    public AccountsController(BankCoreDbContext db, BalanceService balances)
    {
        _db = db;
        _balances = balances;
    }

    [HttpPost]
    public async Task<AccountResponse> Create([FromBody] AccountCreateRequest req)
    {
        var tenantId = HttpContext.RequireTenantId();

        if (string.IsNullOrWhiteSpace(req.Code))
            throw new ValidationException("Code é obrigatório.");
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Name é obrigatório.");
        if (string.IsNullOrWhiteSpace(req.Currency))
            throw new ValidationException("Currency é obrigatório.");

        var exists = await _db.Accounts.AnyAsync(a => a.TenantId == tenantId && a.Code == req.Code);
        if (exists) throw new ConflictException("Conta já existe (Code duplicado).");

        var acc = new Account
        {
            TenantId = tenantId,
            CustomerId = req.CustomerId,
            Code = req.Code,
            Name = req.Name,
            Currency = req.Currency.ToUpperInvariant(),
            Type = req.Type,
            IsBlocked = false
        };

        _db.Accounts.Add(acc);
        await _db.SaveChangesAsync();

        return new AccountResponse(acc.Id, acc.CustomerId, acc.Code, acc.Name, acc.Currency, acc.Type, acc.IsBlocked);
    }

    // GET /accounts
    [HttpGet]
    public async Task<IEnumerable<AccountResponse>> GetAll()
    {
        var tenantId = HttpContext.RequireTenantId();

        var accounts = await _db.Accounts
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId)
            .OrderBy(a => a.Code)
            .ToListAsync();

        return accounts.Select(acc =>
            new AccountResponse(acc.Id, acc.CustomerId, acc.Code, acc.Name, acc.Currency, acc.Type, acc.IsBlocked)
        );
    }

    // GET /accounts/{id}
    [HttpGet("{accountId:guid}")]
    public async Task<AccountResponse> GetById([FromRoute] Guid accountId)
    {
        var tenantId = HttpContext.RequireTenantId();

        var acc = await _db.Accounts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.TenantId == tenantId && a.Id == accountId);

        if (acc is null) throw new NotFoundException("Conta não encontrada.");

        return new AccountResponse(acc.Id, acc.CustomerId, acc.Code, acc.Name, acc.Currency, acc.Type, acc.IsBlocked);
    }

    // GET /accounts/{id}/balance
    [HttpGet("{accountId:guid}/balance")]
    public async Task<BalanceResponse> Balance([FromRoute] Guid accountId)
    {
        var tenantId = HttpContext.RequireTenantId();

        var acc = await _db.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.TenantId == tenantId && a.Id == accountId);

        if (acc is null) throw new NotFoundException("Conta não encontrada.");

        var bal = await _balances.EnsureAsync(tenantId, accountId, acc.Currency);
        var available = _balances.AvailableAmount(bal);

        return new BalanceResponse(accountId, acc.Currency, bal.LedgerAmount, bal.ReservedAmount, available);
    }
}
