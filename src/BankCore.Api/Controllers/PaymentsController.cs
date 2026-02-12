using BankCore.Api.Contracts;
using BankCore.Api.Db;
using BankCore.Api.Domain.Errors;
using BankCore.Api.Domain.Services;
using BankCore.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Controllers;

[ApiController]
[Route("payments")]
public class PaymentsController : ControllerBase
{
    private readonly BankCoreDbContext _db;
    private readonly PaymentService _payments;

    public PaymentsController(BankCoreDbContext db, PaymentService payments)
    {
        _db = db;
        _payments = payments;
    }

    // POST /payments
    [HttpPost]
    public async Task<PaymentResponse> Create([FromBody] CreatePaymentRequest req)
    {
        var tenantId = HttpContext.RequireTenantId();
        var idemKey = HttpContext.RequireIdempotencyKey();

        if (string.IsNullOrWhiteSpace(req.Reference))
            throw new ValidationException("Reference é obrigatório.");

        var p = await _payments.CreateAsync(
            tenantId,
            idemKey,
            req.Method,
            req.Reference,
            req.DebtorAccountId,
            req.CreditorAccountId,
            req.Amount,
            req.Currency
        );

        return new PaymentResponse(
            p.Id, p.Method, p.Status, p.Reference, p.Currency, p.Amount,
            p.DebtorAccountId, p.CreditorAccountId, p.ProviderRef, p.HoldId,
            p.CreatedAt, p.UpdatedAt
        );
    }

    // GET /payments?take=50
    [HttpGet]
    public async Task<IEnumerable<PaymentResponse>> GetAll([FromQuery] int take = 50)
    {
        var tenantId = HttpContext.RequireTenantId();

        if (take <= 0) take = 50;
        if (take > 200) take = 200;

        var list = await _db.Payments
            .AsNoTracking()
            .Where(p => p.TenantId == tenantId)
            .OrderByDescending(p => p.CreatedAt)
            .Take(take)
            .ToListAsync();

        return list.Select(p => new PaymentResponse(
            p.Id, p.Method, p.Status, p.Reference, p.Currency, p.Amount,
            p.DebtorAccountId, p.CreditorAccountId, p.ProviderRef, p.HoldId,
            p.CreatedAt, p.UpdatedAt
        ));
    }

    // GET /payments/{paymentId}
    [HttpGet("{paymentId:guid}")]
    public async Task<PaymentResponse> GetById([FromRoute] Guid paymentId)
    {
        var tenantId = HttpContext.RequireTenantId();

        var p = await _db.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == paymentId);

        if (p is null) throw new NotFoundException("Payment não encontrado.");

        return new PaymentResponse(
            p.Id, p.Method, p.Status, p.Reference, p.Currency, p.Amount,
            p.DebtorAccountId, p.CreditorAccountId, p.ProviderRef, p.HoldId,
            p.CreatedAt, p.UpdatedAt
        );
    }

    // =========================
    // CHARGEBACK / ESTORNO
    // =========================

    public record ReversePaymentRequest(
        string ReversalReference,
        string? Reason
    );

    // POST /payments/{paymentId}/reverse
    [HttpPost("{paymentId:guid}/reverse")]
    public async Task<PaymentResponse> Reverse(
        [FromRoute] Guid paymentId,
        [FromBody] ReversePaymentRequest req)
    {
        var tenantId = HttpContext.RequireTenantId();
        var idemKey = HttpContext.RequireIdempotencyKey(); // obrigatório

        if (string.IsNullOrWhiteSpace(req.ReversalReference))
            throw new ValidationException("ReversalReference é obrigatório.");

        var p = await _payments.ReverseAsync(
            tenantId,
            paymentId,
            idempotencyKey: idemKey,
            reversalReference: req.ReversalReference,
            reason: req.Reason
        );

        return new PaymentResponse(
            p.Id, p.Method, p.Status, p.Reference, p.Currency, p.Amount,
            p.DebtorAccountId, p.CreditorAccountId, p.ProviderRef, p.HoldId,
            p.CreatedAt, p.UpdatedAt
        );
    }
}
