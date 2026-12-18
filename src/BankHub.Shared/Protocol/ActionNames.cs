namespace BankHub.Shared.Protocol;

/// <summary>Имена действий протокола (поле action кадра-запроса). Всего 60 действий.</summary>
public static class ActionNames
{
    public const string SysPing = "sys.ping";

    public const string AuthLogin = "auth.login";
    public const string AuthRegister = "auth.register";
    public const string AuthLogout = "auth.logout";
    public const string AuthChangePassword = "auth.changePassword";

    public const string ProfileGet = "profile.get";
    public const string ProfileUpdate = "profile.update";

    public const string AccountsMy = "accounts.my";
    public const string AccountsTransactions = "accounts.transactions";
    public const string AccountsStatement = "accounts.statement";
    public const string AccountsDeposit = "accounts.deposit";
    public const string AccountsSetLimit = "accounts.setLimit";

    public const string TransfersExecute = "transfers.execute";

    public const string ServicesList = "services.list";
    public const string ServicesMy = "services.my";
    public const string ServicesDisconnect = "services.disconnect";
    public const string ServicesSave = "services.save";

    public const string ApplicationsCreate = "applications.create";
    public const string ApplicationsMy = "applications.my";
    public const string ApplicationsQueue = "applications.queue";
    public const string ApplicationsGet = "applications.get";
    public const string ApplicationsTakeInReview = "applications.takeInReview";
    public const string ApplicationsDecide = "applications.decide";

    /// <summary>Вернуть заявку из работы в очередь (оператор, расширение S17).</summary>
    public const string ApplicationsRelease = "applications.release";

    /// <summary>Отменить свою заявку, пока она не взята в работу (клиент, расширение S17).</summary>
    public const string ApplicationsCancel = "applications.cancel";

    public const string ClientsSearch = "clients.search";
    public const string ClientsGet = "clients.get";
    public const string ClientsSetBlocked = "clients.setBlocked";

    /// <summary>Проверка клиента оператором: операции по счетам разрешаются (расширение S16g).</summary>
    public const string ClientsVerify = "clients.verify";

    /// <summary>Справочник поставщиков услуг с поиском и фильтром по категории (расширение S16h).</summary>
    public const string PaymentsPayees = "payments.payees";

    /// <summary>Платёж в пользу поставщика услуг: списание с BYN-счёта клиента (расширение S16h).</summary>
    public const string PaymentsExecute = "payments.execute";

    /// <summary>Шаблоны платежей клиента (расширение S16h).</summary>
    public const string PaymentsTemplates = "payments.templates";

    /// <summary>Удаление шаблона платежа (расширение S16h).</summary>
    public const string PaymentsTemplateDelete = "payments.templateDelete";

    /// <summary>Автоплатежи клиента по расписанию (расширение S16i).</summary>
    public const string PaymentsSchedules = "payments.schedules";

    /// <summary>Создание или изменение автоплатежа: период и активность (расширение S16i).</summary>
    public const string PaymentsScheduleSave = "payments.scheduleSave";

    /// <summary>Удаление автоплатежа (расширение S16i).</summary>
    public const string PaymentsScheduleDelete = "payments.scheduleDelete";

    /// <summary>Виртуальные карты клиента (расширение S16j).</summary>
    public const string CardsMy = "cards.my";

    /// <summary>Выпуск виртуальной карты на счёт клиента (расширение S16j).</summary>
    public const string CardsIssue = "cards.issue";

    /// <summary>Блокировка или разблокировка виртуальной карты (расширение S16j).</summary>
    public const string CardsSetBlocked = "cards.setBlocked";

    /// <summary>Реквизиты карты для её владельца: полный номер и срок действия (расширение S17).</summary>
    public const string CardsReveal = "cards.reveal";

    /// <summary>Оплата с виртуальной карты в пользу поставщика услуг (расширение S17).</summary>
    public const string CardsPay = "cards.pay";

    /// <summary>Запрос нового CVV карты в SMS: подтверждается одноразовым кодом (расширение S18).</summary>
    public const string CardsCvvRequest = "cards.cvvRequest";

    public const string OperationsList = "operations.list";
    public const string BankAccounts = "bank.accounts";
    public const string BankTransactions = "bank.transactions";

    public const string NotificationsList = "notifications.list";
    public const string NotificationsUnreadCount = "notifications.unreadCount";
    public const string NotificationsMarkRead = "notifications.markRead";
    public const string NotificationsMarkAllRead = "notifications.markAllRead";

    public const string ReportsApplications = "reports.applications";
    public const string ReportsOperations = "reports.operations";
    public const string ReportsAdminStats = "reports.adminStats";

    public const string UsersList = "users.list";
    public const string UsersCreate = "users.create";
    public const string UsersUpdate = "users.update";
    public const string UsersSetBlocked = "users.setBlocked";
    public const string UsersResetPassword = "users.resetPassword";

    public const string AuditList = "audit.list";

    /// <summary>Аналитика клиента по счёту: доходы, расходы, динамика по дням (расширение S17).</summary>
    public const string AnalyticsPersonal = "analytics.personal";

    /// <summary>Аналитика банка: клиенты, операции, доходы от сервисов (расширение S17).</summary>
    public const string AnalyticsBank = "analytics.bank";
}
