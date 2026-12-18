using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>Шаги smoke-сценария. На каждый запуск создаются временные клиент и сотрудник; демо-данные не меняются.</summary>
internal sealed partial class SmokeSteps
{
    private const string RoleAnon = "A";
    private const string RoleCustomer = "C";
    private const string RoleOperator = "O";
    private const string RoleAdmin = "Ad";
    private const string TempPassword = "Smoke123!";
    private const string NewClientPassword = "Smoke456!";
    private const string ResetPassword = "Smoke789!";
    private const string BlockReason = "Проверка smoke-теста";
    private const int RetryCount = 3;

    private readonly SmokeReport _report;
    private readonly SmokeClient _ivanov;
    private readonly SmokeClient _operator;
    private readonly SmokeClient _admin;
    private readonly SmokeClient _client;

    private string _clientLogin = string.Empty;
    private string _clientPassword = TempPassword;
    private int _clientId;
    private int _accountA;
    private int _accountB;
    private string _numberA = string.Empty;
    private string _numberB = string.Empty;
    private int _serviceId;
    private string _serviceName = string.Empty;
    private int _connectApplicationId;
    private int _openApplicationId;
    private bool _depositDone;
    private bool _transferDone;
    private bool _clientBlocked;
    private int _notificationId;
    private int _unreadBefore;
    private int _staffUserId;
    private string _staffLogin = string.Empty;
    private int _deniedBefore = -1;

    /// <summary>Создаёт набор шагов над четырьмя соединениями.</summary>
    public SmokeSteps(SmokeReport report, SmokeClient ivanov, SmokeClient operatorClient, SmokeClient admin, SmokeClient client)
    {
        _report = report;
        _ivanov = ivanov;
        _operator = operatorClient;
        _admin = admin;
        _client = client;
    }

    /// <summary>Выполняет весь сценарий по порядку; зависимые шаги при отсутствии данных пропускаются.</summary>
    public async Task RunAsync()
    {
        _report.BeginSection("Проверка действий", "Действие", "Роль", "Результат", "Примечание");
        await AuthAsync();
        await ClientBasicsAsync();
        await ApplicationsAsync();
        await ApplicationLifecycleAsync();
        await ClientAfterApprovalAsync();
        await ClientsAsync();
        await VerificationAsync();
        await MoneyAsync();
        await IdempotencyAsync();
        await ConnectPaidServicesAsync();
        await PaymentsAsync();
        await SchedulesAsync();
        await CardsAsync();
        await NotificationsAsync();
        await SmsAsync();
        await OtpAsync();
        await DisconnectAsync();
        await ReportsAsync();
        await BankAccountAsync();
        await AnalyticsAsync();
        await CatalogAsync();
        await UsersAsync();
        await ClientSessionAsync();
        await AuditAsync();
        await AccessAsync();
    }

    private static int RandomId()
    {
        return Random.Shared.Next(10_000_000, 100_000_000);
    }

    private static string RandomPhone()
    {
        return $"+37529{Random.Shared.Next(0, 10_000_000):D7}";
    }

    private static string RandomPassport()
    {
        var first = (char)('A' + Random.Shared.Next(26));
        var second = (char)('A' + Random.Shared.Next(26));
        return $"{first}{second}{Random.Shared.Next(0, 10_000_000):D7}";
    }

    // Дата без часового пояса (Unspecified), как требует соглашение для фильтров по дням
    private static DateTime Today()
    {
        var now = DateTime.Now;
        return new DateTime(now.Year, now.Month, now.Day);
    }

