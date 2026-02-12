using System.Text.Json;
using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Errors;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Domain.Services;

public class PaymentService
{
    private readonly BankCoreDbContext _db;
    private readonly HoldService _holds;
    private readonly OutboxService _outbox;
    private readonly LedgerService _ledger;

    public PaymentService(
        BankCoreDbContext db,
        HoldService holds,
        OutboxService outbox,
        LedgerService ledger)
    {
        _db = db;
        _holds = holds;
        _outbox = outbox;
        _ledger = ledger;
    }

    // =========================
    // CREATE
    // =========================
    public async Task<Payment> CreateAsync(
        Guid tenantId,
        string idempotencyKey,
        PaymentMethod method,
        string reference,
        Guid debtorAccountId,
        Guid creditorAccountId,
        decimal amount,
        string currency)
    {
        if (amount <= 0m)
            throw new ValidationException("Amount deve ser > 0.");

        currency = string.IsNullOrWhiteSpace(currency)
            ? "BRL"
            : currency.ToUpperInvariant();

        var existing = await _db.Payments.FirstOrDefaultAsync(p =>
            p.TenantId == tenantId &&
            p.IdempotencyKey == idempotencyKey);

        if (existing is not null)
            return existing;

        Guid? holdId = null;

        if (method is PaymentMethod.Card or PaymentMethod.Boleto)
        {
            var hold = await _holds.CreateHoldAsync(
                tenantId,
                debtorAccountId,
                currency,
                amount,
                reference,
                DateTimeOffset.UtcNow.AddDays(2));

            holdId = hold.Id;
        }

        var p = new Payment
        {
            TenantId = tenantId,
            Method = method,
            Status = PaymentStatus.Created,
            Reference = reference,
            IdempotencyKey = idempotencyKey,
            DebtorAccountId = debtorAccountId,
            CreditorAccountId = creditorAccountId,
            Currency = currency,
            Amount = amount,
            HoldId = holdId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        _db.Payments.Add(p);
        await _db.SaveChangesAsync();

        await _outbox.EnqueueAsync(tenantId, "PAYMENT_CREATED", new
        {
            paymentId = p.Id,
            method = p.Method.ToString(),
            reference = p.Reference
        });

        return p;
    }

    // =========================
    // REVERSE
    // =========================
    public async Task<Payment> ReverseAsync(
        Guid tenantId,
        Guid paymentId,
        string idempotencyKey,
        string reversalReference,
        string? reason = null)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new ValidationException("Idempotency-Key obrigatório.");

        const string scope = "PAYMENT_REVERSE";

        var existingKey = await _db.IdempotencyKeys
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.TenantId == tenantId &&
                x.Scope == scope &&
                x.Key == idempotencyKey);

        var payment = await _db.Payments
            .FirstOrDefaultAsync(x =>
                x.TenantId == tenantId &&
                x.Id == paymentId);

        if (payment is null)
            throw new NotFoundException("Payment não encontrado.");

        if (existingKey is not null)
            return payment;

        if (payment.Status != PaymentStatus.Settled)
            throw new ValidationException("Só pode reverter payment Settled.");

        var idem = new IdempotencyKey
        {
            TenantId = tenantId,
            Scope = scope,
            Key = idempotencyKey,
            ResponseJson = "{}"
        };

        _db.IdempotencyKeys.Add(idem);
        await _db.SaveChangesAsync();

        await _ledger.PostAsync(
            tenantId,
            $"REVERSAL:{payment.Reference}:{reversalReference}",
            $"Reversal {reason}",
            new()
            {
                (payment.DebtorAccountId, EntrySide.Debit,  payment.Amount, payment.Currency),
                (payment.CreditorAccountId, EntrySide.Credit, payment.Amount, payment.Currency)
            }
        );

        payment.Status = PaymentStatus.Reversed;
        payment.UpdatedAt = DateTimeOffset.UtcNow;

        await _outbox.EnqueueAsync(tenantId, "PAYMENT_REVERSED", new
        {
            paymentId = payment.Id
        });

        await _db.SaveChangesAsync();

        return payment;
    }
}