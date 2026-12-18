using System.Diagnostics;
using System.Text.Json;
using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.Network;

/// <summary>
/// Типизированная обёртка над сетевым клиентом: один метод на каждое из 60 действий протокола.
/// Токен берётся из AppState.Token (кроме анонимных действий), при ok=false бросается ApiException.
/// Push-кадры превращаются в типизированные события (в UI-потоке).
/// </summary>
public sealed class ApiClient
{
    private readonly NetworkClient _network;

    /// <summary>Создаёт обёртку и подписывается на push-кадры указанного сетевого клиента.</summary>
    public ApiClient(NetworkClient network)
    {
        ArgumentNullException.ThrowIfNull(network);
        _network = network;
        _network.PushReceived += OnPush;
    }

    /// <summary>Push session.terminated: сервер завершил сессию.</summary>
    public event Action<SessionTerminatedEvent>? SessionTerminated;

    /// <summary>Push notification.new: новое уведомление.</summary>
    public event Action<NotificationDto>? NotificationReceived;

    /// <summary>Push balance.changed: изменился остаток счёта.</summary>
    public event Action<BalanceChangedEvent>? BalanceChanged;

    /// <summary>Push application.changed: изменился статус заявки клиента.</summary>
    public event Action<ApplicationChangedEvent>? ApplicationChanged;

    /// <summary>Push application.created: новая заявка (для оператора).</summary>
    public event Action<ApplicationDto>? ApplicationCreated;

    /// <summary>sys.ping: время сервера (без токена).</summary>
    public Task<PingResult> SysPingAsync() => CallAsync<PingResult>(ActionNames.SysPing, null, anonymous: true);

    /// <summary>auth.login: вход; токен в AppState не сохраняется, это делает вызывающий код.</summary>
    public Task<LoginResult> AuthLoginAsync(LoginRequest request) => CallAsync<LoginResult>(ActionNames.AuthLogin, request, anonymous: true);

    /// <summary>auth.register: регистрация клиента (сессию не создаёт).</summary>
    public Task<UserDto> AuthRegisterAsync(RegisterRequest request) => CallAsync<UserDto>(ActionNames.AuthRegister, request, anonymous: true);

    /// <summary>auth.logout: выход.</summary>
    public Task AuthLogoutAsync() => ExecuteAsync(ActionNames.AuthLogout, null);

    /// <summary>auth.changePassword: смена пароля.</summary>
    public Task AuthChangePasswordAsync(ChangePasswordRequest request) => ExecuteAsync(ActionNames.AuthChangePassword, request);

    /// <summary>profile.get: профиль клиента.</summary>
    public Task<ClientDto> ProfileGetAsync() => CallAsync<ClientDto>(ActionNames.ProfileGet, null);

    /// <summary>profile.update: изменение контактов клиента.</summary>
    public Task<ClientDto> ProfileUpdateAsync(UpdateProfileRequest request) => CallAsync<ClientDto>(ActionNames.ProfileUpdate, request);

    /// <summary>accounts.my: счета клиента.</summary>
    public Task<List<AccountDto>> AccountsMyAsync() => CallAsync<List<AccountDto>>(ActionNames.AccountsMy, null);

    /// <summary>accounts.transactions: операции клиента с фильтрами.</summary>
    public Task<PagedResult<TransactionDto>> AccountsTransactionsAsync(TransactionsQuery query) => CallAsync<PagedResult<TransactionDto>>(ActionNames.AccountsTransactions, query);

    /// <summary>accounts.statement: выписка по счёту за период.</summary>
    public Task<StatementDto> AccountsStatementAsync(StatementQuery query) => CallAsync<StatementDto>(ActionNames.AccountsStatement, query);

    /// <summary>transfers.execute: перевод.</summary>
    public Task<TransactionDto> TransfersExecuteAsync(TransferRequest request) => CallAsync<TransactionDto>(ActionNames.TransfersExecute, request);

    /// <summary>accounts.deposit: пополнение счёта (оператор).</summary>
    public Task<TransactionDto> AccountsDepositAsync(DepositRequest request) => CallAsync<TransactionDto>(ActionNames.AccountsDeposit, request);

    /// <summary>accounts.setLimit: суточный лимит счёта (оператор).</summary>
    public Task<AccountDto> AccountsSetLimitAsync(SetLimitRequest request) => CallAsync<AccountDto>(ActionNames.AccountsSetLimit, request);

    /// <summary>services.list: каталог сервисов.</summary>
    public Task<List<ServiceDto>> ServicesListAsync(ServicesQuery query) => CallAsync<List<ServiceDto>>(ActionNames.ServicesList, query);

    /// <summary>services.my: подключения сервисов клиента.</summary>
    public Task<List<ClientServiceDto>> ServicesMyAsync() => CallAsync<List<ClientServiceDto>>(ActionNames.ServicesMy, null);

