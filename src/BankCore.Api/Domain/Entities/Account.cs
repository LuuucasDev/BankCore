using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Domain.Entities;

public class Account
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid? CustomerId { get; set; }

    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Currency { get; set; } = "BRL";
    public AccountType Type { get; set; }

    public bool IsBlocked { get; set; } = false;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
