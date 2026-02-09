using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Domain.Entities;

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }

    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Created;

    public string Reference { get; set; } = null!;
    public string? ProviderRef { get; set; }
    public string IdempotencyKey { get; set; } = null!;

    public Guid DebtorAccountId { get; set; }
    public Guid CreditorAccountId { get; set; }

    public string Currency { get; set; } = "BRL";
    public decimal Amount { get; set; }

    public Guid? HoldId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
