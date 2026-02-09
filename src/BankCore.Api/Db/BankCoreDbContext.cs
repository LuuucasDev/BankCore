using BankCore.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Db;

public class BankCoreDbContext : DbContext
{
	public BankCoreDbContext(DbContextOptions<BankCoreDbContext> options) : base(options) { }

	public DbSet<Tenant> Tenants => Set<Tenant>();
	public DbSet<Customer> Customers => Set<Customer>();
	public DbSet<Account> Accounts => Set<Account>();
	public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();
	public DbSet<Transaction> Transactions => Set<Transaction>();
	public DbSet<Entry> Entries => Set<Entry>();
	public DbSet<Balance> Balances => Set<Balance>();
	public DbSet<Hold> Holds => Set<Hold>();
	public DbSet<Payment> Payments => Set<Payment>();
	public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();

	protected override void OnModelCreating(ModelBuilder b)
	{
		// Tenant
		b.Entity<Tenant>().HasIndex(x => x.Name).IsUnique();

		// Customer
		b.Entity<Customer>().HasIndex(x => new { x.TenantId, x.ExternalId }).IsUnique();

		// Account
		b.Entity<Account>().HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
		b.Entity<Account>().HasIndex(x => new { x.TenantId, x.Currency });

		// IdempotencyKey
		b.Entity<IdempotencyKey>().HasIndex(x => new { x.TenantId, x.Scope, x.Key }).IsUnique();

		// Transaction
		b.Entity<Transaction>().HasIndex(x => new { x.TenantId, x.Reference });

		// Entry
		b.Entity<Entry>().HasIndex(x => new { x.TenantId, x.TxId });
		b.Entity<Entry>().HasIndex(x => new { x.TenantId, x.AccountId });

		// Balance
		b.Entity<Balance>().HasIndex(x => new { x.TenantId, x.AccountId, x.Currency }).IsUnique();

		// Hold
		b.Entity<Hold>().HasIndex(x => new { x.TenantId, x.Reference });

		// Payment
		b.Entity<Payment>().HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
		b.Entity<Payment>().HasIndex(x => new { x.TenantId, x.Reference });

		// Outbox
		b.Entity<OutboxEvent>().HasIndex(x => new { x.TenantId, x.Status });
		b.Entity<OutboxEvent>().HasIndex(x => x.LockedUntil);

		// precisão de dinheiro
		b.Entity<Entry>().Property(x => x.Amount).HasPrecision(18, 2);
		b.Entity<Balance>().Property(x => x.LedgerAmount).HasPrecision(18, 2);
		b.Entity<Balance>().Property(x => x.ReservedAmount).HasPrecision(18, 2);
		b.Entity<Hold>().Property(x => x.Amount).HasPrecision(18, 2);
		b.Entity<Payment>().Property(x => x.Amount).HasPrecision(18, 2);

		base.OnModelCreating(b);
	}
}