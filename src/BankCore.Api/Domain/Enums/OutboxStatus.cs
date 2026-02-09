namespace BankCore.Api.Domain.Enums;

public enum OutboxStatus
{
    New = 1,
    Processing = 2,
    Done = 3,
    Error = 4
}
