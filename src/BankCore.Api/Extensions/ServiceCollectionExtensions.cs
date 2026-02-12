using BankCore.Api.Db;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using BankCore.Api.Domain.Services;
using BankCore.Api.Infrastructure;

namespace BankCore.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBankCoreServices(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<BankCoreDbContext>(opt =>
        {
            var cs = config.GetConnectionString("Postgres");
            opt.UseNpgsql(cs);
        });

        services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var redis = config.GetConnectionString("Redis")!;
            return ConnectionMultiplexer.Connect(redis);
        });

        services.AddScoped<IdempotencyService>();
        services.AddScoped<BalanceService>();
        services.AddScoped<LedgerService>();
        services.AddScoped<HoldService>();
        services.AddScoped<OutboxService>();
        services.AddScoped<PaymentService>();
        services.AddScoped<MockProviderService>();
        services.Configure<OutboxWorkerOptions>(config.GetSection("OutboxWorker"));
        services.AddHostedService<OutboxWorker>();
        services.AddHostedService<BoletoExpiryWorker>();
        return services;
    }
}