    /// <summary>services.disconnect: отключение сервиса (Id — идентификатор подключения).</summary>
    public Task ServicesDisconnectAsync(IdRequest request) => ExecuteAsync(ActionNames.ServicesDisconnect, request);

    /// <summary>services.save: создание или изменение сервиса (администратор).</summary>
    public Task<ServiceDto> ServicesSaveAsync(ServiceEditRequest request) => CallAsync<ServiceDto>(ActionNames.ServicesSave, request);

    /// <summary>applications.create: заявка клиента.</summary>
    public Task<ApplicationDto> ApplicationsCreateAsync(CreateApplicationRequest request) => CallAsync<ApplicationDto>(ActionNames.ApplicationsCreate, request);

    /// <summary>applications.my: заявки клиента.</summary>
    public Task<PagedResult<ApplicationDto>> ApplicationsMyAsync(ApplicationsQuery query) => CallAsync<PagedResult<ApplicationDto>>(ActionNames.ApplicationsMy, query);

    /// <summary>applications.queue: очередь заявок (оператор).</summary>
    public Task<PagedResult<ApplicationDto>> ApplicationsQueueAsync(ApplicationsQuery query) => CallAsync<PagedResult<ApplicationDto>>(ActionNames.ApplicationsQueue, query);

    /// <summary>applications.get: одна заявка.</summary>
    public Task<ApplicationDto> ApplicationsGetAsync(IdRequest request) => CallAsync<ApplicationDto>(ActionNames.ApplicationsGet, request);

    /// <summary>applications.takeInReview: взять заявку в работу (оператор).</summary>
    public Task<ApplicationDto> ApplicationsTakeInReviewAsync(IdRequest request) => CallAsync<ApplicationDto>(ActionNames.ApplicationsTakeInReview, request);

    /// <summary>applications.decide: одобрить или отклонить заявку (оператор).</summary>
    public Task<ApplicationDto> ApplicationsDecideAsync(DecideApplicationRequest request) => CallAsync<ApplicationDto>(ActionNames.ApplicationsDecide, request);

    /// <summary>applications.release: вернуть заявку из работы в очередь (оператор, расширение S17).</summary>
    public Task<ApplicationDto> ApplicationsReleaseAsync(IdRequest request) => CallAsync<ApplicationDto>(ActionNames.ApplicationsRelease, request);

    /// <summary>applications.cancel: отозвать свою заявку, пока она не взята в работу (расширение S17).</summary>
    public Task<ApplicationDto> ApplicationsCancelAsync(CancelApplicationRequest request) => CallAsync<ApplicationDto>(ActionNames.ApplicationsCancel, request);

    /// <summary>clients.search: поиск клиентов (оператор).</summary>
    public Task<PagedResult<ClientListItemDto>> ClientsSearchAsync(ClientsQuery query) => CallAsync<PagedResult<ClientListItemDto>>(ActionNames.ClientsSearch, query);

    /// <summary>clients.get: карточка клиента (Id — ClientId).</summary>
    public Task<ClientDetailDto> ClientsGetAsync(IdRequest request) => CallAsync<ClientDetailDto>(ActionNames.ClientsGet, request);

    /// <summary>clients.setBlocked: блокировка или разблокировка клиента (Id — ClientId).</summary>
    public Task ClientsSetBlockedAsync(SetBlockedRequest request) => ExecuteAsync(ActionNames.ClientsSetBlocked, request);

    /// <summary>clients.verify: проверка клиента банком (Id — ClientId, расширение S16g).</summary>
    public Task<ClientDto> ClientsVerifyAsync(IdRequest request) => CallAsync<ClientDto>(ActionNames.ClientsVerify, request);

    /// <summary>payments.payees: справочник поставщиков услуг (расширение S16h).</summary>
    public Task<List<PayeeDto>> PaymentsPayeesAsync(PayeesQuery query) => CallAsync<List<PayeeDto>>(ActionNames.PaymentsPayees, query);

    /// <summary>payments.execute: платёж в пользу поставщика услуги (расширение S16h).</summary>
    public Task<TransactionDto> PaymentsExecuteAsync(PaymentRequest request) => CallAsync<TransactionDto>(ActionNames.PaymentsExecute, request);

    /// <summary>payments.templates: шаблоны платежей клиента (расширение S16h).</summary>
    public Task<List<PaymentTemplateDto>> PaymentsTemplatesAsync() => CallAsync<List<PaymentTemplateDto>>(ActionNames.PaymentsTemplates, null);

    /// <summary>payments.templateDelete: удаление шаблона платежа (расширение S16h).</summary>
    public Task PaymentsTemplateDeleteAsync(IdRequest request) => ExecuteAsync(ActionNames.PaymentsTemplateDelete, request);

