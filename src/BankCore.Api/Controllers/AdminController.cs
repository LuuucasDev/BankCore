using System.Text.Json;
using BankCore.Api.Contracts;
using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Errors;
using BankCore.Api.Domain.Services;
using BankCore.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace BankCore.Api.Controllers;

[ApiController]
[Route("admin")]
public class AdminController : ControllerBase
{
    private readonly BankCoreDbContext _db;
    private readonly IConnectionMultiplexer _redis;
    private readonly MockProviderService _provider;

    public AdminController(BankCoreDbContext db, IConnectionMultiplexer redis, MockProviderService provider)
    {
        _db = db;
        _redis = redis;
        _provider = provider;
    }

    [HttpGet("health")]
    public async Task<HealthResponse> Health()
    {
        // Postgres
        var pgOk = "ok";
        try
        {
            await _db.Database.ExecuteSqlRawAsync("select 1;");
        }
        catch
        {
            pgOk = "fail";
        }

        // Redis
        var redisOk = "ok";
        try
        {
            await _redis.GetDatabase().PingAsync();
        }
        catch
        {
            redisOk = "fail";
        }

        return new HealthResponse(pgOk, redisOk);
    }

    // GET /admin/outbox?status=New&take=50
    [HttpGet("outbox")]
    public async Task<IActionResult> GetOutbox([FromQuery] OutboxStatus? status = null, [FromQuery] int take = 50)
    {
        if (take <= 0) take = 50;
        if (take > 200) take = 200;

        var q = _db.OutboxEvents.AsNoTracking();

        if (status.HasValue)
            q = q.Where(e => e.Status == status.Value);

        var items = await q
            .OrderBy(e => e.CreatedAt)
            .Take(take)
            .Select(e => new
            {
                e.Id,
                e.TenantId,
                e.Type,
                e.Status,
                e.Attempts,
                e.CreatedAt,
                e.ProcessedAt
            })
            .ToListAsync();

        return Ok(items);
    }

    // POST /admin/outbox/process?take=20
    [HttpPost("outbox/process")]
    public async Task<IActionResult> ProcessOutbox([FromQuery] int take = 20)
    {
        if (take <= 0) take = 20;
        if (take > 200) take = 200;

        var events = await _db.OutboxEvents
            .Where(e => e.Status == OutboxStatus.New)
            .OrderBy(e => e.CreatedAt)
            .Take(take)
            .ToListAsync();

        // Marca como Processing (boa prática)
        foreach (var evt in events)
            evt.Status = OutboxStatus.Processing;

        await _db.SaveChangesAsync();

        int processed = 0;
        int failed = 0;

        foreach (var evt in events)
        {
            try
            {
                // Suporte a PIX/CARD (PAYMENT_CREATED) e BOLETO (BOLETO_PAID)
                if (evt.Type == "PAYMENT_CREATED" || evt.Type == "BOLETO_PAID")
                {
                    using var doc = JsonDocument.Parse(evt.PayloadJson);

                    if (!doc.RootElement.TryGetProperty("paymentId", out var pid))
                        throw new Exception("Payload inválido: paymentId ausente.");

                    var paymentId = pid.GetGuid();

                    await _provider.ProcessPaymentAsync(evt.TenantId, paymentId);
                }
                else
                {
                    // Se quiser, você pode simplesmente ignorar outros tipos
                    // mas em produção é melhor sinalizar
                    throw new Exception($"Tipo de outbox não suportado: {evt.Type}");
                }

                evt.Status = OutboxStatus.Done;
                evt.ProcessedAt = DateTimeOffset.UtcNow;
                processed++;
            }
            catch
            {
                evt.Attempts++;
                evt.Status = OutboxStatus.Error;
                failed++;
            }
        }

        await _db.SaveChangesAsync();

        return Ok(new { processed, failed, total = events.Count });
    }

    // POST /admin/boletos/{paymentId}/paid
    [HttpPost("boletos/{paymentId:guid}/paid")]
    public async Task<IActionResult> MarkBoletoAsPaid([FromRoute] Guid paymentId)
    {
        var tenantId = HttpContext.RequireTenantId();

        var p = await _db.Payments
            .FirstOrDefaultAsync(x =>
                x.TenantId == tenantId &&
                x.Id == paymentId &&
                x.Method == PaymentMethod.Boleto);

        if (p is null)
            throw new ValidationException("Boleto não encontrado.");

        if (p.Status != PaymentStatus.Created)
            throw new ValidationException("Boleto não está pendente (status inválido).");

        // Enfileira evento de liquidação (assíncrono)
        _db.OutboxEvents.Add(new OutboxEvent
        {
            TenantId = tenantId,
            Type = "BOLETO_PAID",
            PayloadJson = JsonSerializer.Serialize(new { paymentId = p.Id }),
            Status = OutboxStatus.New,
            Attempts = 0,
            CreatedAt = DateTimeOffset.UtcNow
        });

        await _db.SaveChangesAsync();

        return Ok(new { message = "Boleto marcado como pago. Execute /admin/outbox/process para liquidar." });
    }
}
