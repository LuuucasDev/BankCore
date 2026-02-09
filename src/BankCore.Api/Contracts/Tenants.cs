using System.ComponentModel.DataAnnotations;

namespace BankCore.Api.Contracts;

public class TenantCreateRequest
{
    [Required]
    public string Name { get; set; } = null!;
}

public record TenantResponse(Guid Id, string Name);
