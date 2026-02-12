namespace BankCore.Api.Domain.Enums;

public enum PaymentStatus
{
    Created = 1,
    Settled = 2,
    Failed = 3,
    Reversed = 4,
    Expired = 5
}

