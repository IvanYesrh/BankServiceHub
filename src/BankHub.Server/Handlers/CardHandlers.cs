using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Handlers;

/// <summary>
/// Виртуальные карты клиента (расширение S16j): cards.my, cards.issue, cards.setBlocked, а также
/// cards.reveal и cards.pay (расширение S17) — только роль Customer: карта принадлежит клиенту,
/// у сотрудников профиля клиента нет. Бизнес-логика — в CardService.
/// </summary>
public sealed class CardHandlers : IHandlerGroup
{
    private readonly CardService _cards;

    /// <summary>Создаёт группу обработчиков.</summary>
    public CardHandlers(ServerServices s)
    {
        _cards = new CardService(s);
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.CardsMy, [Role.Customer], ListAsync);
        d.Register(ActionNames.CardsIssue, [Role.Customer], IssueAsync);
        d.Register(ActionNames.CardsSetBlocked, [Role.Customer], SetBlockedAsync);
        d.Register(ActionNames.CardsReveal, [Role.Customer], RevealAsync);
        d.Register(ActionNames.CardsPay, [Role.Customer], PayAsync);
        d.Register(ActionNames.CardsCvvRequest, [Role.Customer], RequestCvvAsync);
    }

    private async Task<object?> ListAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _cards.ListAsync(session);
    }

    private async Task<object?> IssueAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _cards.IssueAsync(session, ctx.Payload<IssueCardRequest>(), ctx.Ip);
    }

    private async Task<object?> SetBlockedAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _cards.SetBlockedAsync(session, ctx.Payload<CardBlockRequest>(), ctx.Ip);
    }

    private async Task<object?> RevealAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _cards.RevealAsync(session, ctx.Payload<IdRequest>().Id, ctx.Ip);
    }

    private async Task<object?> PayAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _cards.PayAsync(session, ctx.Payload<CardPayRequest>(), ctx.Ip);
    }

    private async Task<object?> RequestCvvAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        return await _cards.RequestCvvAsync(session, ctx.Payload<CardCvvRequest>(), ctx.Ip);
    }
}
