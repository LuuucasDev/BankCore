using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Domain.Entities;

public class Transaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }

    public string Reference { get; set; } = null!;
    public string? Description { get; set; }
    public TxStatus Status { get; set; } = TxStatus.Posted;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<Entry> Entries { get; set; } = new();
}
