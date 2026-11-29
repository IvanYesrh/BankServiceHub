using BankHub.Server.Net;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Handlers;

/// <summary>Служебные действия протокола: sys.ping.</summary>
public sealed class SystemHandlers : IHandlerGroup
{
    /// <summary>Создаёт группу; sys.ping не требует сервисов, параметр нужен для единообразия групп.</summary>
    public SystemHandlers(ServerServices s)
    {
    }

    /// <summary>Регистрирует sys.ping с анонимным доступом (активность сессии не обновляется).</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.SysPing, null, PingAsync);
    }

    private static Task<object?> PingAsync(RequestContext ctx)
    {
        return Task.FromResult<object?>(new PingResult { Time = DateTime.UtcNow });
    }
}
