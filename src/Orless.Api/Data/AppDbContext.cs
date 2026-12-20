using Microsoft.EntityFrameworkCore;
using Orless.Api.Domain;

namespace Orless.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<FinancialConnection> Connections => Set<FinancialConnection>();
    public DbSet<ConsentEvent> ConsentEvents => Set<ConsentEvent>();
    public DbSet<FinancialAccount> Accounts => Set<FinancialAccount>();
    public DbSet<AccountProfile> AccountProfiles => Set<AccountProfile>();
    public DbSet<TrustedMerchant> TrustedMerchants => Set<TrustedMerchant>();
    public DbSet<FraudAlert> Alerts => Set<FraudAlert>();
    public DbSet<FraudAlertReason> AlertReasons => Set<FraudAlertReason>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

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

        modelBuilder.Entity<FinancialConnection>(e =>
        {
            e.ToTable("financial_connections");
            e.HasKey(c => c.Id);
            e.Property(c => c.ProviderCode).IsRequired().HasMaxLength(40);
            e.Property(c => c.InstitutionCode).IsRequired().HasMaxLength(60);
            e.Property(c => c.InstitutionName).IsRequired().HasMaxLength(120);
            e.Property(c => c.ExternalConsentId).IsRequired().HasMaxLength(120);
            e.Property(c => c.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(c => c.Permissions).HasMaxLength(200);
            e.Property(c => c.LastSyncStatus).HasMaxLength(40);
            e.Property(c => c.LastError).HasMaxLength(240);
            e.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(c => new { c.UserId, c.Status });
        });

        modelBuilder.Entity<ConsentEvent>(e =>
        {
            e.ToTable("consent_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).IsRequired().HasMaxLength(30);
            e.Property(x => x.Detail).HasMaxLength(240);
            e.HasOne(x => x.Connection).WithMany(c => c.Events).HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.ConnectionId);
        });

        modelBuilder.Entity<FinancialAccount>(e =>
        {
            e.ToTable("financial_accounts");
            e.HasKey(a => a.Id);
            e.Property(a => a.Name).IsRequired().HasMaxLength(80);
            e.Property(a => a.InstitutionName).IsRequired().HasMaxLength(120);
            e.Property(a => a.Last4).HasMaxLength(4);
            e.Property(a => a.ExternalAccountId).HasMaxLength(160);
            e.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
            e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Connection).WithMany(c => c.Accounts).HasForeignKey(a => a.ConnectionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => a.UserId);
        });

        modelBuilder.Entity<AccountProfile>(e =>
        {
            e.ToTable("account_profiles");
            e.HasKey(p => p.AccountId);
            e.Property(p => p.ProfileJson).IsRequired();
            e.HasOne(p => p.Account).WithOne(a => a.Profile).HasForeignKey<AccountProfile>(p => p.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrustedMerchant>(e =>
        {
            e.ToTable("trusted_merchants");
            e.HasKey(t => t.Id);
            e.Property(t => t.MerchantHash).IsRequired().HasMaxLength(64);
            e.HasOne(t => t.Account).WithMany().HasForeignKey(t => t.AccountId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(t => new { t.AccountId, t.MerchantHash }).IsUnique();
        });

        modelBuilder.Entity<FraudAlert>(e =>
        {
            e.ToTable("fraud_alerts");
            e.HasKey(a => a.Id);
            e.Property(a => a.Fingerprint).IsRequired().HasMaxLength(64);
            e.Property(a => a.MerchantLabel).IsRequired().HasMaxLength(80);
            e.Property(a => a.MerchantHash).IsRequired().HasMaxLength(64);
            e.Property(a => a.Amount).HasPrecision(18, 2);
            e.Property(a => a.Title).IsRequired().HasMaxLength(200);
            e.Property(a => a.Explanation).IsRequired().HasMaxLength(800);
            e.Property(a => a.Level).HasConversion<string>().HasMaxLength(10);
            e.Property(a => a.Classification).HasConversion<string>().HasMaxLength(12);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(16);
            e.HasOne(a => a.Account).WithMany(x => x.Alerts).HasForeignKey(a => a.AccountId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => new { a.AccountId, a.Fingerprint }).IsUnique();
            e.HasIndex(a => new { a.AccountId, a.Status });
            e.HasIndex(a => a.CreatedAt);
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

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasKey(a => a.Id);
            e.Property(a => a.Event).IsRequired().HasMaxLength(40);
            e.Property(a => a.ActorKey).HasMaxLength(64);
            e.Property(a => a.Detail).HasMaxLength(200);
            e.HasIndex(a => new { a.ActorKey, a.Event, a.CreatedAt });
            e.HasIndex(a => a.CreatedAt);
        });
    }
}
