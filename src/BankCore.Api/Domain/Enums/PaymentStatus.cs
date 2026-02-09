namespace BankCore.Api.Domain.Enums;

public enum PaymentStatus
{
    Created = 1,
    Submitted = 2,
    Authorized = 3,
    Settled = 4,
    Failed = 5,
    Canceled = 6,
    Refunded = 7
}
