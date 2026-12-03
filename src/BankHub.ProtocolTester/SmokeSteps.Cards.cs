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
            var tx = await _client.CallAsync<TransactionDto>(ActionNames.CardsPay, request);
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
    }
}
