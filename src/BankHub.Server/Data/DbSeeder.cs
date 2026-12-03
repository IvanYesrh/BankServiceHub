using BankHub.Server.Data.Entities;
using BankHub.Server.Services;
using BankHub.Shared;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data;

/// <summary>Заполнение пустой БД демонстрационными данными (п. 5.2 ТЗ).</summary>
public static class DbSeeder
{
    /// <summary>Добавляет демо-данные, если таблица Users пуста; одним вызовом SaveChanges (одна транзакция).</summary>
    public static async Task SeedAsync(BankDbContext db)
    {
        if (await db.Users.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;

        var admin = NewUser("admin", "Admin123!", Role.Administrator, "Администратор Системы", now.AddDays(-60));
        var oper = NewUser("operator", "Operator123!", Role.Operator, "Петрова Анна Сергеевна", now.AddDays(-60));
        var oper2 = NewUser("operator2", "Operator123!", Role.Operator, "Кузнецов Алексей Викторович", now.AddDays(-60));
        var ivanovUser = NewUser("ivanov", "Client123!", Role.Customer, "Иванов Иван Иванович", now.AddDays(-20));
        var sidorovaUser = NewUser("sidorova", "Client123!", Role.Customer, "Сидорова Мария Петровна", now.AddDays(-20));

        var ivanov = new Client
        {
            User = ivanovUser,
            Passport = "MP1234567",
            BirthDate = new DateTime(1995, 5, 14, 0, 0, 0, DateTimeKind.Utc),
            Phone = "+375291234567",
            Email = "ivanov@example.by",
            Address = "г. Минск, ул. Ленина, 10-25",
            CreatedAt = now.AddDays(-20),
            Verification = ClientStatus.Verified,
            VerifiedAt = now.AddDays(-20),
            VerifiedBy = oper
        };
        var sidorova = new Client
        {
            User = sidorovaUser,
            Passport = "KH7654321",
            BirthDate = new DateTime(1999, 11, 2, 0, 0, 0, DateTimeKind.Utc),
            Phone = "+375339876543",
            Email = "sidorova@example.by",
            Address = null,
            CreatedAt = now.AddDays(-20),
            Verification = ClientStatus.Verified,
            VerifiedAt = now.AddDays(-20),
            VerifiedBy = oper
        };

        var ivanovByn = NewAccount(ivanov, "BY11BSHB1000000000000001", "BYN", 2500.00m, 5000m, now.AddDays(-20));
        var ivanovUsd = NewAccount(ivanov, "BY12BSHB1000000000000002", "USD", 300.00m, 2000m, now.AddDays(-20));
        var sidorovaByn = NewAccount(sidorova, "BY13BSHB1000000000000003", "BYN", 1200.50m, 5000m, now.AddDays(-20));

        var services = NewServices(now.AddDays(-60));

        // ivanov: два бесплатных сервиса и один платный — чтобы S16b (ежемесячные начисления) было видно сразу.
        // Плата за «Автоплатежи» считается уже списанной 5 дней назад; следующее начисление — по Billing:PeriodDays (30)
        var connections = new[]
        {
            new ClientService { Client = ivanov, Service = services[0], Status = ClientServiceStatus.Active, ConnectedAt = now.AddDays(-19) },
            new ClientService { Client = ivanov, Service = services[1], Status = ClientServiceStatus.Active, ConnectedAt = now.AddDays(-19) },
            new ClientService
            {
                Client = ivanov,
                Service = services[4],
                Status = ClientServiceStatus.Active,
                ConnectedAt = now.AddDays(-5),
                LastChargedAt = now.AddDays(-5),
                NextChargeAt = now.AddDays(25)
            }
        };

        var applications = new[]
        {
            new Application
            {
                Client = sidorova,
                Type = ApplicationType.ConnectService,
                Service = services[2],
                ClientComment = "Хочу получать SMS по операциям",
                Status = ApplicationStatus.New,
                CreatedAt = now.AddDays(-1),
                UpdatedAt = now.AddDays(-1)
            },
            new Application
            {
                Client = ivanov,
                Type = ApplicationType.ConnectService,
                Service = services[0],
                Status = ApplicationStatus.Approved,
                Operator = oper,
                OperatorComment = "Одобрено",
                CreatedAt = now.AddDays(-19).AddHours(-1),
                UpdatedAt = now.AddDays(-19),
                DecidedAt = now.AddDays(-19)
            }
        };

        var transactions = new[]
        {
            new BankTransaction
            {
                Type = TransactionType.Deposit,
                ToAccount = ivanovByn,
                Amount = 500.00m,
                Currency = "BYN",
                Purpose = "Пополнение счёта",
                Status = TransactionStatus.Success,
                ToBalanceAfter = 2600.00m,
                InitiatedByUser = oper,
                CreatedAt = now.AddDays(-2)
            },
            new BankTransaction
            {
                Type = TransactionType.Transfer,
                FromAccount = ivanovByn,
                ToAccount = sidorovaByn,
                Amount = 100.00m,
                Currency = "BYN",
                Purpose = "Возврат долга",
                Status = TransactionStatus.Success,
                FromBalanceAfter = 2500.00m,
                ToBalanceAfter = 1200.50m,
                InitiatedByUser = ivanovUser,
                CreatedAt = now.AddDays(-2)
            }
        };

        // Справочник поставщиков услуг для платежей (S16h): имитация ЕРИП — код услуги, название, категория
        var payees = new[]
        {
            NewPayee("101", "Минскводоканал", Constants.PayeeCategories[0],
                "Холодное водоснабжение и водоотведение по лицевому счёту", now.AddDays(-60)),
            NewPayee("102", "Минскэнерго", Constants.PayeeCategories[0],
                "Электроэнергия по лицевому счёту абонента", now.AddDays(-60)),
            NewPayee("201", "А1", Constants.PayeeCategories[1],
                "Мобильная связь и домашний интернет по номеру договора", now.AddDays(-60)),
            NewPayee("202", "Белтелеком", Constants.PayeeCategories[1],
                "Городской телефон, интернет byfly и телевидение", now.AddDays(-60)),
            NewPayee("301", "Минсктранс", Constants.PayeeCategories[2],
                "Пополнение транспортной карты по её номеру", now.AddDays(-60)),
            NewPayee("401", "БНТУ", Constants.PayeeCategories[3],
                "Оплата обучения по номеру студенческого билета", now.AddDays(-60)),
            NewPayee("901", "Белгосстрах", Constants.PayeeCategories[4],
                "Страховые взносы по номеру договора", now.AddDays(-60)),
            NewPayee("902", "Белпочта", Constants.PayeeCategories[4],
                "Подписка на периодические издания по индексу издания", now.AddDays(-60))
        };

        // Шаблоны платежей демо-клиентов: поставщик и лицевой счёт уже заполнены (S16h)
        var templates = new[]
        {
            NewTemplate(ivanov, payees[0], "8450012345", 25.60m, now.AddDays(-10)),
            NewTemplate(ivanov, payees[2], "+375291234567", 30.00m, now.AddDays(-8)),
            NewTemplate(sidorova, payees[1], "70123456", 54.30m, now.AddDays(-6))
        };

        // Автоплатежи демо-клиентов (S16i): сроки в будущем, чтобы первый прогон планировщика не списывал деньги
        var autoPayments = new[]
        {
            NewAutoPayment(ivanov, ivanovByn, payees[0], "8450012345", 25.60m, 30, now.AddDays(12), now.AddDays(-10)),
            NewAutoPayment(sidorova, sidorovaByn, payees[1], "70123456", 54.30m, 30, now.AddDays(3), now.AddDays(-6))
        };

        // Виртуальные карты демо-клиентов (S16j): срок действия — до конца месяца через три года
        var cards = new[]
        {
            NewCard(ivanov, ivanovByn, "4276123456789014", "IVAN IVANOV", now.AddDays(-200)),
            NewCard(sidorova, sidorovaByn, "4276987654321097", "ANNA SIDOROVA", now.AddDays(-120))
        };

        var notifications = new[]
        {
            NewNotification(ivanovUser, NotificationType.System, "Добро пожаловать в BankServiceHub!",
                "Спасибо, что выбрали наш банк. Здесь вы управляете счетами и сервисами.", true, now.AddDays(-20)),
            NewNotification(ivanovUser, NotificationType.Deposit, "Пополнение счёта",
                "Счёт BY11BSHB1000000000000001 пополнен на 500,00 BYN.", false, now.AddDays(-2)),
            NewNotification(sidorovaUser, NotificationType.System, "Добро пожаловать в BankServiceHub!",
                "Спасибо, что выбрали наш банк. Здесь вы управляете счетами и сервисами.", true, now.AddDays(-20)),
            NewNotification(sidorovaUser, NotificationType.TransferIn, "Поступление средств",
                "Поступление 100,00 BYN от Иванов И.И.", false, now.AddDays(-2))
        };

        db.AddRange(admin, oper, oper2, ivanov, sidorova, ivanovByn, ivanovUsd, sidorovaByn);
        db.AddRange(services);
        db.AddRange(connections);
        db.AddRange(applications);
        db.AddRange(transactions);
        db.AddRange(payees);
        db.AddRange(templates);
        db.AddRange(autoPayments);
        db.AddRange(cards);
        db.AddRange(notifications);

        await db.SaveChangesAsync();
    }

    private static User NewUser(string login, string password, Role role, string fullName, DateTime createdAt) => new()
    {
        Login = login,
        PasswordHash = PasswordHasher.Hash(password),
        Role = role,
        Status = UserStatus.Active,
        FullName = fullName,
        CreatedAt = createdAt
    };

    private static Account NewAccount(Client client, string number, string currency, decimal balance, decimal limit, DateTime openedAt) => new()
    {
        Client = client,
        Number = number,
        Currency = currency,
        Balance = balance,
        DailyLimit = limit,
        OpenedAt = openedAt
    };

    private static Notification NewNotification(User user, NotificationType type, string title, string message, bool isRead, DateTime createdAt) => new()
    {
        User = user,
        Type = type,
        Title = title,
        Message = message,
        IsRead = isRead,
        CreatedAt = createdAt
    };

    private static Service[] NewServices(DateTime createdAt) =>
    [
        NewService("Интернет-банкинг", "Основные", 0m, true, createdAt,
            "Доступ к счетам, переводам и заявкам через клиентское приложение в любое время.",
            "Наличие действующего счёта"),
        NewService("Мобильный банкинг", "Основные", 0m, true, createdAt,
            "Управление счетами и переводы со смартфона без визита в банк.",
            "Наличие действующего счёта и номера телефона"),
        NewService("SMS-информирование", "Информирование", 2.50m, true, createdAt,
            "SMS-сообщения о каждом движении средств по вашим счетам.",
            "Номер телефона белорусского оператора"),
        NewService("Электронные выписки", "Информирование", 0m, true, createdAt,
            "Выписки по счетам на электронную почту раз в месяц.",
            "Указанный email в профиле"),
        NewService("Автоплатежи", "Платежи", 1.00m, true, createdAt,
            "Справочная запись о регулярных платежах по расписанию (в учебной версии не исполняется).",
            "Наличие действующего счёта"),
        NewService("Виртуальная карта", "Карты", 3.00m, true, createdAt,
            "Цифровая карта для оплаты в интернете без выпуска пластикового носителя.",
            "Наличие счёта в BYN"),
        NewService("Push-уведомления", "Информирование", 0m, true, createdAt,
            "Мгновенные уведомления о событиях по счетам и заявкам.",
            "Подключённый мобильный банкинг"),
        NewService("Премиум-поддержка 24/7", "Поддержка", 10.00m, false, createdAt,
            "Персональный менеджер и круглосуточная линия поддержки для клиентов банка.",
            "Отсутствие просроченной задолженности")
    ];

    private static Payee NewPayee(string code, string name, string category, string description, DateTime createdAt) => new()
    {
        Code = code,
        Name = name,
        Category = category,
        Description = description,
        IsActive = true,
        CreatedAt = createdAt
    };

    private static Card NewCard(Client client, Account account, string number, string holder, DateTime createdAt) => new()
    {
        Client = client,
        Account = account,
        Number = number,
        HolderName = holder,
        ExpiresAt = new DateTime(createdAt.Year + 3, createdAt.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1).AddDays(-1),
        Status = CardStatus.Active,
        CreatedAt = createdAt
    };

    private static PaymentTemplate NewTemplate(Client client, Payee payee, string payerAccount, decimal amount, DateTime createdAt) => new()
    {
        Client = client,
        Payee = payee,
        PayerAccount = payerAccount,
        Amount = amount,
        CreatedAt = createdAt,
        UpdatedAt = createdAt
    };

    private static AutoPayment NewAutoPayment(Client client, Account account, Payee payee, string payerAccount,
        decimal amount, int periodDays, DateTime nextRunAt, DateTime createdAt) => new()
    {
        Client = client,
        Account = account,
        Payee = payee,
        PayerAccount = payerAccount,
        Amount = amount,
        PeriodDays = periodDays,
        NextRunAt = nextRunAt,
        IsActive = true,
        CreatedAt = createdAt
    };

    private static Service NewService(string name, string category, decimal fee, bool isActive, DateTime createdAt,
        string description, string requirements) => new()
    {
        Name = name,
        Category = category,
        MonthlyFee = fee,
        IsActive = isActive,
        Description = description,
        Requirements = requirements,
        CreatedAt = createdAt,
        UpdatedAt = createdAt
    };
}
