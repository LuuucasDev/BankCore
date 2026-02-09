using System.ComponentModel.DataAnnotations;
using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Contracts;

public class CreatePaymentRequest
{
    [Required]
    public PaymentMethod Method { get; set; }

    [Required]
    public string Reference { get; set; } = null!;

    [Required]
    public Guid DebtorAccountId { get; set; }

    [Required]
    public Guid CreditorAccountId { get; set; }

    [Required]
    public decimal Amount { get; set; }

    public string Currency { get; set; } = "BRL";

    // campos “de mundo real” (mock)
    public string? PayerName { get; set; }
    public string? PayerDocument { get; set; }
    public string? Description { get; set; }
}

public record PaymentResponse(
    Guid Id,
    PaymentMethod Method,
    PaymentStatus Status,
    string Reference,
    string Currency,
    decimal Amount,
    Guid DebtorAccountId,
    Guid CreditorAccountId,
    string? ProviderRef,
    Guid? HoldId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);
