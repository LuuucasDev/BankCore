using System.Text.Json;
using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BankCore.Api.Infrastructure;

public class OutboxWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OutboxWorkerOptions _options;
    private readonly ILogger<OutboxWorker> _logger;

    public OutboxWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<OutboxWorkerOptions> options,
        ILogger<OutboxWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogWarning("OutboxWorker DESABILITADO.");
            return;
        }

        _logger.LogInformation(
            "OutboxWorker INICIADO | Poll={Poll}ms Batch={Batch} MaxAttempts={Max}",
            _options.PollIntervalMs,
            _options.BatchSize,
            _options.MaxAttempts);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no ciclo do OutboxWorker");
            }

            await Task.Delay(_options.PollIntervalMs, stoppingToken);
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<BankCoreDbContext>();
        var provider = scope.ServiceProvider.GetRequiredService<MockProviderService>();

        var ids = await db.OutboxEvents
            .Where(e =>
                e.Status == OutboxStatus.New &&
                e.Attempts < _options.MaxAttempts)
            .OrderBy(e => e.CreatedAt)
            .Take(_options.BatchSize)
            .Select(e => e.Id)
            .ToListAsync(ct);

        foreach (var id in ids)
        {
            // Claim atômico: New -> Processing
            var claimed = await db.OutboxEvents
                .Where(e => e.Id == id && e.Status == OutboxStatus.New)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(e => e.Status, OutboxStatus.Processing),
                    ct);

            if (claimed != 1)
                continue;

            try
            {
                var evt = await db.OutboxEvents.FirstAsync(e => e.Id == id, ct);

                await HandleEventAsync(provider, evt, ct);

                evt.Status = OutboxStatus.Done;
                evt.ProcessedAt = DateTimeOffset.UtcNow;

                await db.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Falha ao processar OutboxEvent {Id}", id);

                var evt = await db.OutboxEvents.FirstAsync(e => e.Id == id, ct);
                evt.Attempts++;

                evt.Status = evt.Attempts >= _options.MaxAttempts
                    ? OutboxStatus.Error
                    : OutboxStatus.New;

                await db.SaveChangesAsync(ct);
            }
        }
    }

    private static async Task HandleEventAsync(
        MockProviderService provider,
        OutboxEvent evt,
        CancellationToken ct)
    {
        // Tipos suportados
        if (evt.Type != "PAYMENT_CREATED" && evt.Type != "BOLETO_PAID")
            throw new Exception($"Tipo de evento não suportado: {evt.Type}");

        using var doc = JsonDocument.Parse(evt.PayloadJson);
        var root = doc.RootElement;

        if (!root.TryGetProperty("paymentId", out var pid))
            throw new Exception("paymentId ausente no payload");

        var paymentId = pid.GetGuid();

        // Precisamos do method para aplicar regra correta do boleto
        // (PaymentService já envia "method": "Pix"/"Boleto"/"Card"...)
        string? method = null;
        if (root.TryGetProperty("method", out var m))
            method = m.GetString();

        // Regra banco-real:
        // - PAYMENT_CREATED: liquida Pix/Card, NÃO liquida Boleto
        // - BOLETO_PAID: liquida Boleto
        if (evt.Type == "PAYMENT_CREATED")
        {
            if (string.Equals(method, "Boleto", StringComparison.OrdinalIgnoreCase))
            {
                // Boleto não liquida na criação. Só cria hold e aguarda pagamento.
                return;
            }

            // Pix/Card: liquida na criação (mock)
            await provider.ProcessPaymentAsync(evt.TenantId, paymentId);
            return;
        }

        // evt.Type == "BOLETO_PAID"
        // Só faz sentido liquidar boleto aqui. Se method não veio, liquidamos mesmo assim.
        await provider.ProcessPaymentAsync(evt.TenantId, paymentId);
    }
}
