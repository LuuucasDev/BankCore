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

    public PaymentService(BankCoreDbContext db, HoldService holds, OutboxService outbox)
    {
        _db = db;
        _holds = holds;
        _outbox = outbox;
    }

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
        if (amount <= 0m) throw new ValidationException("Amount deve ser > 0.");
        currency = string.IsNullOrWhiteSpace(currency) ? "BRL" : currency.ToUpperInvariant();

        // idempotência por Payment
        var existing = await _db.Payments.FirstOrDefaultAsync(p =>
            p.TenantId == tenantId && p.IdempotencyKey == idempotencyKey);

        if (existing is not null) return existing;

        var debtor = await _db.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.TenantId == tenantId && a.Id == debtorAccountId);
        var creditor = await _db.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.TenantId == tenantId && a.Id == creditorAccountId);

        if (debtor is null) throw new ValidationException("DebtorAccountId inválido.");
        if (creditor is null) throw new ValidationException("CreditorAccountId inválido.");
        if (debtor.IsBlocked) throw new ValidationException("Conta do devedor bloqueada.");
        if (creditor.IsBlocked) throw new ValidationException("Conta do credor bloqueada.");

        Guid? holdId = null;

        // Mock realista:
        // Card/Boleto: reserva saldo antes de “liquidar”
        if (method is PaymentMethod.Card or PaymentMethod.Boleto)
        {
            var hold = await _holds.CreateHoldAsync(
                tenantId,
                debtorAccountId,
                currency,
                amount,
                reference,
                expiresAt: DateTimeOffset.UtcNow.AddDays(2)
            );
            holdId = hold.Id;
        }

        var p = new Payment
        {
            TenantId = tenantId,
            Method = method,
            Status = PaymentStatus.Created,
            Reference = reference,
            ProviderRef = null,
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
}
