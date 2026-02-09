namespace BankCore.Api.Domain.Entities;

public class Balance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid AccountId { get; set; }
    public string Currency { get; set; } = "BRL";

    public decimal LedgerAmount { get; set; } = 0m;
    public decimal ReservedAmount { get; set; } = 0m;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
