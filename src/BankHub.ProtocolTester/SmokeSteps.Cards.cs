using System.Text.RegularExpressions;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    // S16j: виртуальные карты. Секция идёт после платежей и автоплатежей: карта выпускается
    // на BYN-счёт временного клиента, который к этому моменту уже проверен банком
    private int _cardId;
    private string _cardCvv = string.Empty;
    // S18: сколько запросов нового CVV осталось у временного клиента до конца суток
    private int _cvvRemaining = Constants.CvvSmsDailyLimit;

    private async Task CardsAsync()
    {
        await _report.StepAsync(ActionNames.CardsIssue, RoleCustomer, async () =>
        {
            SmokeReport.Need(_accountA != 0, "счёт клиента");
            // S17: выпуск возвращает карту и CVV, который показывается клиенту один раз
            var issued = await _client.CallAsync<IssueCardResult>(ActionNames.CardsIssue,
                new IssueCardRequest { AccountId = _accountA });
            var card = issued.Card;

            SmokeReport.Check(issued.Cvv.Length == 3 && issued.Cvv.All(char.IsAsciiDigit),
                $"CVV «{issued.Cvv}» не состоит из трёх цифр");
            _cardCvv = issued.Cvv;
            SmokeReport.Check(card.Status == CardStatus.Active, $"статус {card.Status}, ожидался Active");
            SmokeReport.Check(card.MaskedNumber.StartsWith("**** **** **** "),
                $"номер «{card.MaskedNumber}» не замаскирован");
            SmokeReport.Check(card.AccountId == _accountA && card.Currency == "BYN",
                $"счёт {card.AccountId}/{card.Currency}, ожидался {_accountA}/BYN");
            SmokeReport.Check(card.ExpiresAt > DateTime.UtcNow.AddYears(Constants.CardValidityYears - 1),
                $"срок действия {card.ExpiresAt:u} короче ожидаемого");
            SmokeReport.Check(card.HolderName.Length > 0, "не заполнен держатель карты");
            _cardId = card.Id;
            return $"{card.MaskedNumber} на счёт …{card.AccountNumber[^4..]}, до {card.ExpiresAt:MM.yyyy}";
        });

        // Одна карта на счёт: повторный выпуск на тот же счёт отклоняется
        await _report.StepAsync(ActionNames.CardsIssue, RoleCustomer, async () =>
        {
            SmokeReport.Need(_cardId != 0, "выпущенная карта");
            var frame = await _client.SendAsync(ActionNames.CardsIssue, new IssueCardRequest { AccountId = _accountA });
            ExpectError(frame, ErrorCodes.Conflict);
            return $"повторный выпуск отклонён: {frame.Message}";
        });

        await _report.StepAsync(ActionNames.CardsMy, RoleCustomer, async () =>
        {
            SmokeReport.Need(_cardId != 0, "выпущенная карта");
            var cards = await _client.CallAsync<List<CardDto>>(ActionNames.CardsMy);
            var card = cards.FirstOrDefault(c => c.Id == _cardId);
            if (card is null)
            {
                SmokeReport.Check(false, "выпущенной карты нет в списке");
                return $"карт {cards.Count}, нужной нет";
            }

            SmokeReport.Check(card.Status == CardStatus.Active, $"статус {card.Status}, ожидался Active");
            SmokeReport.Check(cards.All(c => c.MaskedNumber.StartsWith("**** **** **** ")
                                            && c.MaskedNumber.Length == "**** **** **** 0000".Length),
                "в списке есть карта с неполной маской");
            return $"карт {cards.Count}, {card.MaskedNumber}";
        });

        // S17: владелец видит полный номер карты; в списке остаётся только маска
        await _report.StepAsync(ActionNames.CardsReveal, RoleCustomer, async () =>
        {
            SmokeReport.Need(_cardId != 0, "выпущенная карта");
            var revealed = await _client.CallAsync<CardRevealDto>(ActionNames.CardsReveal, new IdRequest { Id = _cardId });
            SmokeReport.Check(revealed.Number.Length == 16 && revealed.Number.All(char.IsAsciiDigit),
                $"номер «{revealed.Number}» не состоит из 16 цифр");
            SmokeReport.Check(revealed.Expiry.Length == 7 && revealed.HolderName.Length > 0
                              && revealed.Status == CardStatus.Active && revealed.Currency == "BYN",
                $"реквизиты неполные: срок «{revealed.Expiry}», статус {revealed.Status}, валюта {revealed.Currency}");

            var cards = await _client.CallAsync<List<CardDto>>(ActionNames.CardsMy);
            var masked = cards.FirstOrDefault(c => c.Id == _cardId);
            SmokeReport.Check(masked is not null && revealed.Number.EndsWith(masked.MaskedNumber[^4..], StringComparison.Ordinal),
                "последние четыре цифры полного номера и маски не совпадают");

            var missing = await _client.SendAsync(ActionNames.CardsReveal, new IdRequest { Id = 999_999 });
            ExpectError(missing, ErrorCodes.NotFound);
            return $"номер {revealed.Number[..4]} **** **** {revealed.Number[^4..]}, до {revealed.Expiry}";
        });

        // S18: новый CVV в SMS. Запрос подтверждается одноразовым кодом, в ответе CVV нет — он приходит
        // только в SMS; хеш в карточке перезаписывается, и прежний CVV перестаёт действовать
        await _report.StepAsync(ActionNames.CardsCvvRequest, RoleCustomer, async () =>
        {
            SmokeReport.Need(_cardId != 0 && _cardCvv.Length == 3, "выпущенная карта и её CVV");
            var issuedCvv = _cardCvv;
            var withoutCode = await _client.SendAsync(ActionNames.CardsCvvRequest, new CardCvvRequest { CardId = _cardId });
            ExpectError(withoutCode, ErrorCodes.OtpRequired);
            var code = await LatestOtpCodeAsync();
            var wrong = await _client.SendAsync(ActionNames.CardsCvvRequest,
                new CardCvvRequest { CardId = _cardId, Code = code == "000000" ? "000001" : "000000" });
            ExpectError(wrong, ErrorCodes.Validation);
            var result = await _client.CallAsync<CardCvvResultDto>(ActionNames.CardsCvvRequest,
                new CardCvvRequest { CardId = _cardId, Code = code });
            SmokeReport.Check(result.CardId == _cardId && result.MaskedNumber.StartsWith("**** **** **** ", StringComparison.Ordinal),
                $"в ответе карта {result.CardId} {result.MaskedNumber}");
            SmokeReport.Check(result.RemainingToday == Constants.CvvSmsDailyLimit - 1,
                $"осталось запросов {result.RemainingToday}, ожидалось {Constants.CvvSmsDailyLimit - 1}");
            _cvvRemaining = result.RemainingToday;
            var newCvv = await LatestCvvSmsAsync();
            _cardCvv = newCvv;
            // Прежний CVV больше не действует (если новый случайно не совпал с прежним)
            var payees = await _client.CallAsync<List<PayeeDto>>(ActionNames.PaymentsPayees, new PayeesQuery());
            SmokeReport.Need(payees.Count > 0, "поставщики услуг в справочнике");
            if (!string.Equals(newCvv, issuedCvv, StringComparison.Ordinal))
            {
                var old = await _client.SendAsync(ActionNames.CardsPay, new CardPayRequest
                {
                    CardId = _cardId,
                    Cvv = issuedCvv,
                    PayeeId = payees[0].Id,
                    PayerAccount = "smoke-card",
                    Amount = 1m
                });
                ExpectError(old, ErrorCodes.Validation);
            }

            return $"новый CVV получен в SMS на номер {result.Phone}, осталось запросов: {result.RemainingToday}";
        });
        // S17: оплата с карты в пользу поставщика услуг — по CVV, с ключом идемпотентности
        await _report.StepAsync(ActionNames.CardsPay, RoleCustomer, async () =>
        {
            SmokeReport.Need(_cardId != 0 && _cardCvv.Length == 3, "выпущенная карта и её CVV");
            var payees = await _client.CallAsync<List<PayeeDto>>(ActionNames.PaymentsPayees, new PayeesQuery());
            SmokeReport.Need(payees.Count > 0, "поставщики услуг в справочнике");

            var before = await BalanceAsync();
            var wrong = await _client.SendAsync(ActionNames.CardsPay, new CardPayRequest
            {
                CardId = _cardId,
                Cvv = _cardCvv == "000" ? "111" : "000",
                PayeeId = payees[0].Id,
                PayerAccount = "smoke-card",
                Amount = 1m
            });
            ExpectError(wrong, ErrorCodes.Validation);
            SmokeReport.Check(await BalanceAsync() == before, "при неверном CVV деньги списаны");

            var requestId = Guid.NewGuid().ToString("N");
            var request = new CardPayRequest
            {
                CardId = _cardId,
                Cvv = _cardCvv,
                PayeeId = payees[0].Id,
                PayerAccount = "smoke-card",
                Amount = 1m,
                RequestId = requestId
            };
            // S18: оплата подтверждается одноразовым кодом; повтор с тем же ключом возвращает операцию до проверки кода
            var tx = await WithOtpAsync<TransactionDto>(ActionNames.CardsPay, request, code => request.Code = code);
            SmokeReport.Check(tx.Status == TransactionStatus.Success && tx.Type == TransactionType.Payment,
                $"статус {tx.Status}, вид {tx.Type}");
            SmokeReport.Check(await BalanceAsync() == before - 1m, "остаток не уменьшился на сумму оплаты");

            // Повтор с тем же ключом возвращает ту же операцию и не списывает деньги второй раз
            var repeat = await _client.CallAsync<TransactionDto>(ActionNames.CardsPay, request);
            SmokeReport.Check(repeat.Id == tx.Id, $"повтор вернул операцию №{repeat.Id} вместо №{tx.Id}");
            SmokeReport.Check(await BalanceAsync() == before - 1m, "повтор с тем же ключом списал деньги ещё раз");
            return $"оплата 1,00 BYN с карты, «{payees[0].Name}»; повтор по ключу вернул операцию №{tx.Id}";
        });

        await _report.StepAsync(ActionNames.CardsSetBlocked, RoleCustomer, async () =>
        {
            SmokeReport.Need(_cardId != 0, "выпущенная карта");
            var blocked = await _client.CallAsync<CardDto>(ActionNames.CardsSetBlocked,
                new CardBlockRequest { Id = _cardId, IsBlocked = true, Reason = "smoke-тест" });
            SmokeReport.Check(blocked.Status == CardStatus.Blocked, $"статус {blocked.Status}, ожидался Blocked");
            SmokeReport.Check(blocked.BlockReason == "smoke-тест", $"причина «{blocked.BlockReason}»");

            var again = await _client.SendAsync(ActionNames.CardsSetBlocked,
                new CardBlockRequest { Id = _cardId, IsBlocked = true });
            ExpectError(again, ErrorCodes.Conflict);

            var cards = await _client.CallAsync<List<CardDto>>(ActionNames.CardsMy);
            SmokeReport.Check(cards.FirstOrDefault(c => c.Id == _cardId) is { Status: CardStatus.Blocked },
                "в списке карта не заблокирована");
            return "карта заблокирована, повторная блокировка — CONFLICT";
        });

        await _report.StepAsync(ActionNames.CardsSetBlocked, RoleCustomer, async () =>
        {
            SmokeReport.Need(_cardId != 0, "выпущенная карта");
            var active = await _client.CallAsync<CardDto>(ActionNames.CardsSetBlocked,
                new CardBlockRequest { Id = _cardId, IsBlocked = false });
            SmokeReport.Check(active.Status == CardStatus.Active, $"статус {active.Status}, ожидался Active");
            SmokeReport.Check(active.BlockReason is null, $"причина блокировки не очищена: «{active.BlockReason}»");

            var missing = await _client.SendAsync(ActionNames.CardsSetBlocked,
                new CardBlockRequest { Id = 999_999, IsBlocked = true });
            ExpectError(missing, ErrorCodes.NotFound);
            return "карта разблокирована, чужая карта — NOT_FOUND";
        });
        // S18: не больше трёх запросов нового CVV в сутки
        await _report.StepAsync(ActionNames.CardsCvvRequest, RoleCustomer, async () =>
        {
            SmokeReport.Need(_cardId != 0 && _cvvRemaining > 0, "выпущенная карта и остаток запросов");
            var sent = 0;
            while (_cvvRemaining > 0)
            {
                var result = await RequestCvvAsync();
                _cvvRemaining = result.RemainingToday;
                _cardCvv = await LatestCvvSmsAsync();
                sent++;
            }

            var denied = await _client.SendAsync(ActionNames.CardsCvvRequest, new CardCvvRequest { CardId = _cardId });
            ExpectError(denied, ErrorCodes.Conflict);
            return $"ещё {sent} запроса выполнено, {Constants.CvvSmsDailyLimit + 1}-й отклонён: {denied.Message}";
        });
    }

    // Один запрос нового CVV с подтверждением: без кода сервер отвечает OTP_REQUIRED, с кодом — отправляет SMS
    private Task<CardCvvResultDto> RequestCvvAsync()
    {
        var request = new CardCvvRequest { CardId = _cardId };
        return WithOtpAsync<CardCvvResultDto>(ActionNames.CardsCvvRequest, request, code => request.Code = code);
    }

    // Новый CVV из последней записи «СМС-центра» типа CardSecurityCode
    private async Task<string> LatestCvvSmsAsync()
    {
        var page = await _client.CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList,
            new NotificationsQuery { Channel = NotificationChannel.Sms, PageSize = Constants.MaxPageSize });
        var sms = page.Items.FirstOrDefault(n => n.Type == NotificationType.CardSecurityCode);
        SmokeReport.Check(sms is not null, "в журнале SMS нет сообщения с новым CVV");
        var match = Regex.Match(sms!.Message, @"CVV карты \*\*\*\* \*\*\*\* \*\*\*\* \d{4}: (\d{3})\.");
        SmokeReport.Check(match.Success, $"в тексте SMS нет CVV из трёх цифр: {sms.Message}");
        return match.Groups[1].Value;
    }
}
