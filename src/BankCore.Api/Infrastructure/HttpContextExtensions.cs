using BankCore.Api.Domain.Errors;

namespace BankCore.Api.Infrastructure;

public static class HttpContextExtensions
{
    public static Guid RequireTenantId(this HttpContext ctx)
    {
        if (!ctx.Request.Headers.TryGetValue(RequestHeaders.TenantId, out var v))
            throw new ValidationException("Header X-Tenant-Id é obrigatório.");

        if (!Guid.TryParse(v.ToString(), out var tenantId))
            throw new ValidationException("Header X-Tenant-Id inválido.");

        return tenantId;
    }

    public static string RequireIdempotencyKey(this HttpContext ctx)
    {
        if (!ctx.Request.Headers.TryGetValue(RequestHeaders.IdempotencyKey, out var v))
            throw new ValidationException("Header X-Idempotency-Key é obrigatório.");

        var key = v.ToString().Trim();
        if (key.Length < 8)
            throw new ValidationException("X-Idempotency-Key deve ter pelo menos 8 caracteres.");

        return key;
    }
}
