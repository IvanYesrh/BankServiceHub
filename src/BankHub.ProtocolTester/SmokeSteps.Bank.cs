using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    // S18: счёт банка. Пополнение счёта клиента оператором списывает сумму со счёта банка,
    // комиссия за перевод и плата за сервис на него зачисляются
    private int _bankBynId;
    private string _bankBynNumber = string.Empty;

    private async Task BankAccountAsync()
    {
        await _report.StepAsync(ActionNames.BankAccounts, RoleOperator, async () =>
        {
            var accounts = await _operator.CallAsync<List<BankAccountDto>>(ActionNames.BankAccounts);
            SmokeReport.Check(accounts.Count == Constants.Currencies.Length,
                $"счетов банка {accounts.Count}, ожидалось {Constants.Currencies.Length}");
            SmokeReport.Check(accounts.Select(a => a.Currency).Distinct().Count() == accounts.Count,
                "у банка два счёта в одной валюте");
            SmokeReport.Check(accounts.All(a => a.Number.Length > 0 && Constants.Currencies.Contains(a.Currency)),
                "счёт банка без номера или с неизвестной валютой");
            var byn = accounts.First(a => a.Currency == "BYN");
            _bankBynId = byn.Id;
            _bankBynNumber = byn.Number;
            return "счета банка: " + string.Join(", ", accounts.Select(a => $"{a.Currency} {a.Balance:N2}"));
        });

        // Пополнение счёта клиента идёт со счёта банка: его остаток уменьшается на сумму пополнения
        await _report.StepAsync(ActionNames.AccountsDeposit, RoleOperator, async () =>
        {
            SmokeReport.Need(_bankBynId != 0 && _accountA != 0, "счёт банка и счёт клиента");
            var before = await BankBynBalanceAsync();
            var tx = await _operator.CallAsync<TransactionDto>(ActionNames.AccountsDeposit,
                new DepositRequest { AccountId = _accountA, Amount = 10m, Note = "smoke bank" });
            SmokeReport.Check(tx.Status == TransactionStatus.Success, $"статус {tx.Status}");
            var after = await BankBynBalanceAsync();
            SmokeReport.Check(after == before - 10m,
                $"остаток счёта банка {after}, ожидалось {before - 10m}");
            SmokeReport.Check(tx.FromAccountNumber == _bankBynNumber && tx.FromClientName == "Банк",
                $"отправитель пополнения «{tx.FromClientName}», счёт {tx.FromAccountNumber}");
            return $"пополнение 10,00 BYN со счёта банка, остаток банка {after:N2}";
        });

        // Журнал операций по счёту банка: пополнения — расход, комиссии и плата за сервисы — приход
        await _report.StepAsync(ActionNames.BankTransactions, RoleOperator, async () =>
        {
            SmokeReport.Need(_bankBynId != 0, "счёт банка");
            var page = await _operator.CallAsync<PagedResult<TransactionDto>>(ActionNames.BankTransactions,
                new BankTransactionsQuery { BankAccountId = _bankBynId, PageSize = Constants.MaxPageSize });
            SmokeReport.Check(page.TotalCount >= 3, $"операций по счёту банка {page.TotalCount}, ожидалось 3+");
            SmokeReport.Check(page.Items.All(t => t.Direction is "In" or "Out" && t.BalanceAfter is not null),
                "операция без направления или без остатка счёта банка");
            var deposit = page.Items.FirstOrDefault(t => t.Type == TransactionType.Deposit && t.Purpose == "smoke bank");
            SmokeReport.Check(deposit is { Direction: "Out" }, "пополнение клиента не отражено как расход счёта банка");
            var commission = page.Items.FirstOrDefault(t => t.Type == TransactionType.Commission);
            SmokeReport.Check(commission is { Direction: "In" }, "комиссия за перевод не зачислена на счёт банка");
            var fee = page.Items.FirstOrDefault(t => t.Type == TransactionType.ServiceFee);
            SmokeReport.Check(fee is { Direction: "In" }, "плата за сервис не зачислена на счёт банка");
            var missing = await _operator.SendAsync(ActionNames.BankTransactions,
                new BankTransactionsQuery { BankAccountId = 999_999 });
            ExpectError(missing, ErrorCodes.NotFound);
            // Счёт банка виден оператору и администратору, клиенту — нет
            var admin = await _admin.CallAsync<List<BankAccountDto>>(ActionNames.BankAccounts);
            SmokeReport.Check(admin.Count == Constants.Currencies.Length,
                $"администратор видит {admin.Count} счетов банка");
            var forbidden = await _client.SendAsync(ActionNames.BankAccounts);
            ExpectError(forbidden, ErrorCodes.Forbidden);
            return $"операций по счёту банка: {page.TotalCount}";
        });
    }

    private async Task<decimal> BankBynBalanceAsync()
    {
        var accounts = await _operator.CallAsync<List<BankAccountDto>>(ActionNames.BankAccounts);
        return accounts.First(a => a.Currency == "BYN").Balance;
    }
}
