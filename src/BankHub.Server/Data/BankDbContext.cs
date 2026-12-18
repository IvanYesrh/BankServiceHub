using BankHub.Server.Data.Entities;
using BankHub.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BankHub.Server.Data;

/// <summary>Контекст базы данных BankServiceHub (создаётся на каждый запрос).</summary>
public class BankDbContext : DbContext
{
    private static readonly ValueConverter<DateTime, DateTime> UtcConverter = new(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private static readonly ValueConverter<DateTime?, DateTime?> NullableUtcConverter = new(
        v => v.HasValue && v.Value.Kind == DateTimeKind.Local ? v.Value.ToUniversalTime() : v,
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    public BankDbContext(DbContextOptions<BankDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<Client> Clients => Set<Client>();

    public DbSet<Service> Services => Set<Service>();

    public DbSet<ClientService> ClientServices => Set<ClientService>();

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Application> Applications => Set<Application>();

    public DbSet<BankTransaction> Transactions => Set<BankTransaction>();

    public DbSet<ServiceCharge> ServiceCharges => Set<ServiceCharge>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();

    public DbSet<Payee> Payees => Set<Payee>();

    public DbSet<PaymentTemplate> PaymentTemplates => Set<PaymentTemplate>();

    /// <summary>Автоплатежи по расписанию (расширение S16i).</summary>
    public DbSet<AutoPayment> AutoPayments => Set<AutoPayment>();

    public DbSet<Card> Cards => Set<Card>();

    /// <summary>Счета банка по валютам (расширение S18).</summary>
    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(x => x.Login).IsUnique();
            e.Property(x => x.Status).HasDefaultValue(UserStatus.Active);
            e.Property(x => x.FailedAttempts).HasDefaultValue(0);
        });

        modelBuilder.Entity<Client>(e =>
        {
            e.HasIndex(x => x.Passport).IsUnique();
            e.HasIndex(x => x.Phone).IsUnique();
            e.Property(x => x.BirthDate).HasColumnType("date");
            // Новый клиент регистрируется непроверенным (S16g); демо-клиенты в DbSeeder сразу проверены
            e.Property(x => x.Verification).HasDefaultValue(ClientStatus.Pending);
            e.HasIndex(x => x.Verification);
            e.HasIndex(x => x.VerifiedByUserId);
            e.HasOne(x => x.User).WithOne(u => u.Client)
                .HasForeignKey<Client>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.VerifiedBy).WithMany()
                .HasForeignKey(x => x.VerifiedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Service>(e =>
        {
            e.ToTable("Services", t => t.HasCheckConstraint("CK_Services_MonthlyFee", "[MonthlyFee] >= 0"));
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<ClientService>(e =>
        {
            e.HasOne(x => x.Client).WithMany(c => c.ClientServices)
                .HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Service).WithMany(s => s.ClientServices)
                .HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ClientId, x.ServiceId }).IsUnique().HasFilter("[Status] = 1");
            e.HasIndex(x => new { x.Status, x.NextChargeAt });
        });

        modelBuilder.Entity<ServiceCharge>(e =>
        {
            e.ToTable("ServiceCharges", t => t.HasCheckConstraint("CK_ServiceCharges_Amount", "[Amount] >= 0"));
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.ClientServiceId, x.CreatedAt });
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.ClientService).WithMany(cs => cs.Charges)
                .HasForeignKey(x => x.ClientServiceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Transaction).WithMany()
                .HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Account>(e =>
        {
            e.ToTable("Accounts", t =>
            {
                t.HasCheckConstraint("CK_Accounts_Balance", "[Balance] >= 0");
                t.HasCheckConstraint("CK_Accounts_DailyLimit", "[DailyLimit] > 0");
            });
            e.HasIndex(x => x.Number).IsUnique();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Client).WithMany(c => c.Accounts)
                .HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Application>(e =>
        {
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasOne(x => x.Client).WithMany(c => c.Applications)
                .HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Service).WithMany(s => s.Applications)
                .HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Operator).WithMany()
                .HasForeignKey(x => x.OperatorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Payee>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Name).IsUnique();
            e.HasIndex(x => new { x.Category, x.IsActive });
            e.Property(x => x.IsActive).HasDefaultValue(true);
        });

