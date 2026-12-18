using Anthropic;
using Anthropic.Core;
using Microsoft.Extensions.AI;

namespace BankCore.Api.Assistant;

public static class AssistantServiceCollectionExtensions
{
    public static IServiceCollection AddBankAssistant(this IServiceCollection services, IConfiguration config)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<BankingToolsFactory>();

        var apiKey = config["Anthropic:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            services.AddSingleton<IBankAssistant, DemoBankAssistant>();
        }
        else
        {
            services.AddChatClient(_ => new AnthropicClient(new ClientOptions { ApiKey = apiKey }).AsIChatClient(config["Anthropic:Model"] ?? "claude-haiku-5-5", 2048))
                .UseFunctionInvocation(configure: f => f.MaximumIterationsPerRequest = 6)
                .UseLogging()
                .UseOpenTelemetry(sourceName: "BankCore.AI", configure: c => c.EnableSensitiveData = false);
            services.AddSingleton<IBankAssistant, ClaudeBankAssistant>();
        }

        services.AddMcpServer(o => o.ServerInfo = new() { Name = "bankcore", Version = "1.0.0" })
            .WithHttpTransport(o => o.Stateless = true)
            .WithTools<McpBankTools>();
        return services;
    }
}
