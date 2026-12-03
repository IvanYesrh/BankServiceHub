using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    // S16g: проверка клиента банком (KYC). Временный клиент регистрируется непроверенным,
    // поэтому до clients.verify денежные операции запрещены — это и проверяется в секции
    private bool _clientVerified;

    private async Task VerificationAsync()
    {
        await _report.StepAsync(ActionNames.ClientsSearch, RoleOperator, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            var page = await _operator.CallAsync<PagedResult<ClientListItemDto>>(ActionNames.ClientsSearch,
                new ClientsQuery { Verification = ClientStatus.Pending, PageSize = Constants.MaxPageSize });
            SmokeReport.Check(page.Items.Any(c => c.ClientId == _clientId && c.Verification == ClientStatus.Pending),
                $"новый клиент не найден среди {page.TotalCount} непроверенных");
            return $"клиентов на проверке: {page.TotalCount}";
        });

        // Непроверенному клиенту перевод запрещён раньше любых проверок остатка и лимита
        await _report.StepAsync(ActionNames.TransfersExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_accountA != 0 && _numberB.Length > 0, "счёт клиента и счёт получателя");
            var before = await BalanceAsync();
            var frame = await _client.SendAsync(ActionNames.TransfersExecute, new TransferRequest
            {
                FromAccountId = _accountA,
                ToAccountNumber = _numberB,
                Amount = 1m,
                Purpose = "smoke verify"
            });
            ExpectError(frame, ErrorCodes.ClientNotVerified);

            var after = await BalanceAsync();
            SmokeReport.Check(before == after, $"остаток изменился ({before} → {after}) у непроверенного клиента");
            return "перевод отклонён, остаток не изменился";
        });

        await _report.StepAsync(ActionNames.ClientsVerify, RoleOperator, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            var client = await _operator.CallAsync<ClientDto>(ActionNames.ClientsVerify, new IdRequest { Id = _clientId });
            SmokeReport.Check(client.Verification == ClientStatus.Verified, $"статус проверки {client.Verification}");
            _clientVerified = true;
            return "клиент проверен, статус Verified";
        });

        // Повторная проверка — конфликт: клиент уже проверен, действие не идемпотентно
        await _report.StepAsync(ActionNames.ClientsVerify, RoleOperator, async () =>
        {
            SmokeReport.Need(_clientVerified, "проверка клиента");
            var frame = await _operator.SendAsync(ActionNames.ClientsVerify, new IdRequest { Id = _clientId });
            ExpectError(frame, ErrorCodes.Conflict);
            return $"повторная проверка отклонена: {frame.Message}";
        });

        // Проверенный клиент получает уведомление о результате проверки (push notification.new)
        await _report.StepAsync(ActionNames.NotificationsList, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientVerified, "проверка клиента");
            var page = await _client.CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList,
                new NotificationsQuery { PageSize = Constants.MaxPageSize });
            SmokeReport.Check(page.Items.Any(n => n.Title == "Проверка клиента пройдена"),
                "уведомление о проверке не пришло");
            return "уведомление о проверке получено";
        });
    }
}
