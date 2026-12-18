using System.ComponentModel;
using BankCore.Api.Infrastructure;
using ModelContextProtocol.Server;

namespace BankCore.Api.Assistant;

/// <summary>
/// MCP server: the assistant's tools for external agents (Claude Desktop, Claude Code...).
/// The tenant comes from the X-Tenant-Id header and the optional customer scope from X-Customer-Id,
/// exactly like the REST API, so MCP clients get the same isolation guarantees.
/// </summary>
[McpServerToolType]
public sealed class McpBankTools(BankingToolsFactory factory, IHttpContextAccessor http)
{
    private BankingTools Tools()
    {
        var ctx = http.HttpContext ?? throw new InvalidOperationException("No HTTP context.");
        var tenant = ctx.RequireTenantId();
        Guid? customer = Guid.TryParse(ctx.Request.Headers["X-Customer-Id"], out var c) ? c : null;
        return factory.For(tenant, customer);
    }

    [McpServerTool(Name = "list_accounts", ReadOnly = true), Description("Lists accessible accounts with ledger, reserved and available balances.")]
    public Task<IReadOnlyList<AccountView>> ListAccounts() => Tools().ListAccounts();

    [McpServerTool(Name = "get_statement", ReadOnly = true), Description("Ledger movements of an account in the last N days (1-90).")]
    public Task<StatementSummary> GetStatement(Guid accountId, int days = 30) => Tools().GetStatement(accountId, days);

    [McpServerTool(Name = "list_payments", ReadOnly = true), Description("Payments sent/received in the last N days, optionally filtered by status.")]
    public Task<IReadOnlyList<PaymentView>> ListPayments(int days = 30, string? status = null) => Tools().ListPayments(days, status);
}
