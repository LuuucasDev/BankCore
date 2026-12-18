using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BankCore.Api.Db;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BankCore.Tests;

public sealed class ApiTests : IClassFixture<ApiTests.Factory>
{
    private readonly Factory _factory;

    public ApiTests(Factory factory) => _factory = factory;

    public sealed class Factory : WebApplicationFactory<Program>
    {
        public string DbName { get; } = Guid.NewGuid().ToString();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("OutboxWorker:Enabled", "false");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<BankCoreDbContext>>();
                services.RemoveAll<DbContextOptions>();
                services.AddScoped(_ => TestBank.Options(DbName));
            });
        }
    }

    private async Task<TestBank> Seeded()
    {
        var bank = new TestBank(_factory.DbName);
        if (!await bank.Db.Accounts.AnyAsync(TestContext.Current.CancellationToken)) await bank.SeedAsync();
        return bank;
    }

    [Fact]
    public async Task Assistant_requires_tenant_and_answers_scoped_to_the_customer()
    {
        using var bank = await Seeded();
        var client = _factory.CreateClient();

        var noTenant = await client.PostAsJsonAsync("/assistant/ask", new { question = "saldo?" }, TestContext.Current.CancellationToken);
        noTenant.IsSuccessStatusCode.Should().BeFalse();

        client.DefaultRequestHeaders.Add("X-Tenant-Id", bank.Tenant.ToString());
        var response = await client.PostAsJsonAsync("/assistant/ask", new { question = "Quais foram meus pagamentos PIX?", customerId = bank.Alice }, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.GetProperty("answer").GetString().Should().Contain("Pix");
        body.GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("tool").GetString()).Should().Contain("list_payments");
    }

    [Fact]
    public async Task Mcp_lists_banking_tools()
    {
        using var bank = await Seeded();
        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method = "tools/list", @params = new { } }) };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");

        var text = await (await client.SendAsync(request, TestContext.Current.CancellationToken)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        text.Should().Contain("\"list_accounts\"").And.Contain("\"get_statement\"").And.Contain("\"list_payments\"");
    }

    [Fact]
    public async Task OpenApi_documents_the_tenant_header()
    {
        var json = await _factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        json.Should().Contain("X-Tenant-Id").And.Contain("/assistant/ask");
    }
}
