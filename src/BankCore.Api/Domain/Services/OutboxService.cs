using System.Text.Json;
using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Enums;

namespace BankCore.Api.Domain.Services;

public class OutboxService
{
    private readonly BankCoreDbContext _db;
    public OutboxService(BankCoreDbContext db) => _db = db;

    public async Task EnqueueAsync(Guid tenantId, string type, object payload)
    {
        var evt = new OutboxEvent
        {
            TenantId = tenantId,
            Type = type,
            PayloadJson = JsonSerializer.Serialize(payload),
            Status = OutboxStatus.New,
            Attempts = 0,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.OutboxEvents.Add(evt);
        await _db.SaveChangesAsync();
    }
}
