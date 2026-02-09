using BankCore.Api.Db;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Errors;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Domain.Services;

public class MockProviderService
{
    private readonly BankCoreDbContext _db;
    private readonly LedgerService _ledger;
    private readonly HoldService _holds;

    public MockProviderService(BankCoreDbContext db, LedgerService ledger, HoldService holds)
    {
        _db = db;
        _ledger = ledger;
        _holds = holds;
    }

    public async Task ProcessPaymentAsync(Guid tenantId, Guid paymentId)
    {
        var p = await _db.Payments
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == paymentId);

        if (p is null)
            throw new NotFoundException("Payment não encontrado.");

        // idempotente
        if (p.Status != PaymentStatus.Created)
            return;

        // === PIX: liquida direto, sem hold ===
        // === CARD/BOLETO: liquida e captura hold se existir ===

        await _ledger.PostAsync(
            tenantId,
            $"SETTLEMENT:{p.Reference}",
            $"Settlement mock ({p.Method})",
            new()
            {
                // Debtor diminui => Credit
                (p.DebtorAccountId, EntrySide.Credit, p.Amount, p.Currency),
                // Creditor aumenta => Debit
                (p.CreditorAccountId, EntrySide.Debit,  p.Amount, p.Currency)
            }
        );

        if (p.HoldId.HasValue)
            await _holds.CaptureAsync(tenantId, p.HoldId.Value);

        p.Status = PaymentStatus.Settled;

        // providerRef mock realista:
        // PIX usa "E2E" style (só mock)
        p.ProviderRef = p.Method == PaymentMethod.Pix
            ? $"E2E{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}"
            : $"MOCK-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";

        p.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();
    }
}
