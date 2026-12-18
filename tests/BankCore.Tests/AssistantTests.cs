using BankCore.Api.Assistant;

namespace BankCore.Tests;

public class AssistantTests
{
    [Fact]
    public async Task Customer_scope_only_exposes_the_customers_own_accounts()
    {
        using var bank = new TestBank();
        await bank.SeedAsync();
        var tools = new BankingToolsFactory(bank.Db, bank.Balances).For(bank.Tenant, bank.Alice);

        var accounts = await tools.ListAccounts();

        accounts.Should().ContainSingle().Which.Should().Match<AccountView>(a => a.Code == "ALICE-001" && a.Available == 650m && a.Reserved == 200m);
    }

    [Fact]
    public async Task Accessing_another_customers_or_tenants_account_is_denied()
    {
        using var bank = new TestBank();
        await bank.SeedAsync();
        var alice = new BankingToolsFactory(bank.Db, bank.Balances).For(bank.Tenant, bank.Alice);

        await ((Func<Task>)(() => alice.GetStatement(bank.BobAccount))).Should().ThrowAsync<UnauthorizedAccessException>();
        await ((Func<Task>)(() => alice.GetStatement(bank.OtherTenantAccount))).Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Statement_and_payments_come_from_the_ledger()
    {
        using var bank = new TestBank();
        await bank.SeedAsync();
        var alice = new BankingToolsFactory(bank.Db, bank.Balances).For(bank.Tenant, bank.Alice);

        var statement = await alice.GetStatement(bank.AliceAccount);
        var payments = await alice.ListPayments();

        statement.TotalIn.Should().Be(1000m);
        statement.TotalOut.Should().Be(150m);
        payments.Should().HaveCount(2).And.OnlyContain(p => p.Direction == "sent");
        (await alice.ListPayments(status: "Created")).Should().ContainSingle(p => p.Method == "Boleto");
    }

    [Fact]
    public async Task Demo_assistant_explains_available_balance_and_holds()
    {
        using var bank = new TestBank();
        await bank.SeedAsync();
        var tools = new BankingToolsFactory(bank.Db, bank.Balances).For(bank.Tenant, bank.Alice);

        var answer = await new DemoBankAssistant().AskAsync("Qual é o meu saldo?", tools, TestContext.Current.CancellationToken);

        answer.Steps.Should().ContainSingle(s => s.Tool == "list_accounts");
        answer.Answer.Should().Contain("650,00").And.Contain("200,00").And.Contain("reservado");
    }

    [Fact]
    public void Toolset_is_read_only_and_described()
    {
        using var bank = new TestBank();
        var tools = AssistantToolset.Create(new BankingToolsFactory(bank.Db, bank.Balances).For(bank.Tenant, null))
            .OfType<Microsoft.Extensions.AI.AIFunction>().ToList();

        tools.Select(t => t.Name).Should().BeEquivalentTo("list_accounts", "get_statement", "list_payments");
        tools.Should().OnlyContain(t => !string.IsNullOrWhiteSpace(t.Description));
    }
}
