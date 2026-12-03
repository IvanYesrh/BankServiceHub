using BankHub.Server.Net;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Handlers;

/// <summary>Служебные действия протокола: sys.ping (время сервера и правила комиссии за перевод).</summary>
public sealed class SystemHandlers : IHandlerGroup
{
    private readonly ServerServices _s;

    /// <summary>Создаёт группу; сервисы нужны, чтобы вернуть клиенту действующие правила комиссии (S16c).</summary>
    public SystemHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует sys.ping с анонимным доступом (активность сессии не обновляется).</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.SysPing, null, PingAsync);
    }

    // Правила комиссии передаются клиенту, чтобы он показал сумму до отправки перевода
    private Task<object?> PingAsync(RequestContext ctx)
    {
        var commission = _s.Settings.Commission;
        return Task.FromResult<object?>(new PingResult
        {
            Time = DateTime.UtcNow,
            CommissionPercent = commission.Percent,
            CommissionMin = commission.MinAmount,
            CommissionMax = commission.MaxAmount
        });
    }
}
