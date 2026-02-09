using System.ComponentModel.DataAnnotations;

namespace BankCore.Api.Contracts;

public class CustomerCreateRequest
{
    [Required]
    public string ExternalId { get; set; } = null!;

    [Required]
    public string Name { get; set; } = null!;

    public string? Document { get; set; }
}

public record CustomerResponse(
    Guid Id,
    string ExternalId,
    string Name,
    string? Document,
    string KycLevel
);
