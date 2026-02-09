using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Errors;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Domain.Services;

public class HoldService
{
    private readonly BankCoreDbContext _db;

    public HoldService(BankCoreDbContext db) => _db = db;

    public async Task<Hold> CreateHoldAsync(Guid tenantId, Guid accountId, string currency, decimal amount, string reference, DateTimeOffset? expiresAt = null)
    {
        if (amount <= 0m) throw new ValidationException("Hold amount deve ser > 0.");

        var bal = await _db.Balances.FirstOrDefaultAsync(x =>
            x.TenantId == tenantId && x.AccountId == accountId && x.Currency == currency);

        if (bal is null)
        {
            bal = new Balance { TenantId = tenantId, AccountId = accountId, Currency = currency };
            _db.Balances.Add(bal);
            await _db.SaveChangesAsync();
        }

        var available = bal.LedgerAmount - bal.ReservedAmount;
        if (available < amount)
            throw new ValidationException($"Saldo insuficiente. Available={available} amount={amount}");

        bal.ReservedAmount += amount;
        bal.UpdatedAt = DateTimeOffset.UtcNow;

        var hold = new Hold
        {
            TenantId = tenantId,
            AccountId = accountId,
            Currency = currency,
            Amount = amount,
            Reference = reference,
            Status = HoldStatus.Active,
            ExpiresAt = expiresAt,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        _db.Holds.Add(hold);
        await _db.SaveChangesAsync();

        return hold;
    }

    public async Task CancelAsync(Guid tenantId, Guid holdId)
    {
        var hold = await _db.Holds.FirstOrDefaultAsync(h => h.TenantId == tenantId && h.Id == holdId);
        if (hold is null) throw new NotFoundException("Hold não encontrado.");

        if (hold.Status != HoldStatus.Active)
            throw new ValidationException("Hold não está Active.");

        var bal = await _db.Balances.FirstOrDefaultAsync(b =>
            b.TenantId == tenantId && b.AccountId == hold.AccountId && b.Currency == hold.Currency);

        if (bal is null) throw new ValidationException("Balance não encontrado para cancelar hold.");

        bal.ReservedAmount -= hold.Amount;
        bal.UpdatedAt = DateTimeOffset.UtcNow;

        hold.Status = HoldStatus.Canceled;
        hold.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();
    }

    public async Task CaptureAsync(Guid tenantId, Guid holdId)
    {
        var hold = await _db.Holds.FirstOrDefaultAsync(h => h.TenantId == tenantId && h.Id == holdId);
        if (hold is null) throw new NotFoundException("Hold não encontrado.");

        if (hold.Status != HoldStatus.Active)
            throw new ValidationException("Hold não está Active.");

        hold.Status = HoldStatus.Captured;
        hold.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
    }
}
