using System.ComponentModel;
using BankCore.Api.Db;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Assistant;

public sealed record AccountView(Guid AccountId, string Code, string Name, string Currency, decimal LedgerBalance, decimal Reserved, decimal Available, bool Blocked);
public sealed record StatementLine(DateTimeOffset At, string Reference, string? Description, string Direction, decimal Amount);
public sealed record StatementSummary(Guid AccountId, int Days, decimal TotalIn, decimal TotalOut, int Movements, IReadOnlyList<StatementLine> Lines);
public sealed record PaymentView(Guid PaymentId, string Method, string Status, decimal Amount, string Currency, string Reference, string Direction, DateTimeOffset CreatedAt);

/// <summary>
/// Read-only tools for the banking assistant, bound to ONE tenant and optionally ONE customer.
/// Scoping happens here, in code: the model can only ask for data the caller is allowed to see,
/// no matter what the prompt says. Results come from the ledger (the source of truth), never from the model.
/// </summary>
public sealed class BankingTools(BankCoreDbContext db, BalanceService balances, Guid tenantId, Guid? customerId)
{
    public Guid TenantId => tenantId;
    public Guid? CustomerId => customerId;

    [Description("Lists the accounts the user can access, with ledger balance, amount reserved by holds and available balance.")]
    public async Task<IReadOnlyList<AccountView>> ListAccounts()
    {
        var accounts = await ScopedAccounts().OrderBy(a => a.Code).ToListAsync();
        var result = new List<AccountView>();
        foreach (var a in accounts)
        {
            var bal = await balances.EnsureAsync(tenantId, a.Id, a.Currency);
            result.Add(new AccountView(a.Id, a.Code, a.Name, a.Currency, bal.LedgerAmount, bal.ReservedAmount, balances.AvailableAmount(bal), a.IsBlocked));
        }
        return result;
    }

    [Description("Ledger movements of an account in the last N days: totals in/out and the most recent lines.")]
    public async Task<StatementSummary> GetStatement(
        [Description("Account id (from list_accounts).")] Guid accountId,
        [Description("How many days back (1-90).")] int days = 30)
    {
        await EnsureAccess(accountId);
        days = Math.Clamp(days, 1, 90);
        var since = DateTimeOffset.UtcNow.AddDays(-days);

        var lines = await (
            from e in db.Entries.AsNoTracking()
            join t in db.Transactions.AsNoTracking() on e.TxId equals t.Id
            where e.TenantId == tenantId && e.AccountId == accountId && t.CreatedAt >= since && t.Status == TxStatus.Posted
            select new { t.CreatedAt, t.Reference, t.Description, e.Side, e.Amount }).ToListAsync();

        // Customer accounts are asset accounts from the bank's perspective: debit = money in, credit = money out.
        var view = lines.OrderByDescending(l => l.CreatedAt)
            .Select(l => new StatementLine(l.CreatedAt, l.Reference, l.Description, l.Side == EntrySide.Debit ? "in" : "out", l.Amount))
            .ToList();
        return new StatementSummary(accountId, days, view.Where(v => v.Direction == "in").Sum(v => v.Amount),
            view.Where(v => v.Direction == "out").Sum(v => v.Amount), view.Count, view.Take(15).ToList());
    }

    [Description("Payments (PIX, boleto, card) sent or received by the user's accounts in the last N days, optionally filtered by status (Created, Settled, Failed, Reversed, Expired).")]
    public async Task<IReadOnlyList<PaymentView>> ListPayments(int days = 30, string? status = null)
    {
        var ids = await ScopedAccounts().Select(a => a.Id).ToListAsync();
        var since = DateTimeOffset.UtcNow.AddDays(-Math.Clamp(days, 1, 180));
        PaymentStatus? filter = Enum.TryParse<PaymentStatus>(status, true, out var s) ? s : null;

        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.TenantId == tenantId && (ids.Contains(p.DebtorAccountId) || ids.Contains(p.CreditorAccountId)))
            .Where(p => filter == null || p.Status == filter)
            .ToListAsync();

        return payments.Where(p => p.CreatedAt >= since).OrderByDescending(p => p.CreatedAt).Take(50)
            .Select(p => new PaymentView(p.Id, p.Method.ToString(), p.Status.ToString(), p.Amount, p.Currency, p.Reference,
                ids.Contains(p.DebtorAccountId) ? "sent" : "received", p.CreatedAt))
            .ToList();
    }

    private IQueryable<Domain.Entities.Account> ScopedAccounts() =>
        db.Accounts.AsNoTracking().Where(a => a.TenantId == tenantId && (customerId == null || a.CustomerId == customerId));

    private async Task EnsureAccess(Guid accountId)
    {
        if (!await ScopedAccounts().AnyAsync(a => a.Id == accountId))
            throw new UnauthorizedAccessException("Account not found or not accessible for this user.");
    }
}

public sealed class BankingToolsFactory(BankCoreDbContext db, BalanceService balances)
{
    public BankingTools For(Guid tenantId, Guid? customerId) => new(db, balances, tenantId, customerId);
}
