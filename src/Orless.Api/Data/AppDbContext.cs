using Microsoft.EntityFrameworkCore;
using Orless.Api.Domain;

namespace Orless.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<FinancialAccount> Accounts => Set<FinancialAccount>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<FraudAlert> Alerts => Set<FraudAlert>();
    public DbSet<FraudAlertReason> AlertReasons => Set<FraudAlertReason>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(u => u.Id);
            e.Property(u => u.Name).IsRequired().HasMaxLength(120);
            e.Property(u => u.Email).IsRequired().HasMaxLength(254);
            e.Property(u => u.PasswordHash).IsRequired().HasMaxLength(100);
            e.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<FinancialAccount>(e =>
        {
            e.ToTable("financial_accounts");
            e.HasKey(a => a.Id);
            e.Property(a => a.Name).IsRequired().HasMaxLength(80);
            e.Property(a => a.InstitutionName).IsRequired().HasMaxLength(80);
            e.Property(a => a.Last4).HasMaxLength(4);
            e.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
            e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => a.UserId);
        });

        modelBuilder.Entity<Transaction>(e =>
        {
            e.ToTable("transactions");
            e.HasKey(t => t.Id);
            e.Property(t => t.Description).IsRequired().HasMaxLength(200);
            e.Property(t => t.Amount).HasPrecision(18, 2);
            e.Property(t => t.DedupKey).IsRequired().HasMaxLength(64);
            e.HasOne(t => t.Account).WithMany(a => a.Transactions).HasForeignKey(t => t.AccountId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(t => new { t.AccountId, t.DedupKey }).IsUnique();
            e.HasIndex(t => new { t.AccountId, t.OccurredAt });
        });

        modelBuilder.Entity<FraudAlert>(e =>
        {
            e.ToTable("fraud_alerts");
            e.HasKey(a => a.Id);
            e.Property(a => a.Title).IsRequired().HasMaxLength(200);
            e.Property(a => a.Level).HasConversion<string>().HasMaxLength(10);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(12);
            e.HasOne(a => a.Account).WithMany().HasForeignKey(a => a.AccountId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Transaction).WithMany().HasForeignKey(a => a.TransactionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => new { a.AccountId, a.TransactionId }).IsUnique();
            e.HasIndex(a => new { a.AccountId, a.Status });
        });

        modelBuilder.Entity<FraudAlertReason>(e =>
        {
            e.ToTable("fraud_alert_reasons");
            e.HasKey(r => r.Id);
            e.Property(r => r.RuleCode).IsRequired().HasMaxLength(40);
            e.Property(r => r.Message).IsRequired().HasMaxLength(400);
            e.HasOne(r => r.Alert).WithMany(a => a.Reasons).HasForeignKey(r => r.AlertId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(r => r.AlertId);
        });
    }
}
