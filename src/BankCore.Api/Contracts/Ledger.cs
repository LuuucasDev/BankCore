using System.ComponentModel.DataAnnotations;
using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Contracts;

public class LedgerLine
{
    [Required]
    public Guid AccountId { get; set; }

    [Required]
    public EntrySide Side { get; set; }

    [Required]
    public decimal Amount { get; set; }

    [Required]
    public string Currency { get; set; } = "BRL";
}

public class PostTransactionRequest
{
    [Required]
    public string Reference { get; set; } = null!;

    public string? Description { get; set; }

    [Required]
    public List<LedgerLine> Lines { get; set; } = new();
}

public record TransactionResponse(
    Guid Id,
    string Reference,
    string Status
);
