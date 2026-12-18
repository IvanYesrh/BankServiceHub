using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    // S16h: платежи в пользу поставщиков услуг. Секция идёт после денежных шагов, потому что
    // она списывает деньги с первого счёта временного клиента
    private int _payeeId;
    private int _paymentTemplateId;
    private decimal _paymentBalance;

    private async Task PaymentsAsync()
    {
        await _report.StepAsync(ActionNames.PaymentsPayees, RoleCustomer, async () =>
        {
            var all = await _client.CallAsync<List<PayeeDto>>(ActionNames.PaymentsPayees, new PayeesQuery());
            SmokeReport.Check(all.Count >= 5, $"поставщиков {all.Count}, ожидалось 5+");
            SmokeReport.Check(all.All(p => p.IsActive && p.Code.Length > 0 && p.Category.Length > 0),
                "в справочнике есть запись без кода, категории или с признаком «неактивен»");

            // Поиск и фильтр по категории работают и в справочнике
            var found = await _client.CallAsync<List<PayeeDto>>(ActionNames.PaymentsPayees,
                new PayeesQuery { Category = Constants.PayeeCategories[0], Search = "вод" });
            SmokeReport.Check(found.Count == 1, $"по фильтру найдено {found.Count}, ожидался 1");
            _payeeId = found[0].Id;
            return $"поставщиков {all.Count}, выбран «{found[0].Name}»";
        });

        await _report.StepAsync(ActionNames.PaymentsExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_payeeId != 0 && _accountA != 0, "поставщик и счёт клиента");
            var before = await BalanceAsync();
            var request = new PaymentRequest
            {
                AccountId = _accountA,
                PayeeId = _payeeId,
                PayerAccount = "smoke-0001",
                Amount = 15m,
                SaveTemplate = true
            };
            // S18: платёж подтверждается одноразовым кодом из «СМС-центра»
            var tx = await WithOtpAsync<TransactionDto>(ActionNames.PaymentsExecute, request, code => request.Code = code);

            SmokeReport.Check(tx.Type == TransactionType.Payment && tx.Status == TransactionStatus.Success,
                $"тип {tx.Type}, статус {tx.Status}");
            SmokeReport.Check(!string.IsNullOrEmpty(tx.PayeeName) && tx.PayerAccount == "smoke-0001",
                $"поставщик «{tx.PayeeName}», лицевой счёт «{tx.PayerAccount}»");
            SmokeReport.Check(tx.BalanceAfter == before - 15m,
                $"остаток {tx.BalanceAfter}, ожидалось {before - 15m}");
            _paymentBalance = tx.BalanceAfter ?? 0m;
            return $"15,00 BYN → «{tx.PayeeName}», остаток {_paymentBalance:N2}";
        });

        await _report.StepAsync(ActionNames.PaymentsTemplates, RoleCustomer, async () =>
        {
            SmokeReport.Need(_paymentBalance > 0m, "выполненный платёж");
            var templates = await _client.CallAsync<List<PaymentTemplateDto>>(ActionNames.PaymentsTemplates);
            var created = templates.FirstOrDefault(t => t.PayerAccount == "smoke-0001");
            SmokeReport.Check(created is not null, "шаблон не сохранён");
            SmokeReport.Check(created!.Amount == 15m, $"сумма шаблона {created.Amount}, ожидалось 15");
            _paymentTemplateId = created.Id;
            return $"шаблонов {templates.Count}, «{created.PayeeName}» на 15,00 BYN";
        });

        // Платёж без флага не перезаписывает шаблон: сумма последнего платежа по шаблону не меняется
        await _report.StepAsync(ActionNames.PaymentsExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_payeeId != 0, "поставщик услуг");
            var request = new PaymentRequest
            {
                AccountId = _accountA,
                PayeeId = _payeeId,
                PayerAccount = "smoke-0001",
                Amount = 5m,
                SaveTemplate = false
            };
            var tx = await WithOtpAsync<TransactionDto>(ActionNames.PaymentsExecute, request, code => request.Code = code);
            SmokeReport.Check(tx.BalanceAfter == _paymentBalance - 5m,
                $"остаток {tx.BalanceAfter}, ожидалось {_paymentBalance - 5m}");
            _paymentBalance = tx.BalanceAfter ?? 0m;

            var templates = await _client.CallAsync<List<PaymentTemplateDto>>(ActionNames.PaymentsTemplates);
            var created = templates.FirstOrDefault(t => t.Id == _paymentTemplateId);
            SmokeReport.Check(created is { Amount: 15m }, $"сумма шаблона {created?.Amount}, ожидалось 15");
            return $"5,00 BYN без сохранения шаблона, остаток {_paymentBalance:N2}";
        });

        await _report.StepAsync(ActionNames.PaymentsExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_payeeId != 0, "поставщик услуг");
            var frame = await _client.SendAsync(ActionNames.PaymentsExecute, new PaymentRequest
            {
                AccountId = _accountA,
                PayeeId = _payeeId,
                PayerAccount = "smoke-0001",
                Amount = 100_000m
            });
            ExpectError(frame, ErrorCodes.InsufficientFunds);

            var after = await BalanceAsync();
            SmokeReport.Check(after == _paymentBalance, $"остаток изменился ({_paymentBalance} → {after})");
            return $"100 000,00 BYN отклонено, остаток {after:N2}";
        });

        await _report.StepAsync(ActionNames.PaymentsExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_payeeId != 0, "поставщик услуг");
            var frame = await _client.SendAsync(ActionNames.PaymentsExecute, new PaymentRequest
            {
                AccountId = _accountA,
                PayeeId = _payeeId,
                PayerAccount = "!!!",
                Amount = 1m
            });
            ExpectError(frame, ErrorCodes.Validation);
            return $"лицевой счёт «!!!» отклонён: {frame.Message}";
        });

        await _report.StepAsync(ActionNames.PaymentsTemplateDelete, RoleCustomer, async () =>
        {
            SmokeReport.Need(_paymentTemplateId != 0, "сохранённый шаблон");
            await _client.CallAsync(ActionNames.PaymentsTemplateDelete, new IdRequest { Id = _paymentTemplateId });
            var templates = await _client.CallAsync<List<PaymentTemplateDto>>(ActionNames.PaymentsTemplates);
            SmokeReport.Check(templates.All(t => t.Id != _paymentTemplateId), "удалённый шаблон остался в списке");
            return $"шаблонов осталось: {templates.Count}";
        });

        // Платежи видны в журнале операций банка как отдельный тип
        await _report.StepAsync(ActionNames.OperationsList, RoleOperator, async () =>
        {
            SmokeReport.Need(_numberA.Length > 0, "номер счёта клиента");
            var page = await _operator.CallAsync<PagedResult<TransactionDto>>(ActionNames.OperationsList,
                new TransactionsQuery { AccountNumber = _numberA, Type = TransactionType.Payment });
            SmokeReport.Check(page.TotalCount >= 3, $"платежей {page.TotalCount}, ожидалось 3+");
            SmokeReport.Check(page.Items.All(t => t.Type == TransactionType.Payment), "в выборке другой тип операции");
            return $"платежей в журнале: {page.TotalCount}";
        });
    }
}
