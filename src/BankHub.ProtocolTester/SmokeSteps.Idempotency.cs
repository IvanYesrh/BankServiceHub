using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>
/// Идемпотентность денежных операций (расширение S17): повтор запроса с тем же ключом возвращает
/// уже созданную операцию и не списывает деньги второй раз.
/// </summary>
internal sealed partial class SmokeSteps
{
    private async Task IdempotencyAsync()
    {
        await _report.StepAsync(ActionNames.TransfersExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_accountA != 0 && _accountB != 0, "оба счёта временного клиента");
            var before = await BalanceAsync();
            var request = new TransferRequest
            {
                FromAccountId = _accountA,
                ToAccountNumber = _numberB,
                Amount = 1m,
                Purpose = "smoke idempotency",
                RequestId = Guid.NewGuid().ToString("N")
            };

            var first = await _client.CallAsync<TransactionDto>(ActionNames.TransfersExecute, request);
            SmokeReport.Check(first.Status == TransactionStatus.Success, $"статус {first.Status}");
            var afterFirst = await BalanceAsync();
            SmokeReport.Check(afterFirst == before - 1m, $"остаток {afterFirst}, ожидалось {before - 1m}");

            var second = await _client.CallAsync<TransactionDto>(ActionNames.TransfersExecute, request);
            SmokeReport.Check(second.Id == first.Id, $"повтор вернул операцию №{second.Id} вместо №{first.Id}");
            SmokeReport.Check(await BalanceAsync() == afterFirst, "повтор с тем же ключом списал деньги ещё раз");

            // Новый ключ — новая операция: ключ защищает только от повтора одного и того же запроса
            var next = await _client.CallAsync<TransactionDto>(ActionNames.TransfersExecute, new TransferRequest
            {
                FromAccountId = _accountA,
                ToAccountNumber = _numberB,
                Amount = 1m,
                Purpose = "smoke idempotency",
                RequestId = Guid.NewGuid().ToString("N")
            });
            SmokeReport.Check(next.Id != first.Id, "новый ключ не создал новую операцию");
            return $"операция №{first.Id} создана один раз, повтор вернул её же; новый ключ — №{next.Id}";
        });
    }
}
