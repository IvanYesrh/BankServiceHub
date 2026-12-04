using BankHub.Server.Net;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Handlers;

/// <summary>
/// Служебные действия протокола: sys.ping (время сервера, правила комиссии за перевод и порог
/// подтверждения кодом — расширения S16c и S16f).
/// </summary>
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

    // Правила комиссии и порог кода передаются клиенту, чтобы он показал их до отправки перевода
    private Task<object?> PingAsync(RequestContext ctx)
    {
        var commission = _s.Settings.Commission;
        return Task.FromResult<object?>(new PingResult
        {
            Time = DateTime.UtcNow,
            CommissionPercent = commission.Percent,
            CommissionMin = commission.MinAmount,
            CommissionMax = commission.MaxAmount,
            OtpThreshold = _s.Settings.Otp.Threshold,
            OtpForeignThreshold = _s.Settings.Otp.ForeignThreshold
        });
    }
}
