using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Domain.Entities;

public class OutboxEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }

    public string Type { get; set; } = null!;
    public string PayloadJson { get; set; } = null!;

    public OutboxStatus Status { get; set; } = OutboxStatus.New;
    public int Attempts { get; set; } = 0;
    public string? LastError { get; set; }

    public DateTimeOffset? LockedUntil { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAt { get; set; }
}
