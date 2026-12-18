using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    private const int ForbiddenChecks = 14;
    private const int AuditDelayMs = 300;

    private async Task CatalogAsync()
    {
        await _report.StepAsync(ActionNames.ServicesList, RoleOperator, async () =>
        {
            var list = await _operator.CallAsync<List<ServiceDto>>(ActionNames.ServicesList, new ServicesQuery { OnlyActive = true });
            SmokeReport.Check(list.Count > 0 && list.All(s => s.IsActive), "ожидались только активные сервисы");
            return $"активных сервисов: {list.Count}";
        });

        await _report.StepAsync(ActionNames.ServicesList, RoleAdmin, async () =>
        {
            var list = await _admin.CallAsync<List<ServiceDto>>(ActionNames.ServicesList, new ServicesQuery());
            SmokeReport.Check(list.Count > 0, "каталог пуст");
            return $"сервисов в каталоге: {list.Count}";
        });

        await _report.StepAsync(ActionNames.ServicesSave, RoleAdmin, SaveServiceAsync);
    }

    // Сервис создаётся и сразу деактивируется; при сбое между шагами выполняется попытка деактивации
    private async Task<string?> SaveServiceAsync()
    {
        SmokeReport.Need(_client.Token is not null, "вход временного клиента");
        var name = $"Smoke {RandomId()}";
        var request = new ServiceEditRequest
        {
            Id = 0,
            Name = name,
            Description = "Временный сервис smoke-теста",
            Category = Constants.ServiceCategories[0],
            MonthlyFee = 1m,
            Requirements = null,
            IsActive = true
        };
        var created = await _admin.CallAsync<ServiceDto>(ActionNames.ServicesSave, request);
        var deactivated = false;
        try
        {
            SmokeReport.Check(created.Id > 0 && created.IsActive, "сервис не создан активным");
            var visible = await _client.CallAsync<List<ServiceDto>>(ActionNames.ServicesList, new ServicesQuery { Search = name });
            SmokeReport.Check(visible.Any(s => s.Id == created.Id), "новый сервис не виден клиенту");

            request.Id = created.Id;
            request.IsActive = false;
            var updated = await _admin.CallAsync<ServiceDto>(ActionNames.ServicesSave, request);
            deactivated = true;
            SmokeReport.Check(!updated.IsActive, "сервис не деактивирован");
            var hidden = await _client.CallAsync<List<ServiceDto>>(ActionNames.ServicesList, new ServicesQuery { Search = name });
            SmokeReport.Check(hidden.All(s => s.Id != created.Id), "деактивированный сервис виден клиенту");
            return $"«{name}»: создан и деактивирован (TC24)";
        }
        finally
        {
            if (!deactivated)
            {
                await TryDeactivateAsync(request, created.Id);
            }
        }
    }

    private async Task TryDeactivateAsync(ServiceEditRequest request, int id)
    {
        try
        {
            request.Id = id;
            request.IsActive = false;
            await _admin.CallAsync<ServiceDto>(ActionNames.ServicesSave, request);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Внимание: временный сервис «{request.Name}» не деактивирован: {ex.Message}");
        }
    }

    private async Task UsersAsync()
    {
        await _report.StepAsync(ActionNames.UsersCreate, RoleAdmin, async () =>
        {
            for (var attempt = 1; attempt <= RetryCount; attempt++)
            {
                var login = $"smo{RandomId()}";
                var request = new CreateUserRequest { Login = login, Password = TempPassword, FullName = "Смоков Оператор Смокович", Role = Role.Operator };
                var frame = await _admin.SendAsync(ActionNames.UsersCreate, request);
                if (frame.Ok != true && frame.ErrorCode == ErrorCodes.Conflict)
                {
                    continue;
                }

                var user = SmokeClient.Unwrap<UserDto>(frame);
                SmokeReport.Check(user.Role == Role.Operator && user.Status == UserStatus.Active && user.ClientId is null, "ожидался активный оператор");
                _staffUserId = user.Id;
                _staffLogin = user.Login;
                return $"временный сотрудник {user.Login}, Id={user.Id}";
            }

            throw SmokeReport.Fail($"не удалось подобрать свободный логин ({RetryCount} попытки)");
        });

        await _report.StepAsync(ActionNames.UsersList, RoleAdmin, async () =>
        {
            SmokeReport.Need(_staffUserId != 0, "временный сотрудник");
            var page = await _admin.CallAsync<PagedResult<UserDto>>(ActionNames.UsersList, new UsersQuery { Search = _staffLogin, Role = Role.Operator });
            SmokeReport.Check(page.TotalCount == 1 && page.Items[0].Id == _staffUserId, $"найдено {page.TotalCount}, ожидался 1");
            return $"найден {page.Items[0].Login}";
        });

        await _report.StepAsync(ActionNames.UsersUpdate, RoleAdmin, async () =>
        {
            SmokeReport.Need(_staffUserId != 0, "временный сотрудник");
            var request = new UpdateUserRequest { Id = _staffUserId, FullName = "Смоков Администратор Смокович", Role = Role.Administrator };
            var user = await _admin.CallAsync<UserDto>(ActionNames.UsersUpdate, request);
            SmokeReport.Check(user.Role == Role.Administrator && user.FullName == request.FullName, "роль или ФИО не изменились");
            return "роль Operator → Administrator";
        });

        await _report.StepAsync(ActionNames.UsersSetBlocked, RoleAdmin, async () =>
        {
            SmokeReport.Need(_staffUserId != 0, "временный сотрудник");
            await _admin.CallAsync(ActionNames.UsersSetBlocked, new SetBlockedRequest { Id = _staffUserId, Blocked = true, Reason = BlockReason });
            var page = await _admin.CallAsync<PagedResult<UserDto>>(ActionNames.UsersList, new UsersQuery { Search = _staffLogin, Status = UserStatus.Blocked });
            SmokeReport.Check(page.TotalCount == 1, "сотрудник не найден среди заблокированных");
            return "сотрудник заблокирован";
        });

        await _report.StepAsync(ActionNames.UsersSetBlocked, RoleAdmin, async () =>
        {
            SmokeReport.Need(_staffUserId != 0, "временный сотрудник");
            await _admin.CallAsync(ActionNames.UsersSetBlocked, new SetBlockedRequest { Id = _staffUserId, Blocked = false });
            var page = await _admin.CallAsync<PagedResult<UserDto>>(ActionNames.UsersList, new UsersQuery { Search = _staffLogin, Status = UserStatus.Active });
            SmokeReport.Check(page.TotalCount == 1, "сотрудник не найден среди активных");
            return "сотрудник разблокирован";
        });

        await _report.StepAsync(ActionNames.UsersResetPassword, RoleAdmin, async () =>
        {
            SmokeReport.Need(_staffUserId != 0, "временный сотрудник");
            await _admin.CallAsync(ActionNames.UsersResetPassword, new ResetPasswordRequest { Id = _staffUserId, NewPassword = ResetPassword });
            return "пароль сотрудника сброшен";
        });
    }

    private async Task ClientSessionAsync()
    {
        await _report.StepAsync(ActionNames.AuthChangePassword, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientLogin.Length > 0, "регистрация временного клиента");
            await _client.CallAsync(ActionNames.AuthChangePassword, new ChangePasswordRequest { OldPassword = _clientPassword, NewPassword = NewClientPassword });
            _clientPassword = NewClientPassword;
            return "пароль временного клиента изменён";
        });

        await _report.StepAsync(ActionNames.ClientsSetBlocked, RoleOperator, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            await _operator.CallAsync(ActionNames.ClientsSetBlocked, new SetBlockedRequest { Id = _clientId, Blocked = true, Reason = BlockReason });
            _clientBlocked = true;
            return "клиент заблокирован, его сессия завершена";
        });

        await _report.StepAsync(ActionNames.AuthLogin, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientBlocked, "блокировка клиента");
            var frame = await _client.SendAsync(ActionNames.AuthLogin, new LoginRequest { Login = _clientLogin, Password = _clientPassword }, anonymous: true);
            ExpectError(frame, ErrorCodes.AccountBlocked);
            return "заблокированный клиент → ACCOUNT_BLOCKED (TC19)";
        });

        await _report.StepAsync(ActionNames.ClientsSetBlocked, RoleOperator, async () =>
        {
            SmokeReport.Need(_clientBlocked, "блокировка клиента");
            await _operator.CallAsync(ActionNames.ClientsSetBlocked, new SetBlockedRequest { Id = _clientId, Blocked = false });
            _clientBlocked = false;
            return "клиент разблокирован";
        });

        await _report.StepAsync(ActionNames.AuthLogin, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientLogin.Length > 0, "регистрация временного клиента");
            await _client.LoginAsync(_clientLogin, _clientPassword);
            return "вход с новым паролем после разблокировки";
        });

        await _report.StepAsync(ActionNames.AuthLogout, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientLogin.Length > 0, "регистрация временного клиента");
            await _client.CallAsync(ActionNames.AuthLogout);
            var frame = await _client.SendAsync(ActionNames.AccountsMy);
            ExpectError(frame, ErrorCodes.Unauthorized);
            return "после выхода токен недействителен (UNAUTHORIZED)";
        });
    }

    private async Task AuditAsync()
    {
        await _report.StepAsync(ActionNames.AuditList, RoleAdmin, async () =>
        {
            SmokeReport.Need(_clientLogin.Length > 0, "регистрация временного клиента");
            var query = new AuditQuery { UserLogin = _clientLogin, PageSize = Constants.MaxPageSize };
            var page = await _admin.CallAsync<PagedResult<AuditLogDto>>(ActionNames.AuditList, query);
            var actions = page.Items.Select(a => a.Action).ToHashSet();
            string[] expected = [AuditActions.Register, AuditActions.LoginSuccess, AuditActions.Transfer, AuditActions.PasswordChange,
                AuditActions.Logout, AuditActions.CardCvvSms];
            var missing = expected.Where(a => !actions.Contains(a)).ToList();
            SmokeReport.Check(missing.Count == 0, $"в журнале нет записей: {string.Join(", ", missing)}");
            return $"записей по временному клиенту: {page.TotalCount}";
        });
    }

    private async Task AccessAsync()
    {
        _report.BeginSection("Проверка доступа (чужие действия, TC25)", "Вызов", "Ожидание", "Результат", "Примечание");
        await _report.StepAsync("audit.list: ACCESS_DENIED до", "OK", async () =>
        {
            _deniedBefore = await CountDeniedAsync();
            return $"записей ACCESS_DENIED: {_deniedBefore}";
        });

        await ForbiddenAsync(_ivanov, ActionNames.UsersList, new UsersQuery());
        await ForbiddenAsync(_ivanov, ActionNames.AuditList, new AuditQuery());
        await ForbiddenAsync(_ivanov, ActionNames.AccountsDeposit, new DepositRequest { AccountId = 0, Amount = 1m });
        await ForbiddenAsync(_operator, ActionNames.ServicesSave, new ServiceEditRequest());
        await ForbiddenAsync(_operator, ActionNames.UsersList, new UsersQuery());
        await ForbiddenAsync(_admin, ActionNames.TransfersExecute, new TransferRequest());
        await ForbiddenAsync(_ivanov, ActionNames.ClientsVerify, new IdRequest { Id = 0 });
        await ForbiddenAsync(_operator, ActionNames.PaymentsExecute, new PaymentRequest());
        await ForbiddenAsync(_operator, ActionNames.PaymentsSchedules, new IdRequest { Id = 0 });
        await ForbiddenAsync(_operator, ActionNames.PaymentsScheduleSave, new AutoPaymentRequest());
        await ForbiddenAsync(_operator, ActionNames.PaymentsScheduleDelete, new IdRequest { Id = 0 });
        await ForbiddenAsync(_operator, ActionNames.CardsMy, new IdRequest { Id = 0 });
        await ForbiddenAsync(_operator, ActionNames.CardsIssue, new IssueCardRequest());
        await ForbiddenAsync(_operator, ActionNames.CardsSetBlocked, new CardBlockRequest());

        await _report.StepAsync("audit.list: ACCESS_DENIED после", $"+{ForbiddenChecks}", async () =>
        {
            SmokeReport.Need(_deniedBefore >= 0, "счётчик до проверок");
            await Task.Delay(AuditDelayMs);
            var after = await CountDeniedAsync();
            SmokeReport.Check(after - _deniedBefore >= ForbiddenChecks, $"новых записей {after - _deniedBefore}, ожидалось {ForbiddenChecks}");
            return $"новых записей ACCESS_DENIED: {after - _deniedBefore}";
        });
    }

    private Task ForbiddenAsync(SmokeClient who, string action, object payload)
    {
        return _report.StepAsync($"{who.Name} → {action}", "FORBIDDEN", async () =>
        {
            var frame = await who.SendAsync(action, payload);
            ExpectError(frame, ErrorCodes.Forbidden);
            return null;
        });
    }

    private async Task<int> CountDeniedAsync()
    {
        var query = new AuditQuery { Action = AuditActions.AccessDenied, PageSize = 1 };
        var page = await _admin.CallAsync<PagedResult<AuditLogDto>>(ActionNames.AuditList, query);
        return page.TotalCount;
    }

    private static void ExpectError(Frame frame, string code)
    {
        if (frame.Ok == true)
        {
            throw SmokeReport.Fail($"ожидалась ошибка {code}, получен успех");
        }

        SmokeReport.Check(frame.ErrorCode == code, $"ожидалось {code}, получено {frame.ErrorCode}: {frame.Message}");
    }
}
