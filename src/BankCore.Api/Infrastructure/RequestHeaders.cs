namespace BankCore.Api.Infrastructure;

public static class RequestHeaders
{
    public const string TenantId = "X-Tenant-Id";
    public const string IdempotencyKey = "X-Idempotency-Key";
}
