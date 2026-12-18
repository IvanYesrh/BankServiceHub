using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>
/// Шаги подключения платных сервисов (расширение S17). Автоплатежи, выпуск карт и экспорт выписки
/// работают только при активном подключении, поэтому временный клиент проходит обычный путь клиента:
/// заявка → взятие в работу → одобрение оператором со списанием платы за первый месяц.
/// </summary>
internal sealed partial class SmokeSteps
{
    private static readonly string[] PaidServices = ["Автоплатежи", "Виртуальная карта"];

    private readonly Dictionary<string, int> _paidApplicationIds = new();

    private async Task ConnectPaidServicesAsync()
    {
        foreach (var name in PaidServices)
        {
            await _report.StepAsync(ActionNames.ApplicationsCreate, RoleCustomer, async () =>
            {
                // Плата за первый месяц списывается при одобрении, поэтому счёт должен быть пополнен
                SmokeReport.Need(_depositDone, "пополнение счёта для оплаты подключения");

                var services = await _client.CallAsync<List<ServiceDto>>(ActionNames.ServicesList,
                    new ServicesQuery { OnlyActive = true });
                var service = services.FirstOrDefault(s => s.Name == name);
                SmokeReport.Need(service is not null, $"сервис «{name}» в каталоге");

                var app = await _client.CallAsync<ApplicationDto>(ActionNames.ApplicationsCreate,
                    new CreateApplicationRequest
                    {
                        Type = ApplicationType.ConnectService,
                        ServiceId = service!.Id,
                        Comment = "smoke: подключение платного сервиса"
                    });
                SmokeReport.Check(app.Status == ApplicationStatus.New, $"статус заявки {app.Status}");
                _paidApplicationIds[name] = app.Id;
                return $"«{name}», заявка №{app.Id}";
            });

            await _report.StepAsync(ActionNames.ApplicationsTakeInReview, RoleOperator, async () =>
            {
                SmokeReport.Need(_paidApplicationIds.TryGetValue(name, out var id), $"заявка на «{name}»");
                var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsTakeInReview,
                    new IdRequest { Id = _paidApplicationIds[name] });
                SmokeReport.Check(app.Status == ApplicationStatus.InReview, $"статус заявки {app.Status}");
                return $"заявка №{app.Id}: InReview";
            });

            await _report.StepAsync(ActionNames.ApplicationsDecide, RoleOperator, async () =>
            {
                SmokeReport.Need(_paidApplicationIds.TryGetValue(name, out var id), $"заявка на «{name}»");
                var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsDecide,
                    new DecideApplicationRequest
                    {
                        Id = _paidApplicationIds[name],
                        Approve = true,
                        Comment = "Одобрено (smoke)"
                    });
                SmokeReport.Check(app.Status == ApplicationStatus.Approved, $"статус заявки {app.Status}");
                return $"«{name}» подключён, плата за первый месяц списана";
            });
        }

        await _report.StepAsync(ActionNames.ServicesMy, RoleCustomer, async () =>
        {
            SmokeReport.Need(_paidApplicationIds.Count == PaidServices.Length, "подключение платных сервисов");
            var list = await _client.CallAsync<List<ClientServiceDto>>(ActionNames.ServicesMy);
            var missing = PaidServices
                .Where(name => list.All(s => s.ServiceName != name || s.Status != ClientServiceStatus.Active))
                .ToList();
            SmokeReport.Check(missing.Count == 0, $"не подключены: {string.Join(", ", missing)}");
            return $"активных подключений: {list.Count(s => s.Status == ClientServiceStatus.Active)}";
        });

        // S17: без сервиса «Автоплатежи» расписание не создаётся
        await _report.StepAsync(ActionNames.ServicesDisconnect, RoleCustomer, async () =>
        {
            SmokeReport.Need(_paidApplicationIds.ContainsKey(PaidServices[0]), "подключение «Автоплатежей»");
            var list = await _client.CallAsync<List<ClientServiceDto>>(ActionNames.ServicesMy);
            var autoPay = list.FirstOrDefault(s => s.ServiceName == PaidServices[0] && s.Status == ClientServiceStatus.Active);
            SmokeReport.Need(autoPay is not null, "активное подключение «Автоплатежей»");

            await _client.CallAsync(ActionNames.ServicesDisconnect, new IdRequest { Id = autoPay!.Id });

            var payees = await _client.CallAsync<List<PayeeDto>>(ActionNames.PaymentsPayees, new PayeesQuery());
            var frame = await _client.SendAsync(ActionNames.PaymentsScheduleSave, new AutoPaymentRequest
            {
                AccountId = _accountA,
                PayeeId = payees[0].Id,
                PayerAccount = "smoke-gate",
                Amount = 1m,
                PeriodDays = 30,
                IsActive = true
            });
            ExpectError(frame, ErrorCodes.ServiceNotActive);

            // Возвращаем сервис: без него не пройдут шаги автоплатежей
            var services = await _client.CallAsync<List<ServiceDto>>(ActionNames.ServicesList, new ServicesQuery { OnlyActive = true });
            var service = services.First(s => s.Name == PaidServices[0]);
            var app = await _client.CallAsync<ApplicationDto>(ActionNames.ApplicationsCreate,
                new CreateApplicationRequest { Type = ApplicationType.ConnectService, ServiceId = service.Id, Comment = "smoke: возврат" });
            await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsTakeInReview, new IdRequest { Id = app.Id });
            await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsDecide,
                new DecideApplicationRequest { Id = app.Id, Approve = true, Comment = "Одобрено (smoke)" });
            return "без сервиса расписание отклонено (SERVICE_NOT_ACTIVE), сервис подключён заново";
        });
    }
}
