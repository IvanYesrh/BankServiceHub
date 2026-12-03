using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    // S16j: виртуальные карты. Секция идёт после платежей и автоплатежей: карта выпускается
    // на BYN-счёт временного клиента, который к этому моменту уже проверен банком
    private int _cardId;

    private async Task CardsAsync()
    {
        await _report.StepAsync(ActionNames.CardsIssue, RoleCustomer, async () =>
        {
            SmokeReport.Need(_accountA != 0, "счёт клиента");
            var card = await _client.CallAsync<CardDto>(ActionNames.CardsIssue,
                new IssueCardRequest { AccountId = _accountA });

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
