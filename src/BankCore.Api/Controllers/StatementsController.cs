using BankCore.Api.Db;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Errors;
using BankCore.Api.Domain.Services;
using BankCore.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Controllers;

[ApiController]
[Route("accounts")]
public class StatementsController : ControllerBase
{
    private readonly BankCoreDbContext _db;
    private readonly BalanceService _balances;

    public StatementsController(BankCoreDbContext db, BalanceService balances)
    {
        _db = db;
        _balances = balances;
    }

    // GET /accounts/{accountId}/statement?take=200&order=desc
    // order=asc  -> mais antigo primeiro (runningBalance "bonito")
    // order=desc -> mais recente primeiro (layout de banco/app)
    [HttpGet("{accountId:guid}/statement")]
    public async Task<IActionResult> Statement(
        [FromRoute] Guid accountId,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] int take = 200,
        [FromQuery] string order = "desc")
    {
        var tenantId = HttpContext.RequireTenantId();

        if (take <= 0) take = 200;
        if (take > 500) take = 500;

        var acc = await _db.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.TenantId == tenantId && a.Id == accountId);

        if (acc is null)
            throw new NotFoundException("Conta não encontrada.");

        var start = from ?? DateTimeOffset.UtcNow.AddDays(-30);
        var end = to ?? DateTimeOffset.UtcNow;

        // Snapshot atual
        var bal = await _balances.EnsureAsync(tenantId, accountId, acc.Currency);
        var available = _balances.AvailableAmount(bal);

        // =========================================================
        // Opening balance (saldo antes do período)
        // =========================================================
        var openingBalance = await (
            from e in _db.Entries.AsNoTracking()
            join t in _db.Transactions.AsNoTracking() on e.TxId equals t.Id
            where e.TenantId == tenantId
                  && e.AccountId == accountId
                  && e.Currency == acc.Currency
                  && t.CreatedAt < start
            select (e.Side == EntrySide.Debit) ? e.Amount : -e.Amount
        ).SumAsync();

        // =========================================================
        // 1) LEDGER do período (fonte de verdade)
        // =========================================================
        var ledgerRows = await (
            from e in _db.Entries.AsNoTracking()
            join t in _db.Transactions.AsNoTracking() on e.TxId equals t.Id
            where e.TenantId == tenantId
                  && e.AccountId == accountId
                  && e.Currency == acc.Currency
                  && t.CreatedAt >= start && t.CreatedAt <= end
            select new StatementItem
            {
                Kind = "LEDGER",
                At = t.CreatedAt,
                Reference = t.Reference,
                Description = t.Description ?? "",
                Currency = e.Currency,
                AmountDelta = (e.Side == EntrySide.Debit) ? e.Amount : -e.Amount,
                Direction = (e.Side == EntrySide.Debit) ? "IN" : "OUT",
                Status = t.Status.ToString(),
                TxId = t.Id
            }
        ).ToListAsync();

        // =========================================================
        // 2) PAYMENTS do período (informativo)
        // =========================================================
        var paymentRows = await _db.Payments.AsNoTracking()
            .Where(p =>
                p.TenantId == tenantId &&
                p.Currency == acc.Currency &&
                (p.DebtorAccountId == accountId || p.CreditorAccountId == accountId) &&
                p.CreatedAt >= start && p.CreatedAt <= end)
            .Select(p => new StatementItem
            {
                Kind = "PAYMENT",
                At = p.CreatedAt,
                Reference = p.Reference,
                Description =
                    $"{p.Method} {p.Status}" +
                    (p.ProviderRef != null ? $" (providerRef={p.ProviderRef})" : ""),
                Currency = p.Currency,
                Amount = p.Amount,
                AmountDelta = 0m,
                Direction = (p.DebtorAccountId == accountId) ? "OUT" : "IN",
                Status = p.Status.ToString(),
                PaymentId = p.Id,
                HoldId = p.HoldId
            })
            .ToListAsync();

        // =========================================================
        // 3) HOLDS do período (informativo)
        // =========================================================
        var holdRows = await _db.Holds.AsNoTracking()
            .Where(h =>
                h.TenantId == tenantId &&
                h.AccountId == accountId &&
                h.Currency == acc.Currency &&
                h.CreatedAt >= start && h.CreatedAt <= end)
            .Select(h => new StatementItem
            {
                Kind = "HOLD",
                At = h.CreatedAt,
                Reference = h.Reference,
                Description = $"Hold {h.Status} (expiresAt={h.ExpiresAt:O})",
                Currency = h.Currency,
                Amount = h.Amount,
                AmountDelta = 0m,
                Direction = "RESERVE",
                Status = h.Status.ToString(),
                HoldId = h.Id
            })
            .ToListAsync();

        // =========================================================
        // Merge ASC (necessário para runningBalance correto)
        // =========================================================
        var allAsc = ledgerRows
            .Concat(paymentRows)
            .Concat(holdRows)
            .OrderBy(x => x.At)
            .ThenBy(x => x.Kind) // estabilidade
            .ToList();

        decimal running = openingBalance;

        foreach (var row in allAsc)
        {
            if (row.Kind == "LEDGER")
                running += row.AmountDelta;

            row.RunningBalance = running;
        }

        // =========================================================
        // Saída: ASC ou DESC
        // =========================================================
        List<StatementItem> items;

        if (string.Equals(order, "asc", StringComparison.OrdinalIgnoreCase))
        {
            // Mais antigo primeiro (runningBalance "natural")
            items = allAsc.Take(take).ToList();
        }
        else
        {
            // Mais recente primeiro (visual de banco/app)
            items = allAsc
                .OrderByDescending(x => x.At)
                .ThenByDescending(x => x.Kind)
                .Take(take)
                .ToList();
        }

        return Ok(new StatementResponse
        {
            AccountId = accountId,
            Code = acc.Code,
            Currency = acc.Currency,
            From = start,
            To = end,
            Take = take,
            Order = string.Equals(order, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc",

            OpeningBalance = openingBalance,

            CurrentLedgerAmount = bal.LedgerAmount,
            CurrentReservedAmount = bal.ReservedAmount,
            CurrentAvailableAmount = available,

            Items = items
        });
    }

    // =========================
    // DTOs
    // =========================

    public class StatementResponse
    {
        public Guid AccountId { get; set; }
        public string Code { get; set; } = default!;
        public string Currency { get; set; } = default!;
        public DateTimeOffset From { get; set; }
        public DateTimeOffset To { get; set; }
        public int Take { get; set; }
        public string Order { get; set; } = "desc";

        public decimal OpeningBalance { get; set; }

        public decimal CurrentLedgerAmount { get; set; }
        public decimal CurrentReservedAmount { get; set; }
        public decimal CurrentAvailableAmount { get; set; }

        public List<StatementItem> Items { get; set; } = new();
    }

    public class StatementItem
    {
        public string Kind { get; set; } = default!; // LEDGER | PAYMENT | HOLD
        public DateTimeOffset At { get; set; }

        public string Reference { get; set; } = default!;
        public string Description { get; set; } = default!;
        public string Currency { get; set; } = default!;

        public decimal AmountDelta { get; set; }     // só LEDGER muda
        public decimal RunningBalance { get; set; }  // saldo contábil naquele momento

        public decimal Amount { get; set; }          // payment/hold

        public string Direction { get; set; } = default!;
        public string Status { get; set; } = default!;

        public Guid? TxId { get; set; }
        public Guid? PaymentId { get; set; }
        public Guid? HoldId { get; set; }
    }
}
