using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    private async Task ClientsAsync()
    {
        await _report.StepAsync(ActionNames.ClientsSearch, RoleOperator, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            var page = await _operator.CallAsync<PagedResult<ClientListItemDto>>(ActionNames.ClientsSearch, new ClientsQuery { Search = _clientLogin });
            SmokeReport.Check(page.TotalCount == 1 && page.Items[0].ClientId == _clientId, $"найдено {page.TotalCount}, ожидался 1");
            return $"счетов {page.Items[0].AccountsCount}, сервисов {page.Items[0].ServicesCount}";
        });

        await _report.StepAsync(ActionNames.ClientsGet, RoleOperator, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            var detail = await _operator.CallAsync<ClientDetailDto>(ActionNames.ClientsGet, new IdRequest { Id = _clientId });
            SmokeReport.Check(detail.Client.Id == _clientId && detail.Client.Login == _clientLogin, "карточка другого клиента");
            SmokeReport.Check(detail.Accounts.Count == 2 && detail.Services.Count >= 2,
                $"счетов {detail.Accounts.Count}, сервисов {detail.Services.Count}");
            return $"счетов {detail.Accounts.Count}, сервисов {detail.Services.Count}";
        });
    }

    private async Task MoneyAsync()
    {
        await _report.StepAsync(ActionNames.AccountsDeposit, RoleOperator, async () =>
        {
            SmokeReport.Need(_accountA != 0, "первый счёт клиента");
            var request = new DepositRequest { AccountId = _accountA, Amount = 100m, Note = "smoke" };
            var tx = await _operator.CallAsync<TransactionDto>(ActionNames.AccountsDeposit, request);
            SmokeReport.Check(tx.Type == TransactionType.Deposit && tx.Status == TransactionStatus.Success && tx.BalanceAfter == 100m,
                $"остаток после пополнения {tx.BalanceAfter}, ожидалось 100");
            _depositDone = true;
            return "баланс 0,00 → 100,00 BYN";
        });

        await _report.StepAsync(ActionNames.TransfersExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_depositDone && _accountB != 0, "пополнение и второй счёт");
            var request = new TransferRequest { FromAccountId = _accountA, ToAccountNumber = _numberB, Amount = 40m, Purpose = "smoke" };
            // S18: перевод подтверждается одноразовым кодом из «СМС-центра»
            var tx = await WithOtpAsync<TransactionDto>(ActionNames.TransfersExecute, request, code => request.Code = code);
            SmokeReport.Check(tx.Status == TransactionStatus.Success && tx.Direction == "Out" && tx.BalanceAfter == 60m,
                $"статус {tx.Status}, остаток {tx.BalanceAfter}, ожидалось Success и 60");
            _transferDone = true;
            return "между своими счетами, 40,00 BYN";
        });

        await _report.StepAsync(ActionNames.AccountsSetLimit, RoleOperator, async () =>
        {
            SmokeReport.Need(_accountA != 0, "первый счёт клиента");
            var account = await _operator.CallAsync<AccountDto>(ActionNames.AccountsSetLimit, new SetLimitRequest { AccountId = _accountA, DailyLimit = 1500m });
            SmokeReport.Check(account.DailyLimit == 1500m, $"лимит {account.DailyLimit}, ожидалось 1500");
            return "суточный лимит 1500,00";
        });

        await _report.StepAsync(ActionNames.AccountsMy, RoleCustomer, async () =>
        {
            SmokeReport.Need(_transferDone, "выполненный перевод");
            var accounts = await _client.CallAsync<List<AccountDto>>(ActionNames.AccountsMy);
            var a = accounts.FirstOrDefault(x => x.Id == _accountA);
            var b = accounts.FirstOrDefault(x => x.Id == _accountB);
            SmokeReport.Check(a is not null && b is not null, "счета не найдены");
            SmokeReport.Check(a!.Balance == 60m && b!.Balance == 40m, $"балансы {a.Balance} и {b!.Balance}, ожидалось 60 и 40");
            SmokeReport.Check(a.SpentToday == 40m && a.DailyLimit == 1500m, $"потрачено {a.SpentToday}, лимит {a.DailyLimit}");
            return "балансы 60,00 и 40,00; потрачено 40,00 из 1500,00";
        });

        await _report.StepAsync(ActionNames.AccountsTransactions, RoleCustomer, async () =>
        {
            SmokeReport.Need(_transferDone, "выполненный перевод");
            var page = await _client.CallAsync<PagedResult<TransactionDto>>(ActionNames.AccountsTransactions, new TransactionsQuery { AccountId = _accountA });
            SmokeReport.Check(page.TotalCount >= 2 && page.Items.All(t => t.Direction is not null), "ожидались 2+ операции с Direction");
            var all = await _client.CallAsync<PagedResult<TransactionDto>>(ActionNames.AccountsTransactions, new TransactionsQuery());
            SmokeReport.Check(all.TotalCount >= 2 && all.Items.All(t => t.Direction is null), "без AccountId Direction должен быть пустым");
            return $"по счёту {page.TotalCount}, по всем счетам {all.TotalCount}";
        });

        // S16e: выписка — документ с остатками на начало и конец и оборотами за период
        await _report.StepAsync(ActionNames.AccountsStatement, RoleCustomer, async () =>
        {
            SmokeReport.Need(_transferDone, "выполненный перевод");
            var query = new StatementQuery { AccountId = _accountA, From = Today().AddDays(-1), To = Today() };
            var statement = await _client.CallAsync<StatementDto>(ActionNames.AccountsStatement, query);
            SmokeReport.Check(statement.Items.Count >= 2, $"строк {statement.Items.Count}, ожидалось 2+");
            SmokeReport.Check(statement.Items.Zip(statement.Items.Skip(1), (x, y) => x.CreatedAt <= y.CreatedAt).All(ok => ok),
                "выписка не по возрастанию даты");
            SmokeReport.Check(statement.AccountNumber == _numberA && statement.Currency == "BYN",
                $"счёт в выписке {statement.AccountNumber} ({statement.Currency})");
            SmokeReport.Check(statement.Count == statement.Items.Count, $"Count {statement.Count}, строк {statement.Items.Count}");
            // Пополнение 100,00 и перевод между своими счетами 40,00: 0,00 + 100,00 − 40,00 = 60,00
            SmokeReport.Check(statement.OpeningBalance == 0m, $"остаток на начало {statement.OpeningBalance}, ожидалось 0");
            SmokeReport.Check(statement.IncomeSum == 100m, $"приход {statement.IncomeSum}, ожидалось 100");
            SmokeReport.Check(statement.OutcomeSum == 40m, $"расход {statement.OutcomeSum}, ожидалось 40");
            SmokeReport.Check(statement.ClosingBalance == 60m, $"остаток на конец {statement.ClosingBalance}, ожидалось 60");
            SmokeReport.Check(statement.OpeningBalance + statement.IncomeSum - statement.OutcomeSum == statement.ClosingBalance,
                "остатки и обороты выписки не сходятся");
            return $"0,00 → 60,00 BYN, приход 100,00, расход 40,00, строк {statement.Count}";
        });

        await _report.StepAsync(ActionNames.OperationsList, RoleOperator, async () =>
        {
            SmokeReport.Need(_transferDone, "выполненный перевод");
            var page = await _operator.CallAsync<PagedResult<TransactionDto>>(ActionNames.OperationsList, new TransactionsQuery { AccountNumber = _numberA });
            SmokeReport.Check(page.TotalCount >= 2, $"операций {page.TotalCount}, ожидалось 2+");
            return $"операций по счёту: {page.TotalCount}";
        });

        // S16c: комиссия взимается только за перевод другому клиенту. Шаг последний в блоке,
        // потому что он меняет остаток первого счёта временного клиента
        await _report.StepAsync(ActionNames.TransfersExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_depositDone && _accountA != 0, "пополнение счёта");

            var clients = await _operator.CallAsync<PagedResult<ClientListItemDto>>(ActionNames.ClientsSearch,
                new ClientsQuery { PageSize = 50 });
            // S17: перевод другому клиенту возможен только проверенному и не заблокированному получателю
            var other = clients.Items.FirstOrDefault(c => c.ClientId != _clientId && c.Verification == ClientStatus.Verified);
            SmokeReport.Need(other is not null, "второй клиент в системе (демо-данные)");

            var detail = await _operator.CallAsync<ClientDetailDto>(ActionNames.ClientsGet, new IdRequest { Id = other!.ClientId });
            var target = detail.Accounts.FirstOrDefault(a => a.Currency == "BYN");
            SmokeReport.Need(target is not null, "BYN-счёт другого клиента");

            var request = new TransferRequest
            {
                FromAccountId = _accountA,
                ToAccountNumber = target!.Number,
                Amount = 10m,
                Purpose = "smoke commission"
            };
            var tx = await WithOtpAsync<TransactionDto>(ActionNames.TransfersExecute, request, code => request.Code = code);
            SmokeReport.Check(tx.Status == TransactionStatus.Success && tx.Commission > 0m,
                $"статус {tx.Status}, комиссия {tx.Commission}");
            // 1 % от 10,00 = 0,10 ниже минимума, поэтому комиссия 0,50: 60,00 − 10,00 − 0,50 = 49,50
            SmokeReport.Check(tx.BalanceAfter == 49.50m, $"остаток {tx.BalanceAfter}, ожидалось 49,50");
            return $"«{other.Login}»: 10,00 BYN, комиссия {tx.Commission}";
        });
    }

    private async Task NotificationsAsync()
    {
        await _report.StepAsync(ActionNames.NotificationsList, RoleCustomer, async () =>
        {
            var page = await _client.CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList, new NotificationsQuery { OnlyUnread = true });
            SmokeReport.Check(page.Items.Count > 0 && page.Items.All(n => !n.IsRead), "ожидались непрочитанные уведомления");
            _notificationId = page.Items[0].Id;
            return $"непрочитанных: {page.TotalCount}";
        });

        await _report.StepAsync(ActionNames.NotificationsUnreadCount, RoleCustomer, async () =>
        {
            var count = await _client.CallAsync<int>(ActionNames.NotificationsUnreadCount);
            SmokeReport.Check(count >= 1, "счётчик непрочитанных равен нулю");
            _unreadBefore = count;
            return $"непрочитанных: {count}";
        });

        await _report.StepAsync(ActionNames.NotificationsMarkRead, RoleCustomer, async () =>
        {
            SmokeReport.Need(_notificationId != 0 && _unreadBefore > 0, "список уведомлений");
            await _client.CallAsync(ActionNames.NotificationsMarkRead, new IdRequest { Id = _notificationId });
            var count = await _client.CallAsync<int>(ActionNames.NotificationsUnreadCount);
            SmokeReport.Check(count == _unreadBefore - 1, $"счётчик {count}, ожидалось {_unreadBefore - 1}");
            return $"осталось непрочитанных: {count}";
        });

        await _report.StepAsync(ActionNames.NotificationsMarkAllRead, RoleCustomer, async () =>
        {
            await _client.CallAsync(ActionNames.NotificationsMarkAllRead);
            var count = await _client.CallAsync<int>(ActionNames.NotificationsUnreadCount);
            SmokeReport.Check(count == 0, $"осталось непрочитанных: {count}");
            return "непрочитанных: 0";
        });
    }

    private async Task DisconnectAsync()
    {
        await _report.StepAsync(ActionNames.ServicesDisconnect, RoleCustomer, async () =>
        {
            SmokeReport.Need(_serviceId != 0, "сервис для заявки");
            var list = await _client.CallAsync<List<ClientServiceDto>>(ActionNames.ServicesMy);
            var connection = list.FirstOrDefault(s => s.ServiceId == _serviceId && s.Status == ClientServiceStatus.Active);
            SmokeReport.Need(connection is not null, "активное подключение сервиса");
            await _client.CallAsync(ActionNames.ServicesDisconnect, new IdRequest { Id = connection!.Id });
            var after = await _client.CallAsync<List<ClientServiceDto>>(ActionNames.ServicesMy);
            SmokeReport.Check(after.Any(s => s.Id == connection.Id && s.Status == ClientServiceStatus.Disconnected),
                "статус подключения не стал Disconnected");
            return $"«{_serviceName}» отключён";
        });
    }

    private async Task ReportsAsync()
    {
        var period = new PeriodRequest { From = Today().AddDays(-6), To = Today() };

        await _report.StepAsync(ActionNames.ReportsApplications, RoleOperator, async () =>
        {
            var report = await _operator.CallAsync<ApplicationsReportDto>(ActionNames.ReportsApplications, period);
            SmokeReport.Check(report.ByStatus.Count == 4 && report.ByType.Count == 2 && report.ByDay.Count == 7,
                $"ByStatus {report.ByStatus.Count}, ByType {report.ByType.Count}, ByDay {report.ByDay.Count}");
            SmokeReport.Check(report.Total >= 2 && report.ByStatus.Sum(s => s.Count) == report.Total, "сумма по статусам не равна Total");
            return $"заявок за 7 дней: {report.Total}";
        });

        await _report.StepAsync(ActionNames.ReportsOperations, RoleOperator, async () =>
        {
            SmokeReport.Need(_transferDone, "выполненный перевод");
            var report = await _operator.CallAsync<OperationsReportDto>(ActionNames.ReportsOperations, period);
            var byn = report.ByCurrency.FirstOrDefault(c => c.Currency == "BYN");
            SmokeReport.Check(report.ByCurrency.Count == 3 && report.ByDay.Count == 7, "ожидались 3 валюты и 7 дней");
            SmokeReport.Check(byn is { DepositsCount: >= 1, TransfersCount: >= 1 }, "в BYN нет пополнения и перевода");
            // S16b: доходы по сервисам согласованы со счётчиком плат в разрезе валют
            var fees = report.ByCurrency.Sum(c => c.FeesCount);
            SmokeReport.Check(report.Services.Sum(s => s.ChargesCount) == fees,
                "доходы от услуг не согласованы с числом списаний платы");
            return $"BYN: переводов {byn!.TransfersCount}, пополнений {byn.DepositsCount}, доходов от услуг {fees}";
        });

        await _report.StepAsync(ActionNames.ReportsAdminStats, RoleAdmin, async () =>
        {
            var stats = await _admin.CallAsync<AdminStatsDto>(ActionNames.ReportsAdminStats);
            SmokeReport.Check(stats.UsersByRole.Count == 3 && stats.OperationsLast7Days.Count == 7, "ожидались 3 роли и 7 точек");
            SmokeReport.Check(stats.OnlineSessions >= 4, $"онлайн-сессий {stats.OnlineSessions}, ожидалось 4+");
            return $"клиентов {stats.ClientsCount}, онлайн-сессий {stats.OnlineSessions}";
        });
    }
}
