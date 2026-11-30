using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Handlers;

/// <summary>Переводы: transfers.execute (только роль Customer). Бизнес-логика — в TransferService.</summary>
public sealed class TransferHandlers : IHandlerGroup
{
    private readonly TransferService _transfers;

    /// <summary>Создаёт группу обработчиков.</summary>
    public TransferHandlers(ServerServices s)
    {
        _transfers = new TransferService(s);
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.TransfersExecute, [Role.Customer], ExecuteAsync);
    }

    private async Task<object?> ExecuteAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<TransferRequest>();
        return await _transfers.TransferAsync(session, request, ctx.Ip);
    }
}
