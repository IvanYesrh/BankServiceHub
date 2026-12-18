using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>
/// Отзыв заявки клиентом и возврат заявки из работы в очередь (расширение S17).
/// Шаги идут после основного сценария заявок: временный клиент уже проверен, счёт открыт.
/// </summary>
internal sealed partial class SmokeSteps
{
    private async Task ApplicationLifecycleAsync()
    {
        var serviceId = 0;
        var cancelId = 0;
        var releaseId = 0;

        await _report.StepAsync(ActionNames.ApplicationsCreate, RoleCustomer, async () =>
        {
            SmokeReport.Need(_clientId != 0, "регистрация временного клиента");
            var services = await _client.CallAsync<List<ServiceDto>>(ActionNames.ServicesList, new ServicesQuery());
            var candidate = services.FirstOrDefault(s => !s.IsConnected && !s.HasPendingApplication && s.MonthlyFee == 0m);
            SmokeReport.Need(candidate is not null, "свободный бесплатный сервис для проверки отзыва");
            serviceId = candidate!.Id;

            var app = await _client.CallAsync<ApplicationDto>(ActionNames.ApplicationsCreate,
                new CreateApplicationRequest
                {
                    Type = ApplicationType.ConnectService,
                    ServiceId = serviceId,
                    Comment = "smoke: отзыв"
                });
            SmokeReport.Check(app.Status == ApplicationStatus.New, $"статус заявки {app.Status}");
            cancelId = app.Id;
            return $"«{candidate.Name}», заявка №{app.Id}";
        });

        await _report.StepAsync(ActionNames.ApplicationsCancel, RoleCustomer, async () =>
        {
            SmokeReport.Need(cancelId != 0, "заявка для отзыва");
            var app = await _client.CallAsync<ApplicationDto>(ActionNames.ApplicationsCancel,
                new CancelApplicationRequest { Id = cancelId, Reason = "smoke: клиент передумал" });
            SmokeReport.Check(app.Status == ApplicationStatus.Cancelled, $"статус заявки {app.Status}");
            SmokeReport.Check(app.ClientComment?.Contains("smoke: клиент передумал", StringComparison.Ordinal) == true,
                $"причина отзыва не сохранена: «{app.ClientComment}»");

            // Повторный отзыв и отзыв чужой заявки невозможны
            var again = await _client.SendAsync(ActionNames.ApplicationsCancel, new CancelApplicationRequest { Id = cancelId });
            ExpectError(again, ErrorCodes.Conflict);
            var foreign = await _client.SendAsync(ActionNames.ApplicationsCancel, new CancelApplicationRequest { Id = 999_999 });
            ExpectError(foreign, ErrorCodes.NotFound);
            return $"заявка №{app.Id} отозвана, повторный отзыв — CONFLICT";
        });

        await _report.StepAsync(ActionNames.ApplicationsCreate, RoleCustomer, async () =>
        {
            SmokeReport.Need(serviceId != 0, "сервис для повторной заявки");
            var app = await _client.CallAsync<ApplicationDto>(ActionNames.ApplicationsCreate,
                new CreateApplicationRequest { Type = ApplicationType.ConnectService, ServiceId = serviceId });
            SmokeReport.Check(app.Status == ApplicationStatus.New, $"статус заявки {app.Status}");
            releaseId = app.Id;
            return $"та же услуга после отзыва, заявка №{app.Id}";
        });

        await _report.StepAsync(ActionNames.ApplicationsTakeInReview, RoleOperator, async () =>
        {
            SmokeReport.Need(releaseId != 0, "заявка для возврата в очередь");
            var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsTakeInReview,
                new IdRequest { Id = releaseId });
            SmokeReport.Check(app.Status == ApplicationStatus.InReview && app.OperatorId is not null,
                $"статус {app.Status}, оператор {app.OperatorId}");
            return $"заявка №{app.Id}: InReview";
        });

        // Оператор возвращает заявку в очередь: она снова новая и без оператора
        await _report.StepAsync(ActionNames.ApplicationsRelease, RoleOperator, async () =>
        {
            SmokeReport.Need(releaseId != 0, "заявка в работе");
            var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsRelease,
                new IdRequest { Id = releaseId });
            SmokeReport.Check(app.Status == ApplicationStatus.New && app.OperatorId is null,
                $"статус {app.Status}, оператор {app.OperatorId}");

            var again = await _operator.SendAsync(ActionNames.ApplicationsRelease, new IdRequest { Id = releaseId });
            ExpectError(again, ErrorCodes.Conflict);
            return $"заявка №{app.Id} возвращена в очередь, повторный возврат — CONFLICT";
        });

        // После возврата заявку снова можно взять в работу и решить
        await _report.StepAsync(ActionNames.ApplicationsDecide, RoleOperator, async () =>
        {
            SmokeReport.Need(releaseId != 0, "возвращённая заявка");
            await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsTakeInReview, new IdRequest { Id = releaseId });
            var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsDecide,
                new DecideApplicationRequest { Id = releaseId, Approve = true, Comment = "Одобрено (smoke)" });
            SmokeReport.Check(app.Status == ApplicationStatus.Approved, $"статус заявки {app.Status}");
            return $"заявка №{app.Id} после возврата одобрена";
        });
    }
}
