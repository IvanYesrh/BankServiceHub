using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Handlers;

/// <summary>
/// Платежи в пользу поставщиков услуг (расширение S16h) и автоплатежи (S16i): payments.payees,
/// payments.execute, payments.templates, payments.templateDelete, payments.schedules, payments.scheduleSave,
/// payments.scheduleDelete — только роль Customer. Бизнес-логика — в PaymentService.
/// </summary>
public sealed class PaymentHandlers : IHandlerGroup
{
    private readonly PaymentService _payments;

    /// <summary>Создаёт группу обработчиков.</summary>
    public PaymentHandlers(ServerServices s)
    {
        _payments = new PaymentService(s);
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.PaymentsPayees, [Role.Customer], ListPayeesAsync);
        d.Register(ActionNames.PaymentsExecute, [Role.Customer], ExecuteAsync);
        d.Register(ActionNames.PaymentsTemplates, [Role.Customer], ListTemplatesAsync);
        d.Register(ActionNames.PaymentsTemplateDelete, [Role.Customer], DeleteTemplateAsync);
        d.Register(ActionNames.PaymentsSchedules, [Role.Customer], ListSchedulesAsync);
        d.Register(ActionNames.PaymentsScheduleSave, [Role.Customer], SaveScheduleAsync);
        d.Register(ActionNames.PaymentsScheduleDelete, [Role.Customer], DeleteScheduleAsync);
    }

    private async Task<object?> ListPayeesAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        return await _payments.ListPayeesAsync(ctx.Payload<PayeesQuery>());
    }

    private async Task<object?> ExecuteAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _payments.ExecuteAsync(session, ctx.Payload<PaymentRequest>(), ctx.Ip);
    }

    private async Task<object?> ListTemplatesAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _payments.ListTemplatesAsync(session);
    }

    private async Task<object?> DeleteTemplateAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<IdRequest>();
        await _payments.DeleteTemplateAsync(session, request.Id, ctx.Ip);
        return null;
    }

    private async Task<object?> ListSchedulesAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _payments.ListSchedulesAsync(session);
    }

    private async Task<object?> SaveScheduleAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _payments.SaveScheduleAsync(session, ctx.Payload<AutoPaymentRequest>(), ctx.Ip);
    }

    private async Task<object?> DeleteScheduleAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<IdRequest>();
        await _payments.DeleteScheduleAsync(session, request.Id, ctx.Ip);
        return null;
    }
}
