using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    // S17: аналитика. Личная — по счёту временного клиента, банковская — глазами оператора.
    // Раздел идёт после отчётов: к этому моменту у клиента есть операции, заявки и подключения.
    private async Task AnalyticsAsync()
    {
        await _report.StepAsync(ActionNames.AnalyticsPersonal, RoleCustomer, async () =>
        {
            SmokeReport.Need(_accountA != 0, "счёт клиента");
            var from = CalendarDate.DaysAgo(6);
            var to = CalendarDate.Today;

            var result = await _client.CallAsync<PersonalAnalyticsDto>(ActionNames.AnalyticsPersonal,
                new AnalyticsRequest { AccountId = _accountA, From = from, To = to });

            SmokeReport.Check(result.AccountId == _accountA && result.Currency == "BYN",
                $"счёт {result.AccountId}/{result.Currency}, ожидался {_accountA}/BYN");
            SmokeReport.Check(result.ByDay.Count == 7, $"дней в периоде {result.ByDay.Count}, ожидалось 7");
            SmokeReport.Check(result.Net == result.Income - result.Expense,
                $"сальдо {result.Net} не равно приходу {result.Income} минус расходу {result.Expense}");
            SmokeReport.Check(result.OperationsCount == result.ByDay.Sum(d => d.Count),
                "число операций не совпадает с суммой по дням");
            SmokeReport.Check(result.ExpensesByType.Sum(p => p.Amount) == result.Expense,
                "расходы по видам операций не дают в сумме расход периода");
            SmokeReport.Check(result.Balances.Count > 0 && result.Balances.Any(b => b.Amount >= 0m),
                "нет остатков по счетам клиента");

            var foreign = await _client.SendAsync(ActionNames.AnalyticsPersonal,
                new AnalyticsRequest { AccountId = 999_999, From = from, To = to });
            ExpectError(foreign, ErrorCodes.NotFound);

            var reversed = await _client.SendAsync(ActionNames.AnalyticsPersonal,
                new AnalyticsRequest { AccountId = _accountA, From = to, To = from });
            ExpectError(reversed, ErrorCodes.Validation);

            var tooLong = await _client.SendAsync(ActionNames.AnalyticsPersonal,
                new AnalyticsRequest { AccountId = _accountA, From = CalendarDate.DaysAgo(Constants.ReportMaxDays), To = to });
            ExpectError(tooLong, ErrorCodes.Validation);

            return $"приход {result.Income:0.00}, расход {result.Expense:0.00}, операций {result.OperationsCount}; "
                   + "чужой счёт — NOT_FOUND, обратный и длинный период — VALIDATION";
        });

        await _report.StepAsync(ActionNames.AnalyticsBank, RoleOperator, async () =>
        {
            var from = CalendarDate.DaysAgo(6);
            var to = CalendarDate.Today;

            var result = await _operator.CallAsync<BankAnalyticsDto>(ActionNames.AnalyticsBank,
                new AnalyticsRequest { From = from, To = to });

            SmokeReport.Check(result.OperationsByDay.Count == 7, $"дней в периоде {result.OperationsByDay.Count}, ожидалось 7");
            SmokeReport.Check(result.ClientsTotal > 0 && result.ClientsTotal == result.ClientsByStatus.Sum(s => s.Count),
                "число клиентов не совпадает с разбивкой по статусам");
            SmokeReport.Check(result.ClientsVerified + result.ClientsPending <= result.ClientsTotal,
                "проверенных и ожидающих клиентов больше, чем всего");
            SmokeReport.Check(result.OperationsCount == result.OperationsByDay.Sum(d => d.Count),
                "число успешных операций не совпадает с суммой по дням");
            SmokeReport.Check(result.OperationsCount == result.OperationsByType.Sum(p => p.Count),
                "число успешных операций не совпадает с разбивкой по видам");
            SmokeReport.Check(result.RevenueByn >= result.RevenueByService.Sum(r => r.Total),
                "доход банка меньше суммы начислений за сервисы");
            SmokeReport.Check(result.ActiveConnections == result.ConnectionsByService.Sum(c => c.Count),
                "число активных подключений не совпадает с разбивкой по сервисам");

            // Клиенту банковская аналитика недоступна: действие только для сотрудников
            var forbidden = await _client.SendAsync(ActionNames.AnalyticsBank, new AnalyticsRequest { From = from, To = to });
            ExpectError(forbidden, ErrorCodes.Forbidden);

            return $"клиентов {result.ClientsTotal}, операций {result.OperationsCount}, оборот {result.TurnoverByn:0.00} BYN, "
                   + $"доход {result.RevenueByn:0.00} BYN; клиенту — FORBIDDEN";
        });
    }
}
