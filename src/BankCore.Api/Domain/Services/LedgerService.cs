using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Errors;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Domain.Services;

public class LedgerService
{
    private readonly BankCoreDbContext _db;
    private readonly BalanceService _balances;

    public LedgerService(BankCoreDbContext db, BalanceService balances)
    {
        _db = db;
        _balances = balances;
    }

    private static decimal DeltaForAccount(AccountType type, EntrySide side, decimal amount)
    {
        // ASSET/EXPENSE: Debit +, Credit -
        // LIABILITY/EQUITY/REVENUE: Credit +, Debit -
        var isAssetOrExpense = type is AccountType.Asset or AccountType.Expense;

        if (isAssetOrExpense)
            return side == EntrySide.Debit ? amount : -amount;

        return side == EntrySide.Credit ? amount : -amount;
    }

    public async Task<Transaction> PostAsync(Guid tenantId, string reference, string? description, List<(Guid accountId, EntrySide side, decimal amount, string currency)> lines)
    {
        if (lines.Count < 2)
            throw new ValidationException("Transação precisa ter no mínimo 2 linhas.");

        // validar por moeda: soma debit == soma credit
        foreach (var cur in lines.Select(x => x.currency).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var debit = lines.Where(x => x.currency.Equals(cur, StringComparison.OrdinalIgnoreCase) && x.side == EntrySide.Debit).Sum(x => x.amount);
            var credit = lines.Where(x => x.currency.Equals(cur, StringComparison.OrdinalIgnoreCase) && x.side == EntrySide.Credit).Sum(x => x.amount);

            if (debit != credit)
                throw new ValidationException($"Transação desbalanceada em {cur}: debit={debit} credit={credit}");
        }

        var accIds = lines.Select(x => x.accountId).Distinct().ToList();
        var accounts = await _db.Accounts
            .Where(a => a.TenantId == tenantId && accIds.Contains(a.Id))
            .ToListAsync();

        if (accounts.Count != accIds.Count)
            throw new ValidationException("Conta(s) inexistente(s) para este tenant.");

        var map = accounts.ToDictionary(x => x.Id, x => x);

        await using var txDb = await _db.Database.BeginTransactionAsync();

        var tx = new Transaction
        {
            TenantId = tenantId,
            Reference = reference,
            Description = description,
            Status = TxStatus.Posted,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.Transactions.Add(tx);
        await _db.SaveChangesAsync();

        foreach (var l in lines)
        {
            if (l.amount <= 0m)
                throw new ValidationException("Amount precisa ser > 0.");

            var acc = map[l.accountId];

            var entry = new Entry
            {
                TenantId = tenantId,
                TxId = tx.Id,
                AccountId = acc.Id,
                Side = l.side,
                Amount = l.amount,
                Currency = l.currency,
                CreatedAt = DateTimeOffset.UtcNow
            };
            _db.Entries.Add(entry);

            var delta = DeltaForAccount(acc.Type, l.side, l.amount);
            await _balances.ApplyLedgerDeltaAsync(tenantId, acc.Id, l.currency, delta);
        }

        await _db.SaveChangesAsync();
        await txDb.CommitAsync();

        return tx;
    }
}
