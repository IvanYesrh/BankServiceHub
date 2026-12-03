using BankHub.Server.Logging;
using BankHub.Server.Net;

namespace BankHub.Server.Services;

/// <summary>
/// Фоновый планировщик автоплатежей (расширение S16i): периодически проверяет расписания клиентов,
/// у которых наступил срок, и передаёт их в <see cref="PaymentService"/>. В отличие от начислений за
/// сервисы автоплатёж — обычный платёж поставщику, поэтому проверки и события у него те же.
/// </summary>
public sealed class AutoPaymentScheduler
{
    private readonly ServerServices _s;

    /// <summary>Создаёт планировщик поверх зависимостей сервера.</summary>
    public AutoPaymentScheduler(ServerServices services)
    {
        _s = services;
    }

    /// <summary>
    /// Запускает цикл проверок до отмены ct. Ошибка отдельного прогона логируется и не останавливает цикл.
    /// </summary>
    public async Task RunAsync(CancellationToken ct)
    {
        var settings = _s.Settings.AutoPayments;
        var interval = TimeSpan.FromSeconds(Math.Max(10, settings.CheckIntervalSeconds));
        var payments = new PaymentService(_s);

        Log.Info($"Планировщик автоплатежей запущен: проверка каждые {interval.TotalSeconds:0} с, "
                 + $"повтор после неудачи через {Math.Max(1, settings.RetryHours)} ч");

        using var timer = new PeriodicTimer(interval);
        try
        {
            do
            {
                try
                {
                    await payments.RunDueAsync(false, ct);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Сбой прогона не должен останавливать сервер и следующие проверки
                    Log.Error("Планировщик автоплатежей: ошибка прогона", ex);
                }
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException)
        {
            Log.Info("Планировщик автоплатежей остановлен");
        }
    }
}
