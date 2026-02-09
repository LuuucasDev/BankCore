using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Domain.Entities;

public class Entry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }

    public Guid TxId { get; set; }
    public Guid AccountId { get; set; }

    public EntrySide Side { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "BRL";

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
