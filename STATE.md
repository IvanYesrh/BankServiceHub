# STATE

Проект: BankServiceHub. ТЗ: версия 1.5. Платформа: .NET 10 (`net10.0`, клиент `net10.0-windows`), C# 14.

## Статус подэтапов

| Подэтап | Статус | Примечание |
| --- | --- | --- |
| S0 | готов | Каркас решения; сборка проверена заказчиком: `dotnet build BankServiceHub.slnx` — успешно |
| S1a | готов | Shared: Enums, Constants, Protocol/*; сборка проверена заказчиком |
| S1b | готов | Shared: Dto/*, Validators; сборка проверена заказчиком |
| S2a | готов | Server: ServerSettings, Entities/*, BankDbContext; сборка проверена заказчиком |
| S2b | готов | Server: PasswordHasher, AccountNumberGenerator, DbSeeder, appsettings.json; сборка проверена заказчиком |
| S3a | готов | Server: Log, ServerStats, AuditService (partial), Session, ClientConnection, SessionManager; сборка проверена заказчиком |
| S3b | готов | Server: NotificationService, ServerServices, RequestContext, IHandlerGroup, Dispatcher, SystemHandlers, AuditService.Context.cs; сборка проверена заказчиком |
| S3c | готов | Server: TcpServer, ServerConsole, Program.cs (окончательный, `--recreate-db`); сборка и запуск проверены заказчиком (баннер, `help`, `stats`, `sessions`, `stop`) |
| S3d | готов | ProtocolTester: Program.cs, TesterConnection.cs, LoadTest.cs; сборка и запуск проверены заказчиком (`ping`, `load 10 5`: 460 запросов, 0 ошибок; переподключение после остановки сервера) |
| S4a | готов | AuthHandlers, ProfileHandlers (auth.login, auth.register, auth.logout, auth.changePassword, profile.get, profile.update); сборка проверена заказчиком, сервер пишет «Групп обработчиков: 3, действий: 7» |
| S4b | готов | TransferService (sealed partial: TransferService.cs, TransferService.Helpers.cs); сборка проверена заказчиком |
| S4c | готов | AccountHandlers (эталон обработчика), TransactionMapper, TransferHandlers; сборка и сценарии через ProtocolTester проверены заказчиком (перевод, отказы, лимит, пополнение, push получателю) |
| S4d | готов | NotificationHandlers, ServiceHandlers; сборка и сценарии через ProtocolTester проверены заказчиком |
| S5a | готов | ApplicationHandlers (sealed partial: ApplicationHandlers.cs, ApplicationHandlers.Decisions.cs); сборка и сценарии через ProtocolTester проверены заказчиком (создание, отказы, push, взятие в работу, TC17, одобрение подключения и счёта, отклонение, права, фильтры очереди) |
| S5b | готов | ClientHandlers, OperationHandlers; сборка и сценарии через ProtocolTester проверены заказчиком |
| S6a | готов | ReportHandlers (reports.applications, reports.operations, reports.adminStats); сборка и сценарии через ProtocolTester проверены заказчиком |
| S6b | готов | UserHandlers (sealed partial: UserHandlers.cs, UserHandlers.Access.cs), AuditHandlers — серверная часть завершена; сборка и сценарии users.* / audit.list проверены заказчиком (сервер пишет «Групп обработчиков: 13, действий: 40») |
| S6c | готов | ProtocolTester: команда `smoke` (SmokeClient, SmokeReport, SmokeTest, SmokeSteps в трёх частях), Program.cs дополнен; сборка и запуск проверены заказчиком: два прогона подряд — действий OK 40 из 40, проверок доступа 8 из 8, код выхода 0; при остановленном сервере — одна строка «Не удалось подключиться» |
| S7a | готов | Client: csproj, App (минимальный), client.settings.json, Colors, Icons, Typography, Templates; сборка проверена заказчиком |
| S7b | готов | Client: Buttons, Inputs, DataGrid, Infrastructure/Hint.cs (перенесён из S7c по решению заказчика), App.xaml (подключение словарей); сборка проверена заказчиком |
| S7c | готов | Client Infrastructure: ViewModelBase, RelayCommand, PageViewModel, DialogViewModel, PagerViewModel, Converters (по решению заказчика, вариант B: AsyncRelayCommand перенесён в S7d, AppState — в S8a); сборка проверена заказчиком |
| S7d | готов | Client: AsyncRelayCommand (перенесён из S7c), ToastService (+ToastWindow, ToastItem), WindowHelper, DialogHostViewModel, DialogWindow, DialogService, ConfirmDialogViewModel, FileDialogService, PagerControl, EmptyStateControl, Templates.xaml (шаблон подтверждения); сборка проверена заказчиком (0 ошибок) |
| S8a | готов | AppState (перенесён из S7c), NetworkClient, ApiClient; первая сборка дала CS0103 `IOException` в NetworkClient.cs — исправлено добавлением `using System.IO;` (Накопленный опыт № 4); повторная сборка проверена заказчиком (0 ошибок) |
| S8b | готов | RegisterView.xaml(.cs) + RegisterViewModel; сборка проверена заказчиком (0 ошибок) |
| S8c | выдан | LoginWindow.xaml(.cs) + LoginViewModel, App.xaml.cs (запуск окна входа, обработка session.terminated, временная панель «Вход выполнен»), Templates.xaml (RegisterViewModel → RegisterView); сборку проверяет человек |
| S8d | не начат | MainWindow, ShellViewModel, MenuItemViewModel, MenuCatalog, App (окончательный) |
| S9a | не начат | ProfileView (эталон страницы) |
| S9b | не начат | DashboardView |
| S9c | не начат | AccountsView (без экспорта CSV) |
| S9d | не начат | TransferView |
| S9e | не начат | ServicesView, ConnectServiceDialog |
| S9f | не начат | MyApplicationsView, OpenAccountDialog |
| S10a | не начат | DepositDialog (эталон диалога), LimitDialog, BlockReasonDialog |
| S10b | не начат | ClientsView, ClientDetailDialog |
| S10c | не начат | QueueView |
| S11a | не начат | UsersView, UserEditDialog, ResetPasswordDialog |
| S11b | не начат | AuditView (конец P0) |
| S12a | не начат (P1) | NotificationsView |
| S12b | не начат (P1) | OperationsView |
| S12c | не начат (P1) | ServicesAdminView, ServiceEditDialog |
| S12d | не начат (P1) | AdminDashboardView |
| S12e | не начат (P1) | Экспорт CSV в AccountsView |
| S13 | не начат (P2) | ReportsView |
| S14a | не начат (P2) | README, docs/test-cases.md, docs/db-description.md |
| S14b | не начат (P2) | docs/traceability-matrix.md, class-descriptions.md, screens.md |
| S14c | не начат (P2) | docs/diagrams/*.puml |
| S15 | не начат (P2) | Итоговое ревью |

## Выданные файлы

- BankServiceHub.slnx
- global.json
- Directory.Build.props
- .editorconfig
- .gitignore
- README.md (заготовка)
- STATE.md
- src/BankHub.Shared/BankHub.Shared.csproj
- src/BankHub.Server/BankHub.Server.csproj
- src/BankHub.Server/Program.cs (окончательный, S3c; заменил временный из S0)
- src/BankHub.ProtocolTester/BankHub.ProtocolTester.csproj
- src/BankHub.Shared/Enums.cs
- src/BankHub.Shared/Constants.cs
- src/BankHub.Shared/Protocol/Frame.cs
- src/BankHub.Shared/Protocol/FrameCodec.cs
- src/BankHub.Shared/Protocol/Serializer.cs
- src/BankHub.Shared/Protocol/ActionNames.cs
- src/BankHub.Shared/Protocol/EventNames.cs
- src/BankHub.Shared/Protocol/ErrorCodes.cs
- src/BankHub.Shared/Protocol/AuditActions.cs
- src/BankHub.Shared/Protocol/ApiException.cs
- src/BankHub.Shared/Dto/Common.cs
- src/BankHub.Shared/Dto/Auth.cs
- src/BankHub.Shared/Dto/Accounts.cs
- src/BankHub.Shared/Dto/Services.cs
- src/BankHub.Shared/Dto/Applications.cs
- src/BankHub.Shared/Dto/Clients.cs
- src/BankHub.Shared/Dto/Notifications.cs
- src/BankHub.Shared/Dto/Reports.cs
- src/BankHub.Shared/Dto/Users.cs
- src/BankHub.Shared/Dto/Audit.cs
- src/BankHub.Shared/Validation/Validators.cs
- src/BankHub.Server/Config/ServerSettings.cs
- src/BankHub.Server/Data/BankDbContext.cs
- src/BankHub.Server/Data/DbSeeder.cs
- src/BankHub.Server/Data/Entities/User.cs
- src/BankHub.Server/Data/Entities/Client.cs
- src/BankHub.Server/Data/Entities/Service.cs
- src/BankHub.Server/Data/Entities/ClientService.cs
- src/BankHub.Server/Data/Entities/Account.cs
- src/BankHub.Server/Data/Entities/Application.cs
- src/BankHub.Server/Data/Entities/BankTransaction.cs
- src/BankHub.Server/Data/Entities/Notification.cs
- src/BankHub.Server/Data/Entities/AuditLog.cs
- src/BankHub.Server/Services/PasswordHasher.cs
- src/BankHub.Server/Services/AccountNumberGenerator.cs
- src/BankHub.Server/appsettings.json
- src/BankHub.Server/Logging/Log.cs
- src/BankHub.Server/Net/ServerStats.cs
- src/BankHub.Server/Net/Session.cs
- src/BankHub.Server/Net/ClientConnection.cs
- src/BankHub.Server/Net/SessionManager.cs
- src/BankHub.Server/Services/AuditService.cs
- src/BankHub.Server/Services/AuditService.Context.cs
- src/BankHub.Server/Services/NotificationService.cs
- src/BankHub.Server/Net/ServerServices.cs
- src/BankHub.Server/Net/RequestContext.cs
- src/BankHub.Server/Net/IHandlerGroup.cs
- src/BankHub.Server/Net/Dispatcher.cs
- src/BankHub.Server/Handlers/SystemHandlers.cs
- src/BankHub.Server/Net/TcpServer.cs
- src/BankHub.Server/Logging/ServerConsole.cs
- src/BankHub.ProtocolTester/Program.cs (S6c: добавлены команда `smoke` и код выхода; допустимое переписывание, раздел 16.1)
- src/BankHub.ProtocolTester/TesterConnection.cs (S3d)
- src/BankHub.ProtocolTester/LoadTest.cs (S3d)
- src/BankHub.Server/Handlers/AuthHandlers.cs (S4a)
- src/BankHub.Server/Handlers/ProfileHandlers.cs (S4a)
- src/BankHub.Server/Services/TransferService.cs (S4b)
- src/BankHub.Server/Services/TransferService.Helpers.cs (S4b; вторая часть partial)
- src/BankHub.Server/Handlers/AccountHandlers.cs (S4c; эталон обработчика сервера)
- src/BankHub.Server/Handlers/TransactionMapper.cs (S4c; internal static, общий для accounts.* и operations.list)
- src/BankHub.Server/Handlers/TransferHandlers.cs (S4c)
- src/BankHub.Server/Handlers/NotificationHandlers.cs (S4d)
- src/BankHub.Server/Handlers/ServiceHandlers.cs (S4d)
- src/BankHub.Server/Handlers/ApplicationHandlers.cs (S5a)
- src/BankHub.Server/Handlers/ApplicationHandlers.Decisions.cs (S5a; вторая часть partial)
- src/BankHub.Server/Handlers/ClientHandlers.cs (S5b)
- src/BankHub.Server/Handlers/OperationHandlers.cs (S5b)
- src/BankHub.Server/Handlers/ReportHandlers.cs (S6a)
- src/BankHub.Server/Handlers/UserHandlers.cs (S6b)
- src/BankHub.Server/Handlers/UserHandlers.Access.cs (S6b; вторая часть partial)
- src/BankHub.Server/Handlers/AuditHandlers.cs (S6b)
- src/BankHub.ProtocolTester/SmokeClient.cs (S6c)
- src/BankHub.ProtocolTester/SmokeReport.cs (S6c)
- src/BankHub.ProtocolTester/SmokeTest.cs (S6c)
- src/BankHub.ProtocolTester/SmokeSteps.cs (S6c; sealed partial, часть 1)
- src/BankHub.ProtocolTester/SmokeSteps.Money.cs (S6c; часть 2)
- src/BankHub.ProtocolTester/SmokeSteps.Staff.cs (S6c; часть 3)
- src/BankHub.Client/BankHub.Client.csproj (S7a)
- src/BankHub.Client/App.xaml (S7a; переписан в S7b: подключены Buttons, Inputs, DataGrid; в S8c не менялся — StartupUri не нужен, окно входа создаётся в OnStartup; будет переписан в S8d, только если потребуется)
- src/BankHub.Client/App.xaml.cs (S7a; переписан в S8c: культура ru-RU без временного `Shutdown()`, запуск LoginWindow, подписка на session.terminated; переписывается в S8d)
- src/BankHub.Client/client.settings.json (S7a)
- src/BankHub.Client/Resources/Colors.xaml (S7a)
- src/BankHub.Client/Resources/Icons.xaml (S7a)
- src/BankHub.Client/Resources/Typography.xaml (S7a)
- src/BankHub.Client/Resources/Templates.xaml (S7a; в S7d переписан: добавлен DataTemplate для ConfirmDialogViewModel — допустимое переписывание, раздел 16.1; в S8c дополнен строкой RegisterViewModel → RegisterView; дополняется на каждом подэтапе страницы или диалога)
- src/BankHub.Client/Resources/Buttons.xaml (S7b)
- src/BankHub.Client/Resources/Inputs.xaml (S7b)
- src/BankHub.Client/Resources/DataGrid.xaml (S7b)
- src/BankHub.Client/Infrastructure/Hint.cs (S7b; по таблице 16.1 ТЗ был в S7c)
- src/BankHub.Client/Infrastructure/ViewModelBase.cs (S7c)
- src/BankHub.Client/Infrastructure/RelayCommand.cs (S7c)
- src/BankHub.Client/Infrastructure/PageViewModel.cs (S7c)
- src/BankHub.Client/Infrastructure/DialogViewModel.cs (S7c)
- src/BankHub.Client/Infrastructure/PagerViewModel.cs (S7c)
- src/BankHub.Client/Infrastructure/Converters.cs (S7c; 11 конвертеров в одном файле по п. 11.1 ТЗ)
- src/BankHub.Client/Infrastructure/AsyncRelayCommand.cs (S7d; перенесён из S7c)
- src/BankHub.Client/Infrastructure/WindowHelper.cs (S7d; internal static)
- src/BankHub.Client/Infrastructure/ToastItem.cs (S7d; internal: ToastKind и ToastItem)
- src/BankHub.Client/Infrastructure/ToastWindow.xaml (S7d)
- src/BankHub.Client/Infrastructure/ToastWindow.xaml.cs (S7d)
- src/BankHub.Client/Infrastructure/ToastService.cs (S7d)
- src/BankHub.Client/Infrastructure/DialogHostViewModel.cs (S7d; internal)
- src/BankHub.Client/Infrastructure/DialogWindow.xaml (S7d)
- src/BankHub.Client/Infrastructure/DialogWindow.xaml.cs (S7d)
- src/BankHub.Client/Infrastructure/ConfirmDialogViewModel.cs (S7d; internal)
- src/BankHub.Client/Infrastructure/DialogService.cs (S7d)
- src/BankHub.Client/Infrastructure/FileDialogService.cs (S7d)
- src/BankHub.Client/Views/Controls/PagerControl.xaml (S7d)
- src/BankHub.Client/Views/Controls/PagerControl.xaml.cs (S7d)
- src/BankHub.Client/Views/Controls/EmptyStateControl.xaml (S7d)
- src/BankHub.Client/Views/Controls/EmptyStateControl.xaml.cs (S7d)
- src/BankHub.Client/Infrastructure/AppState.cs (S8a; перенесён из S7c)
- src/BankHub.Client/Network/NetworkClient.cs (S8a)
- src/BankHub.Client/Network/ApiClient.cs (S8a)
- src/BankHub.Client/ViewModels/Auth/RegisterViewModel.cs (S8b)
- src/BankHub.Client/Views/Auth/RegisterView.xaml (S8b)
- src/BankHub.Client/Views/Auth/RegisterView.xaml.cs (S8b)
- src/BankHub.Client/ViewModels/Auth/LoginViewModel.cs (S8c)
- src/BankHub.Client/Views/Auth/LoginWindow.xaml (S8c)
- src/BankHub.Client/Views/Auth/LoginWindow.xaml.cs (S8c)
- Пустые папки: docs/

## Индекс публичного API

Shared (типы без сигнатур): Enums.cs — Role, UserStatus, ApplicationType, ApplicationStatus, ClientServiceStatus, TransactionType, TransactionStatus, AuditResult, NotificationType; Constants.cs — Constants (все значения по п. 6.2); ActionNames (40 const string), EventNames (5), ErrorCodes (15), AuditActions (28) — имена по п. 6.6.

Shared/Dto (только имена типов, свойства — по п. 6.3 ТЗ без изменений):
- Common.cs: PageRequest (+ `void Normalize()`), PagedResult<T>, IdRequest, PingResult
- Auth.cs: LoginRequest, LoginResult, RegisterRequest, ChangePasswordRequest, UserDto, ClientDto, UpdateProfileRequest
- Accounts.cs: AccountDto, TransactionDto, TransactionsQuery, StatementQuery, TransferRequest, DepositRequest, SetLimitRequest
- Services.cs: ServiceDto, ServiceEditRequest, ServicesQuery, ClientServiceDto
- Applications.cs: ApplicationDto, CreateApplicationRequest, DecideApplicationRequest, ApplicationsQuery
- Clients.cs: ClientsQuery, ClientListItemDto, ClientDetailDto, SetBlockedRequest
- Notifications.cs: NotificationDto, NotificationsQuery, SessionTerminatedEvent, BalanceChangedEvent, ApplicationChangedEvent
- Reports.cs: PeriodRequest, NamedCount, DayValue, ApplicationsReportDto, CurrencySum, OperationsReportDto, AdminStatsDto
- Users.cs: UsersQuery, CreateUserRequest, UpdateUserRequest, ResetPasswordRequest
- Audit.cs: AuditLogDto, AuditQuery

Shared/Validation: `Validators` (static, namespace BankHub.Shared.Validation), методы `string? Login(string?)`, `Password(string?)`, `FullName(string?)`, `BirthDate(DateTime)`, `Passport(string?)`, `Phone(string?)`, `Email(string?)`, `Address(string?)`, `Amount(decimal)`, `Purpose(string?)`, `Comment(string?)`, `Reason(string?)`, `ServiceName(string?)`, `ServiceDescription(string?)`, `MonthlyFee(decimal)`, `AccountNumber(string?)`, `Currency(string?)` — все возвращают текст ошибки или null.

Shared/Protocol (сигнатуры):
- Serializer (static): `JsonSerializerOptions Options { get; }`; `string Serialize(object? value)`; `T? Deserialize<T>(string json)` (JsonException при битом JSON); `JsonElement ToElement(object? value)`; `T? FromElement<T>(JsonElement? element)` (null/Null/Undefined → default)
- Frame (sealed): свойства `string Type`, `string? Id`, `string? Action`, `string? Event`, `string? Token`, `bool? Ok`, `string? ErrorCode`, `string? Message`, `JsonElement? Payload`; `static Frame CreateRequest(string action, object? payload, string? token)`; `CreateOk(string id, object? payload)`; `CreateError(string id, string errorCode, string message)`; `CreatePush(string eventName, object? payload)`
- FrameCodec (static): `Task<int> WriteFrameAsync(Stream stream, Frame frame, CancellationToken ct = default)`; `Task<Frame?> ReadFrameAsync(Stream stream, Action<int>? onBytesRead = null, CancellationToken ct = default)`
- ApiException (sealed): `string Code { get; }`; `ApiException(string code, string message)`

Server (S2a, S2b):
- Config/ServerSettings.cs (namespace BankHub.Server.Config): `ServerSettings` (sealed): `ServerSection Server`, `DatabaseSection Database`, `SecuritySection Security`, `LimitsSection Limits`, `static ServerSettings Load(string path)` (FileNotFoundException, InvalidDataException, JsonException); `ServerSection`: string Host, int Port, int MaxConnections, int IdleSessionMinutes, int ReadTimeoutSeconds; `DatabaseSection`: string ConnectionString; `SecuritySection`: int MaxFailedAttempts, int LockMinutes; `LimitsSection`: decimal DefaultDailyLimitByn, decimal DefaultDailyLimitForeign, int MaxAccountsPerClient
- Data/Entities (namespace BankHub.Server.Data.Entities; свойства названы как столбцы в п. 5 ТЗ, плюс навигации):
  - User: Id, Login, PasswordHash, Role, Status, FullName, FailedAttempts, LockedUntil?, CreatedAt, LastLoginAt?; навигации `Client? Client`, `List<Notification> Notifications`
  - Client: Id, UserId, Passport, BirthDate, Phone, Email, Address?, CreatedAt; навигации `User User`, `List<Account> Accounts`, `List<Application> Applications`, `List<ClientService> ClientServices`
  - Service: Id, Name, Description, Category, MonthlyFee, Requirements?, IsActive, CreatedAt, UpdatedAt; навигации `List<ClientService> ClientServices`, `List<Application> Applications`
  - ClientService: Id, ClientId, ServiceId, Status, ConnectedAt, DisconnectedAt?; навигации `Client Client`, `Service Service`
  - Account: Id, ClientId, Number, Currency, Balance, DailyLimit, OpenedAt, `byte[] RowVersion`; навигации `Client Client`, `List<BankTransaction> OutgoingTransactions` (From), `List<BankTransaction> IncomingTransactions` (To)
  - Application: Id, ClientId, Type, ServiceId?, Currency?, ClientComment?, Status, OperatorId?, OperatorComment?, CreatedAt, UpdatedAt, DecidedAt?; навигации `Client Client`, `Service? Service`, `User? Operator`
  - BankTransaction (таблица Transactions): Id, Type, FromAccountId?, ToAccountId?, Amount, Currency, Purpose?, Status, RejectReason?, FromBalanceAfter?, ToBalanceAfter?, InitiatedByUserId, CreatedAt; навигации `Account? FromAccount`, `Account? ToAccount`, `User InitiatedByUser`
  - Notification: Id, UserId, Type, Title, Message, IsRead, CreatedAt; навигация `User User`
  - AuditLog: `long Id`, UserId?, Login?, Action, Entity?, EntityId?, Details?, Result, IpAddress, CreatedAt; навигация `User? User`
- Data/BankDbContext: `BankDbContext(DbContextOptions<BankDbContext> options)`; DbSet: `Users`, `Clients`, `Services`, `ClientServices`, `Accounts`, `Applications`, `Transactions` (BankTransaction), `Notifications`, `AuditLogs`
- Data/DbSeeder (static): `Task SeedAsync(BankDbContext db)` — ничего не делает, если в Users есть записи
- Services/PasswordHasher (static): `string Hash(string password)`, `bool Verify(string password, string stored)`
- Services/AccountNumberGenerator (static): `Task<string> GenerateAsync(BankDbContext db)`

Server (S3a):
- Logging/Log (static, namespace BankHub.Server.Logging): `void Info(string text)`, `void Warn(string text)`, `void Error(string text, Exception? ex = null)`; вывод в консоль цветом и в файл `logs/server-yyyyMMdd.log` рядом с исполняемым файлом
- Net/ServerStats (sealed, namespace BankHub.Server.Net): `DateTime StartedAt`; `long TotalConnections`, `CurrentConnections`, `TotalRequests`, `TotalErrors`, `BytesReceived`, `BytesSent`; `void ConnectionOpened()`, `ConnectionClosed()`, `RequestHandled(bool error)`, `AddBytesReceived(long n)`, `AddBytesSent(long n)`
- Services/AuditService (sealed partial): `AuditService(DbContextOptions<BankDbContext> dbOptions)`; `Task WriteAsync(int? userId, string? login, string action, string? entity, string? entityId, string? details, AuditResult result, string ip)` (сбой записи ловится и пишется как WARN). Перегрузка с `RequestContext` — во второй части partial (S3b), см. ниже
- Net/Session (sealed): required `string Token`, `int UserId`, `string Login`, `Role Role`, `string FullName`, `ClientConnection Connection`; `int? ClientId`; `DateTime CreatedAt`; `DateTime LastActivityAt { get; set; }`
- Net/ClientConnection (sealed): `ClientConnection(TcpClient client, Func<Frame, ClientConnection, Task<Frame>> handler, ServerStats stats, ServerSection settings)`; `Func<ClientConnection, Task>? OnClosed { get; set; }`; `string Id`; `string RemoteAddress`; `Session? Session { get; set; }`; `DateTime LastReceivedAt`; `Task SendAsync(Frame frame, CancellationToken ct = default)`; `Task RunAsync(CancellationToken ct)`; `void Close()`
- Net/SessionManager (sealed): `SessionManager(AuditService audit)`; `int Count`; `Session Create(int userId, string login, Role role, string fullName, int? clientId, ClientConnection connection)`; `Session? GetByToken(string token)`; `Session? GetByUserId(int userId)`; `IReadOnlyCollection<Session> All()`; `void Remove(Session session)`; `Task TerminateAsync(Session session, string reason, string? auditAction, bool closeConnection = false)`; `Task TerminateUserAsync(int userId, string reason, string? auditAction)`; `Task SendToUserAsync(int userId, string eventName, object payload)`; `Task SendToRoleAsync(Role role, string eventName, object payload)`; `Task TerminateAllAsync(string reason)`

Server (S3b):
- Services/AuditService.Context.cs (вторая часть `sealed partial class AuditService`): `Task WriteAsync(RequestContext ctx, string action, string? entity = null, string? entityId = null, string? details = null, AuditResult result = AuditResult.Success)` — UserId и Login берутся из `ctx.Session` (для анонимных запросов null), IP — из `ctx.Ip`
- Services/NotificationService (sealed): `NotificationService(DbContextOptions<BankDbContext> dbOptions, SessionManager sessions)`; `Task<NotificationDto> NotifyAsync(int userId, NotificationType type, string title, string message)` — сохраняет уведомление своим контекстом, затем push notification.new владельцу (если он в сети); заголовок усекается до 100, текст до 400 символов
- Net/ServerServices (sealed): required init `ServerSettings Settings`, `SessionManager Sessions`, `AuditService Audit`, `NotificationService Notifications`, `ServerStats Stats`, `DbContextOptions<BankDbContext> DbOptions`; `BankDbContext NewDb()`
- Net/RequestContext (sealed): required init `Frame Request`, `ClientConnection Connection`, `ServerServices Services`; init `Session? Session`; `string Ip`; `T Payload<T>() where T : class, new()` (нет payload → `new T()`; JsonException → `ApiException(BadRequest, "Некорректные данные запроса")`); `Session RequireSession()` (нет сессии → `ApiException(Unauthorized, "Требуется вход в систему")`)
- Net/IHandlerGroup (interface): `void Register(Dispatcher d)`
- Net/Dispatcher (sealed): `Dispatcher(ServerServices services)`; `void Register(string action, Role[]? roles, Func<RequestContext, Task<object?>> handler)` (повторная регистрация действия → `InvalidOperationException`); `void RegisterAll(Assembly assembly)`; `Task<Frame> HandleAsync(Frame request, ClientConnection connection)` (всегда возвращает кадр res)
- Handlers/SystemHandlers (sealed, IHandlerGroup): `SystemHandlers(ServerServices s)`; регистрирует `sys.ping` (roles = null) → `PingResult`

Server (S3c):
- Net/TcpServer (sealed): `TcpServer(ServerServices services, Dispatcher dispatcher)`; `Task RunAsync(CancellationToken ct)` — слушает Host:Port (`"::"` → IPv6Any + DualMode, иначе явный IP), пишет «Сервер запущен на {Host}:{Port}», принимает подключения до отмены `ct`, раз в 30 с завершает простаивающие сессии; `Task StopAsync()` — push «Сервер остановлен» всем сессиям, закрытие соединений, ожидание до 5 с
- Logging/ServerConsole (sealed, namespace BankHub.Server.Logging): `ServerConsole(ServerServices services, Action requestStop)`; `Task RunAsync(CancellationToken ct)` — команды `help`, `sessions`, `kick <login>`, `stats`, `stop`
- Program.cs (top-level statements, без публичных типов): порядок запуска — кодировка консоли UTF-8 → разбор ключа `--recreate-db` → загрузка `appsettings.json` (из `AppContext.BaseDirectory`) → `EnsureDeleted` (только с ключом) → `EnsureCreated` → `DbSeeder.SeedAsync` → сборка сервисов → `Dispatcher.RegisterAll` → `ServerConsole` и `TcpServer.RunAsync` → `TcpServer.StopAsync`; код выхода 0 или 1 (ошибка настроек, БД, инициализации или сети)

Server (S4a; namespace BankHub.Server.Handlers):
- Handlers/AuthHandlers (sealed, IHandlerGroup): `AuthHandlers(ServerServices s)`; регистрирует `auth.login` и `auth.register` (roles = null), `auth.logout` и `auth.changePassword` (все три роли); `internal static UserDto ToUserDto(User user, int? clientId)`
- Handlers/ProfileHandlers (sealed, IHandlerGroup): `ProfileHandlers(ServerServices s)`; регистрирует `profile.get` → `ClientDto`, `profile.update` → `ClientDto` (роль Customer); `internal static ClientDto ToClientDto(Client client)` (клиент должен быть загружен вместе с `User`; будет использоваться в `clients.get`)

Server (S4b; namespace BankHub.Server.Services):
- Services/TransferService (sealed partial; файлы TransferService.cs и TransferService.Helpers.cs): `TransferService(ServerServices services)`; `Task<TransactionDto> TransferAsync(Session session, TransferRequest request, string ip)` (п. 8.3); `Task<TransactionDto> DepositAsync(Session session, DepositRequest request, string ip)` (п. 8.5); бросает `ApiException` с кодами VALIDATION, FORBIDDEN, NOT_FOUND, CURRENCY_MISMATCH, INSUFFICIENT_FUNDS, LIMIT_EXCEEDED, CONFLICT; internal (не public) для следующих групп обработчиков: `static Task<decimal> SpentTodayAsync(BankDbContext db, int accountId)` (сумма успешных исходящих переводов со счёта с `DateTime.Today.ToUniversalTime()`; для `accounts.my`), `static string MaskName(string fullName)` («Иванов Иван Иванович» → «Иванов И.И.»; для маскирования чужих имён в `accounts.transactions` и `accounts.statement`)

Server (S4c; namespace BankHub.Server.Handlers):
- Handlers/AccountHandlers (sealed, IHandlerGroup; эталон обработчика сервера): `AccountHandlers(ServerServices s)`; регистрирует `accounts.my`, `accounts.transactions`, `accounts.statement` (Customer), `accounts.deposit`, `accounts.setLimit` (Operator); `internal static AccountDto ToAccountDto(Account account, decimal spentToday)` (будет использоваться в `clients.get`, S5b)
- Handlers/TransferHandlers (sealed, IHandlerGroup): `TransferHandlers(ServerServices s)`; регистрирует `transfers.execute` (Customer) → `TransactionDto`
- Handlers/TransactionMapper (internal static): `IQueryable<BankTransaction> WithDetails(BankDbContext db)` (AsNoTracking + счета, владельцы, инициатор); `IQueryable<BankTransaction> ApplyFilters(IQueryable<BankTransaction> query, DateTime? from, DateTime? to, TransactionType? type, TransactionStatus? status)`; `DateTime DayStartUtc(DateTime date)`; `TransactionDto ToDto(BankTransaction t, int? viewerClientId, int viewerUserId, int? accountId)` — `viewerClientId = null` означает полные имена (для `operations.list`, S5b); `accountId` заполняет Direction и BalanceAfter

Server (S4d; namespace BankHub.Server.Handlers):
- Handlers/NotificationHandlers (sealed, IHandlerGroup): `NotificationHandlers(ServerServices s)`; регистрирует `notifications.list` → `PagedResult<NotificationDto>`, `notifications.unreadCount` → `int`, `notifications.markRead`, `notifications.markAllRead` (все — Customer)
- Handlers/ServiceHandlers (sealed, IHandlerGroup): `ServiceHandlers(ServerServices s)`; регистрирует `services.list` (все роли) → `List<ServiceDto>`, `services.my`, `services.disconnect` (Customer), `services.save` (Administrator) → `ServiceDto`; `internal static ServiceDto ToServiceDto(Service service, bool isConnected = false, bool hasPendingApplication = false)`; `internal static ClientServiceDto ToClientServiceDto(ClientService connection)` (подключение с загруженным `Service`; будет использоваться в `clients.get`, S5b)

Server (S5a; namespace BankHub.Server.Handlers):
- Handlers/ApplicationHandlers (sealed partial, IHandlerGroup; файлы ApplicationHandlers.cs и ApplicationHandlers.Decisions.cs): `ApplicationHandlers(ServerServices s)`; регистрирует `applications.create`, `applications.my`, `applications.get` (Customer; `get` также Operator), `applications.queue`, `applications.takeInReview`, `applications.decide` (Operator); `internal static ApplicationDto ToDto(Application application, bool maskOperator = false)` (заявка с загруженными `Client.User`, `Service`, `Operator`); `internal static IQueryable<Application> WithDetails(BankDbContext db)`

Server (S5b; namespace BankHub.Server.Handlers):
- Handlers/ClientHandlers (sealed, IHandlerGroup): `ClientHandlers(ServerServices s)`; регистрирует `clients.search` → `PagedResult<ClientListItemDto>`, `clients.get` → `ClientDetailDto`, `clients.setBlocked` (все — Operator)
- Handlers/OperationHandlers (sealed, IHandlerGroup): `OperationHandlers(ServerServices s)`; регистрирует `operations.list` (Operator) → `PagedResult<TransactionDto>`

Server (S6a; namespace BankHub.Server.Handlers):
- Handlers/ReportHandlers (sealed, IHandlerGroup): `ReportHandlers(ServerServices s)`; регистрирует `reports.applications` → `ApplicationsReportDto`, `reports.operations` → `OperationsReportDto` (Operator), `reports.adminStats` → `AdminStatsDto` (Administrator); публичных статических членов нет

Server (S6b; namespace BankHub.Server.Handlers):
- Handlers/UserHandlers (sealed partial, IHandlerGroup; файлы UserHandlers.cs и UserHandlers.Access.cs): `UserHandlers(ServerServices s)`; регистрирует `users.list` → `PagedResult<UserDto>`, `users.create` → `UserDto`, `users.update` → `UserDto`, `users.setBlocked`, `users.resetPassword` (все — Administrator); публичных статических членов нет
- Handlers/AuditHandlers (sealed, IHandlerGroup): `AuditHandlers(ServerServices s)`; регистрирует `audit.list` (Administrator) → `PagedResult<AuditLogDto>`

ProtocolTester (S3d; все типы `internal`, namespace `BankHub.ProtocolTester`):
- Program.cs (static): `Task<int> Main(string[] args)` — параметры `--host`, `--port`; интерактивный цикл команд `help`, `ping`, `login <логин> <пароль>`, `send <action> [json]`, `push`, `load <соединений> <сек>`, `smoke` (S6c), `exit`; код выхода 1, если не удалось подключиться, указан неверный порт или последний `smoke` завершился с ошибками. Состояние (хост, порт, соединение, токен, буфер push, признак ошибки smoke) — приватные static-поля
- TesterConnection.cs (sealed, IDisposable): `bool IsConnected`; `event Action<Frame>? PushReceived`; `event Action<string>? Closed` (не вызывается при Dispose); `Task ConnectAsync(string host, int port)` (ApiException NETWORK_TIMEOUT/NETWORK_ERROR); `Task<Frame> SendAsync(string action, object? payload, string? token)` (ответ до RequestTimeoutSeconds, иначе ApiException NETWORK_TIMEOUT «Сервер не отвечает»); `void Dispose()`
- LoadTest.cs (static): `Task RunAsync(string host, int port, int connections, int seconds)` — открывает соединения параллельно, затем каждое шлёт sys.ping каждые 100 мс; печатает запросы, запросы/с, среднюю и максимальную задержку, ошибки
- SmokeTest.cs (static, S6c): `Task<bool> RunAsync(string host, int port)` — открывает 4 соединения (ivanov, operator, admin, временный клиент), выполняет сценарий, печатает таблицы и итог; true — всё прошло
- SmokeClient.cs (sealed, IDisposable): `string Name`; `string? Token`; `Task ConnectAsync(host, port)`; `Task<Frame> SendAsync(string action, object? payload = null, bool anonymous = false)` (без входа и без `anonymous` бросает SKIP-исключение шага); `Task<T> CallAsync<T>(action, payload = null, anonymous = false)`; `Task CallAsync(action, payload = null)`; `Task<LoginResult> LoginAsync(login, password)` (запоминает токен); `static void EnsureOk(Frame)`; `static T Unwrap<T>(Frame)`; `Dispose()`
- SmokeReport.cs (sealed): `bool IsAborted`, `string AbortReason`; `static StepException Fail(string)`, `Skip(string)`; `static void Check(bool, string)` (FAIL), `Need(bool, string)` (SKIP); `void BeginSection(title, c1, c2, c3, c4)`; `Task StepAsync(string action, string role, Func<Task<string?>> body)` — печатает строку сразу; `bool PrintSummary()`; вложенный `StepException` (Message, `bool IsSkip`). Полный список действий берётся рефлексией из `ActionNames`
- SmokeSteps (sealed partial: SmokeSteps.cs, SmokeSteps.Money.cs, SmokeSteps.Staff.cs; internal): `SmokeSteps(SmokeReport, SmokeClient ivanov, SmokeClient operatorClient, SmokeClient admin, SmokeClient client)`; `Task RunAsync()`; остальное — приватные шаги

Client (S7a; namespace BankHub.Client):
- App (public partial, Application): `OnStartup` — культура ru-RU (DefaultThread* и Current*), `FrameworkElement.LanguageProperty.OverrideMetadata` на ru-RU, затем временный `Shutdown()` (окон ещё нет; убирается в S8c)
- Resources/Colors.xaml: для каждого цвета таблицы 10.2 пара `{Имя}Color` и `{Имя}Brush` (Primary, PrimaryDark, PrimaryLight, Accent, Navy, NavyHover, SidebarText, Background, Surface, SurfaceAlt, Border, BorderStrong, TextPrimary, TextSecondary, Success, SuccessBg, Warning, WarningBg, Danger, DangerBg, Muted, MutedBg, Overlay); градиенты `LoginGradientBrush`, `CardBynBrush`, `CardUsdBrush`, `CardEurBrush`
- Resources/Icons.xaml: `IconFontFamily` (Segoe MDL2 Assets) и 24 строки `Icon{Имя}` (IconHome, IconBank, IconSend, IconClock, IconServices, IconDocument, IconBell, IconUser, IconUsers, IconChart, IconSearch, IconAdd, IconEdit, IconDelete, IconRefresh, IconLock, IconBack, IconAccept, IconCancel, IconDownload, IconCalendar, IconSettings, IconCopy, IconMail)
- Resources/Typography.xaml: `AppFontFamily`; размеры `FontSizeCaption` (12), `FontSizeBody` (14), `FontSizeSubtitle` (16), `FontSizeTitle` (22), `FontSizeDisplay` (28); стили TextBlock `Caption`, `Body`, `Subtitle`, `Title`, `Display`, `PageTitle`, `SectionTitle`, `FieldLabel`, `ErrorText` (скрыт при пустом Text); стили Border `Card`, `Badge`; стиль ProgressBar `BusyProgressBar`
- Resources/Templates.xaml: словарь «ViewModel → View»; с S7d содержит `DataTemplate` для `ConfirmDialogViewModel` (только текст вопроса), с S8c — `DataTemplate` для `RegisterViewModel` (`RegisterView`); пространства имён в словаре: `infra:`, `authvm:` (ViewModels.Auth), `authviews:` (Views.Auth)
- Infrastructure/Hint.cs (S7b; static, namespace BankHub.Client.Infrastructure): присоединённые свойства `string Text` (подсказка, по умолчанию пусто), `bool HasError` (красная граница), `bool IsPasswordEmpty` (служебное, для PasswordBox ведётся автоматически через `PasswordChanged`, когда задан `Hint.Text`); `GetText/SetText`, `GetHasError/SetHasError`, `GetIsPasswordEmpty/SetIsPasswordEmpty`; поля `TextProperty`, `HasErrorProperty`, `IsPasswordEmptyProperty`
- Resources/Buttons.xaml (S7b): стили Button `PrimaryButton`, `SecondaryButton`, `DangerButton`, `SuccessButton`, `GhostButton`, `IconButton` (36×36, содержимое — глиф `Icon*`), стиль RadioButton `NavButton`; служебные ресурсы `AppButton` (основа), `AppButtonTemplate`, `IconButtonTemplate`
- Resources/Inputs.xaml (S7b): стили `AppTextBox`, `AppPasswordBox`, `AppComboBox`, `AppDatePicker`, `AppCheckBox`; служебные `AppTextBoxTemplate`, `AppPasswordBoxTemplate`
- Resources/DataGrid.xaml (S7b): стиль `AppDataGrid`; служебные `AppDataGridRowStyle`, `AppDataGridCellStyle`, `AppDataGridColumnHeaderStyle`

Client (S7c; namespace BankHub.Client.Infrastructure):
- ViewModelBase (abstract, INotifyPropertyChanged): `event PropertyChangedEventHandler? PropertyChanged`; `bool IsBusy { get; protected set; }`; `protected void OnPropertyChanged([CallerMemberName] string? name = null)`; `protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)` (false, если значение не изменилось)
- RelayCommand (class, ICommand): `RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)`; `event EventHandler? CanExecuteChanged`; `bool CanExecute(object?)`; `void Execute(object?)`; `void RaiseCanExecuteChanged()`
- PageViewModel (abstract : ViewModelBase): `abstract string Title { get; }`; `virtual Task LoadAsync()` (по умолчанию завершённая задача); `virtual void OnLeave()`
- DialogViewModel (abstract : ViewModelBase): `abstract string Title { get; }`; `virtual string ConfirmText` («Сохранить»); `virtual string CancelText` («Отмена»); `virtual bool IsDanger` (false); `string? ServerError { get; set; }` (с уведомлением); `abstract Task<bool> ConfirmAsync()`
- PagerViewModel (sealed : ViewModelBase): `PagerViewModel(Func<Task> reloadAsync, int pageSize = 20)`; `int Page { get; set; }`; `int PageSize { get; }`; `int TotalCount { get; set; }`; `int TotalPages { get; }` (не менее 1); `ICommand NextCommand`, `PrevCommand`; `void Reset()` (Page = 1 без перезагрузки)
- Converters.cs: все конвертеры — `public sealed class … : IValueConverter` со статическим полем `Instance` (подключение: `{x:Static infra:XxxConverter.Instance}`, ресурсы не нужны): `BoolToVisibilityConverter` (параметр "invert"), `InverseBoolConverter`, `NullToVisibilityConverter` (параметр "invert"), `StringEmptyToVisibilityConverter` (параметр "invert"), `MoneyConverter` (+ `static string Format(decimal amount, string? currency = null)`; параметр — валюта), `LocalDateConverter` (+ `static string Format(DateTime value, bool dateOnly = false)`; параметр "d"), `EnumRuConverter` (+ `static string Translate(object? value)`), `StatusBackgroundConverter`, `StatusForegroundConverter`, `AccountNumberFormatter` (+ `static string Format(string? number)`), `InitialsConverter` (+ `static string Initials(string? fullName)`); `internal`: `ConverterHelper`, `StatusPalette`

Client (S7d; namespace BankHub.Client.Infrastructure, если не указано иное):
- AsyncRelayCommand (class, ICommand; перенесён из S7c): `AsyncRelayCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null)`; `event EventHandler? CanExecuteChanged`; `bool IsRunning`; `bool CanExecute(object?)` (false, пока выполняется); `async void Execute(object?)` — `ApiException` → `ToastService.Error("Ошибка", ex.Message)`, прочие исключения → `Error("Непредвиденная ошибка")` и строка в `Debug`; `void RaiseCanExecuteChanged()`
- ToastService (sealed, singleton): `static ToastService Instance`; `void Success(string title, string? message = null)`, `Info`, `Warning`, `Error` (вызов из любого потока; не более 3 тостов; 4 с, ошибки 6 с; закрытие кликом). Тост — отдельное прозрачное окно `ToastWindow` без активации; владелец — активное окно приложения (`WindowHelper.FindOwner`), нет окон — тост пропускается
- ToastWindow (public partial : Window), ToastItem и ToastKind (internal), WindowHelper (internal static: `Window? FindOwner()` — активное видимое окно, кроме тостов; `Rect BoundsOf(Window? window)` — границы Normal-окна, иначе рабочая область экрана)
- DialogHostViewModel (internal sealed : ViewModelBase): `DialogHostViewModel(DialogViewModel dialog, Action<bool> close)`; `DialogViewModel Dialog`; `ICommand ConfirmCommand` (AsyncRelayCommand; `ApiException` из `ConfirmAsync` → `Dialog.ServerError`, диалог не закрывается), `ICommand CancelCommand` (недоступна, пока выполняется подтверждение)
- DialogWindow (public partial : Window): DataContext — `DialogHostViewModel`; карточка по центру на затемнении; Enter — основная кнопка (PrimaryButton или DangerButton при `IsDanger`), Esc — «Отмена»; красная плашка `ServerError`
- DialogService (sealed, singleton): `static DialogService Instance`; `Task<bool> ShowAsync(DialogViewModel viewModel)` — модально (`ShowDialog` внутри; возвращаемая задача уже завершена); true — подтверждён, false — отменён или закрыт; `Task<bool> ConfirmAsync(string title, string message, string confirmText = "Подтвердить", bool isDanger = false)`
- ConfirmDialogViewModel (internal sealed : DialogViewModel): `ConfirmDialogViewModel(string title, string message, string confirmText, bool isDanger)`; `string Message`; `ConfirmAsync()` всегда true
- FileDialogService (sealed, singleton): `static FileDialogService Instance`; `string? PickSavePath(string defaultFileName, string filter)` — окно «Сохранить как» (filter вида `CSV (*.csv)|*.csv`); null — отказ

Client (S7d; namespace BankHub.Client.Views.Controls):
- PagerControl (public partial : UserControl): DataContext — `PagerViewModel`; «‹ Назад», «Стр. X из Y», «Вперёд ›», справа «Всего: N»; верхний отступ 16 включён в контрол. Подключение: `xmlns:controls="clr-namespace:BankHub.Client.Views.Controls"`, `<controls:PagerControl DataContext="{Binding Pager}" />`
- EmptyStateControl (public partial : UserControl): свойства зависимости `string Icon` (по умолчанию глиф «документ» E8A5), `string Text` (по умолчанию «Нет данных»); внутри использует `RelativeSource`, DataContext контрола не требуется. Пример: `<controls:EmptyStateControl Icon="{StaticResource IconBank}" Text="Нет счетов" />`; видимость переключает страница

Client (S8a; namespace BankHub.Client.Network, AppState — BankHub.Client.Infrastructure):
- NetworkClient (sealed, IDisposable): `bool IsConnected`; `event Action<Frame>? PushReceived` и `event Action? Disconnected` (оба в UI-потоке; `Disconnected` не возникает после `Close()`); `Task ConnectAsync(string host, int port)` (таймаут `ConnectTimeoutSeconds`; ошибки — `ApiException` NETWORK_TIMEOUT / NETWORK_ERROR с текстом «Не удалось подключиться к серверу {host}:{port}»; прежнее соединение закрывается молча); `Task<Frame> SendAsync(string action, object? payload, string? token)` (возвращает кадр-ответ как есть, не разбирая `ok`; ошибки сети — `ApiException` NETWORK_TIMEOUT «Сервер не отвечает» / NETWORK_ERROR «Соединение с сервером потеряно» / VALIDATION «Размер запроса превышает допустимый»); `void Close()`; `void Dispose()` (= Close). После `Close()` объект подключается заново.
- ApiClient (sealed): `ApiClient(NetworkClient network)` (подписывается на `PushReceived`); события (в UI-потоке) `SessionTerminated` (`SessionTerminatedEvent`), `NotificationReceived` (`NotificationDto`), `BalanceChanged` (`BalanceChangedEvent`), `ApplicationChanged` (`ApplicationChangedEvent`), `ApplicationCreated` (`ApplicationDto`); 40 методов `{ИмяКонстантыActionNames}Async` по п. 9.2 (имена, параметры и результаты — ровно из списка контракта; `AuthLogoutAsync`, `AuthChangePasswordAsync`, `ServicesDisconnectAsync`, `ClientsSetBlockedAsync`, `NotificationsMarkReadAsync`, `NotificationsMarkAllReadAsync`, `UsersSetBlockedAsync`, `UsersResetPasswordAsync` возвращают `Task`, остальные — `Task<T>`; `NotificationsUnreadCountAsync` → `Task<int>`). Без токена (поле `token` = null) отправляются только `SysPingAsync`, `AuthLoginAsync`, `AuthRegisterAsync`; остальные берут `AppState.Token`. Ошибка сервера (`ok=false`) → `ApiException(errorCode, message)`.
- AppState (static): `NetworkClient Network { get; set; }`, `ApiClient Api { get; set; }` (создаются один раз при инициализации и переиспользуются), `UserDto? CurrentUser`, `string? Token`, `string Host` («127.0.0.1»), `int Port` (`Constants.DefaultPort`), `DateTime? PreviousLoginAt`; `void Reset()` — `Network.Close()`, затем `CurrentUser`, `Token`, `PreviousLoginAt` = null; `Host` и `Port` сохраняются.

Client (S8b; ViewModels — namespace BankHub.Client.ViewModels.Auth, View — BankHub.Client.Views.Auth):
- RegisterViewModel (sealed : ViewModelBase): `RegisterViewModel(Action<string?> returnToLogin)` — обратный вызов получает логин нового пользователя после успешной регистрации или `null` по кнопке «Назад ко входу» (окно входа само переключает содержимое); `ICommand RegisterCommand` (AsyncRelayCommand), `ICommand BackCommand` (RelayCommand); поля формы (`string` с уведомлением): `Login`, `FullName`, `Passport`, `Phone`, `Email`, `Address`, `Password`, `ConfirmPassword`; `DateTime? BirthDate`; `DateTime MaxBirthDate` (сегодня), `DateTime CalendarStartDate` (сегодня минус 30 лет); ошибки (пустая строка — нет ошибки): `LoginError`, `FullNameError`, `BirthDateError`, `PassportError`, `PhoneError`, `EmailError`, `AddressError`, `PasswordError`, `ConfirmPasswordError` и одноимённые признаки `HasLoginError` … `HasConfirmPasswordError`; `string FormError` (общая ошибка: сервер, сеть); `void ValidatePasswords()` (вызывает форма при потере фокуса паролем)
- RegisterView (public partial : UserControl; `x:Class` = `BankHub.Client.Views.Auth.RegisterView`): DataContext — `RegisterViewModel`; собственный белый фон и отступ 40,24, внутри `ScrollViewer`; ожидает размещения в правой части `LoginWindow` без дополнительных отступов. Код формы: `OnPasswordChanged`, `OnPasswordLostFocus` (приватные)

Client (S8c; ViewModels — namespace BankHub.Client.ViewModels.Auth, View — BankHub.Client.Views.Auth; вне контракта 9.2 — раздел 9 окно входа не описывает, публичный API определил исполнитель):
- LoginViewModel (sealed : ViewModelBase): `LoginViewModel()` — читает `client.settings.json` из `AppContext.BaseDirectory` и применяет адрес с портом к `AppState.Host`/`Port`; `event Action? LoggedIn` (возникает после успешного входа; с S8d App по нему открывает главное окно); команды `ICommand`: `LoginCommand` (AsyncRelayCommand), `ShowRegisterCommand`, `LogoutCommand`, `ToggleSettingsCommand`, `SaveSettingsCommand` (RelayCommand), `TestConnectionCommand` (AsyncRelayCommand); поля `string Login`, `string Password` (передаёт код формы), `string Host`, `string Port` (порт — строкой, чтобы поле могло содержать любой текст); `string FormError` (пустая — ошибки нет), `string Notice` и `bool HasNotice` (причина session.terminated для жёлтой плашки); `bool IsSettingsOpen`, `bool IsRegistering`, `bool IsLoggedIn`, `bool IsLoginFormVisible` (`!IsRegistering && !IsLoggedIn`), `string LoggedInFullName`, `RegisterViewModel? Register`; `void ShowNotice(string? notice)` — возвращает окно к форме входа и показывает причину (вызывает App)
- LoginWindow (public partial : Window; `x:Class` = `BankHub.Client.Views.Auth.LoginWindow`): 920×600, без изменения размера, по центру; DataContext — `LoginViewModel`; левая колонка 400 px (`LoginGradientBrush`, логотип-круг 72, «BankServiceHub», три пункта с глифом `IconAccept`), правая — `ProgressBar` занятости и `ScrollViewer` с отступом 56, внутри три состояния (форма входа / `ContentControl` с `RegisterViewModel` / панель «Вход выполнен»). Код формы: `OnPasswordChanged` (приватный)

## Эталоны

- Обработчик сервера: Handlers/AccountHandlers.cs (S4c, проверен заказчиком)
- Страница клиента: Views/Pages/ProfileView.xaml + ViewModels/Pages/ProfileViewModel.cs (после S9a)
- Диалог клиента: Views/Dialogs/DepositDialogView.xaml + ViewModels/Dialogs/DepositDialogViewModel.cs (после S10a)

## Принятые соглашения

- Решение: `BankServiceHub.slnx` (формат .slnx по умолчанию для .NET 10 SDK). Сборка: `dotnet build BankServiceHub.slnx`.
- `Nullable`, `ImplicitUsings`, `LangVersion=14` заданы в Directory.Build.props; `TargetFramework` — в каждом .csproj.
- `global.json`: SDK 10.0.100 с `rollForward: latestFeature` (на машине заказчика выбирается 10.0.404).
- В Server.csproj заранее объявлено копирование `appsettings.json` (файл создаётся в S2b); в Client.csproj аналогично будет объявлено `client.settings.json` (S7a).
- Файлы выдаются с переводами строк CRLF, `.cs` — в UTF-8 с BOM (как в .editorconfig). Если файлы скопированы из чата вручную, Visual Studio приведёт окончания строк сама; на сборку это не влияет.
- JSON: перечисления передаются именами без смены регистра (`"Customer"`), числа-значения при чтении перечислений не принимаются; даты всегда UTC в формате ISO 8601 (`O`), `DateTime` с Kind=Unspecified считается UTC, Local приводится к UTC; кириллица пишется без экранирования (`UnsafeRelaxedJsonEscaping`), чтобы кадры были читаемы в Wireshark; чтение регистронезависимое.
- Идентификатор запроса `Frame.Id` — `Guid.NewGuid().ToString("N")`. Поле `payload` не пишется, если результата нет (null).
- Типы кадров "req"/"res"/"push" в Shared существуют только как приватные константы `Frame`; сервер и клиент сравнивают `Frame.Type` с литералами `"req"`, `"res"`, `"push"`.
- FrameCodec: `WriteFrameAsync` кидает `InvalidOperationException` при теле больше `MaxFrameBytes`; `ReadFrameAsync` кидает `InvalidDataException` (нулевая/слишком большая длина, битый JSON, пустой кадр) и `EndOfStreamException` (обрыв посреди кадра); `onBytesRead` вызывается один раз на кадр после полного чтения, с числом байт вместе с префиксом длины. Вызывающая сторона закрывает соединение при любом из этих исключений.
- Пространства имён Shared: `BankHub.Shared` (Enums, Constants), `BankHub.Shared.Protocol`, `BankHub.Shared.Dto`, `BankHub.Shared.Validation`. Из вложенных пространств типы родительского `BankHub.Shared` видны без `using`.
- `PageRequest.Normalize()`: Page < 1 → 1; PageSize < 1 → DefaultPageSize (20); PageSize > MaxPageSize → MaxPageSize (200).
- DTO push-событий (SessionTerminatedEvent, BalanceChangedEvent, ApplicationChangedEvent) лежат в `Dto/Notifications.cs`.
- Validators: в регулярных выражениях вместо `$` используется `\z`, вместо `\d` — `[0-9]` (иначе проходят символ перевода строки в конце и нелатинские цифры); поведение для обычных значений совпадает с п. 6.4. Пустое или null значение: обязательные поля (Login, Password, FullName, Passport, Phone, Email, Reason, ServiceName, ServiceDescription, AccountNumber, Currency) дают ошибку, необязательные (Address, Purpose, Comment) — null (нет ошибки). Длины ФИО, Reason, названия и описания сервиса считаются после Trim.
- `Validators.BirthDate`: корректна дата не позже `DateTime.Today.AddYears(-18)` и не раньше 1900 года (защита от незаполненной даты); сравнивается только календарная дата (`value.Date`).
- `Validators.Amount` и `MonthlyFee`: «не более 2 знаков» проверяется как `decimal.Round(value, 2) == value`.
- Сущности EF: строковые длины и точность чисел заданы атрибутами (`[MaxLength]`, `[Precision]`), связи, индексы, CHECK, `RowVersion` и значения по умолчанию — в `BankDbContext.OnModelCreating` (fluent). `BankDbContext.cs` вмещается в один файл (≈150 строк), `partial` не нужен.
- Даты: все `DateTime` и `DateTime?` модели читаются из БД с `Kind=Utc` через `ValueConverter`, который назначается циклом по всем свойствам модели (`ApplyUtcDates`); `BirthDate` хранится как `date`.
- Все внешние ключи `DeleteBehavior.Restrict`, кроме `AuditLogs.UserId` (`SetNull`); `Clients.UserId` уникален (связь 1:1); отфильтрованный уникальный индекс `ClientServices(ClientId, ServiceId) WHERE [Status] = 1`.
- Имена навигаций: `Client.ClientServices`, `Account.OutgoingTransactions`/`IncomingTransactions`, `Application.Operator`, `BankTransaction.InitiatedByUser` (см. индекс API). Обработчики используют эти имена без изменений.
- `DbSeeder.SeedAsync` добавляет все демо-данные из п. 5.2 (в том числе `operator2`) одним `SaveChangesAsync`; операции датированы «сейчас минус 2 суток», чтобы не попасть в «потрачено сегодня». Остатки счетов в сиде согласованы с `FromBalanceAfter`/`ToBalanceAfter`: Иванов BYN 2500.00, Сидорова BYN 1200.50.
- `PasswordHasher.Verify` возвращает `false` (не бросает исключение) при любом неверном формате хеша.
- `AccountNumberGenerator.GenerateAsync` при исчерпании 10 попыток бросает `InvalidOperationException` (это не бизнес-ошибка, клиенту уйдёт `INTERNAL_ERROR`).
- Client (S7a): `.slnx` не переписывался (файла нет в контексте исполнителя); клиент добавляется командой `dotnet sln BankServiceHub.slnx add src/BankHub.Client/BankHub.Client.csproj`.
- Client (S7a): ключи иконок — `Icon{Имя}` (в ТЗ заданы только имена и коды глифов); размеры текста хранятся в ресурсах `FontSize*`, чтобы в XAML страниц и стилей не было числовых литералов размеров шрифта; бейдж задаёт шрифт через `TextElement.*` на Border, цвета фона и текста назначаются в месте применения (конвертеры `StatusBackgroundConverter` / `StatusForegroundConverter`, S7c).
- Client (S7a): `StaticResource` в `Typography.xaml` ссылается на кисти из `Colors.xaml`; порядок подключения в `App.xaml`: Colors → Icons → Typography → Templates (порядок нарушать нельзя).
- Client (S7b): порядок подключения в `App.xaml`: Colors → Icons → Typography → Buttons → Inputs → DataGrid → Templates.
- Client (S7b): все кнопки используют общий `AppButtonTemplate` (Border + ContentPresenter, радиус 8), цвета берут из свойств кнопки, а наведение и нажатие задаются триггерами стилей. Для DangerButton и SuccessButton тёмных вариантов цвета в палитре ТЗ нет: наведение показывается прозрачностью (0.9, нажатие 0.8). Отключённая кнопка — Opacity 0.5.
- Client (S7b): `AppTextBox` и `AppPasswordBox` — полные шаблоны (Border + ScrollViewer, радиус 8, MinHeight 40, границы BorderStrong → Primary при фокусе → Danger при `Hint.HasError`). Многострочное поле получается заданием в месте применения `AcceptsReturn`, `TextWrapping`, `Height`, `VerticalContentAlignment="Top"`, `Padding`; отдельного стиля нет. `AppComboBox`, `AppDatePicker`, `AppDataGrid` стилизуются только свойствами и Row/Cell/ColumnHeader-стилями (правило шаблонов п. 10.2).
- Client (S7b): в `AppDataGrid` выбор строки рисует `RowStyle` (PrimaryLight), ячейка при выборе остаётся прозрачной; сортировка по столбцам отключена (`CanUserSortColumns=False`), так как списки сортирует сервер; вертикальные разделители заголовков скрыты.
- Требование заказчика: каждый раз, когда выдаётся несколько файлов, в ответ добавляется актуальная структура корневой папки проекта (дерево с учётом всех выданных к этому моменту файлов).
- Требование заказчика: файлы выдаются созданными (на диске, через present_files), а не текстом в чате.
- Требование заказчика: в дереве папки проекта (которое прилагается к выдаче файлов) файлы текущего подэтапа помечаются: `← новый` для созданных, `← изменён` для переписанных ранее выданных файлов.
- Требование заказчика: в конце каждой выдачи нейросеть даёт готовый текст сообщения коммита на русском: первая строка — `Sx: краткое описание` (до ~72 символов), затем пустая строка и список изменений по пунктам.
- Счётчики `ServerStats` ведёт сам `ClientConnection`: `RunAsync` вызывает `ConnectionOpened()` в начале и `ConnectionClosed()` в конце, после каждого ответа — `RequestHandled(response.Ok != true)`, байты считает при чтении и записи. `TcpServer` и `Dispatcher` эти методы не вызывают.
- `ClientConnection`: кадры с типом, отличным от "req", игнорируются; запись в уже закрытое соединение молча пропускается (без исключения); при активном соединении ошибка записи передаётся вызывающему; таймаут `ReadTimeoutSeconds` ограничивает ожидание следующего кадра (закрытие с INFO); `InvalidDataException` (битый кадр) закрывает соединение с WARN; необработанное исключение обработчика → ответ INTERNAL_ERROR и ERROR в журнале. `OnClosed` вызывается ровно один раз в конце `RunAsync`, после `Close()`.
- `SessionManager.Create` без push удаляет прежнюю сессию того же пользователя и сессию, уже связанную с этим соединением. Push «Выполнен вход с другого устройства» и аудит SESSION_REPLACED отправляет `AuthHandlers` (S4a) до `Create` вызовом `TerminateUserAsync`.
- `SessionManager.TerminateAsync`: порядок — удалить сессию (`Connection.Session` становится null), отправить push session.terminated (ошибка отправки — WARN), записать аудит (Details = причина), закрыть соединение при `closeConnection = true`. Поэтому DISCONNECT не пишется для сессий, завершённых этим методом или через logout.
- `AuditService`: строки усекаются по длинам столбцов (Login 20, Action 40, Entity 30, EntityId 30, Details 500, IpAddress 45); ошибка записи не пробрасывается (WARN).
- `Log`: время локальное, формат `[yyyy-MM-dd HH:mm:ss] [LEVEL] текст`; при сбое записи в файл файловый вывод отключается до перезапуска (одно предупреждение в консоль).
- Приватные поля `_camelCase`, file-scoped namespace, одна публичная сущность на файл (раздел 11 ТЗ).
- `Dispatcher`: действие, зарегистрированное с `roles = null`, считается анонимным: токен не проверяется, `RequestContext.Session` равен null, `LastActivityAt` не обновляется (так работает `sys.ping`; для `auth.login` и `auth.register` — то же). Для остальных действий порядок проверок: известное действие (BAD_REQUEST) → токен существует и принадлежит этому соединению (UNAUTHORIZED) → роль (FORBIDDEN + аудит ACCESS_DENIED с Details «Действие …, роль …») → обновление `LastActivityAt` → обработчик. `ApiException` обработчика превращается в ответ с её кодом, любое другое исключение — в INTERNAL_ERROR и ERROR в журнале. Если у запроса нет `Id`, в ответ подставляется пустая строка.
- `Dispatcher.RegisterAll` создаёт группы в порядке полного имени типа (ordinal) и пишет в журнал число групп и действий. Все регистрации выполняются при старте до приёма подключений, поэтому словарь маршрутов не требует блокировок.
- Порядок создания объектов в `Program.cs` (S3c): `AuditService` → `SessionManager(audit)` → `NotificationService(dbOptions, sessions)` → `ServerServices` → `Dispatcher(services)` → `dispatcher.RegisterAll(typeof(Dispatcher).Assembly)` → `TcpServer(services, dispatcher)`; обработчик кадров для `ClientConnection` — `dispatcher.HandleAsync`.

- ProtocolTester: `login` сохраняет токен в памяти; токен привязан к соединению (п. 3.5), поэтому при переподключении (соединение потеряно, следующая команда подключается заново) токен сбрасывается и нужен новый `login`. `ping` и `login` отправляются без токена, `send` — с запомненным токеном (если он есть).
- ProtocolTester: `push` — переключатель. Пока печать выключена, push-кадры копятся в буфере (до 1000, старые отбрасываются); при включении буфер печатается, далее кадры печатаются сразу по приходу. Кадры печатаются как форматированный JSON.
- ProtocolTester: `send` передаёт JSON как есть (`JsonElement`), печатает весь кадр-ответ (включая ok, errorCode, message) форматированным JSON. JSON после имени действия читается до конца строки (пробелы внутри допустимы).
- ProtocolTester: `load` ограничен 1–1000 соединений и 1–600 секунд. Соединения открываются параллельно до начала отсчёта времени теста; неудачные подключения считаются ошибками. Задержка считается только по успешным ответам.

- `auth.login`: проверки по порядку п. 8.1 — формат логина и непустой пароль (VALIDATION) → пользователь есть → не заблокирован (ACCOUNT_BLOCKED) → нет временной блокировки (ACCOUNT_LOCKED, минуты — округление вверх, не менее 1) → пароль. Логин ищется без учёта регистра (сортировка БД); в сессии и аудите используется логин из БД. Аудит: LOGIN_FAILED (Failure) для неизвестного логина (Details «Пользователь не найден»), блокировки учётной записи (в т. ч. заблокированной по п. 8.6), временной блокировки входа и неверного пароля; LOGIN_LOCKED (Failure) — когда неверный пароль исчерпал `MaxFailedAttempts` (LOGIN_FAILED в этом случае не пишется); LOGIN_SUCCESS (Details «Роль …»). При блокировке по неверному паролю сообщение содержит `LockMinutes`.
- `auth.login`: если у пользователя уже есть сессия на другом соединении — ей уходит push session.terminated «Выполнен вход с другого устройства» и пишется SESSION_REPLACED (`SessionManager.TerminateAsync`, соединение не закрывается). Если сессия на этом же соединении — заменяется без push (`SessionManager.Create`). `ClientId` для роли Customer берётся из таблицы Clients.
- `auth.register`: валидация всех полей в порядке п. 6.4 (первая ошибка → VALIDATION); уникальность логина, паспорта, телефона проверяется до записи; User, Client, счёт BYN (баланс 0, лимит `DefaultDailyLimitByn`), подключение «Интернет-банкинг» и приветственное уведомление сохраняются одним `SaveChangesAsync` (одна транзакция БД). Если сервиса «Интернет-банкинг» нет в каталоге — клиент регистрируется без него, пишется WARN. При `DbUpdateException` (параллельная регистрация) поля проверяются повторно и клиент получает точное CONFLICT-сообщение, иначе исключение уходит как INTERNAL_ERROR. Приветственное уведомление пишется напрямую в БД (push не нужен: пользователь не в сети). Дата рождения сохраняется как дата (`.Date`), ФИО — после `Trim`, пустой адрес — как `null`. Аудит REGISTER пишется с UserId и логином нового пользователя.
- `auth.logout`: удаляет сессию (`SessionManager.Remove`), пишет LOGOUT; соединение остаётся открытым, DISCONNECT при его закрытии не пишется.
- `auth.changePassword`: порядок проверок — старый пароль (INVALID_CREDENTIALS «Неверный текущий пароль», аудит PASSWORD_CHANGE с результатом Failure) → новый пароль по `Validators.Password` → новый не равен старому (VALIDATION «Новый пароль должен отличаться от текущего»). Другие сессии пользователя не завершаются (ТЗ этого не требует).
- `profile.update`: телефон занят другим клиентом → CONFLICT «Телефон уже используется»; пустой адрес сохраняется как `null`; ответ — обновлённый `ClientDto`. Доступ только для роли Customer; ClientId берётся из сессии, чужой профиль запросить нельзя.
- Приватный метод `ThrowFirst(params string?[] errors)` (первая ошибка валидации → `ApiException(Validation)`) пока продублирован в `AuthHandlers` и `ProfileHandlers`, см. «Предложения».

- `TransferService.TransferAsync`: порядок — валидация (`Validators.Amount` → `Validators.AccountNumber` → `Validators.Purpose`) → сессия должна быть клиентской (`ClientId`, иначе FORBIDDEN «Операция доступна только клиентам банка») → счёт-источник (нет — NOT_FOUND «Счёт не найден»; чужой — FORBIDDEN «Счёт не принадлежит вам») → счёт получателя (NOT_FOUND «Счёт получателя не найден») → тот же счёт (VALIDATION «Нельзя переводить на тот же счёт») → валюты → транзакция БД. Номер счёта получателя нормализуется (`Trim` + верхний регистр) до проверки формата; пустое назначение заменяется на «Перевод».
- Отклонённые операции (разные валюты, нехватка средств, суточный лимит) пишутся методом `RejectAsync` отдельным контекстом вне транзакции перевода: Status=Rejected, Currency = валюта счёта-источника, RejectReason — «Разные валюты счетов» / «Недостаточно средств» / «Превышен суточный лимит»; аудит TRANSFER с результатом Failure (Details «Отклонён: …»). Сбой записи отклонённой операции только логируется (WARN): клиент всё равно получает бизнес-ошибку. Валюты сравниваются до начала транзакции; баланс и лимит — внутри транзакции по перечитанным счетам.
- Сообщения бизнес-ошибок перевода: CURRENCY_MISMATCH «Перевод возможен только между счетами в одной валюте»; INSUFFICIENT_FUNDS «Недостаточно средств на счёте»; LIMIT_EXCEEDED «Превышен суточный лимит. Остаток лимита: {сумма} {валюта}»; CONFLICT «Операция не выполнена из-за одновременного изменения счёта, повторите». Суммы в сообщениях, уведомлениях и аудите форматируются как «1 234,50» (`N2`, культура ru-RU).
- Перевод и пополнение: до 3 попыток при `DbUpdateConcurrencyException` (RowVersion); каждая попытка — новый контекст, новая транзакция, перечитывание счетов. После трёх неудач — CONFLICT.
- Действия после коммита (`PublishTransferAsync`, `PublishDepositAsync`) выполняются в порядке: аудит → уведомление → push balance.changed. Любой сбой этих шагов пишется как WARN и не отменяет успешную операцию. Уведомление `TransferIn` («Входящий перевод», текст «Поступление {сумма} {валюта} от {Фамилия И.О.}») создаётся, только если счёт получателя принадлежит другому клиенту; при переводе между своими счетами оба push balance.changed уходят одному пользователю. При пополнении уведомление `Deposit` («Пополнение счёта», «Счёт {номер} пополнен на {сумма} {валюта}»).
- Аудит денежных операций: Entity «Transaction», EntityId — Id операции; Details перевода — «{сумма} {валюта}: {счёт отправителя} → {счёт получателя}», пополнения — «{сумма} {валюта} на счёт {номер}».
- `TransactionDto` из `TransferAsync`: Direction=«Out», BalanceAfter = остаток отправителя, FromClientName — полное имя отправителя, ToClientName — полное имя при переводе между своими счетами, иначе «Фамилия И.О.»; InitiatedBy = ФИО из сессии. Из `DepositAsync`: Direction=«In», BalanceAfter = новый остаток, FromAccountNumber = null, ToClientName — полное имя владельца (оператор видит полностью).
- `DepositAsync`: примечание проверяется `Validators.Purpose` (≤ 140, как столбец Purpose); пустое заменяется на «Пополнение счёта». Роль Operator проверяет Dispatcher, сервис её повторно не проверяет.
- `accounts.transactions` / `accounts.statement`: фильтры `From`/`To` берутся по календарной дате (`.Date`), время игнорируется; границы суток — по локальному времени сервера (как суточный лимит), `To` включительно. Клиент (S9c) должен передавать дату как `new DateTime(год, месяц, день)` без часового пояса: сериализатор считает Unspecified временем UTC и не меняет дату, а Local сместил бы её в UTC.
- `accounts.transactions`: сортировка по `CreatedAt` и `Id` по убыванию; без `AccountId` — операции по всем своим счетам (Direction и BalanceAfter = null); с `AccountId` — только по этому счёту (Direction «Out» для исходящих, «In» для входящих, BalanceAfter — остаток этого счёта после операции). Размер страницы ограничен `Normalize()` (1…200). `AccountNumber` для клиента игнорируется.
- `accounts.statement`: период обязателен (`From`, `To` не default), `To` не раньше `From`, не более 366 календарных дней (VALIDATION «Период выписки не более 366 дней»); строк не более 1000, иначе VALIDATION «Слишком много операций за период, сократите период»; сортировка по возрастанию даты; Direction и BalanceAfter заполнены всегда (счёт обязателен).
- Видимость операций клиенту: исходящие со своих счетов (в том числе отклонённые) и только успешные входящие. Отклонённый перевод другого клиента в адрес своего счёта получателю не показывается.
- Маскирование: номера счетов в операциях не скрываются; имя владельца чужого счёта и имя инициатора, если это не сам клиент, выдаются как «Фамилия И.О.» (`TransferService.MaskName`). Для оператора имена полные.
- Чужой или несуществующий счёт в `accounts.transactions` / `accounts.statement`: NOT_FOUND «Счёт не найден» / FORBIDDEN «Счёт не принадлежит вам». Аудит ACCESS_DENIED при этом не пишется (его пишет только Dispatcher при неподходящей роли).
- `accounts.setLimit`: лимит от 1 до `Constants.MaxDailyLimit`, не более двух знаков после запятой (VALIDATION «Суточный лимит: от 1 до 1 000 000»); до 3 попыток при `DbUpdateConcurrencyException`, затем CONFLICT; аудит LIMIT_CHANGE (Entity «Account», Details «Счёт {номер}: лимит {старый} → {новый} {валюта}»); клиенту уведомление и push не отправляются (ТЗ не требует). Лимит ниже уже потраченного за сутки допускается. Ответ — `AccountDto` с актуальным `SpentToday`.
- `accounts.my`: счета по `OpenedAt`, затем `Id`; `SpentToday` — `TransferService.SpentTodayAsync` по каждому счёту.
- `accounts.deposit` и `transfers.execute` целиком делегируют `TransferService` (создаётся в конструкторе группы: `new TransferService(s)`); валидация и бизнес-ошибки — в сервисе.
- `notifications.*`: только роль Customer; выборка всегда по `UserId` из сессии. `notifications.list` — `CreatedAt` и `Id` по убыванию, размер страницы по `Normalize()`; `OnlyUnread` оставляет непрочитанные. `notifications.markRead`: нет такого уведомления — NOT_FOUND «Уведомление не найдено», чужое — FORBIDDEN «Уведомление вам не принадлежит», уже прочитанное — успех без изменений. `notifications.markAllRead` — один `ExecuteUpdateAsync`. Аудит не пишется (таких действий нет в п. 8.7). Другим сессиям пользователя push об изменении счётчика не отправляется.
- `services.list`: поиск — подстрока в названии или описании; категория — точное совпадение; клиент всегда получает только активные сервисы с `IsConnected` (есть подключение Active) и `HasPendingApplication` (заявка ConnectService в статусе New или InReview); оператору и администратору оба признака false, `OnlyActive` для них работает; сортировка по `Category`, затем `Name`.
- `services.my`: все подключения клиента (и Active, и Disconnected), `ConnectedAt` и `Id` по убыванию; `ClientServiceDto.Id` — идентификатор записи `ClientService` (его же принимает `services.disconnect`).
- `services.disconnect`: нет записи — NOT_FOUND «Подключение не найдено», чужая — FORBIDDEN «Подключение вам не принадлежит», уже отключена — CONFLICT «Сервис уже отключён»; аудит SERVICE_DISCONNECT (Entity «ClientService», Details «Сервис «{название}»»).
- `services.save`: поля обрезаются по краям, пустые «Требования» сохраняются как `null`; порядок проверок: название → описание → категория (должна входить в `Constants.ServiceCategories`, иначе «Недопустимая категория») → плата → требования (≤ 300, «Требования не длиннее 300 символов»); `Id = 0` — создание, несуществующий или отрицательный `Id` — NOT_FOUND «Сервис не найден»; название уникально без учёта регистра (по сортировке БД), иначе CONFLICT «Сервис с таким названием уже существует»; деактивация уже подключённым сервис не отключает; ответ — `ServiceDto` без признаков клиента; аудит SERVICE_CREATE / SERVICE_UPDATE (Entity «Service», Details ««{название}», {категория}, {плата} BYN/мес, активен|неактивен»).
- `applications.create`: комментарий обрезается, пустой — `null`, ≤ 300 символов. Тип заявки вне `ApplicationType` — VALIDATION «Некорректный тип заявки». ConnectService: без `ServiceId` — VALIDATION «Выберите сервис»; нет сервиса — NOT_FOUND «Сервис не найден»; неактивный — CONFLICT «Сервис недоступен для подключения»; уже подключён — CONFLICT «Услуга уже подключена»; есть заявка New/InReview на этот сервис — CONFLICT «Заявка уже подана». OpenAccount: валюта приводится к верхнему регистру и проверяется `Validators.Currency`; счетов не меньше `MaxAccountsPerClient` — CONFLICT «Достигнут лимит счетов»; есть заявка New/InReview на ту же валюту — CONFLICT «Заявка уже подана». Лишнее поле (`ServiceId` при OpenAccount, `Currency` при ConnectService) игнорируется и не сохраняется. После сохранения: аудит APPLICATION_CREATE (Entity «Application», Details «Заявка №N: …»), push `application.created` всем операторам онлайн (тот же `ApplicationDto`, что получает клиент).
- `applications.my` / `applications.queue`: сортировка `CreatedAt` и `Id` по убыванию; фильтры `Status`, `Type`, `From`/`To` (по календарной дате, как в операциях), `Search` — подстрока в ФИО клиента или названии сервиса (в `my` тоже). Счётчик новых заявок оператора — `TotalCount` ответа `applications.queue` со `Status = New`.
- `applications.get`: нет заявки — NOT_FOUND «Заявка не найдена»; чужая для клиента — FORBIDDEN «Заявка вам не принадлежит».
- `OperatorName` в `ApplicationDto` для клиента выдаётся как «Фамилия И.О.» (как маскирование инициатора операций), для оператора — полностью. Поток `application.created` идёт операторам и содержит ФИО клиента полностью.
- `applications.takeInReview`: условный `UPDATE … WHERE Status = New` (атомарно); не найдено — NOT_FOUND, иначе (в работе, одобрена, отклонена, в том числе у этого же оператора) — CONFLICT «Заявка уже взята в работу или обработана». Клиенту — push `application.changed` (уведомление в БД не создаётся, п. 8.4). Аудит APPLICATION_REVIEW.
- `applications.decide`: отклонение требует комментарий ≥ 5 символов (`Validators.Reason`, VALIDATION), одобрение — комментарий необязателен, ≤ 300. Уже Approved/Rejected — CONFLICT «Заявка уже обработана»; InReview у другого оператора — CONFLICT «Заявка взята в работу оператором {ФИО}»; потеря гонки на захвате — CONFLICT «Заявка уже обработана или взята в работу другим оператором». Одно решение выполняется в транзакции БД: захват заявки условным `UPDATE` (из New или из InReview у этого же оператора), затем для ConnectService — повторная проверка активного подключения и создание `ClientService`, для OpenAccount — повторная проверка лимита счетов и создание `Account` (баланс 0, лимит `DefaultDailyLimitByn` для BYN, иначе `DefaultDailyLimitForeign`, номер из `AccountNumberGenerator`); любая ошибка откатывает всё, включая статус заявки.
- После коммита решения: аудит APPLICATION_APPROVE / APPLICATION_REJECT (Details «Заявка №N: {описание}; комментарий: …»), уведомление клиенту (`NotificationType.ApplicationStatus`, заголовок «Заявка одобрена» / «Заявка отклонена», текст «{Подключение сервиса «X» | Открытие счёта в Y}. Комментарий оператора: …»), затем push `application.changed`. Сбой уведомления или push пишется в журнал как WARN и ответ не меняет.
- Требование заказчика к ответам исполнителя: в каждом ответе по подэтапу нейросеть сразу пишет полный текст команд, которые человеку нужно выполнить для проверки (по окнам ProtocolTester, с готовыми JSON), и ожидаемый результат по каждой команде — так же, как она выдаёт структуру корневой папки; ссылка на раздел «Следующий шаг» этого файла вместо команд не допускается. В «Следующем шаге» остаётся краткий вариант сценария.
- `clients.search`: поиск — подстрока (без учёта регистра, по сортировке БД) в ФИО, логине, телефоне или паспорте; `Status` фильтрует по статусу учётной записи; сортировка по ФИО, затем `Id`; `AccountsCount` — все счета клиента, `ServicesCount` — только подключения со статусом Active.
- `clients.get`: нет клиента — NOT_FOUND «Клиент не найден»; счета по `OpenedAt`, затем `Id`, с `SpentToday`; сервисы — все подключения (и Active, и Disconnected), `ConnectedAt` и `Id` по убыванию.
- `clients.setBlocked` (`Id` — ClientId): при блокировке обязательна причина ≥ 5 символов и не более 300 (VALIDATION «Укажите причину (не менее 5 символов)» / «Причина не длиннее 300 символов»); блокировка уже заблокированного — CONFLICT «Клиент уже заблокирован», разблокировка активного — CONFLICT «Клиент не заблокирован»; нет клиента — NOT_FOUND. Блокировка: статус Blocked сохраняется, затем сессия клиента завершается push `session.terminated` («Ваша учётная запись заблокирована», соединение не закрывается), аудит CLIENT_BLOCK (Entity «Client», Details «Клиент {ФИО} ({логин}): {причина}»). Разблокировка: статус Active, `FailedAttempts = 0`, `LockedUntil = null`, аудит CLIENT_UNBLOCK. Отдельная запись SESSION_* аудита при блокировке не пишется.
- `operations.list`: все операции (в том числе отклонённые, в том числе отклонённые переводы, адресованные счёту); `AccountId` — операции, где счёт отправитель или получатель; `AccountNumber` — подстрока номера (верхний регистр) отправителя или получателя; `From`/`To`/`Type`/`Status` как в `accounts.transactions`; сортировка `CreatedAt`, `Id` по убыванию; имена и инициатор полностью; `Direction` и `BalanceAfter` только при заданном `AccountId` (Direction «Out», если счёт — отправитель, иначе «In»).

- `reports.applications` / `reports.operations`: период по календарным датам (`From.Date`, `To.Date`, время игнорируется), включительно; границы суток — по локальному времени сервера (`TransactionMapper.DayStartUtc`), как в выписке и суточном лимите. Проверки: `From`/`To` не default (VALIDATION «Укажите период отчёта»), годы 2000…2200 («Некорректный период отчёта»), `To` не раньше `From` («Дата окончания периода раньше даты начала»), не более `ReportMaxDays` = 366 дней («Период отчёта не более 366 дней»). Клиент (S13) передаёт даты как `new DateTime(год, месяц, день)` без часового пояса (см. соглашение для выписки).
- `reports.applications`: учитываются заявки, созданные в периоде (по `CreatedAt`); `Total` — их число; `ByStatus` — по текущему статусу, всегда все 4 статуса в порядке перечисления (Новая, На рассмотрении, Одобрена, Отклонена), нули включительно; `ByType` — оба типа (Подключение сервиса, Открытие счёта); `ByDay` — все дни периода по возрастанию, нули включительно, `Count` — заявок, созданных в этот день. Сумма `ByStatus`, `ByType` и `ByDay` равна `Total`.
- `reports.operations`: учитываются операции, созданные в периоде. `ByCurrency` — всегда все валюты из `Constants.Currencies` (BYN, USD, EUR), нули включительно; суммы и количества только успешных операций (переводы и пополнения отдельно); `RejectedCount` — число отклонённых операций за период (по всем валютам); `ByDay` считает все операции периода (успешные и отклонённые), чтобы число совпадало с журналом операций (TC28).
- В отчётах `From`, `To` и `DayValue.Date` — начало соответствующих локальных суток сервера в UTC (`Kind=Utc`): клиентский `LocalDateConverter` (UTC → локальное, параметр `d`) покажет правильную дату при том же часовом поясе, что и у сервера. `From` и `To` в ответе — нормализованные границы запрошенного периода (`To` — начало последних суток периода).
- `reports.adminStats`: `UsersByRole` — все 3 роли (Клиент, Оператор, Администратор), нули включительно; `BlockedUsers` — пользователи со статусом Blocked (все роли); `ClientsCount` — число профилей клиентов; `ServicesTotal`/`ServicesActive` — по каталогу; `ApplicationsByStatus` — за всё время, все 4 статуса; `OperationsLast7Days` — ровно 7 точек (с `сегодня − 6` по сегодня, сутки по локальному времени сервера), `Count` — все операции за день (как в `reports.operations`); `OnlineSessions` — `SessionManager.Count` (включая сессию самого администратора).
- Отчёты не пишут аудит (в п. 8.7 нет такого действия) и не отправляют push. Все выборки — `AsNoTracking`; группировка по дням выполняется в памяти (даты читаются из БД, затем группируются по локальной дате), так как SQL-группировка по локальным суткам зависит от часового пояса сервера.

- `users.list`: поиск — подстрока (по сортировке БД) в логине или ФИО; фильтры `Role`, `Status`; сортировка по `Login`, затем `Id`; в список входят и клиенты (с `ClientId`), и сотрудники; размер страницы по `Normalize()`.
- `users.create`: порядок проверок — логин → пароль → ФИО → роль (только Operator или Administrator, иначе VALIDATION «Роль: Оператор или Администратор»); занятый логин — CONFLICT «Логин уже занят» (при параллельном создании — повторная проверка после `DbUpdateException`); ФИО сохраняется после `Trim`; статус Active. Аудит USER_CREATE (Entity «User», Details «Сотрудник {логин} ({ФИО}), роль {Роль}»). Ответ — `UserDto` с `ClientId = null`.
- `users.update`: порядок — ФИО → роль → пользователь (NOT_FOUND «Пользователь не найден») → клиент (FORBIDDEN «Изменять можно только сотрудников») → своя роль (FORBIDDEN «Нельзя менять свою роль»; своё ФИО менять можно). Если ничего не изменилось, ответ возвращается без записи и без аудита. При смене роли активная сессия пользователя завершается push `session.terminated` («Ваша роль изменена. Войдите заново»), потому что роль в `Session` неизменяема; отдельной записи SESSION_* нет. Аудит USER_UPDATE (Details «{логин}: ФИО «…» → «…»; роль X → Y»).
- `users.setBlocked` (`Id` — UserId): при блокировке причина ≥ 5 и ≤ 300 символов (как в `clients.setBlocked`); нет пользователя — NOT_FOUND; блокировка себя — FORBIDDEN «Нельзя заблокировать себя»; повторная блокировка — CONFLICT «Пользователь уже заблокирован», разблокировка активного — CONFLICT «Пользователь не заблокирован». Блокировка завершает сессию push `session.terminated` («Ваша учётная запись заблокирована»), без отдельной записи SESSION_*. Разблокировка сбрасывает `FailedAttempts` и `LockedUntil`. Администратор может блокировать любого пользователя, включая оператора и клиента.
- Аудит `users.setBlocked`: для сотрудников USER_BLOCK / USER_UNBLOCK (Entity «User», EntityId — UserId, Details «Сотрудник {ФИО} ({логин}): {причина}»); если целевой пользователь — клиент, пишутся CLIENT_BLOCK / CLIENT_UNBLOCK (Entity «Client», EntityId — ClientId, Details «Клиент {ФИО} ({логин}): {причина}»), как при блокировке оператором через `clients.setBlocked`, чтобы журнал по CLIENT_* был полным.
- `users.resetPassword`: новый пароль проверяется `Validators.Password`; можно сбросить пароль любому пользователю, кроме себя (FORBIDDEN «Свой пароль меняется в профиле»); сбрасываются `FailedAttempts` и `LockedUntil`, активная сессия пользователя завершается push («Пароль сброшен администратором. Войдите заново»), отдельной записи SESSION_* нет. Аудит PASSWORD_RESET (Entity «User», Details «Пароль пользователя {логин} сброшен», пароль в журнал не пишется).
- `audit.list`: `From`/`To` — по календарной дате, включительно, границы суток по локальному времени сервера (`TransactionMapper.DayStartUtc`); годы 2000…2200 (VALIDATION «Некорректный период»), `To` не раньше `From` (VALIDATION «Дата окончания периода раньше даты начала»); `UserLogin` — подстрока по снимку логина в записи (`AuditLogs.Login`); `Action` — точное совпадение (по сортировке БД); сортировка `CreatedAt`, затем `Id` по убыванию; размер страницы по `Normalize()` (клиентский экран задаёт 50). Сам запрос `audit.list` аудит не пишет.

- ProtocolTester `smoke` (S6c): сценарий не меняет демо-данные (пароль и балансы ivanov, sidorova, operator, admin остаются прежними). На каждый запуск регистрируется временный клиент `smk<8 цифр>` (пароль `Smoke123!`, затем меняется на `Smoke456!`) и создаётся временный сотрудник `smo<8 цифр>`; при CONFLICT логин, паспорт и телефон подбираются заново (до 3 попыток). Повторный запуск без `--recreate-db` возможен.
- `smoke`: порядок — ping, регистрация, входы (ivanov, operator, admin, временный клиент), профиль, счета, каталог, две заявки (подключение сервиса и открытие счёта BYN), очередь, взятие в работу, одобрение обеих, клиенты, пополнение 100,00, перевод 40,00 между своими счетами, лимит 1500, история, выписка, журнал операций, уведомления, отключение сервиса, отчёты за 7 дней, каталог админа (создание и деактивация сервиса `Smoke <цифры>`), пользователи (создать, список, изменить роль, блокировка, разблокировка, сброс пароля), смена пароля клиента, блокировка клиента оператором (вход → ACCOUNT_BLOCKED), разблокировка, вход, выход (токен → UNAUTHORIZED), журнал аудита, проверка доступа.
- `smoke`: вывод — две таблицы (действия: `Действие | Роль | Результат | Примечание`; проверки доступа: `Вызов | Ожидание | Результат | Примечание`), строка печатается сразу после шага. Результат шага: OK, FAIL (с причиной: код и сообщение сервера или текст проверки) или SKIP (не создано нужное предыдущим шагом). Итог: действий OK из 40, FAIL, пропущено, не выполнено; проверок доступа OK из N; строка `SMOKE: OK`/`SMOKE: FAIL`. Действие считается пройденным, если все его строки OK. При обрыве сети шаги прекращаются, печатается «Сценарий прерван: …».
- `smoke`: проверки доступа (TC25) — ivanov → users.list, audit.list, accounts.deposit; operator → services.save, users.list; admin → transfers.execute; все ожидают FORBIDDEN. Запись ACCESS_DENIED в аудите проверяется по приросту `TotalCount` (`audit.list` с `Action = ACCESS_DENIED`) на 6 записей, без сравнения часов клиента и сервера; перед повторным чтением пауза 300 мс.
- `smoke`: push не проверяется (ручные сценарии TC); сам `smoke` не использует соединение и токен интерактивного `login`.
- `smoke`: служебные даты (выписка, отчёты) передаются как `new DateTime(год, месяц, день)` без часового пояса — по соглашению для фильтров по дням.
- Требование заказчика (решение по S7c, вариант B): контракт 9.2 ссылается на `ToastService` (S7d) из `AsyncRelayCommand` и на `NetworkClient`/`ApiClient` (S8a) из `AppState`, поэтому `AsyncRelayCommand` выдаётся в S7d (вместе с `ToastService`), а `AppState` — в S8a. Заглушки запрещены правилом 3.
- Client (S7c): конвертеры подключаются через `{x:Static infra:XxxConverter.Instance}` (`xmlns:infra="clr-namespace:BankHub.Client.Infrastructure"`), отдельные ресурсы-экземпляры не нужны. Параметр `"invert"` переворачивает результат конвертеров видимости.
- Client (S7c): `MoneyConverter` всегда использует культуру ru-RU независимо от культуры привязки; групповой разделитель — неразрывный пробел (как в .NET для ru-RU). Строковый параметр добавляется как валюта: `ConverterParameter=BYN` → «1 234,50 BYN». `ConvertBack` убирает любые пробельные символы и принимает «.» как запятую.
- Client (S7c): `LocalDateConverter` считает `DateTime` с Kind=Unspecified временем UTC (как сериализатор), Local не пересчитывает; формат `dd.MM.yyyy HH:mm`, параметр `d` — `dd.MM.yyyy`.
- Client (S7c): `StatusBackgroundConverter` / `StatusForegroundConverter` принимают значение любого из перечислений: ApplicationStatus (New — синий, InReview — жёлтый, Approved — зелёный, Rejected — красный), TransactionStatus (Success — зелёный, Rejected — красный), UserStatus (Active — зелёный, Blocked — красный), ClientServiceStatus (Active — зелёный, Disconnected — серый), AuditResult (Success — зелёный, Failure — красный); всё остальное (в том числе Role) — серый. Кисти берутся из ресурсов приложения: фон — PrimaryLightBrush / WarningBgBrush / SuccessBgBrush / DangerBgBrush / MutedBgBrush, текст — PrimaryDarkBrush / WarningBrush / SuccessBrush / DangerBrush / MutedBrush; если ресурс не найден (режим конструктора) — прозрачная кисть.
- Client (S7c): `PagerViewModel` — команды `NextCommand`/`PrevCommand` меняют `Page`, вызывают `reloadAsync` и блокируются на время загрузки. Ошибки запроса должен обрабатывать сам `reloadAsync` (показать тост); если исключение всё же вышло, пагинатор возвращает прежний номер страницы и пишет строку в `Debug`. Страница после ответа сервера сама задаёт `TotalCount`; при смене фильтров вызывает `Reset()`, затем перезагружает данные. Размер страницы приводится к диапазону 1…`MaxPageSize`.
- Client (S7c): `ViewModelBase.IsBusy` — `protected set`; страницы меняют его в `LoadAsync` (`try … finally`). `DialogViewModel.ServerError` публичный (`set`), `DialogWindow` (S7d) показывает плашку, когда строка не пуста (`StringEmptyToVisibilityConverter`).

- Client (S7d): тосты (`ToastService`) — отдельные прозрачные окна без активации, владелец — активное окно приложения. Пока открыт диалог, владельцем становится `DialogWindow`, поэтому тост всегда виден поверх затемнения (ошибки и push не прячутся за диалогом); тост, созданный до открытия диалога, закрывается сам за 4–6 с, а созданный во время диалога закрывается вместе с ним. Для «успеха» страница показывает тост после закрытия диалога — он принадлежит основному окну. Решение заказчика: «как уместно» (вариант A).
- Client (S7d): `DialogService.ShowAsync` показывает окно через `ShowDialog` (цикл сообщений внутри), возвращаемая задача уже завершена; поэтому вызывать его можно и из `AsyncRelayCommand`, и из обычных обработчиков. Из не-UI потока вызов маршалируется в UI-поток.
- Client (S7d): `DialogWindow` занимает область окна-владельца (Normal — его границы; развёрнутое — экранные координаты содержимого, чтобы окно не «прыгало» на другой монитор) и рисует затемнение; позицию задаёт `DialogService`, размеры и позицию в разметке не задавать. Вложенные диалоги (диалог из диалога) допустимы: владельцем становится верхний `DialogWindow`.
- Client (S7d): закрытие диалога откладывается (`Dispatcher.BeginInvoke`), чтобы не пересекаться с закрытием по Esc (кнопка `IsCancel`) и с завершением команды; пока `DialogHostViewModel.IsBusy` (идёт `ConfirmAsync`), окно закрыть нельзя (включая Alt+F4). После открытия фокус ставится на первое поле; если полей нет (диалог подтверждения), фокус остаётся на окне, чтобы Enter срабатывал на основной кнопке, а не на «Отмена».
- Client (S7d): `ConfirmAsync` — это `ConfirmDialogViewModel` + `DataTemplate` в `Templates.xaml` (текст вопроса, максимальная ширина 420); отдельного `ConfirmDialogView` в `Views/Dialogs` нет (ТЗ: «внутри DialogService.ConfirmAsync»).
- Client (S7d): для содержимого диалогов (Views/Dialogs/*) действует правило: ширину задаёт содержимое (карточка 420–760); если высота может превысить ~500, содержимое диалога оборачивается в `ScrollViewer` с `MaxHeight` само (карточка `DialogWindow` не прокручивается). Касается `ClientDetailDialog` (S10b).
- Client (S7d): `AsyncRelayCommand` показывает ошибки тостом «Ошибка» + текст сервера; внутри диалога ошибки `ApiException` перехватывает `DialogHostViewModel` (красная плашка), тост там не показывается.
- Client (S7d): `PagerControl` и `EmptyStateControl` — в `Views/Controls` (namespace `BankHub.Client.Views.Controls`); `PagerControl` всегда показывает «Стр. 1 из 1» и «Всего: 0» при пустом списке, скрывать его при необходимости должна страница.

- Client (S8a): `NetworkClient` хранит состояние каждого соединения в отдельном приватном объекте (TcpClient, поток, токен отмены, блокировка записи, словарь ожидающих запросов), поэтому после `Close()` или обрыва «хвосты» старого соединения (его цикл чтения, ping) не влияют на новое. Один `NetworkClient` — одно соединение; `ConnectAsync` при живом соединении закрывает его без события `Disconnected`.
- Client (S8a): `Disconnected` поднимается ровно один раз при обрыве, не вызванном `Close()` (сервер закрыл соединение, обрыв сети, битый кадр, ошибка записи). Порядок событий в UI-потоке сохраняется (`Dispatcher.BeginInvoke`, один приоритет): при остановке сервера сначала `PushReceived` с `session.terminated`, затем `Disconnected`. Исключения подписчиков событий перехватываются и пишутся в `Debug`, UI-поток они не роняют.
- Client (S8a): таймаут запроса `RequestTimeoutSeconds` (10 с) покрывает запись и ожидание ответа. Таймаут ожидания ответа соединение не закрывает (поздний ответ отбрасывается). Отмена или ошибка посреди записи закрывает соединение (в потоке мог остаться неполный кадр) и приводит к `Disconnected`. Запрос на уже закрытом соединении сразу получает NETWORK_ERROR «Соединение с сервером потеряно», а не ждёт таймаут.
- Client (S8a): `sys.ping` каждые `PingIntervalSeconds` (30 с) шлёт цикл `NetworkClient`; ошибки ping только пишутся в `Debug` (обрыв обнаруживает цикл чтения). Ping работает и на экране входа (до `auth.login`), токен в нём не передаётся.
- Client (S8a): `ApiClient` не сохраняет токен и пользователя: после `AuthLoginAsync` вызывающий код (`LoginViewModel`, S8c) сам записывает `AppState.Token`, `CurrentUser`, `PreviousLoginAt`. Пока `AppState.Token` пуст, защищённые методы отправляют `token = null` и получают UNAUTHORIZED от сервера.
- Client (S8a): ответ без `payload` или с `null` там, где метод возвращает данные, считается ошибкой протокола (`ApiException` BAD_REQUEST «Ответ сервера не содержит данных»); битый JSON ответа — BAD_REQUEST «Некорректный ответ сервера». Пустой список приходит как `[]`, поэтому проблем не создаёт.
- Client (S8a): для страниц и окон следующих подэтапов: события `AppState.Api` подписывать в `LoadAsync` (или при создании окна/оболочки) и отписывать в `OnLeave` (или при выходе); `AppState.Reset()` экземпляры `Api`/`Network` не пересоздаёт, поэтому подписки, оставшиеся от прежнего сеанса, продолжат получать push. `App` подписывается на `AppState.Api.SessionTerminated` один раз в `OnStartup`.

- Client (S8b): `RegisterViewModel` не зависит от окна входа: возврат ко входу — делегат `Action<string?> returnToLogin` из конструктора. `LoginViewModel` (S8c) создаёт `RegisterViewModel(login => …)`, показывает `RegisterView` как содержимое окна и после возврата подставляет полученный логин в поле входа. В `Templates.xaml` пара «RegisterViewModel → RegisterView» добавляется в S8c вместе с окном входа (страницей оболочки форма не является).
- Client (S8b): форма регистрации проверяет поля через `Validators`, строковые значения перед проверкой и отправкой обрезаются (`Trim`), пароль не обрезается. Поле считается проверенным при установке значения (с `UpdateSourceTrigger=LostFocus` — то есть при потере фокуса); при отправке проверяются все поля подряд, при ошибках запрос не уходит. Пароль проверяется при потере фокуса, а при вводе — только если ошибка уже показана; повтор пароля — «Пароли не совпадают» (текст не из ТЗ). Паспорт вводится в верхнем регистре (`CharacterCasing="Upper"`). Пустой адрес уходит как `null`. Дата рождения не пустая: незаполненная дата даёт сообщение `Validators.BirthDate` «Регистрация доступна с 18 лет».
- Client (S8b): если соединения нет, регистрация сама подключается к `AppState.Host:Port`; ошибка подключения показывается в `FormError` («Не удалось подключиться к серверу …»). После успеха соединение остаётся открытым для входа. Конфликты уникальности от сервера (п. 8.2) раскладываются по полям по тексту сообщения (содержит «паспорт» / «телефон» / «логин»), остальные ошибки сервера — в `FormError`; тост ошибки не показывается (ошибка на форме), успех — тост «Регистрация завершена. Войдите в систему».
- Client (S8b): раскладка формы в две колонки: Логин | Дата рождения; ФИО (на всю ширину); Паспорт | Телефон; Email (на всю ширину); Адрес (на всю ширину); Пароль | Повторите пароль. Email сделан во всю ширину, чтобы в сетке не оставалось пустой ячейки (ТЗ требует во всю ширину только ФИО и адрес). На время запроса вся форма отключается (`IsBusy`).
- Client (S8c): `client.settings.json` читается и пишется приватно в `LoginViewModel` (`System.Text.Json`, путь `Path.Combine(AppContext.BaseDirectory, "client.settings.json")`, регистронезависимое чтение, отступы при записи). `App` файл не читает: `AppState.Host`/`Port` выставляет конструктор `LoginViewModel` до показа окна. Ошибки чтения (нет файла, битый JSON, нет прав) игнорируются — берутся значения по умолчанию `127.0.0.1:5050`; ошибка записи показывается в `FormError`.
- Client (S8c): значения полей «Адрес сервера» и «Порт» применяются к `AppState` перед любым сетевым действием (вход, проверка соединения, сохранение), а не только по кнопке «Сохранить»: иначе введённый адрес игнорировался бы до сохранения файла. Проверки: пустой адрес → «Укажите адрес сервера»; порт не число или вне 1…65535 → «Порт должен быть числом от 1 до 65535» (тексты не из ТЗ).
- Client (S8c): кнопка «Войти» — `IsDefault`, поля логина и пароля обновляют привязку на каждый символ (`PropertyChanged`), поэтому Enter срабатывает на актуальных значениях (в отличие от формы регистрации с `LostFocus`). Пароль передаётся в модель из `PasswordBox` кодом формы (второй обработчик, как в S8b).
- Client (S8c): после успешного входа показываются тосты «Добро пожаловать, {Имя Отчество}!» и, если есть `PreviousLoginAt`, «Последний вход: {дата}» (`LocalDateConverter.Format`); {Имя Отчество} берётся из ФИО (части 2 и 3 через пробел). Причина session.terminated — жёлтая плашка (`WarningBg`) в области формы, текст сервера показывается как есть.
- Client (S8c): «Проверить соединение» подключается (`NetworkClient.ConnectAsync`) и шлёт `sys.ping`; успех — тост «Сервер доступен» + «host:port», ошибка — тост «Сервер недоступен» + текст ошибки (ошибка на форме не дублируется). «Сохранить» пишет файл и показывает тост «Настройки сохранены».

## Накопленный опыт

| № | Подэтап | Симптом (текст ошибки) | Причина | Исправление | Файлы |
| --- | --- | --- | --- | --- | --- |
| 1 | S0 | CS1056 (недопустимый символ) в начале файла | При выдаче файла в начало попал текст «\xef\xbb\xbf» вместо BOM | Не вставлять BOM в текст ответа литералом; файлы `.cs` выдавать без видимых символов в начале (Visual Studio сохранит кодировку по .editorconfig) | src/BankHub.Server/Program.cs, src/BankHub.ProtocolTester/Program.cs |
| 2 | S0 | NU1301 при `dotnet restore` для BankHub.Server (нет связи с api.nuget.org, «response ended prematurely») | Проблема сети заказчика, не кода | Устранена: восстановление и сборка всего решения проходят. Если повторится — повторить `dotnet restore`, при необходимости проверить источник пакетов (`dotnet nuget list source`), прокси/VPN | src/BankHub.Server/BankHub.Server.csproj |
| 3 | S7a | MC6002: нераспознанный тег "x:Double" в пространстве имен http://schemas.microsoft.com/winfx/2006/xaml | В WPF нет `x:Double` (он есть только в Silverlight/UWP) | В XAML-словарях числа объявлять как `sys:Double` с `xmlns:sys="clr-namespace:System;assembly=System.Runtime"` | src/BankHub.Client/Resources/Typography.xaml |
| 4 | S8a | CS0103: Имя "IOException" не существует в текущем контексте (NetworkClient.cs, строки 68 и 146) | В проектах WPF (`net10.0-windows`, `UseWPF=true`) `System.IO` не входит в неявные `using` (конфликт имён с типами WPF), хотя в консольных проектах Server и ProtocolTester он подключается через ImplicitUsings | В каждом клиентском файле, где используются типы `System.IO` (`IOException`, `File`, `Path`, `Stream`, `Directory` и т. п.), добавлять явный `using System.IO;`. Касается, в частности, FileDialogService, чтения и записи client.settings.json, экспорта CSV (S12e) | src/BankHub.Client/Network/NetworkClient.cs |

## Решения и отклонения от ТЗ

- S0: оба временных Program.cs выданы повторно (см. «Накопленный опыт», № 1) — допустимое переписывание (раздел 16.1).
- S3a: перегрузка `AuditService.WriteAsync(RequestContext ctx, …)` из контракта 9.1 не компилируется до появления `RequestContext` (S3b). Поэтому `AuditService` выдан как `sealed partial`, а перегрузка выдана в S3b отдельным файлом `Services/AuditService.Context.cs` (вторая часть partial). Публичный API после S3b совпадает с контрактом.
- S3b: `RequestContext.Payload<T>()` при отсутствующем payload возвращает `new T()` (контракт 9.1 этого не оговаривает; нужно для запросов без параметров и со значениями по умолчанию). Проверка «payload десериализуется» из п. 7 выполняется не в Dispatcher (тип запроса ему неизвестен), а при вызове `Payload<T>()` в обработчике; результат для клиента тот же: BAD_REQUEST «Некорректные данные запроса».
- S3b: конструктор `SystemHandlers(ServerServices s)` не сохраняет параметр (sys.ping не использует сервисы); сигнатура сохранена ради единообразия групп и поиска через `Activator.CreateInstance(type, services)`.
- S3b: `Dispatcher.Register` бросает `InvalidOperationException` при повторной регистрации действия (в контракте не оговорено; ошибка обнаруживается при старте сервера, а не как незаметная перезапись).
- S3c: `Program.cs` переписан целиком (допустимое переписывание, раздел 16.1: S0 → S3c). Баннер выводится через `Log.Info`, а не `Console.WriteLine` (правило 5 раздела 11 ТЗ запрещает прямой вывод в консоль вне `Log`, `ServerConsole`, ProtocolTester). Строка «Сервер запущен на {Host}:{Port}» пишется в `TcpServer.RunAsync` после успешного `Start()` листенера (а не раньше), чтобы она не появлялась при ошибке занятого порта.
- S3c: соединения `ClientConnection` работают на собственном токене отмены `TcpServer`, а не на токене остановки из `Program.cs`. Иначе при остановке они закрылись бы до отправки push «Сервер остановлен». Закрывает их `TcpServer.StopAsync` (`TerminateAllAsync` с закрытием, затем `Close()` оставшимся, ожидание до 5 с).
- S3c: превышение `MaxConnections` определяется по числу объектов в собственном словаре соединений `TcpServer` (а не по `ServerStats.CurrentConnections`, которое растёт только при старте `RunAsync` и допускает гонку). Отклонённое соединение закрывается сразу, пишется WARN; в `ServerStats` оно не попадает.
- S3c: `OnClosed` соединения удаляет его из словаря, снимает сессию через `SessionManager.Remove` и пишет аудит DISCONNECT (только если сессия ещё была, т. е. не завершена через `TerminateAsync` или logout; см. «Принятые соглашения»).
- S3c: очистка простаивающих сессий вызывает `TerminateAsync(session, "Сессия завершена из-за неактивности", AuditActions.SessionTimeout)` без закрытия соединения: по п. 3.5 ТЗ соединение закрывает клиент после push session.terminated. Ошибка очистки логируется и не останавливает цикл.
- S3c: команда `kick <login>` завершает сессию с `closeConnection: true` и причиной «Сеанс завершён администратором сервера»; аудит не пишется (отдельного действия для kick в списке п. 8.7 нет).
- S3c: `ServerConsole.RunAsync` читает `Console.ReadLine` в фоновой задаче: чтение не отменяется, при остановке сервера ожидание прерывается, а висящее чтение завершается вместе с процессом. Если поток ввода закрыт (`ReadLine` вернул null), консоль останавливается, сервер продолжает работать.
- S3d: вместо одного файла `Program.cs` выдано три (`Program.cs`, `TesterConnection.cs`, `LoadTest.cs`): по п. 11.1 ТЗ файл не длиннее ~300 строк, а на S6c в `Program.cs` добавится команда `smoke`. Типы ProtocolTester объявлены `internal` (утилита не библиотека; контракт раздела 9.3 задаёт только команды). Пространство имён по ТЗ: `BankHub.ProtocolTester`.
- S3d: команды строго по п. 9.3 (`smoke` появится в S6c). Выход — команда `exit` или конец ввода (Ctrl+Z, Enter).
- STATE.md создан по ТЗ v1.3; приведён к v1.5: нумерация подэтапов S4–S10 по таблице 16.1 ТЗ v1.5, добавлен раздел «Накопленный опыт». Код S0 от этого не меняется.
- S4b: `TransferService` разделён на `partial` — `TransferService.cs` (операции и отклонение) и `TransferService.Helpers.cs` (вспомогательные методы, DTO-маппинг, `AccountInfo`): единый файл получался около 370 строк при пределе ~300 (п. 11.1 ТЗ); прецедент — `AuditService` (S3a/S3b). Публичный API совпадает с контрактом 9.1.
- S4b: сверх контракта 9.1 добавлены два `internal static` члена (`SpentTodayAsync`, `MaskName`) — они понадобятся в S4c (`accounts.my`, маскирование имён в операциях). Публичный API не расширен.
- S4b: параметры методов названы `payer`/`payee` (а не `from`/`to`), чтобы не пересекаться с контекстным ключевым словом `from`.
- S4c: добавлен файл `Handlers/TransactionMapper.cs` (в таблице 16.1 ТЗ его нет): общие запросы и преобразование операций в DTO для `accounts.transactions`, `accounts.statement` и будущего `operations.list` (S5b), чтобы не дублировать код. Тип `internal static`, публичный API не расширен. `AccountHandlers.cs` вместился в ~250 строк, разделение на `partial` не потребовалось.
- S4c: п. 7 ТЗ для `accounts.transactions` без `AccountId` говорит об операциях «по всем своим счетам (From или To)»; принято уточнение: входящие операции показываются только успешные (отклонённый чужой перевод в адрес клиента ему не виден). Обоснование: конфиденциальность и отсутствие «чужих» отказов в истории получателя. Если заказчик против — убрать условие `Status == Success` в `AccountHandlers` (`TransactionsAsync`, `ForAccount`).
- S4c: ТЗ не задаёт тексты ошибок валидации для `accounts.setLimit` и периода выписки; приняты тексты из «Принятых соглашений».
- S4d: ТЗ не задаёт тексты ошибок для `notifications.markRead`, `services.disconnect` и `services.save` (категория, требования, дубль названия); приняты тексты из «Принятых соглашений».
- S4d: `notifications.markRead` и `services.disconnect` для чужого объекта возвращают FORBIDDEN (как для чужого счёта в S4c), а не NOT_FOUND; для несуществующего — NOT_FOUND.
- S5a: `ApplicationHandlers` разделён на `partial` — `ApplicationHandlers.cs` (создание, списки, чтение, общие помощники) и `ApplicationHandlers.Decisions.cs` (`takeInReview`, `decide`): единый файл получался около 480 строк при пределе ~300 (п. 11).
- S5a: ТЗ не задаёт тексты ошибок для отсутствующего или неактивного сервиса, типа заявки, чужой заявки, и текст CONFLICT при повторной заявке на открытие счёта в той же валюте (принят общий «Заявка уже подана»); приняты тексты из «Принятых соглашений».
- S5a: уникальность «одна заявка New/InReview на сервис или валюту» проверяется запросом, а не ограничением БД (в п. 5 такого индекса нет); при двух одновременных `applications.create` от одного клиента возможны две заявки. Для учебного проекта принято как допустимое.
- S5a: ФИО оператора в заявке для клиента маскируется («Фамилия И.О.») — ТЗ это не оговаривает; обоснование — единая политика показа ФИО сотрудников клиенту (см. S4c). Чтобы показывать полностью, достаточно вызывать `ToDto` без `maskOperator` в `GetAsync` и `MyAsync`.
- S5b: ТЗ не задаёт тексты ошибок и поведение при повторной блокировке/разблокировке; принято CONFLICT с текстами из «Принятых соглашений» (клиентская часть интерфейса просто обновит карточку).
- S5b: `ServicesCount` в списке клиентов считает только активные подключения (ТЗ не уточняет).
- S5b: `AccountNumber` в `operations.list` ищется как подстрока, а не точное совпадение (п. 7 ТЗ: «фильтр по AccountNumber (From или To)»), чтобы номер можно было вводить частично.
- S5b: при блокировке не создаётся запись аудита SESSION_* от `TerminateUserAsync` (передан `auditAction = null`): п. 8.6 требует одну запись CLIENT_BLOCK с причиной в Details.

- S6b: `UserHandlers` разделён на `partial` — `UserHandlers.cs` (список, создание, изменение, общие помощники) и `UserHandlers.Access.cs` (`setBlocked`, `resetPassword`): единый файл получался около 330 строк при пределе ~300 (п. 11); прецедент — `ApplicationHandlers`.
- S6b: по решению заказчика общий вспомогательный класс (`HandlerGuards`) не вводился: приватный `ThrowFirst` продублирован в `UserHandlers` (вариант A из «Предложений»); `AuditHandlers` в нём не нуждается.
- S6b: ТЗ не задаёт тексты ошибок для `users.*`, `audit.list` и порядок проверок; приняты тексты и порядок из «Принятых соглашений».
- S6b: сверх ТЗ добавлены три ограничения/действия: (1) `users.resetPassword` запрещён для самого себя (FORBIDDEN); (2) при смене роли сотрудника его сессия завершается (иначе в сессии осталась бы прежняя роль); (3) для целевых клиентов `users.setBlocked` пишет CLIENT_*, а не USER_*. Если заказчик против — убрать соответствующие блоки в `UserHandlers.Access.cs` / `UserHandlers.cs`.
- S6b: `AuditHandlers` использует `TransactionMapper.DayStartUtc(DateTime)` (internal static, S4c) — тот же расчёт границ суток, что в выписке и отчётах.
- S6c: по решению заказчика (вариант A) `smoke` использует четыре соединения вместо трёх из п. 9.3 ТЗ: ivanov, operator, admin и временный клиент, чтобы не менять демо-данные. Ivanov нужен для чтения и проверки FORBIDDEN.
- S6c: вместо одного файла выдано шесть (SmokeClient, SmokeReport, SmokeTest, SmokeSteps из трёх частей): по п. 11.1 одна сущность на файл и размер ~300 строк. `SmokeSteps.cs` получился около 336 строк (превышение допустимого «~300» принято, дальнейшее разделение не оправдано). Типы `internal`, публичные контракты не затронуты.
- S6c: `Program.cs` переписан целиком (допустимое переписывание: S0 → S3d → S6c); изменения — команда `smoke`, строка в `help`, код выхода 1, если последний `smoke` завершился с ошибками.
- S6c: компиляция не проверялась в среде генерации (нет .NET SDK).
- S7a: `BankServiceHub.slnx` не выдан (допустимое переписывание из 16.1 не использовано): вместо перезаписи неизвестного содержимого клиент добавляется командой `dotnet sln`. Если команда недоступна — вручную добавить в `<Solution>` строку `<Project Path="src/BankHub.Client/BankHub.Client.csproj" />`.
- S7a: в `App.OnStartup` временно вызывается `Shutdown()`: без окон процесс остался бы запущенным невидимым (ShutdownMode = OnLastWindowClose). Строка удаляется в S8c.
- S7a: `Typography.xaml` выдан повторно по ошибке MC6002 (см. «Накопленный опыт», № 3) — правка по сообщению заказчика, допустимая по правилу 7.
- S7a: компиляция не проверялась в среде генерации (нет .NET SDK).
- S7b: `Hint.cs` выдан в S7b, а не в S7c (по таблице 16.1 ТЗ — S7c), по решению заказчика (вариант A): `Inputs.xaml` ссылается на `Hint.Text`/`Hint.HasError`, и без класса S7b не собрался бы. В S7c `Hint.cs` не выдаётся. Сверх п. 10.2 в `Hint` добавлено служебное свойство `IsPasswordEmpty`: у `PasswordBox` нет привязываемого текста, а подсказка должна исчезать при вводе.
- S7b: сверх списка стилей п. 10.2 добавлены служебные ресурсы (`AppButton`, `AppButtonTemplate`, `IconButtonTemplate`, `AppTextBoxTemplate`, `AppPasswordBoxTemplate`, `AppDataGridRowStyle`, `AppDataGridCellStyle`, `AppDataGridColumnHeaderStyle`); страницы и диалоги ими не пользуются напрямую.
- S7b: `App.xaml` переписан целиком (допустимое переписывание S7a → S7b → S8c → S8d); `App.xaml.cs` не менялся.
- S7b: компиляция не проверялась в среде генерации (нет .NET SDK); XAML проверен только на well-formedness.

- S7c: по решению заказчика (вариант B) состав подэтапа изменён относительно таблицы 16.1 ТЗ: `AsyncRelayCommand` перенесён в S7d, `AppState` — в S8a (иначе S7c не собрался бы без заглушек, а заглушки запрещены правилом 3). Таблицы подэтапов и «Следующий шаг» обновлены.
- S7c: сверх контракта 9.2 в конвертерах добавлены публичные статические помощники (`MoneyConverter.Format`, `LocalDateConverter.Format`, `EnumRuConverter.Translate`, `AccountNumberFormatter.Format`, `InitialsConverter.Initials`) — они нужны ViewModel для текстов (например, подписи в ComboBox, сводка подтверждения перевода) без дублирования логики; публичные поля `Instance` у конвертеров нужны для подключения без ресурсов. Типы конвертеров не входят в раздел 9 (публичный API определяет исполнитель).
- S7c: `PagerViewModel` использует `RelayCommand`, а не `AsyncRelayCommand` (его в S7c ещё нет); поэтому ошибки перезагрузки перехватываются внутри пагинатора (см. «Принятые соглашения»). В S7d возможен переход на `AsyncRelayCommand` как правка файла с записью причины (правило 7); решение — по необходимости при реализации страниц.
- S7c: `Converters.cs` — один файл с 11 конвертерами и двумя внутренними помощниками (исключение п. 11.1 ТЗ), 364 строки (превышение «~300» принято: дальнейшее разделение противоречит структуре решения).
- S7c: компиляция не проверялась в среде генерации (нет .NET SDK); файлы `.cs` выданы без BOM (см. «Накопленный опыт», № 1), Visual Studio сохранит кодировку по .editorconfig.

- S7d: предыдущий исполнитель не успел обновить STATE.md (лимит). Файлы `AsyncRelayCommand`, `WindowHelper`, `ToastItem`, `ToastWindow.xaml(.cs)`, `ToastService`, `DialogHostViewModel`, `DialogWindow.xaml` просмотрены при продолжении подэтапа и приняты без изменений; этим ответом выданы недостающие файлы и обновлён STATE.md.
- S7d: сверх таблицы 16.1 ТЗ выданы служебные файлы: `WindowHelper.cs`, `ToastItem.cs`, `ToastWindow.xaml(.cs)`, `DialogHostViewModel.cs`, `ConfirmDialogViewModel.cs` (все internal, кроме `ToastWindow`/`DialogWindow` — они public, так как являются `x:Class` XAML; публичный API раздела 9 не расширен).
- S7d: `Templates.xaml` переписан целиком (допустимое переписывание, раздел 16.1: добавлена строка шаблона `ConfirmDialogViewModel`).
- S7d: `PagerViewModel` на `AsyncRelayCommand` не переведён (правка файла не потребовалась: ошибки перезагрузки обрабатывает `reloadAsync` страницы).
- S7d: компиляция не проверялась в среде генерации (нет .NET SDK); XAML проверен только на well-formedness. Файлы `.cs` выданы без BOM, с переводами строк CRLF.

- S8a: по решению заказчика («как считаешь нужным») вариант `AppState`: `Network` и `Api` инициализируются сразу и переиспользуются, `Reset()` закрывает соединение и очищает пользователя и токен, но экземпляры не пересоздаёт (альтернатива — пересоздавать — отвергнута: подписки `App`/`ShellViewModel` на старый `ApiClient` пришлось бы переоформлять после каждого выхода, а это типичный источник ошибок при передаче работы другой нейросети). Публичный API `AppState` совпадает с контрактом 9.2, члены не добавлены.
- S8a: `NetworkClient.cs` получился около 340 строк при пределе ~300 (п. 11.1): весь код — один класс (соединение, цикл чтения, ping, события), дальнейшее разделение ухудшило бы читаемость; `ApiClient.cs` — около 250 строк (40 однострочных методов-обёрток с XML-doc). Публичный API `NetworkClient` и `ApiClient` совпадает с контрактом 9.2, члены не добавлены; сообщения ошибок сети — по п. 9.2 и 10.1.
- S8a: в `NetworkClient.ConnectAsync` проверяются пустой адрес и порт вне 1…65535 (NETWORK_ERROR «Не указан адрес сервера» / «Некорректный порт сервера»); иначе пустое поле на экране входа дошло бы до `TcpClient` и дало неочевидную ошибку. Сообщение при ошибке подключения не содержит технических деталей сокета (они пишутся в `Debug`), чтобы `LoginViewModel` мог показывать `ex.Message` как есть.
- S8a: `NetworkClient.cs` выдан повторно целиком по ошибке сборки CS0103 (правка по сообщению заказчика, допустимая по правилу 7); единственное изменение — строка `using System.IO;`, логика и публичный API не менялись (Накопленный опыт № 4). Остальные файлы S8a не менялись.
- S8a: компиляция не проверялась в среде генерации (нет .NET SDK); проверено скриптом: 40 методов `ApiClient` один в один соответствуют 40 константам `ActionNames`, скобки сбалансированы. Файлы `.cs` выданы без BOM, с переводами строк CRLF.

- S8b: код формы `RegisterView.xaml.cs` кроме передачи паролей из `PasswordBox` содержит обработчик `LostFocus` пароля (вызов `ViewModel.ValidatePasswords()`): иначе пароль нельзя проверять «при потере фокуса» (п. 10.3), а библиотек для поведений в проекте нет. Небольшое расширение правила 9 раздела 11 («код-за-формой — только InitializeComponent, перетаскивание окна и передача пароля»).
- S8b: сверх таблицы 16.1 ТЗ других файлов нет. `Templates.xaml` и `MenuCatalog.cs` не менялись (форма не страница оболочки). Компиляция не проверялась в среде генерации (нет .NET SDK); XAML проверен только на well-formedness. Файлы `.cs` выданы без BOM.
- S8b: сборка проверена заказчиком (0 ошибок), подэтап переведён в «готов».
- S8c: по решению заказчика (вариант «остаться в окне входа + тосты») после успешного входа окно входа не закрывается: форма заменяется панелью «Вход выполнен» с ФИО и кнопкой «Выйти» (`AppState.Reset()` возвращает форму). Это временное поведение до S8d, где панель заменяется открытием `MainWindow` по событию `LoginViewModel.LoggedIn`; отдельного экрана не придумывалось (правило 11).
- S8c: `LoginViewModel` получил публичное событие `LoggedIn` и публичный `ShowNotice(string?)`, которых нет в разделе 9.2 (окно входа там не описано): событие нужно S8d, чтобы открыть главное окно без правки файлов S8c (правило 7); `ShowNotice` вызывает `App` при push session.terminated.
- S8c: `App.xaml` не переписывался (в таблице 16.1 он указан для S8c): `StartupUri` не нужен — окно входа создаётся в `OnStartup` после настройки культуры, словари ресурсов подключены ещё в S7b. Переписан только `App.xaml.cs` (убрано временное `Shutdown()` из S7a).
- S8c: «Выйти» на панели успешного входа не отправляет `auth.logout`, а закрывает соединение: `TcpServer` при закрытии соединения удаляет сессию и пишет аудит DISCONNECT, а временный экран не является оболочкой с меню (в S8d выход из оболочки отправит `auth.logout`, как требует п. 10.3).
- S8c: поля пароля при выходе и при завершении сессии сервером не очищаются: `PasswordBox` не привязывается, а чистить его из модели можно только дополнительным кодом формы (правило 9 раздела 11). Значения в поле и в `LoginViewModel.Password` остаются согласованными.
- S8c: если `client.settings.json` отсутствует или повреждён, используются `127.0.0.1:5050` без сообщения (файл может быть удалён при копировании сборки); при сохранении файл создаётся заново.
- S8c: полупрозрачный фон круга с логотипом задан литералом `#33FFFFFF` — отдельной кисти для него в палитре ТЗ нет (как `#33FFFFFF` в бейджах не заводился ресурс).
- S8c: компиляция не проверялась в среде генерации (нет .NET SDK); XAML проверен на well-formedness, ссылки `StaticResource`/`x:Static` и пути привязок сверены с фактическими словарями и `LoginViewModel` скриптом.

## Предложения (не реализованы)

- Вынести `ThrowFirst` (первая ошибка валидации → VALIDATION) и `RequireClientId` (клиентский `ClientId` из сессии, иначе FORBIDDEN) в общий вспомогательный класс сервера, чтобы не дублировать их в каждой группе обработчиков (сейчас `ThrowFirst` продублирован в `AuthHandlers`, `ProfileHandlers`, `ServiceHandlers`, `ApplicationHandlers`, `ClientHandlers`, `RequireClientId` — в `AccountHandlers`, `ServiceHandlers`, `ApplicationHandlers`; к S6b групп станет ещё больше). Новый тип потребует решения заказчика (раздел 0, правило 11). Решение заказчика на S6b: вариант A — не вводить, дублировать приватно; в старых группах ничего не меняется.
- Завершать остальные сессии пользователя после `auth.changePassword` (ТЗ этого не требует).

## Известные проблемы

- S4a: сборка и запуск проверены заказчиком (сервер пишет «Групп обработчиков: 3, действий: 7»), замечаний нет.
- S4b: сборка проверена заказчиком, замечаний нет.
- S4c: сборка и сценарии через ProtocolTester проверены заказчиком, замечаний нет. Аудит TRANSFER, DEPOSIT, LIMIT_CHANGE, ACCESS_DENIED проверить через `audit.list` после S6b.
- S4d: сборка и сценарии через ProtocolTester проверены заказчиком, замечаний нет.
- S5a: сборка и сценарии через ProtocolTester проверены заказчиком, замечаний нет.
- S5b: сборка и сценарии через ProtocolTester проверены заказчиком, замечаний нет.
- S6a: сборка и сценарии через ProtocolTester проверены заказчиком, замечаний нет.
- S6b: сборка и сценарии проверены заказчиком, замечаний нет.
- S7a: сборка проверена заказчиком, замечаний нет.
- S7b: сборка проверена заказчиком, замечаний нет. Вид ComboBox/DatePicker проверяется визуально на S8b/S8c.
- S7c: сборка проверена заказчиком, замечаний нет. Привязка статуса через `{x:Static …Instance}` проверяется визуально на S9f/S10c.
- S7d: сборка проверена заказчиком (0 ошибок). Остаются визуальные риски, проверяются на S8c/S9a/S10a: (1) `{ CompositionTarget: { } target }` в `DialogService.AreaOf` и `window.ShowDialog()` как оператор-выражение; (2) `StringFormat='Всего: {0:N0}'` и `MultiBinding` в `PagerControl.xaml`; (3) совместная работа кнопки `IsCancel` (в WPF она может закрывать окно сама) и отложенного закрытия — проверяется на S10a (Esc и «Отмена»). Визуально диалог, тосты и пустое состояние проверяются на S8c/S9a.
- S8a: первая сборка дала 2 ошибки CS0103 (`IOException`), исправлено (Накопленный опыт № 4); повторная сборка проверена заказчиком (0 ошибок). Остаются риски: (1) `dispatcher.BeginInvoke(action)` с `Action`; (2) шаблон `frame.Payload is not { } element || …` и `T?` в `CallAsync<T>` (при жалобе компилятора добавить `where T : notnull`); (3) поведение на живом сервере проверяется с S8c.
- S8b: сборка проверена заказчиком (0 ошибок). Визуальные риски, проверяются вместе с S8c: (1) кнопка с `IsDefault` по Enter из текстового поля должна успевать применить значение (`UpdateSourceTrigger=LostFocus`); если нет — перевести поле на `PropertyChanged`; (2) красная граница `DatePicker` через стиль `BirthDatePicker` (шаблон DatePicker не заменялся, граница может не меняться — тогда достаточно текста ошибки); (3) вид `ComboBox`/`DatePicker`/`PasswordBox` в окне 920×600 (форма прокручивается).
- S8c: сборка не проверена. Проверить человеку: (1) `dotnet build BankServiceHub.slnx` — 0 ошибок; (2) окно 920×600 открывается по центру, левая колонка с градиентом и тремя галочками, правая прокручивается при раскрытых настройках; (3) вход `ivanov / Client123!` — тосты «Добро пожаловать, Иван Иванович!» и «Последний вход: …», панель «Вход выполнен»; повторный вход после «Выйти» работает (соединение переподключается); (4) неверный пароль — текст сервера под формой; сервер остановлен — «Не удалось подключиться к серверу 127.0.0.1:5050» (TC6); (5) регистрация из окна входа и возврат с подставленным логином; (6) «Проверить соединение» и «Сохранить» (файл `client.settings.json` в папке сборки); (7) push session.terminated: при втором входе тем же пользователем с другого клиента (или `kick` в консоли сервера) окно входа показывает жёлтую плашку с причиной. Риски: `FocusManager.FocusedElement` через `ElementName` на `Window`; событие `LoggedIn` пока никем не подписано (подписывается в S8d); тосты — отдельные окна, у окна входа они должны появляться справа внизу (если перекрываются окном входа — поведение `ToastWindow.Topmost` проверить на S8d).
- S6c: сборка и `smoke` проверены заказчиком, замечаний по логике нет. Косметика: в заголовках таблиц `smoke` столбцы «Результат» и «Примечание» слитно («РезультатПримечание»), так как ширина столбца результата (9) равна длине слова; исправляется увеличением `ResultWidth` до 10 в `SmokeReport.cs` при следующем касании файла (не блокирует).
- Зарегистрированы все действия (40): `sys.ping`, `auth.*` (4), `profile.*` (2), `accounts.*` (5), `transfers.execute`, `notifications.*` (4), `services.*` (4), `applications.*` (6), `clients.*` (3), `operations.list`, `reports.*` (3), `users.*` (5), `audit.list`. Ожидаемая строка при старте: «Групп обработчиков: 13, действий: 40».
- S3a–S3d: сборка и запуск проверены заказчиком, замечаний нет.

## Следующий шаг

Подэтап S8d (P0): Client — `Views/MainWindow.xaml(.cs)`, `ViewModels/ShellViewModel.cs`, `ViewModels/MenuItemViewModel.cs`, `Infrastructure/MenuCatalog.cs`, панель потери соединения в `MainWindow`; `App.xaml.cs` (окончательный: после успешного входа по событию `LoginViewModel.LoggedIn` открывается `MainWindow`, окно входа закрывается, обработка session.terminated закрывает оболочку и показывает окно входа с причиной; временная панель «Вход выполнен» из S8c убирается из разметки `LoginWindow` — правка файла с записью причины, правило 7).
Зависит от: STATE.md, `Infrastructure/ViewModelBase.cs`, `PageViewModel.cs`, `RelayCommand.cs`, `AsyncRelayCommand.cs`, `AppState.cs`, `Converters.cs`, `ToastService.cs`, `WindowHelper.cs`, `Hint.cs`, `Network/NetworkClient.cs`, `Network/ApiClient.cs`, `Views/Auth/LoginWindow.xaml(.cs)`, `ViewModels/Auth/LoginViewModel.cs`, `App.xaml`, `App.xaml.cs`, `Resources/*.xaml` (Colors, Icons, Typography, Buttons, Inputs, DataGrid, Templates), `Views/Controls/EmptyStateControl.xaml`. Разделы ТЗ: 0, 11, 9.2 (`ShellViewModel`, `MenuItemViewModel`), 10.1 (навигация, конвертеры), 10.2 (NavButton, индикатор занятости), 10.3 (MainWindow, меню по ролям, потеря соединения).
Открытый вопрос к S8d: пункты меню ссылаются на страницы, которых ещё нет (первая появляется в S9a). По п. 10.3 «для страниц без готового экрана пункт меню не создаётся до подэтапа, в котором появляется страница» — на S8d меню и стартовая страница будут пустыми. Нужно решение заказчика: (A) `MenuCatalog` сразу содержит полные меню ролей, а отсутствующие страницы подставляются заглушкой контента «Страница появится позже» (правилом 3 заглушки запрещены — тогда вариант отпадает); (B) меню собирается из уже существующих страниц (на S8d пусто, наполняется с S9a); (C) иной вариант заказчика.
Критерий: вход открывает оболочку (шапка, боковая панель с карточкой пользователя, кнопка «Выйти»), выход возвращает на окно входа; при остановленном сервере — панель «Соединение с сервером потеряно» с кнопкой «Вернуться ко входу».
Перед S8d человеку: `dotnet build BankServiceHub.slnx` (0 ошибок) для S8c и прогон входа/регистрации по списку из «Известных проблем»; при успехе S8c переводится в «готов».
