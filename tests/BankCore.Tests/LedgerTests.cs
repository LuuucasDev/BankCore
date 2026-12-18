using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Errors;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Tests;

public class LedgerTests
{
    [Fact]
    public async Task Unbalanced_transaction_is_rejected()
    {
        using var bank = new TestBank();
        await bank.SeedAsync();

        var act = () => bank.Ledger.PostAsync(bank.Tenant, "bad", null, [(bank.AliceAccount, EntrySide.Debit, 10m, "BRL"), (bank.Treasury, EntrySide.Credit, 9m, "BRL")]);

        await act.Should().ThrowAsync<ValidationException>().WithMessage("*desbalanceada*");
    }

    [Fact]
    public async Task Every_posted_transaction_keeps_debits_equal_to_credits()
    {
        using var bank = new TestBank();
        await bank.SeedAsync();

        var perTx = await bank.Db.Entries.GroupBy(e => e.TxId)
            .Select(g => g.Sum(e => e.Side == EntrySide.Debit ? e.Amount : -e.Amount)).ToListAsync(TestContext.Current.CancellationToken);

        perTx.Should().NotBeEmpty().And.OnlyContain(sum => sum == 0m);
    }

    [Fact]
    public async Task Hold_reduces_available_but_not_ledger_balance()
    {
        using var bank = new TestBank();
        await bank.SeedAsync();

        var bal = await bank.Balances.EnsureAsync(bank.Tenant, bank.AliceAccount, "BRL");

        bal.LedgerAmount.Should().Be(850m);
        bal.ReservedAmount.Should().Be(200m);
        bank.Balances.AvailableAmount(bal).Should().Be(650m);
    }

    [Fact]
    public async Task Hold_larger_than_available_is_rejected()
    {
        using var bank = new TestBank();
        await bank.SeedAsync();

        var act = () => bank.Holds.CreateHoldAsync(bank.Tenant, bank.AliceAccount, "BRL", 700m, "too-much");

        await act.Should().ThrowAsync<ValidationException>().WithMessage("*Saldo insuficiente*");
    }
}
