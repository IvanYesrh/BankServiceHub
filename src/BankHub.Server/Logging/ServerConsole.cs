using System.Globalization;
using BankHub.Server.Net;
using BankHub.Server.Services;

namespace BankHub.Server.Logging;

/// <summary>Консоль управления сервером: команды help, sessions, kick, stats, charge, autopay, stop.</summary>
public sealed class ServerConsole
{
    private readonly ServerServices _services;
    private readonly Action _requestStop;

    /// <summary>Создаёт консоль; requestStop вызывается по команде stop (инициирует остановку сервера).</summary>
    public ServerConsole(ServerServices services, Action requestStop)
    {
        _services = services;
        _requestStop = requestStop;
    }

    /// <summary>Читает и выполняет команды, пока не отменён ct, не закрыт ввод или не введена команда stop.</summary>
    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            string? line;
            try
            {
                // ReadLine не отменяется: ожидание прерывается, а читающая задача остаётся фоновой
                line = await Task.Run(() => Console.ReadLine()).WaitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (line is null)
            {
                Log.Info("Ввод команд недоступен (поток ввода закрыт)");
                break;
            }

            var stop = await ExecuteSafeAsync(line.Trim());
            if (stop)
            {
                break;
            }
        }
    }

    // true — выполнена команда stop
    private async Task<bool> ExecuteSafeAsync(string line)
    {
        if (line.Length == 0)
        {
            return false;
        }

        var parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var command = parts[0].ToLowerInvariant();
        var argument = parts.Length > 1 ? parts[1] : string.Empty;

        try
        {
            switch (command)
            {
                case "help":
                    PrintHelp();
                    return false;
                case "sessions":
                    PrintSessions();
                    return false;
                case "kick":
                    await KickAsync(argument);
                    return false;
                case "stats":
                    PrintStats();
                    return false;
                case "charge":
                    await ChargeAsync(argument);
                    return false;
                case "autopay":
                    await AutoPayAsync(argument);
                    return false;
                case "stop":
                    Log.Info("Команда stop: остановка сервера");
                    _requestStop();
                    return true;
                default:
                    Console.WriteLine("Неизвестная команда. Введите help.");
                    return false;
            }
        }
        catch (Exception ex)
        {
            Log.Error($"Ошибка выполнения команды {command}", ex);
            return false;
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Команды:");
        Console.WriteLine("  help            список команд");
        Console.WriteLine("  sessions        активные сессии");
        Console.WriteLine("  kick <login>    завершить сессию пользователя и закрыть соединение");
        Console.WriteLine("  stats           статистика сервера");
        Console.WriteLine("  charge [force]  начисления за сервисы: по сроку или принудительно (force)");
        Console.WriteLine("  autopay [force] автоплатежи поставщикам: по сроку или принудительно (force)");
        Console.WriteLine("  stop            остановить сервер");
    }

    // Прогон начислений вручную: без force — только те, у которых наступил срок
    private async Task ChargeAsync(string argument)
    {
        var force = argument.Trim().Equals("force", StringComparison.OrdinalIgnoreCase);
        var billing = new BillingService(_services);
        var run = await billing.ChargeDueAsync(force);

        Console.WriteLine(force
            ? $"Принудительные начисления: обработано {run.Processed}, списано {run.Charged}, "
              + $"приостановлено {run.Suspended}, сумма {run.Total.ToString("N2", CultureInfo.GetCultureInfo("ru-RU"))} BYN"
            : $"Начисления по сроку: обработано {run.Processed}, списано {run.Charged}, "
              + $"приостановлено {run.Suspended}, сумма {run.Total.ToString("N2", CultureInfo.GetCultureInfo("ru-RU"))} BYN");
    }

    // Прогон автоплатежей вручную: без force — только те, у которых наступил срок
    private async Task AutoPayAsync(string argument)
    {
        var force = argument.Trim().Equals("force", StringComparison.OrdinalIgnoreCase);
        var payments = new PaymentService(_services);
        var run = await payments.RunDueAsync(force);

        Console.WriteLine(force
            ? $"Автоплатежи (принудительно): обработано {run.Processed}, выполнено {run.Executed}, "
              + $"отклонено {run.Failed}, сумма {run.Total.ToString("N2", CultureInfo.GetCultureInfo("ru-RU"))} BYN"
            : $"Автоплатежи по сроку: обработано {run.Processed}, выполнено {run.Executed}, "
              + $"отклонено {run.Failed}, сумма {run.Total.ToString("N2", CultureInfo.GetCultureInfo("ru-RU"))} BYN");
    }

    private void PrintSessions()
    {
        var sessions = _services.Sessions.All().OrderBy(s => s.CreatedAt).ToArray();
        if (sessions.Length == 0)
        {
            Console.WriteLine("Активных сессий нет.");
            return;
        }

        Console.WriteLine($"{"Логин",-16}{"Роль",-16}{"Адрес",-24}{"Вход",-21}{"Активность",-21}");
        foreach (var s in sessions)
        {
            Console.WriteLine(
                $"{s.Login,-16}{s.Role,-16}{s.Connection.RemoteAddress,-24}{FormatTime(s.CreatedAt),-21}{FormatTime(s.LastActivityAt),-21}");
        }

        Console.WriteLine($"Всего: {sessions.Length}");
    }

    private async Task KickAsync(string login)
    {
        if (login.Length == 0)
        {
            Console.WriteLine("Использование: kick <login>");
            return;
        }

        var session = _services.Sessions.All()
            .FirstOrDefault(s => string.Equals(s.Login, login, StringComparison.OrdinalIgnoreCase));
        if (session is null)
        {
            Console.WriteLine($"Пользователь {login} не в сети.");
            return;
        }

        await _services.Sessions.TerminateAsync(session, "Сеанс завершён администратором сервера", null, closeConnection: true);
        Log.Info($"Команда kick: сессия {session.Login} завершена");
    }

    private void PrintStats()
    {
        var stats = _services.Stats;
        var uptime = DateTime.UtcNow - stats.StartedAt;
        Console.WriteLine($"Аптайм:            {(int)uptime.TotalDays} д {uptime:hh\\:mm\\:ss}");
        Console.WriteLine($"Соединений всего:  {stats.TotalConnections.ToString("N0", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Соединений сейчас: {stats.CurrentConnections.ToString("N0", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Сессий:            {_services.Sessions.Count}");
        Console.WriteLine($"Запросов:          {stats.TotalRequests.ToString("N0", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Ошибок:            {stats.TotalErrors.ToString("N0", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Байт принято:      {stats.BytesReceived.ToString("N0", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Байт отправлено:   {stats.BytesSent.ToString("N0", CultureInfo.InvariantCulture)}");
    }

    private static string FormatTime(DateTime utc)
    {
        return utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }
}
