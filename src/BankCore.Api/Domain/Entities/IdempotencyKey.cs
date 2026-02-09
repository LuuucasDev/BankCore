namespace BankCore.Api.Domain.Entities;

public class IdempotencyKey
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }

    public string Scope { get; set; } = null!;
    public string Key { get; set; } = null!;
    public string ResponseJson { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