    private async Task AuthAsync()
    {
        await _report.StepAsync(ActionNames.SysPing, RoleAnon, async () =>
        {
            var ping = await _client.CallAsync<PingResult>(ActionNames.SysPing, null, anonymous: true);
            SmokeReport.Check(ping.Time != default, "в ответе нет времени сервера");
            return $"время сервера {ping.Time:HH:mm:ss} UTC";
        });

        await RegisterAsync();
        await LoginStepAsync(_ivanov, "ivanov", "Client123!", RoleCustomer, Role.Customer);
        await LoginStepAsync(_operator, "operator", "Operator123!", RoleOperator, Role.Operator);
        await LoginStepAsync(_admin, "admin", "Admin123!", RoleAdmin, Role.Administrator);
        await _report.StepAsync(ActionNames.AuthLogin, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientLogin.Length > 0, "регистрация временного клиента");
            var result = await _client.LoginAsync(_clientLogin, _clientPassword);
            SmokeReport.Check(result.User.Role == Role.Customer && result.User.ClientId == _clientId, "в ответе чужой пользователь");
            return $"{_clientLogin} (временный клиент)";
        });
    }

    private Task RegisterAsync()
    {
        return _report.StepAsync(ActionNames.AuthRegister, RoleAnon, async () =>
        {
            for (var attempt = 1; attempt <= RetryCount; attempt++)
            {
                var id = RandomId();
                var request = new RegisterRequest
                {
                    Login = $"smk{id}",
                    Password = _clientPassword,
                    FullName = "Смоков Смок Смокович",
                    BirthDate = new DateTime(1990, 1, 1),
                    Passport = RandomPassport(),
                    Phone = RandomPhone(),
                    Email = $"smk{id}@example.by",
                    Address = "г. Минск, ул. Тестовая, 1"
                };
                var frame = await _client.SendAsync(ActionNames.AuthRegister, request, anonymous: true);
                if (frame.Ok != true && frame.ErrorCode == ErrorCodes.Conflict)
                {
                    continue;
                }

                var user = SmokeClient.Unwrap<UserDto>(frame);
                SmokeReport.Check(user.Role == Role.Customer && user.ClientId is not null, "ожидался клиент с ClientId");
                _clientLogin = user.Login;
                _clientId = user.ClientId!.Value;
                return $"{user.Login}, ClientId={_clientId}";
            }

            throw SmokeReport.Fail($"не удалось подобрать свободные логин, паспорт и телефон ({RetryCount} попытки)");
        });
    }

    private Task LoginStepAsync(SmokeClient client, string login, string password, string roleLabel, Role role)
    {
        return _report.StepAsync(ActionNames.AuthLogin, roleLabel, async () =>
        {
            var result = await client.LoginAsync(login, password);
            SmokeReport.Check(result.Token.Length > 0, "пустой токен");
            SmokeReport.Check(result.User.Role == role, $"роль {result.User.Role}, ожидалась {role}");
            return $"{login}: {result.User.Role}";
        });
    }

    private async Task ClientBasicsAsync()
    {
        await _report.StepAsync(ActionNames.ProfileGet, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            var profile = await _client.CallAsync<ClientDto>(ActionNames.ProfileGet);
            SmokeReport.Check(profile.Id == _clientId && profile.Login == _clientLogin, "профиль другого клиента");
            return $"{profile.FullName}, {profile.Phone}";
        });

        await _report.StepAsync(ActionNames.ProfileUpdate, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            var request = new UpdateProfileRequest
            {
                Phone = RandomPhone(),
                Email = $"new{_clientLogin}@example.by",
                Address = "г. Минск, ул. Тестовая, 2"
            };
            var profile = await _client.CallAsync<ClientDto>(ActionNames.ProfileUpdate, request);
            SmokeReport.Check(profile.Phone == request.Phone && profile.Address == request.Address, "контакты не обновились");
            return $"телефон {profile.Phone}";
        });

        await _report.StepAsync(ActionNames.AccountsMy, RoleCustomer, async () =>
        {
            var accounts = await _ivanov.CallAsync<List<AccountDto>>(ActionNames.AccountsMy);
            SmokeReport.Check(accounts.Count >= 1, "у демо-клиента нет счетов");
            return $"демо-клиент ivanov: счетов {accounts.Count} (данные не меняются)";
        });

        await _report.StepAsync(ActionNames.AccountsMy, RoleCustomer, async () =>
        {
            var accounts = await _client.CallAsync<List<AccountDto>>(ActionNames.AccountsMy);
            SmokeReport.Check(accounts.Count == 1 && accounts[0].Currency == "BYN" && accounts[0].Balance == 0m,
                "ожидался один счёт BYN с нулевым балансом");
            _accountA = accounts[0].Id;
            _numberA = accounts[0].Number;
            return $"временный клиент: счёт {_numberA}, 0,00 BYN";
        });

        await _report.StepAsync(ActionNames.ServicesList, RoleCustomer, async () =>
        {
            var list = await _client.CallAsync<List<ServiceDto>>(ActionNames.ServicesList, new ServicesQuery());
            var internet = list.FirstOrDefault(s => s.Name == "Интернет-банкинг");
            SmokeReport.Check(internet is { IsConnected: true }, "«Интернет-банкинг» должен быть подключён после регистрации");
            // Берётся бесплатный сервис: с S16a одобрение платного требует средств на счёте,
            // а временный клиент smoke пополняет счёт позже
            var candidate = list.FirstOrDefault(s => !s.IsConnected && !s.HasPendingApplication && s.MonthlyFee == 0m);
            SmokeReport.Check(candidate is not null, "нет бесплатного сервиса для заявки на подключение");
            _serviceId = candidate!.Id;
            _serviceName = candidate.Name;
            return $"в каталоге {list.Count}, для заявки выбран «{_serviceName}»";
        });

        await _report.StepAsync(ActionNames.ServicesMy, RoleCustomer, async () =>
        {
            var list = await _client.CallAsync<List<ClientServiceDto>>(ActionNames.ServicesMy);
            SmokeReport.Check(list.Any(s => s.ServiceName == "Интернет-банкинг" && s.Status == ClientServiceStatus.Active),
                "нет активного «Интернет-банкинга»");
            // S16b: у бесплатного сервиса нет даты следующего начисления
            var free = list.FirstOrDefault(s => s.ServiceName == _serviceName);
            SmokeReport.Check(free is { NextChargeAt: null },
                $"у бесплатного сервиса «{_serviceName}» не должно быть даты начисления");
            return $"подключений: {list.Count}";
        });
    }

    private async Task ApplicationsAsync()
    {
        await _report.StepAsync(ActionNames.ApplicationsCreate, RoleCustomer, async () =>
        {
            SmokeReport.Need(_serviceId != 0, "сервис для заявки");
            var request = new CreateApplicationRequest { Type = ApplicationType.ConnectService, ServiceId = _serviceId, Comment = "smoke" };
            var app = await _client.CallAsync<ApplicationDto>(ActionNames.ApplicationsCreate, request);
            SmokeReport.Check(app.Status == ApplicationStatus.New && app.ServiceId == _serviceId, "заявка создана не в статусе New");
            _connectApplicationId = app.Id;
            return $"подключение сервиса, заявка №{app.Id}";
        });

        await _report.StepAsync(ActionNames.ApplicationsCreate, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            var request = new CreateApplicationRequest { Type = ApplicationType.OpenAccount, Currency = "BYN", Comment = "smoke" };
            var app = await _client.CallAsync<ApplicationDto>(ActionNames.ApplicationsCreate, request);
            SmokeReport.Check(app.Status == ApplicationStatus.New && app.Currency == "BYN", "заявка создана не в статусе New");
            _openApplicationId = app.Id;
            return $"открытие счёта BYN, заявка №{app.Id}";
        });

        await _report.StepAsync(ActionNames.ApplicationsMy, RoleCustomer, async () =>
        {
            SmokeReport.Need(_connectApplicationId != 0 && _openApplicationId != 0, "созданные заявки");
            var page = await _client.CallAsync<PagedResult<ApplicationDto>>(ActionNames.ApplicationsMy, new ApplicationsQuery());
            SmokeReport.Check(page.Items.Any(a => a.Id == _connectApplicationId) && page.Items.Any(a => a.Id == _openApplicationId),
                "созданные заявки не найдены в списке");
            return $"заявок: {page.TotalCount}";
        });

        await _report.StepAsync(ActionNames.ApplicationsGet, RoleCustomer, async () =>
        {
            SmokeReport.Need(_connectApplicationId != 0, "созданная заявка");
            var app = await _client.CallAsync<ApplicationDto>(ActionNames.ApplicationsGet, new IdRequest { Id = _connectApplicationId });
            SmokeReport.Check(app.Id == _connectApplicationId && app.ClientId == _clientId, "получена чужая заявка");
            return $"заявка №{app.Id}, статус {app.Status}";
        });

        await _report.StepAsync(ActionNames.ApplicationsQueue, RoleOperator, async () =>
        {
            SmokeReport.Need(_connectApplicationId != 0 && _openApplicationId != 0, "созданные заявки");
            var query = new ApplicationsQuery { Status = ApplicationStatus.New, PageSize = Constants.MaxPageSize };
            var page = await _operator.CallAsync<PagedResult<ApplicationDto>>(ActionNames.ApplicationsQueue, query);
            SmokeReport.Check(page.Items.Any(a => a.Id == _connectApplicationId) && page.Items.Any(a => a.Id == _openApplicationId),
                "новые заявки клиента не найдены в очереди");
            return $"новых заявок в очереди: {page.TotalCount}";
        });

        await _report.StepAsync(ActionNames.ApplicationsGet, RoleOperator, async () =>
        {
            SmokeReport.Need(_connectApplicationId != 0, "созданная заявка");
            var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsGet, new IdRequest { Id = _connectApplicationId });
            SmokeReport.Check(app.Id == _connectApplicationId, "получена другая заявка");
            return $"заявка №{app.Id}, клиент {app.ClientName}";
        });

        await _report.StepAsync(ActionNames.ApplicationsTakeInReview, RoleOperator, async () =>
        {
            SmokeReport.Need(_connectApplicationId != 0, "созданная заявка");
            var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsTakeInReview, new IdRequest { Id = _connectApplicationId });
            SmokeReport.Check(app.Status == ApplicationStatus.InReview && app.OperatorId is not null, "заявка не перешла в InReview");
            return $"заявка №{app.Id}: InReview";
        });

        await _report.StepAsync(ActionNames.ApplicationsDecide, RoleOperator, async () =>
        {
            SmokeReport.Need(_connectApplicationId != 0, "созданная заявка");
            var request = new DecideApplicationRequest { Id = _connectApplicationId, Approve = true, Comment = "Одобрено (smoke)" };
            var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsDecide, request);
            SmokeReport.Check(app.Status == ApplicationStatus.Approved, $"статус {app.Status}, ожидался Approved");
            return $"заявка №{app.Id}: Approved, сервис подключён";
        });

        await _report.StepAsync(ActionNames.ApplicationsDecide, RoleOperator, async () =>
        {
            SmokeReport.Need(_openApplicationId != 0, "заявка на открытие счёта");
            var request = new DecideApplicationRequest { Id = _openApplicationId, Approve = true, Comment = "Одобрено (smoke)" };
            var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsDecide, request);
            SmokeReport.Check(app.Status == ApplicationStatus.Approved, $"статус {app.Status}, ожидался Approved");
            return $"заявка №{app.Id}: Approved, создан счёт BYN";
        });
    }

    private async Task ClientAfterApprovalAsync()
    {
        await _report.StepAsync(ActionNames.ServicesMy, RoleCustomer, async () =>
        {
            SmokeReport.Need(_serviceId != 0, "сервис для заявки");
            var list = await _client.CallAsync<List<ClientServiceDto>>(ActionNames.ServicesMy);
            SmokeReport.Check(list.Any(s => s.ServiceId == _serviceId && s.Status == ClientServiceStatus.Active),
                "одобренный сервис не появился в «Мои сервисы»");
            return $"«{_serviceName}» подключён";
        });

        await _report.StepAsync(ActionNames.AccountsMy, RoleCustomer, async () =>
        {
            SmokeReport.Need(_accountA != 0, "первый счёт клиента");
            var accounts = await _client.CallAsync<List<AccountDto>>(ActionNames.AccountsMy);
            SmokeReport.Check(accounts.Count == 2, $"счетов {accounts.Count}, ожидалось 2 после одобрения заявки");
            var second = accounts.First(a => a.Id != _accountA);
            _accountB = second.Id;
            _numberB = second.Number;
            return $"второй счёт {_numberB}";
        });
    }
}
