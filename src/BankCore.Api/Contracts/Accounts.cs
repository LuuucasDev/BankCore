using System.ComponentModel.DataAnnotations;
using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Contracts;

public class AccountCreateRequest
{
    public Guid? CustomerId { get; set; }

    [Required]
    public string Code { get; set; } = null!;

    [Required]
    public string Name { get; set; } = null!;

    [Required]
    public string Currency { get; set; } = null!;

    [Required]
    public AccountType Type { get; set; }
}

public record AccountResponse(
    Guid Id,
    Guid? CustomerId,
    string Code,
    string Name,
    string Currency,
    AccountType Type,
    bool IsBlocked
);

public record BalanceResponse(
    Guid AccountId,
    string Currency,
    decimal LedgerAmount,
    decimal ReservedAmount,
    decimal AvailableAmount
);
