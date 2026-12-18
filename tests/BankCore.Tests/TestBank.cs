using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BankCore.Tests;

/// <summary>An in-memory bank with two customers of the same tenant and one customer of another tenant.</summary>
internal sealed class TestBank : IDisposable
{
    public Guid Tenant { get; } = Guid.NewGuid();
    public Guid OtherTenant { get; } = Guid.NewGuid();
    public Guid Alice { get; } = Guid.NewGuid();
    public Guid Bob { get; } = Guid.NewGuid();
    public Guid AliceAccount { get; } = Guid.NewGuid();
    public Guid BobAccount { get; } = Guid.NewGuid();
    public Guid Treasury { get; } = Guid.NewGuid();
    public Guid OtherTenantAccount { get; } = Guid.NewGuid();
    public BankCoreDbContext Db { get; }
    public BalanceService Balances { get; }
    public LedgerService Ledger { get; }
    public HoldService Holds { get; }

    public static DbContextOptions<BankCoreDbContext> Options(string name) => new DbContextOptionsBuilder<BankCoreDbContext>()
        .UseInMemoryDatabase(name)
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
        .Options;

    public TestBank(string? name = null)
    {
        Db = new BankCoreDbContext(Options(name ?? Guid.NewGuid().ToString()));
        Balances = new BalanceService(Db);
        Ledger = new LedgerService(Db, Balances);
        Holds = new HoldService(Db);
    }

    public async Task SeedAsync()
    {
        Db.Tenants.AddRange(new Tenant { Id = Tenant, Name = "Acme Bank" }, new Tenant { Id = OtherTenant, Name = "Other Bank" });
        Db.Customers.AddRange(
            new Customer { Id = Alice, TenantId = Tenant, ExternalId = "alice", Name = "Alice" },
            new Customer { Id = Bob, TenantId = Tenant, ExternalId = "bob", Name = "Bob" });
        Db.Accounts.AddRange(
            new Account { Id = AliceAccount, TenantId = Tenant, CustomerId = Alice, Code = "ALICE-001", Name = "Alice checking", Type = AccountType.Asset },
            new Account { Id = BobAccount, TenantId = Tenant, CustomerId = Bob, Code = "BOB-001", Name = "Bob checking", Type = AccountType.Asset },
            new Account { Id = Treasury, TenantId = Tenant, Code = "TREASURY", Name = "Treasury", Type = AccountType.Liability },
            new Account { Id = OtherTenantAccount, TenantId = OtherTenant, Code = "X-001", Name = "Other", Type = AccountType.Asset });
        await Db.SaveChangesAsync();

        await Ledger.PostAsync(Tenant, "dep-1", "Salary deposit", [(AliceAccount, EntrySide.Debit, 1000m, "BRL"), (Treasury, EntrySide.Credit, 1000m, "BRL")]);
        await Ledger.PostAsync(Tenant, "pix-1", "PIX to Bob", [(BobAccount, EntrySide.Debit, 150m, "BRL"), (AliceAccount, EntrySide.Credit, 150m, "BRL")]);
        await Holds.CreateHoldAsync(Tenant, AliceAccount, "BRL", 200m, "boleto-1", DateTimeOffset.UtcNow.AddDays(3));
        Db.Payments.Add(new Payment { TenantId = Tenant, Method = PaymentMethod.Pix, Status = PaymentStatus.Settled, Reference = "pix-1", IdempotencyKey = "idem-pix-1", DebtorAccountId = AliceAccount, CreditorAccountId = BobAccount, Amount = 150m });
        Db.Payments.Add(new Payment { TenantId = Tenant, Method = PaymentMethod.Boleto, Status = PaymentStatus.Created, Reference = "boleto-1", IdempotencyKey = "idem-bol-1", DebtorAccountId = AliceAccount, CreditorAccountId = Treasury, Amount = 200m });
        await Db.SaveChangesAsync();
    }

    public void Dispose() => Db.Dispose();
}
