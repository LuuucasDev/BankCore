using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace BankCore.Api.Domain.Services;

public class IdempotencyService
{
    private readonly BankCoreDbContext _db;

    public IdempotencyService(BankCoreDbContext db) => _db = db;

    public async Task<T?> TryGetResponseAsync<T>(Guid tenantId, string scope, string key)
    {
        var row = await _db.IdempotencyKeys
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Scope == scope && x.Key == key);

        if (row is null) return default;
        return JsonSerializer.Deserialize<T>(row.ResponseJson);
    }

    public async Task StoreResponseAsync(Guid tenantId, string scope, string key, object response)
    {
        var json = JsonSerializer.Serialize(response);

        var exists = await _db.IdempotencyKeys
            .AnyAsync(x => x.TenantId == tenantId && x.Scope == scope && x.Key == key);

        if (exists) return;

        _db.IdempotencyKeys.Add(new IdempotencyKey
        {
            TenantId = tenantId,
            Scope = scope,
            Key = key,
            ResponseJson = json
        });

        await _db.SaveChangesAsync();
    }
}
