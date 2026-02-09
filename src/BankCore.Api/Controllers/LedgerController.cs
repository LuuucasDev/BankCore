using BankCore.Api.Contracts;
using BankCore.Api.Db;
using BankCore.Api.Domain.Errors;
using BankCore.Api.Domain.Services;
using BankCore.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Controllers;

[ApiController]
[Route("ledger")]
public class LedgerController : ControllerBase
{
    private readonly BankCoreDbContext _db;
    private readonly LedgerService _ledger;
    private readonly IdempotencyService _idempo;

    public LedgerController(BankCoreDbContext db, LedgerService ledger, IdempotencyService idempo)
    {
        _db = db;
        _ledger = ledger;
        _idempo = idempo;
    }

    // POST /ledger/transactions
    [HttpPost("transactions")]
    public async Task<TransactionResponse> Post([FromBody] PostTransactionRequest req)
    {
        var tenantId = HttpContext.RequireTenantId();
        var idemKey = HttpContext.RequireIdempotencyKey();

        var cached = await _idempo.TryGetResponseAsync<TransactionResponse>(tenantId, "LEDGER_POST", idemKey);
        if (cached is not null) return cached;

        if (string.IsNullOrWhiteSpace(req.Reference))
            throw new ValidationException("Reference é obrigatório.");

        if (req.Lines is null || req.Lines.Count < 2)
            throw new ValidationException("Lines precisa ter no mínimo 2 linhas.");

        var lines = req.Lines.Select(l =>
            (l.AccountId, l.Side, l.Amount, string.IsNullOrWhiteSpace(l.Currency) ? "BRL" : l.Currency.ToUpperInvariant())
        ).ToList();

        var tx = await _ledger.PostAsync(tenantId, req.Reference, req.Description, lines);

        var resp = new TransactionResponse(tx.Id, tx.Reference, tx.Status.ToString());
        await _idempo.StoreResponseAsync(tenantId, "LEDGER_POST", idemKey, resp);

        return resp;
    }

    // GET /ledger/transactions
    [HttpGet("transactions")]
    public async Task<IEnumerable<TransactionResponse>> GetAll([FromQuery] int take = 50)
    {
        var tenantId = HttpContext.RequireTenantId();
        if (take <= 0) take = 50;
        if (take > 200) take = 200;

        var txs = await _db.Transactions
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .OrderByDescending(t => t.CreatedAt)
            .Take(take)
            .ToListAsync();

        return txs.Select(tx => new TransactionResponse(tx.Id, tx.Reference, tx.Status.ToString()));
    }

    // GET /ledger/transactions/{id}
    [HttpGet("transactions/{txId:guid}")]
    public async Task<TransactionResponse> GetById([FromRoute] Guid txId)
    {
        var tenantId = HttpContext.RequireTenantId();

        var tx = await _db.Transactions
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TenantId == tenantId && t.Id == txId);

        if (tx is null) throw new NotFoundException("Transação não encontrada.");

        return new TransactionResponse(tx.Id, tx.Reference, tx.Status.ToString());
    }
}
