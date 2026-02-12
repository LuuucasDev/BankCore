using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;  // <- ADICIONE ISSO
using BankCore.Api.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BankCore.Api.Infrastructure;

public class BoletoExpiryWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BoletoExpiryWorker> _logger;

    public BoletoExpiryWorker(IServiceScopeFactory scopeFactory, ILogger<BoletoExpiryWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BoletoExpiryWorker INICIADO.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<BankCoreDbContext>();

                var now = DateTimeOffset.UtcNow;

                // Busca boletos pendentes (Created) com hold expirado (Active e ExpiresAt < now)
                var candidates = await (
                    from p in db.Payments
                    join h in db.Holds on p.HoldId equals h.Id
                    where p.Method == PaymentMethod.Boleto
                          && p.Status == PaymentStatus.Created
                          && h.Status == HoldStatus.Active
                          && h.ExpiresAt < now
                    orderby h.ExpiresAt
                    select new { Payment = p, Hold = h }
                ).Take(50).ToListAsync(stoppingToken);

                if (candidates.Count == 0)
                {
                    await Task.Delay(2000, stoppingToken);
                    continue;
                }

                int expired = 0;

                foreach (var x in candidates)
                {
                    // Cancelar hold
                    x.Hold.Status = HoldStatus.Canceled;
                    x.Hold.UpdatedAt = now;

                    // Expirar payment
                    x.Payment.Status = PaymentStatus.Expired;
                    x.Payment.UpdatedAt = now;

                    // (Opcional) evento de auditoria
                    db.OutboxEvents.Add(new OutboxEvent
                    {
                        TenantId = x.Payment.TenantId,
                        Type = "BOLETO_EXPIRED",
                        PayloadJson = System.Text.Json.JsonSerializer.Serialize(new
                        {
                            paymentId = x.Payment.Id,
                            reference = x.Payment.Reference,
                            holdId = x.Payment.HoldId,
                            expiredAt = now
                        }),
                        Status = OutboxStatus.New,
                        Attempts = 0,
                        CreatedAt = now
                    });

                    expired++;
                }

                await db.SaveChangesAsync(stoppingToken);
                _logger.LogInformation("BoletoExpiryWorker expirou {Count} boletos.", expired);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no BoletoExpiryWorker");
            }

            await Task.Delay(2000, stoppingToken);
        }
    }
}
