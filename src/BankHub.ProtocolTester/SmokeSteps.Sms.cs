using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    // Название услуги в каталоге, подключение которой включает SMS-информирование (S16d)
    private const string SmsServiceName = "SMS-информирование";

    private int _smsApplicationId;

    // S16d: SMS-информирование. Сначала журнал пуст (услуга не подключена), затем временный клиент
    // подключает «SMS-информирование» через заявку, и после пополнения счёта в журнале появляются SMS
    private async Task SmsAsync()
    {
        await _report.StepAsync(ActionNames.NotificationsList, RoleCustomer, async () =>
        {
            var sms = await _client.CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList,
                new NotificationsQuery { Channel = NotificationChannel.Sms, PageSize = Constants.MaxPageSize });
            // S18: без услуги «SMS-информирование» в журнале есть только коды подтверждения операций —
            // они доставляются всегда, потому что без них операцию выполнить нельзя
            SmokeReport.Check(sms.TotalCount >= 1 && sms.Items.All(n => n.Type == NotificationType.Otp),
                $"без услуги в журнале SMS {sms.TotalCount} записей, ожидались только коды подтверждения");

            // По умолчанию notifications.list отдаёт только канал «в приложении»
            var inbox = await _client.CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList,
                new NotificationsQuery { PageSize = Constants.MaxPageSize });
            SmokeReport.Check(inbox.TotalCount >= 1 && inbox.Items.All(n => n.Channel == NotificationChannel.InApp),
                "в списке уведомлений встретились записи не из канала InApp");
            return $"в приложении {inbox.TotalCount}, SMS {sms.TotalCount} (только коды подтверждения, услуга не подключена)";
        });

        await _report.StepAsync(ActionNames.ApplicationsCreate, RoleCustomer, async () =>
        {
            var list = await _client.CallAsync<List<ServiceDto>>(ActionNames.ServicesList, new ServicesQuery());
            var sms = list.FirstOrDefault(s => s.Name == SmsServiceName);
            SmokeReport.Need(sms is not null, "услуга «SMS-информирование» в каталоге");
            var request = new CreateApplicationRequest
            {
                Type = ApplicationType.ConnectService,
                ServiceId = sms!.Id,
                Comment = "smoke sms"
            };
            var app = await _client.CallAsync<ApplicationDto>(ActionNames.ApplicationsCreate, request);
            SmokeReport.Check(app.Status == ApplicationStatus.New && app.ServiceId == sms.Id, "заявка на SMS создана не в статусе New");
            _smsApplicationId = app.Id;
            return $"«{sms.Name}», заявка №{app.Id}";
        });

        await _report.StepAsync(ActionNames.ApplicationsDecide, RoleOperator, async () =>
        {
            SmokeReport.Need(_smsApplicationId != 0, "заявка на SMS-информирование");
            // Платный сервис: плата за первый месяц списывается при одобрении (S16a), на счёте уже есть средства
            var request = new DecideApplicationRequest { Id = _smsApplicationId, Approve = true, Comment = "Одобрено (smoke sms)" };
            var app = await _operator.CallAsync<ApplicationDto>(ActionNames.ApplicationsDecide, request);
            SmokeReport.Check(app.Status == ApplicationStatus.Approved, $"статус {app.Status}, ожидался Approved");

            var connections = await _client.CallAsync<List<ClientServiceDto>>(ActionNames.ServicesMy);
            var sms = connections.FirstOrDefault(s => s.ServiceName == SmsServiceName);
            SmokeReport.Check(sms is { Status: ClientServiceStatus.Active }, "подключение SMS-информирования не активно");
            return $"SMS-информирование активно, следующее начисление {sms!.NextChargeAt:dd.MM.yyyy}";
        });

        await _report.StepAsync(ActionNames.AccountsDeposit, RoleOperator, async () =>
        {
            SmokeReport.Need(_accountA != 0, "первый счёт клиента");
            var request = new DepositRequest { AccountId = _accountA, Amount = 25m, Note = "smoke sms" };
            var tx = await _operator.CallAsync<TransactionDto>(ActionNames.AccountsDeposit, request);
            SmokeReport.Check(tx.Status == TransactionStatus.Success, $"статус {tx.Status}");
            return $"пополнение 25,00 BYN, остаток {tx.BalanceAfter}";
        });

        await _report.StepAsync(ActionNames.NotificationsList, RoleCustomer, async () =>
        {
            var profile = await _client.CallAsync<ClientDto>(ActionNames.ProfileGet);
            var sms = await _client.CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList,
                new NotificationsQuery { Channel = NotificationChannel.Sms });

            // После подключения услуги SMS приходят и на списание платы за подключение, и на пополнение
            SmokeReport.Check(sms.TotalCount >= 2, $"в журнале SMS {sms.TotalCount} записей, ожидалось 2+");
            SmokeReport.Check(sms.Items.All(n => n.Channel == NotificationChannel.Sms), "в журнале SMS встретился другой канал");
            SmokeReport.Check(sms.Items.All(n => n.Phone == profile.Phone), "телефон в журнале не совпадает с профилем");
            SmokeReport.Check(sms.Items.All(n => n.IsRead), "SMS не должны попадать в непрочитанные");

            var latest = sms.Items[0];
            SmokeReport.Check(latest.Message.StartsWith("BankServiceHub: ", StringComparison.Ordinal),
                "текст SMS без префикса банка");
            SmokeReport.Check(latest.Message.Length <= 160, $"длина SMS {latest.Message.Length}, ожидалось не более 160");
            SmokeReport.Check(latest.Type is NotificationType.Deposit or NotificationType.ServiceFee,
                $"тип SMS {latest.Type}, ожидался Deposit или ServiceFee");

            // Счётчик непрочитанных считает только уведомления в приложении: сверяется со списком OnlyUnread
            var unread = await _client.CallAsync<int>(ActionNames.NotificationsUnreadCount);
            var unreadPage = await _client.CallAsync<PagedResult<NotificationDto>>(ActionNames.NotificationsList,
                new NotificationsQuery { OnlyUnread = true, PageSize = Constants.MaxPageSize });
            SmokeReport.Check(unreadPage.Items.All(n => n.Channel == NotificationChannel.InApp),
                "в непрочитанных встретилась запись SMS");
            SmokeReport.Check(unread == unreadPage.TotalCount,
                $"счётчик непрочитанных {unread}, а в списке приложения {unreadPage.TotalCount}");
            return $"SMS: {sms.TotalCount}, непрочитанных: {unread}, телефон {profile.Phone}";
        });
    }
}
