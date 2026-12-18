using System.Text.RegularExpressions;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    // S16f: подтверждение денежной операции одноразовым кодом. С расширения S18 код нужен для любой суммы
    // (порог 0 в настройках), поэтому шаг работает и при изменённом appsettings.json; код читается
    // из «СМС-центра» клиента
    private decimal _otpAmount;
    private string _otpNumber = string.Empty;
    private string _otpCode = string.Empty;

    // S18: выполняет денежную операцию клиента с подтверждением. Запрос отправляется без кода; если сервер
    // ответил OTP_REQUIRED, из «СМС-центра» читается выданный код и запрос повторяется с ним.
    private async Task<T> WithOtpAsync<T>(string action, object request, Action<string?> setCode)
    {
        setCode(null);
        var frame = await _client.SendAsync(action, request);
        if (frame.Ok == true)
        {
            // Порог в настройках сервера больше суммы: код не потребовался
            return SmokeClient.Unwrap<T>(frame);
        }

        ExpectError(frame, ErrorCodes.OtpRequired);
        setCode(await LatestOtpCodeAsync());
        return await _client.CallAsync<T>(action, request);
    }

    // Последний выданный код подтверждения: самая новая запись канала SMS типа Otp
    private async Task<string> LatestOtpCodeAsync()
    {
        var page = await _client.CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList,
            new NotificationsQuery { Channel = NotificationChannel.Sms, PageSize = Constants.MaxPageSize });
        var otp = page.Items.FirstOrDefault(n => n.Type == NotificationType.Otp);
        SmokeReport.Check(otp is not null, "в журнале SMS нет кода подтверждения");
        var match = Regex.Match(otp!.Message, @"\b\d{" + Constants.OtpCodeLength + @"}\b");
        SmokeReport.Check(match.Success, $"в тексте SMS нет кода из {Constants.OtpCodeLength} цифр: {otp.Message}");
        return match.Value;
    }

    private async Task OtpAsync()
    {
        await _report.StepAsync(ActionNames.SysPing, RoleAnon, async () =>
        {
            var ping = await _client.CallAsync<PingResult>(ActionNames.SysPing, anonymous: true);
            SmokeReport.Check(ping.OtpThreshold >= 0m && ping.OtpForeignThreshold >= 0m,
                $"пороги подтверждения {ping.OtpThreshold} и {ping.OtpForeignThreshold}, ожидались неотрицательные");
            // S18: порог 0 — код нужен для любой суммы, поэтому проверяется небольшой перевод
            _otpAmount = ping.OtpThreshold > 0m ? ping.OtpThreshold : 10m;
            var rule = ping.OtpThreshold > 0m ? $"от {ping.OtpThreshold:N2} BYN" : "для любой суммы";
            return $"подтверждение {rule}; порог для иностранной валюты {ping.OtpForeignThreshold:N2}";
        });
        await _report.StepAsync(ActionNames.ClientsGet, RoleOperator, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            var clients = await _operator.CallAsync<PagedResult<ClientListItemDto>>(ActionNames.ClientsSearch,
                new ClientsQuery { PageSize = 50 });
            // S17: перевод другому клиенту возможен только проверенному и не заблокированному получателю
            var other = clients.Items.FirstOrDefault(c => c.ClientId != _clientId && c.Verification == ClientStatus.Verified);
            SmokeReport.Need(other is not null, "второй клиент в системе (демо-данные)");
            var detail = await _operator.CallAsync<ClientDetailDto>(ActionNames.ClientsGet, new IdRequest { Id = other!.ClientId });
            var target = detail.Accounts.FirstOrDefault(a => a.Currency == "BYN");
            SmokeReport.Need(target is not null, "BYN-счёт другого клиента");
            _otpNumber = target!.Number;
            return $"получатель «{other.Login}», {_otpNumber}";
        });
        await _report.StepAsync(ActionNames.AccountsDeposit, RoleOperator, async () =>
        {
            SmokeReport.Need(_otpAmount > 0m && _accountA != 0, "сумма шага и первый счёт клиента");
            var request = new DepositRequest { AccountId = _accountA, Amount = _otpAmount + 100m, Note = "smoke otp" };
            var tx = await _operator.CallAsync<TransactionDto>(ActionNames.AccountsDeposit, request);
            SmokeReport.Check(tx.Status == TransactionStatus.Success, $"статус {tx.Status}");
            return $"пополнение {_otpAmount + 100m:N2} BYN, остаток {tx.BalanceAfter:N2}";
        });
        // Лимит поднимается под сумму шага: иначе проверка упадёт на суточном лимите, а не на коде
        await _report.StepAsync(ActionNames.AccountsSetLimit, RoleOperator, async () =>
        {
            SmokeReport.Need(_otpAmount > 0m, "сумма шага");
            var limit = Math.Min(Constants.MaxDailyLimit, Math.Max(1500m, _otpAmount * 2m));
            var account = await _operator.CallAsync<AccountDto>(ActionNames.AccountsSetLimit,
                new SetLimitRequest { AccountId = _accountA, DailyLimit = limit });
            SmokeReport.Check(account.DailyLimit == limit, $"лимит {account.DailyLimit}, ожидалось {limit}");
            return $"суточный лимит {limit:N2}";
        });
        // Перевод без кода: сервер выдаёт код, отвечает OTP_REQUIRED и денег не списывает
        await _report.StepAsync(ActionNames.TransfersExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_otpNumber.Length > 0 && _otpAmount > 0m, "счёт получателя и сумма");
            var before = await BalanceAsync();
            var frame = await _client.SendAsync(ActionNames.TransfersExecute, new TransferRequest
            {
                FromAccountId = _accountA,
                ToAccountNumber = _otpNumber,
                Amount = _otpAmount,
                Purpose = "smoke otp"
            });
            ExpectError(frame, ErrorCodes.OtpRequired);
            var after = await BalanceAsync();
            SmokeReport.Check(before == after, $"остаток изменился ({before} → {after}) без кода подтверждения");
            return $"{_otpAmount:N2} BYN без кода отклонён, остаток {after:N2}";
        });
        // Код приходит клиенту записью канала SMS: в демо-режиме это и есть «доставка на телефон»
        await _report.StepAsync(ActionNames.NotificationsList, RoleCustomer, async () =>
        {
            var page = await _client.CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList,
                new NotificationsQuery { Channel = NotificationChannel.Sms, PageSize = Constants.MaxPageSize });
            var otp = page.Items.FirstOrDefault(n => n.Type == NotificationType.Otp);
            SmokeReport.Check(otp is not null, "в журнале SMS нет кода подтверждения");
            SmokeReport.Check(otp!.IsRead, "код подтверждения попал в непрочитанные");
            var match = Regex.Match(otp.Message, @"\b\d{" + Constants.OtpCodeLength + @"}\b");
            SmokeReport.Check(match.Success, $"в тексте SMS нет кода из {Constants.OtpCodeLength} цифр: {otp.Message}");
            _otpCode = match.Value;
            return $"код из {Constants.OtpCodeLength} цифр получен, записей SMS {page.TotalCount}";
        });
        await _report.StepAsync(ActionNames.TransfersExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_otpCode.Length == Constants.OtpCodeLength, "код подтверждения из SMS");
            var wrong = _otpCode == "000000" ? "000001" : "000000";
            var frame = await _client.SendAsync(ActionNames.TransfersExecute, new TransferRequest
            {
                FromAccountId = _accountA,
                ToAccountNumber = _otpNumber,
                Amount = _otpAmount,
                Purpose = "smoke otp",
                Code = wrong
            });
            ExpectError(frame, ErrorCodes.Validation);
            SmokeReport.Check(frame.Message?.Contains("Осталось попыток", StringComparison.Ordinal) == true,
                $"сообщение без счётчика попыток: {frame.Message}");
            return $"неверный код отклонён: {frame.Message}";
        });
        // Верный код: перевод выполняется, код становится использованным
        await _report.StepAsync(ActionNames.TransfersExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_otpCode.Length == Constants.OtpCodeLength, "код подтверждения из SMS");
            var tx = await _client.CallAsync<TransactionDto>(ActionNames.TransfersExecute, new TransferRequest
            {
                FromAccountId = _accountA,
                ToAccountNumber = _otpNumber,
                Amount = _otpAmount,
                Purpose = "smoke otp",
                Code = _otpCode
            });
            SmokeReport.Check(tx.Status == TransactionStatus.Success, $"статус {tx.Status}");
            SmokeReport.Check(tx.Commission > 0m, $"комиссия {tx.Commission}, ожидалась больше нуля");
            // Тот же код повторно не принимается: он одноразовый, действующего кода больше нет
            var repeat = await _client.SendAsync(ActionNames.TransfersExecute, new TransferRequest
            {
                FromAccountId = _accountA,
                ToAccountNumber = _otpNumber,
                Amount = _otpAmount,
                Purpose = "smoke otp",
                Code = _otpCode
            });
            ExpectError(repeat, ErrorCodes.Validation);
            return $"{_otpAmount:N2} BYN подтверждено кодом, комиссия {tx.Commission:N2}";
        });
    }

    // Остаток первого счёта временного клиента — для проверки, что без кода деньги не двигаются
    private async Task<decimal> BalanceAsync()
    {
        var accounts = await _client.CallAsync<List<AccountDto>>(ActionNames.AccountsMy);
        var account = accounts.FirstOrDefault(a => a.Id == _accountA);
        SmokeReport.Check(account is not null, "первый счёт клиента не найден");
        return account!.Balance;
    }
}
