using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Domain.Services;

public class BalanceService
{
    private readonly BankCoreDbContext _db;

    public BalanceService(BankCoreDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Garante que existe um Balance para a conta/moeda e recalcula ReservedAmount
    /// SOMENTE com holds Active (Captured/Cancelled NÃO entram no reserved).
    /// </summary>
    public async Task<Balance> EnsureAsync(Guid tenantId, Guid accountId, string currency)
    {
        currency = string.IsNullOrWhiteSpace(currency) ? "BRL" : currency.ToUpperInvariant();

        var bal = await _db.Balances
            .FirstOrDefaultAsync(b =>
                b.TenantId == tenantId &&
                b.AccountId == accountId &&
                b.Currency == currency);

        if (bal is null)
        {
            bal = new Balance
            {
                TenantId = tenantId,
                AccountId = accountId,
                Currency = currency,
                LedgerAmount = 0m,
                ReservedAmount = 0m,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            _db.Balances.Add(bal);
        }

        // ✅ RESERVED = soma APENAS de holds Active
        var reserved = await _db.Holds
            .Where(h =>
                h.TenantId == tenantId &&
                h.AccountId == accountId &&
                h.Currency == currency &&
                h.Status == HoldStatus.Active)
            .SumAsync(h => (decimal?)h.Amount) ?? 0m;

        bal.ReservedAmount = reserved;
        bal.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();
        return bal;
    }

    public decimal AvailableAmount(Balance bal)
    {
        return bal.LedgerAmount - bal.ReservedAmount;
    }

    /// <summary>
    /// Aplica delta no ledger (contabilidade) e atualiza o UpdatedAt.
    /// Reserved é recalculado via EnsureAsync (holds Active).
    /// </summary>
    public async Task ApplyLedgerDeltaAsync(Guid tenantId, Guid accountId, string currency, decimal delta)
    {
        currency = string.IsNullOrWhiteSpace(currency) ? "BRL" : currency.ToUpperInvariant();

        var bal = await EnsureAsync(tenantId, accountId, currency);
        bal.LedgerAmount += delta;
        bal.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();
    }
}