namespace BankCore.Api.Domain.Entities;

public class Customer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }

    public string ExternalId { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Document { get; set; } // CPF/CNPJ

    public string KycLevel { get; set; } = "UNVERIFIED";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
