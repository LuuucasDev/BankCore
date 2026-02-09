using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Domain.Entities;

public class Hold
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }

    public string Reference { get; set; } = null!; // ex: PaymentId
    public Guid AccountId { get; set; }
    public string Currency { get; set; } = "BRL";
    public decimal Amount { get; set; }

    public HoldStatus Status { get; set; } = HoldStatus.Active;

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