    /// <summary>payments.schedules: автоплатежи клиента по расписанию (расширение S16i).</summary>
    public Task<List<AutoPaymentDto>> PaymentsSchedulesAsync() => CallAsync<List<AutoPaymentDto>>(ActionNames.PaymentsSchedules, null);

    /// <summary>payments.scheduleSave: создание, включение, выключение и период автоплатежа (расширение S16i).</summary>
    public Task<AutoPaymentDto> PaymentsScheduleSaveAsync(AutoPaymentRequest request) =>
        CallAsync<AutoPaymentDto>(ActionNames.PaymentsScheduleSave, request);

    /// <summary>payments.scheduleDelete: удаление автоплатежа (расширение S16i).</summary>
    public Task PaymentsScheduleDeleteAsync(IdRequest request) => ExecuteAsync(ActionNames.PaymentsScheduleDelete, request);

    /// <summary>cards.my: виртуальные карты клиента (расширение S16j).</summary>
    public Task<List<CardDto>> CardsMyAsync() => CallAsync<List<CardDto>>(ActionNames.CardsMy, null);

    /// <summary>cards.issue: выпуск виртуальной карты на счёт клиента; CVV приходит только в этом ответе.</summary>
    public Task<IssueCardResult> CardsIssueAsync(IssueCardRequest request) =>
        CallAsync<IssueCardResult>(ActionNames.CardsIssue, request);

    /// <summary>cards.reveal: полные реквизиты своей карты (расширение S17).</summary>
    public Task<CardRevealDto> CardsRevealAsync(IdRequest request) => CallAsync<CardRevealDto>(ActionNames.CardsReveal, request);

    /// <summary>cards.pay: оплата с виртуальной карты в пользу поставщика услуг (расширение S17).</summary>
    public Task<TransactionDto> CardsPayAsync(CardPayRequest request) => CallAsync<TransactionDto>(ActionNames.CardsPay, request);

    /// <summary>cards.cvvRequest: запрос нового CVV карты в SMS; подтверждается одноразовым кодом (расширение S18).</summary>
    public Task<CardCvvResultDto> CardsCvvRequestAsync(CardCvvRequest request) =>
        CallAsync<CardCvvResultDto>(ActionNames.CardsCvvRequest, request);

    /// <summary>cards.setBlocked: блокировка или разблокировка карты (расширение S16j).</summary>
    public Task<CardDto> CardsSetBlockedAsync(CardBlockRequest request) =>
        CallAsync<CardDto>(ActionNames.CardsSetBlocked, request);

    /// <summary>operations.list: журнал операций (оператор).</summary>
    public Task<PagedResult<TransactionDto>> OperationsListAsync(TransactionsQuery query) => CallAsync<PagedResult<TransactionDto>>(ActionNames.OperationsList, query);

    /// <summary>bank.accounts: счета банка по валютам (оператор и администратор; расширение S18).</summary>
    public Task<List<BankAccountDto>> BankAccountsAsync() => CallAsync<List<BankAccountDto>>(ActionNames.BankAccounts, null);

    /// <summary>bank.transactions: операции по счёту банка (расширение S18).</summary>
    public Task<PagedResult<TransactionDto>> BankTransactionsAsync(BankTransactionsQuery query) =>
        CallAsync<PagedResult<TransactionDto>>(ActionNames.BankTransactions, query);

