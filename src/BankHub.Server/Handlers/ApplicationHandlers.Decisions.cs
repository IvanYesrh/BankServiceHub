using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Logging;
using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

public sealed partial class ApplicationHandlers
{
    private async Task<object?> TakeInReviewAsync(RequestContext ctx)
    {
        var operatorId = ctx.RequireSession().UserId;
        var request = ctx.Payload<IdRequest>();
        var now = DateTime.UtcNow;

        await using var db = _s.NewDb();

        // Условный UPDATE атомарен: из двух операторов заявку возьмёт только один
        var updated = await db.Applications
            .Where(a => a.Id == request.Id && a.Status == ApplicationStatus.New)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.Status, ApplicationStatus.InReview)
                .SetProperty(a => a.OperatorId, (int?)operatorId)
                .SetProperty(a => a.UpdatedAt, now));
        if (updated == 0)
        {
            var exists = await db.Applications.AnyAsync(a => a.Id == request.Id);
            throw exists
                ? new ApiException(ErrorCodes.Conflict, "Заявка уже взята в работу или обработана")
                : new ApiException(ErrorCodes.NotFound, "Заявка не найдена");
        }

        var application = await WithDetails(db).FirstAsync(a => a.Id == request.Id);
        var dto = ToDto(application, isPriority: await IsPriorityAsync(db, application.ClientId));
        await _s.Audit.WriteAsync(ctx, AuditActions.ApplicationReview, "Application", dto.Id.ToString(),
            $"Заявка №{dto.Id}: {Describe(dto)}");
        await _s.Sessions.SendToUserAsync(application.Client.UserId, EventNames.ApplicationChanged,
            new ApplicationChangedEvent { ApplicationId = dto.Id, Status = dto.Status });
        return dto;
    }

    private async Task<object?> DecideAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var operatorId = session.UserId;
        var request = ctx.Payload<DecideApplicationRequest>();
        var comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
        ThrowFirst(request.Approve ? null : Validators.Reason(comment), Validators.Comment(comment));

        await using var db = _s.NewDb();
        var application = await WithDetails(db).FirstOrDefaultAsync(a => a.Id == request.Id)
                          ?? throw new ApiException(ErrorCodes.NotFound, "Заявка не найдена");
        EnsureDecidable(application, operatorId);

        var target = request.Approve ? ApplicationStatus.Approved : ApplicationStatus.Rejected;
        var now = DateTime.UtcNow;

        BillingService.FeeCharge? charge = null;
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            // Заявка захватывается условным UPDATE внутри транзакции (п. 3.6): параллельное решение
            // другого оператора заблокируется на строке и затем не найдёт заявку в допустимом статусе
            var claimed = await db.Applications
                .Where(a => a.Id == application.Id
                            && (a.Status == ApplicationStatus.New
                                || (a.Status == ApplicationStatus.InReview && a.OperatorId == operatorId)))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(a => a.Status, target)
                    .SetProperty(a => a.OperatorId, (int?)operatorId)
                    .SetProperty(a => a.OperatorComment, comment)
                    .SetProperty(a => a.DecidedAt, (DateTime?)now)
                    .SetProperty(a => a.UpdatedAt, now));
            if (claimed == 0)
            {
                throw new ApiException(ErrorCodes.Conflict, "Заявка уже обработана или взята в работу другим оператором");
            }

            if (request.Approve)
            {
                charge = await ApplyApprovalAsync(db, application, now, operatorId);
            }

            await tx.CommitAsync();
        }

        var decided = await WithDetails(db).FirstAsync(a => a.Id == application.Id);
        await PublishDecisionAsync(ctx, decided);

        // Списание абонентской платы (S16a) публикуется после коммита: аудит, уведомление, push баланса
        if (charge is not null)
        {
            await _billing.PublishChargeAsync(session, ctx.Ip, decided.Client.UserId, charge);
        }

        return ToDto(decided, isPriority: await IsPriorityAsync(db, decided.ClientId));
    }

    // Решение возможно из New и из InReview (только у того же оператора)
    private static void EnsureDecidable(Application application, int operatorId)
    {
        if (application.Status is ApplicationStatus.Approved or ApplicationStatus.Rejected)
        {
            throw new ApiException(ErrorCodes.Conflict, "Заявка уже обработана");
        }

        if (application.Status == ApplicationStatus.InReview && application.OperatorId != operatorId)
        {
            var name = application.Operator?.FullName ?? "—";
            throw new ApiException(ErrorCodes.Conflict, $"Заявка взята в работу оператором {name}");
        }
    }

    // Одобрение: создаёт подключение сервиса (со списанием платы за первый месяц, S16a) или счёт;
    // повторно проверяет уникальность подключения и лимит счетов
    private async Task<BillingService.FeeCharge?> ApplyApprovalAsync(
        BankDbContext db, Application application, DateTime now, int operatorUserId)
    {
        BillingService.FeeCharge? charge = null;
        if (application.Type == ApplicationType.ConnectService)
        {
            var serviceId = application.ServiceId
                            ?? throw new ApiException(ErrorCodes.Conflict, "В заявке не указан сервис");
            var service = application.Service
                          ?? throw new ApiException(ErrorCodes.Conflict, "В заявке не указан сервис");
            var connected = await db.ClientServices
                .Where(cs => cs.ClientId == application.ClientId && cs.ServiceId == serviceId)
                .Select(cs => cs.Status)
                .ToListAsync();
            if (connected.Contains(ClientServiceStatus.Suspended))
            {
                throw new ApiException(ErrorCodes.Conflict,
                    "Сервис приостановлен из-за неоплаты: пополните счёт, обслуживание возобновится автоматически");
            }

            if (connected.Contains(ClientServiceStatus.Active))
            {
                throw new ApiException(ErrorCodes.Conflict, "Услуга уже подключена");
            }

            // Платный сервис получает даты начислений: первая плата уже списана как плата за подключение (S16a)
            var connection = new ClientService
            {
                ClientId = application.ClientId,
                ServiceId = serviceId,
                Status = ClientServiceStatus.Active,
                ConnectedAt = now,
                LastChargedAt = service.MonthlyFee > 0m ? now : null,
                NextChargeAt = service.MonthlyFee > 0m
                    ? now.AddDays(Math.Max(1, _s.Settings.Billing.PeriodDays))
                    : null
            };
            db.ClientServices.Add(connection);

            // Плата за первый месяц списывается до SaveChanges: нехватка средств отменяет всё решение
            charge = await _billing.ChargeOnConnectAsync(db, application, service, connection, operatorUserId, now);
        }
        else
        {
            var currency = application.Currency
                           ?? throw new ApiException(ErrorCodes.Conflict, "В заявке не указана валюта");
            var accountsCount = await db.Accounts.CountAsync(a => a.ClientId == application.ClientId);
            if (accountsCount >= _s.Settings.Limits.MaxAccountsPerClient)
            {
                throw new ApiException(ErrorCodes.Conflict, AccountsLimitMessage);
            }

            var limits = _s.Settings.Limits;
            db.Accounts.Add(new Account
            {
                ClientId = application.ClientId,
                Number = await AccountNumberGenerator.GenerateAsync(db),
                Currency = currency,
                Balance = 0m,
                DailyLimit = currency == "BYN" ? limits.DefaultDailyLimitByn : limits.DefaultDailyLimitForeign,
                OpenedAt = now
            });
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Остаток счёта изменён параллельно: решение не применено, оператор повторяет попытку
            throw new ApiException(ErrorCodes.Conflict, "Счёт клиента изменён параллельно, повторите решение");
        }

        return charge;
    }

    // Действия после коммита: сбой любого из них не должен превращать принятое решение в ошибку
    private async Task PublishDecisionAsync(RequestContext ctx, Application application)
    {
        var dto = ToDto(application);
        var approved = application.Status == ApplicationStatus.Approved;
        var details = $"Заявка №{dto.Id}: {Describe(dto)}"
                      + (dto.OperatorComment is null ? string.Empty : $"; комментарий: {dto.OperatorComment}");

        await _s.Audit.WriteAsync(ctx,
            approved ? AuditActions.ApplicationApprove : AuditActions.ApplicationReject,
            "Application", dto.Id.ToString(), details);

        try
        {
            var text = Describe(dto)
                       + (dto.OperatorComment is null ? "." : $". Комментарий оператора: {dto.OperatorComment}");
            await _s.Notifications.NotifyAsync(application.Client.UserId, NotificationType.ApplicationStatus,
                approved ? "Заявка одобрена" : "Заявка отклонена", text);
            await _s.Sessions.SendToUserAsync(application.Client.UserId, EventNames.ApplicationChanged,
                new ApplicationChangedEvent { ApplicationId = dto.Id, Status = dto.Status });
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось уведомить клиента о решении по заявке №{dto.Id}: {ex.Message}");
        }
    }
}
