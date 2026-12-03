using BankHub.Server.Logging;
using BankHub.Server.Net;

namespace BankHub.Server.Services;

/// <summary>
/// Фоновый планировщик ежемесячных начислений за сервисы (расширение S16b): периодически
/// проверяет подключения, у которых наступил срок оплаты, и передаёт их в <see cref="BillingService"/>.
/// </summary>
public sealed class BillingScheduler
{
    private readonly ServerServices _s;

    /// <summary>Создаёт планировщик поверх зависимостей сервера.</summary>
    public BillingScheduler(ServerServices services)
    {
        _s = services;
    }

    /// <summary>
    /// Запускает цикл проверок до отмены ct. Ошибки отдельной проверки логируются и не останавливают цикл.
    /// </summary>
    public async Task RunAsync(CancellationToken ct)
    {
        var settings = _s.Settings.Billing;
        var interval = TimeSpan.FromSeconds(Math.Max(5, settings.CheckIntervalSeconds));
        var billing = new BillingService(_s);

        Log.Info($"Платёжный планировщик запущен: проверка каждые {interval.TotalSeconds:0} с, "
                 + $"период {Math.Max(1, settings.PeriodDays)} дн., повтор при нехватке средств через {Math.Max(1, settings.RetryHours)} ч");

        using var timer = new PeriodicTimer(interval);
        try
        {
            do
            {
                try
                {
                    await billing.ChargeDueAsync(false, ct);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Проверка начислений не должна останавливать сервер и следующие попытки
                    Log.Error("Платёжный планировщик: ошибка проверки начислений", ex);
                }
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException)
        {
            Log.Info("Платёжный планировщик остановлен");
        }
    }
}