    /// <summary>notifications.list: уведомления клиента.</summary>
    public Task<PagedResult<NotificationDto>> NotificationsListAsync(NotificationsQuery query) => CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList, query);

    /// <summary>notifications.unreadCount: число непрочитанных уведомлений.</summary>
    public Task<int> NotificationsUnreadCountAsync() => CallAsync<int>(ActionNames.NotificationsUnreadCount, null);

    /// <summary>notifications.markRead: отметить уведомление прочитанным.</summary>
    public Task NotificationsMarkReadAsync(IdRequest request) => ExecuteAsync(ActionNames.NotificationsMarkRead, request);

    /// <summary>notifications.markAllRead: отметить все уведомления прочитанными.</summary>
    public Task NotificationsMarkAllReadAsync() => ExecuteAsync(ActionNames.NotificationsMarkAllRead, null);

    /// <summary>reports.applications: отчёт по заявкам (оператор).</summary>
    public Task<ApplicationsReportDto> ReportsApplicationsAsync(PeriodRequest request) => CallAsync<ApplicationsReportDto>(ActionNames.ReportsApplications, request);

    /// <summary>reports.operations: отчёт по операциям (оператор).</summary>
    public Task<OperationsReportDto> ReportsOperationsAsync(PeriodRequest request) => CallAsync<OperationsReportDto>(ActionNames.ReportsOperations, request);

    /// <summary>reports.adminStats: сводная статистика (администратор).</summary>
    public Task<AdminStatsDto> ReportsAdminStatsAsync() => CallAsync<AdminStatsDto>(ActionNames.ReportsAdminStats, null);

    /// <summary>users.list: список пользователей (администратор).</summary>
    public Task<PagedResult<UserDto>> UsersListAsync(UsersQuery query) => CallAsync<PagedResult<UserDto>>(ActionNames.UsersList, query);

    /// <summary>users.create: создание сотрудника (администратор).</summary>
    public Task<UserDto> UsersCreateAsync(CreateUserRequest request) => CallAsync<UserDto>(ActionNames.UsersCreate, request);

    /// <summary>users.update: изменение сотрудника (администратор).</summary>
    public Task<UserDto> UsersUpdateAsync(UpdateUserRequest request) => CallAsync<UserDto>(ActionNames.UsersUpdate, request);

    /// <summary>users.setBlocked: блокировка или разблокировка пользователя (Id — UserId).</summary>
    public Task UsersSetBlockedAsync(SetBlockedRequest request) => ExecuteAsync(ActionNames.UsersSetBlocked, request);

    /// <summary>users.resetPassword: сброс пароля (администратор).</summary>
    public Task UsersResetPasswordAsync(ResetPasswordRequest request) => ExecuteAsync(ActionNames.UsersResetPassword, request);

    /// <summary>audit.list: журнал аудита (администратор).</summary>
    public Task<PagedResult<AuditLogDto>> AuditListAsync(AuditQuery query) => CallAsync<PagedResult<AuditLogDto>>(ActionNames.AuditList, query);

    /// <summary>analytics.personal: доходы, расходы и их динамика по счёту клиента (расширение S17).</summary>
    public Task<PersonalAnalyticsDto> AnalyticsPersonalAsync(AnalyticsRequest request) =>
        CallAsync<PersonalAnalyticsDto>(ActionNames.AnalyticsPersonal, request);

    /// <summary>analytics.bank: показатели работы банка с клиентами и сервисами (расширение S17).</summary>
    public Task<BankAnalyticsDto> AnalyticsBankAsync(AnalyticsRequest request) =>
        CallAsync<BankAnalyticsDto>(ActionNames.AnalyticsBank, request);

    private async Task<T> CallAsync<T>(string action, object? payload, bool anonymous = false)
    {
        var frame = await RequestAsync(action, payload, anonymous);
        if (frame.Payload is not { } element || element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            throw new ApiException(ErrorCodes.BadRequest, "Ответ сервера не содержит данных");
        }

        try
        {
            var result = Serializer.FromElement<T>(element);
            if (result is null)
            {
                throw new ApiException(ErrorCodes.BadRequest, "Ответ сервера не содержит данных");
            }

            return result;
        }
        catch (JsonException ex)
        {
            Debug.WriteLine($"{action}: некорректный ответ: {ex.Message}");
            throw new ApiException(ErrorCodes.BadRequest, "Некорректный ответ сервера");
        }
    }

    private async Task ExecuteAsync(string action, object? payload)
    {
        await RequestAsync(action, payload, anonymous: false);
    }

    private async Task<Frame> RequestAsync(string action, object? payload, bool anonymous)
    {
        var token = anonymous ? null : AppState.Token;
        var frame = await _network.SendAsync(action, payload, token);
        if (frame.Ok != true)
        {
            var code = frame.ErrorCode ?? ErrorCodes.InternalError;
            var message = frame.Message ?? "Ошибка сервера";

            // Неактивный сервис: подсказываем, где его подключить (при входе подсказка не нужна)
            if (code == ErrorCodes.ServiceNotActive && action != ActionNames.AuthLogin)
            {
                message += " Подключить услугу можно на странице «Сервисы».";
            }

            throw new ApiException(code, message);
        }

        return frame;
    }

    private void OnPush(Frame frame)
    {
        switch (frame.Event)
        {
            case EventNames.SessionTerminated:
                Raise(frame, SessionTerminated);
                break;
            case EventNames.NotificationNew:
                Raise(frame, NotificationReceived);
                break;
            case EventNames.BalanceChanged:
                Raise(frame, BalanceChanged);
                break;
            case EventNames.ApplicationChanged:
                Raise(frame, ApplicationChanged);
                break;
            case EventNames.ApplicationCreated:
                Raise(frame, ApplicationCreated);
                break;
            default:
                Debug.WriteLine($"Неизвестное push-событие: {frame.Event}");
                break;
        }
    }

    // Ошибка одного подписчика не мешает остальным событиям и не роняет UI-поток
    private static void Raise<T>(Frame frame, Action<T>? handler) where T : class
    {
        if (handler is null)
        {
            return;
        }

        try
        {
            var data = Serializer.FromElement<T>(frame.Payload);
            if (data is not null)
            {
                handler(data);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка обработки push {frame.Event}: {ex}");
        }
    }
}
