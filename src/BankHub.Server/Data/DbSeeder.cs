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

        // Остатки согласованы с демо-операциями ниже: 2602 − 4 (плата за сервисы) + 500 − 100 − 1 = 2997,00
        var ivanovByn = NewAccount(ivanov, "BY11BSHB1000000000000001", "BYN", 2997.00m, 5000m, now.AddDays(-20));
        var ivanovUsd = NewAccount(ivanov, "BY12BSHB1000000000000002", "USD", 300.00m, 2000m, now.AddDays(-20));

        // Сидорова: 1204,50 − 4 (плата за сервисы) + 100 (перевод от Иванова) = 1300,50
        var sidorovaByn = NewAccount(sidorova, "BY13BSHB1000000000000003", "BYN", 1300.50m, 5000m, now.AddDays(-20));

        // Счета банка (расширение S18): собственные средства, из которых пополняются счета клиентов и на которые
        // поступают комиссии и плата за сервисы. Начальный остаток — уставный капитал; овердрафт разрешён.
        // Остаток счёта банка в BYN по операциям ниже: 1 000 000 − 2602 − 1204,50 + 3 + 1 + 1 + 3 − 500 + 1 = 995 702,50
        var bankByn = NewBankAccount("BY00BSHB0000000000000001", "BYN", 1_000_000m, now.AddDays(-60));
        var bankUsd = NewBankAccount("BY00BSHB0000000000000002", "USD", 100_000m, now.AddDays(-60));
        var bankEur = NewBankAccount("BY00BSHB0000000000000003", "EUR", 100_000m, now.AddDays(-60));

        var services = NewServices(now.AddDays(-60));

        // Подключения демо-клиентов (S17): у обоих базовый «Интернет-банкинг» и «Push-уведомления»,
        // у Иванова дополнительно «Электронные выписки». Платные сервисы подключены со списанной платой
        // за первый месяц, поэтому отчёт «Доходы от услуг» и аналитика сразу показывают цифры.
        var ivanovAutoPay = NewConnection(ivanov, services[3], now.AddDays(-5));
        var ivanovCard = NewConnection(ivanov, services[4], now.AddDays(-5));
        var sidorovaCard = NewConnection(sidorova, services[4], now.AddDays(-6));
        var sidorovaAutoPay = NewConnection(sidorova, services[3], now.AddDays(-6));
        var connections = new[]
        {
            NewConnection(ivanov, services[0], now.AddDays(-19)),
            NewConnection(ivanov, services[5], now.AddDays(-19)),
            NewConnection(ivanov, services[2], now.AddDays(-19)),
            ivanovAutoPay,
            ivanovCard,
            NewConnection(sidorova, services[0], now.AddDays(-19)),
            NewConnection(sidorova, services[5], now.AddDays(-19)),
            sidorovaCard,
            sidorovaAutoPay
        };

        var applications = new[]
        {
            new Application
            {
                Client = sidorova,
                Type = ApplicationType.ConnectService,
                Service = services[1],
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

        // Плата за первый месяц по платным сервисам: операция ServiceFee и начисление ServiceCharge.
        // Плата зачисляется на счёт банка (S18); остаток счёта банка указан на момент операции
        var feeAutoPay = NewFee(ivanovByn, bankByn, 996_198.50m, ivanovUser, services[3], 1.00m, 2601.00m, now.AddDays(-5));
        var feeCard = NewFee(ivanovByn, bankByn, 996_201.50m, ivanovUser, services[4], 3.00m, 2598.00m, now.AddDays(-5));
        var sidorovaFeeCard = NewFee(sidorovaByn, bankByn, 996_196.50m, sidorovaUser, services[4], 3.00m, 1201.50m, now.AddDays(-6));
        var sidorovaFeeAutoPay = NewFee(sidorovaByn, bankByn, 996_197.50m, sidorovaUser, services[3], 1.00m, 1200.50m, now.AddDays(-6));

        var transactions = new[]
        {
            // Открытие счетов: остатки клиентов появляются переводом со счёта банка (S18)
            NewOpening(bankByn, 997_398.00m, ivanovByn, 2602.00m, oper, now.AddDays(-20)),
            NewOpening(bankByn, 996_193.50m, sidorovaByn, 1204.50m, oper, now.AddDays(-20)),
            NewOpening(bankUsd, 99_700.00m, ivanovUsd, 300.00m, oper, now.AddDays(-20)),
            feeAutoPay,
            feeCard,
            sidorovaFeeCard,
            sidorovaFeeAutoPay,
            new BankTransaction
            {
                Type = TransactionType.Deposit,
                FromBankAccount = bankByn,
                ToAccount = ivanovByn,
                Amount = 500.00m,
                Currency = "BYN",
                Purpose = "Пополнение счёта",
                Status = TransactionStatus.Success,
                FromBalanceAfter = 995_701.50m,
                ToBalanceAfter = 3098.00m,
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
                FromBalanceAfter = 2998.00m,
                ToBalanceAfter = 1300.50m,
                InitiatedByUser = ivanovUser,
                CreatedAt = now.AddDays(-2)
            },
            // Комиссия 1 % за перевод другому клиенту — отдельная операция, как в TransferService;
            // с расширения S18 она зачисляется на счёт банка
            new BankTransaction
            {
                Type = TransactionType.Commission,
                FromAccount = ivanovByn,
                ToBankAccount = bankByn,
                Amount = 1.00m,
                Currency = "BYN",
                Purpose = "Комиссия за перевод 100,00 BYN",
                Status = TransactionStatus.Success,
                FromBalanceAfter = 2997.00m,
                ToBalanceAfter = 995_702.50m,
                InitiatedByUser = ivanovUser,
                CreatedAt = now.AddDays(-2)
            }
        };

        var charges = new[]
        {
            NewCharge(ivanovAutoPay, feeAutoPay, 1.00m, now.AddDays(-5)),
            NewCharge(ivanovCard, feeCard, 3.00m, now.AddDays(-5)),
            NewCharge(sidorovaCard, sidorovaFeeCard, 3.00m, now.AddDays(-6)),
            NewCharge(sidorovaAutoPay, sidorovaFeeAutoPay, 1.00m, now.AddDays(-6))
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
            NewCard(ivanov, ivanovByn, "4276123456789014", "ИВАНОВ ИВАН ИВАНОВИЧ", now.AddDays(-200)),
            NewCard(sidorova, sidorovaByn, "4276987654321097", "СИДОРОВА МАРИЯ ПЕТРОВНА", now.AddDays(-120))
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
        db.AddRange(bankByn, bankUsd, bankEur);
        db.AddRange(services);
        db.AddRange(connections);
        db.AddRange(applications);
        db.AddRange(transactions);
        db.AddRange(charges);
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

    // Каталог сервисов (S17): у каждого сервиса есть проверяемый эффект — см. ServiceNames
    private static Service[] NewServices(DateTime createdAt) =>
    [
        NewService("Интернет-банкинг", "Основные", 0m, true, createdAt,
            "Базовый сервис: доступ к счетам, переводам, платежам и заявкам через клиентское приложение. "
            + "Подключается автоматически при регистрации.",
            "Наличие действующего счёта"),
        NewService("SMS-информирование", "Информирование", 2.50m, true, createdAt,
            "SMS-сообщения о каждом движении средств по счетам: записи видны в журнале «СМС-центр».",
            "Номер телефона белорусского оператора"),
        NewService("Электронные выписки", "Информирование", 0m, true, createdAt,
            "Выгрузка выписки по счёту за выбранный период в файл CSV или HTML.",
            "Указанный email в профиле"),
        NewService("Автоплатежи", "Платежи", 1.00m, true, createdAt,
            "Регулярные платежи поставщикам услуг по расписанию: сервер сам списывает сумму каждые 7, 14 или 30 дней.",
            "Наличие счёта в BYN"),
        NewService("Виртуальная карта", "Карты", 3.00m, true, createdAt,
            "Цифровая карта для оплаты в интернете: выпуск к счёту, оплата поставщикам и блокировка в приложении.",
            "Наличие счёта в BYN"),
        NewService("Push-уведомления", "Информирование", 0m, true, createdAt,
            "Мгновенные уведомления о событиях по счетам и заявкам прямо во время работы в приложении.",
            "Наличие действующего счёта"),
        NewService("Премиум-поддержка 24/7", "Поддержка", 10.00m, true, createdAt,
            "Персональный менеджер и приоритетное рассмотрение заявок: заявки клиента оператор видит первыми.",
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

    // Подключение сервиса: у платного сразу отмечается списанная плата за первый месяц
    private static ClientService NewConnection(Client client, Service service, DateTime connectedAt) => new()
    {
        Client = client,
        Service = service,
        Status = ClientServiceStatus.Active,
        ConnectedAt = connectedAt,
        LastChargedAt = service.MonthlyFee > 0m ? connectedAt : null,
        NextChargeAt = service.MonthlyFee > 0m ? connectedAt.AddDays(30) : null
    };

    // Счёт банка в одной валюте: начальный остаток — собственные средства банка (расширение S18)
    private static BankAccount NewBankAccount(string number, string currency, decimal balance, DateTime openedAt) => new()
    {
        Number = number,
        Currency = currency,
        Balance = balance,
        OpenedAt = openedAt
    };

    // Открытие счёта клиента: сумма переводится со счёта банка (расширение S18)
    private static BankTransaction NewOpening(BankAccount bank, decimal bankBalanceAfter, Account account, decimal amount,
        User initiator, DateTime createdAt) => new()
    {
        Type = TransactionType.Deposit,
        FromBankAccount = bank,
        ToAccount = account,
        Amount = amount,
        Currency = account.Currency,
        Purpose = "Открытие счёта",
        Status = TransactionStatus.Success,
        FromBalanceAfter = bankBalanceAfter,
        ToBalanceAfter = amount,
        InitiatedByUser = initiator,
        CreatedAt = createdAt
    };

    // Плата за первый месяц: операция по счёту клиента с зачислением на счёт банка (расширение S18)
    private static BankTransaction NewFee(Account account, BankAccount bank, decimal bankBalanceAfter, User initiator,
        Service service, decimal amount, decimal balanceAfter, DateTime createdAt) => new()
    {
        Type = TransactionType.ServiceFee,
        FromAccount = account,
        ToBankAccount = bank,
        Amount = amount,
        Currency = account.Currency,
        Purpose = $"Плата за подключение сервиса «{service.Name}» (первый месяц)",
        Status = TransactionStatus.Success,
        FromBalanceAfter = balanceAfter,
        ToBalanceAfter = bankBalanceAfter,
        InitiatedByUser = initiator,
        CreatedAt = createdAt
    };

    // Начисление за сервис: по нему отчёт «Доходы от услуг» и аналитика считают доход банка
    private static ServiceCharge NewCharge(ClientService connection, BankTransaction transaction, decimal amount,
        DateTime createdAt) => new()
    {
        ClientService = connection,
        Transaction = transaction,
        Amount = amount,
        Currency = "BYN",
        PeriodStart = createdAt,
        PeriodEnd = createdAt.AddDays(30),
        Status = ServiceChargeStatus.Paid,
        CreatedAt = createdAt
    };

    /// <summary>CVV демонстрационных карт: одинаковый для обеих карт сидера, чтобы оплату можно было показать на защите.</summary>
    private const string DemoCardCvv = "123";

    private static Card NewCard(Client client, Account account, string number, string holder, DateTime createdAt) => new()
    {
        Client = client,
        Account = account,
        Number = number,
        HolderName = holder,
        ExpiresAt = new DateTime(createdAt.Year + 3, createdAt.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1).AddDays(-1),
        Status = CardStatus.Active,
        // CVV демо-карт — 123: как и у выпущенных карт, на сервере хранится только PBKDF2-хеш (S17)
        CvvHash = PasswordHasher.Hash(DemoCardCvv),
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