        modelBuilder.Entity<PaymentTemplate>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            // Один шаблон на пару «поставщик + лицевой счёт»: повторный платёж обновляет сумму
            e.HasIndex(x => new { x.ClientId, x.PayeeId, x.PayerAccount }).IsUnique();
            e.HasOne(x => x.Client).WithMany(c => c.PaymentTemplates)
                .HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Payee).WithMany(p => p.Templates)
                .HasForeignKey(x => x.PayeeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AutoPayment>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            // Один автоплатёж на пару «поставщик + лицевой счёт»: клиент настраивает периодичность, а не дубли
            e.HasIndex(x => new { x.ClientId, x.PayeeId, x.PayerAccount }).IsUnique();
            // Выборка планировщиком: включённые автоплатежи, у которых наступил срок
            e.HasIndex(x => new { x.IsActive, x.NextRunAt });
            e.HasOne(x => x.Client).WithMany(c => c.AutoPayments)
                .HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Account).WithMany()
                .HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Payee).WithMany(p => p.AutoPayments)
                .HasForeignKey(x => x.PayeeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Card>(e =>
        {
            // Номер карты уникален: генератор проверяет его перед вставкой
            e.HasIndex(x => x.Number).IsUnique();
            // Список карт клиента и поиск действующей карты по счёту
            e.HasIndex(x => new { x.ClientId, x.CreatedAt });
            e.HasIndex(x => new { x.AccountId, x.Status });
            e.Property(x => x.Status).HasDefaultValue(CardStatus.Active);
            e.HasOne(x => x.Client).WithMany(c => c.Cards)
                .HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Account).WithMany()
                .HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BankTransaction>(e =>
        {
            e.ToTable("Transactions", t => t.HasCheckConstraint("CK_Transactions_Amount", "[Amount] > 0"));
            e.HasIndex(x => new { x.FromAccountId, x.CreatedAt });
            e.HasIndex(x => new { x.ToAccountId, x.CreatedAt });
            e.HasOne(x => x.FromAccount).WithMany(a => a.OutgoingTransactions)
                .HasForeignKey(x => x.FromAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToAccount).WithMany(a => a.IncomingTransactions)
                .HasForeignKey(x => x.ToAccountId).OnDelete(DeleteBehavior.Restrict);
            // Счёт банка как источник пополнения и как получатель комиссии или платы за сервис (S18)
            e.HasIndex(x => new { x.FromBankAccountId, x.CreatedAt });
            e.HasIndex(x => new { x.ToBankAccountId, x.CreatedAt });
            e.HasOne(x => x.FromBankAccount).WithMany(a => a.OutgoingTransactions)
                .HasForeignKey(x => x.FromBankAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToBankAccount).WithMany(a => a.IncomingTransactions)
                .HasForeignKey(x => x.ToBankAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.InitiatedByUser).WithMany()
                .HasForeignKey(x => x.InitiatedByUserId).OnDelete(DeleteBehavior.Restrict);
            // Платёж в пользу поставщика: получателя-счёта нет, есть поставщик и лицевой счёт (S16h)
            e.HasOne(x => x.Payee).WithMany()
                .HasForeignKey(x => x.PayeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.PayeeId, x.CreatedAt });
            // Идемпотентность (S17): один ключ запроса — одна операция клиента; NULL-ключи в индекс не входят
            e.HasIndex(x => new { x.InitiatedByUserId, x.RequestKey }).IsUnique().HasFilter("[RequestKey] IS NOT NULL");
        });

        modelBuilder.Entity<Notification>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.IsRead });
            // Журнал «СМС-центра» выбирает записи по каналу и дате (расширение S16d)
            e.HasIndex(x => new { x.UserId, x.Channel, x.CreatedAt });
            e.Property(x => x.IsRead).HasDefaultValue(false);
            e.Property(x => x.Channel).HasDefaultValue(NotificationChannel.InApp);
            e.HasOne(x => x.User).WithMany(u => u.Notifications)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OtpCode>(e =>
        {
            e.ToTable("OtpCodes", t => t.HasCheckConstraint("CK_OtpCodes_Attempts", "[Attempts] >= 0"));
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Attempts).HasDefaultValue(0);
            e.Property(x => x.IsUsed).HasDefaultValue(false);
            // Действующий код ищется по пользователю и признаку использования, журнал — по дате
            e.HasIndex(x => new { x.UserId, x.IsUsed });
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<BankAccount>(e =>
        {
            // Один счёт банка на валюту; номер, как и у счёта клиента, уникален
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Currency).IsUnique();
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        ApplyUtcDates(modelBuilder);
    }

    /// <summary>Даты из БД читаются с Kind=Utc.</summary>
    private static void ApplyUtcDates(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime))
                {
                    property.SetValueConverter(UtcConverter);
                }
                else if (property.ClrType == typeof(DateTime?))
                {
                    property.SetValueConverter(NullableUtcConverter);
                }
            }
        }
    }
}
