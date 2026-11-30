using System.Diagnostics;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>Нагрузочный тест: открывает N соединений, каждое шлёт sys.ping каждые 100 мс, затем печатает итоги.</summary>
internal static class LoadTest
{
    private const int IntervalMs = 100;

    /// <summary>Выполняет тест и печатает: запросов, запросов/с, среднюю и максимальную задержку, ошибки.</summary>
    public static async Task RunAsync(string host, int port, int connections, int seconds)
    {
        Console.WriteLine($"Нагрузочный тест: соединений {connections}, длительность {seconds} с, sys.ping каждые {IntervalMs} мс");
        var stats = new LoadStats();

        var opened = (await Task.WhenAll(Enumerable.Range(0, connections).Select(_ => OpenAsync(host, port, stats))))
            .OfType<TesterConnection>()
            .ToList();
        Console.WriteLine($"Открыто соединений: {opened.Count} из {connections}");
        if (opened.Count == 0)
        {
            Console.WriteLine("Тест прерван: нет ни одного соединения.");
            return;
        }

        var started = Stopwatch.GetTimestamp();
        var deadline = started + (long)seconds * Stopwatch.Frequency;
        await Task.WhenAll(opened.Select(c => WorkerAsync(c, deadline, stats)));
        var elapsed = Stopwatch.GetElapsedTime(started).TotalSeconds;

        foreach (var connection in opened)
        {
            connection.Dispose();
        }

        var total = stats.Success + stats.Errors;
        Console.WriteLine("Результат:");
        Console.WriteLine($"  Соединений открыто: {opened.Count}");
        Console.WriteLine($"  Запросов всего:     {total}");
        Console.WriteLine($"  Запросов в секунду: {total / Math.Max(elapsed, 0.001):F1}");
        Console.WriteLine($"  Задержка средняя:   {stats.AverageMs:F1} мс");
        Console.WriteLine($"  Задержка максимум:  {stats.MaxMs:F1} мс");
        Console.WriteLine($"  Ошибок:             {stats.Errors}");
    }

    private static async Task<TesterConnection?> OpenAsync(string host, int port, LoadStats stats)
    {
        var connection = new TesterConnection();
        try
        {
            await connection.ConnectAsync(host, port);
            return connection;
        }
        catch (ApiException ex)
        {
            Console.WriteLine($"Ошибка подключения: {ex.Message}");
            stats.AddError();
            connection.Dispose();
            return null;
        }
    }

    private static async Task WorkerAsync(TesterConnection connection, long deadline, LoadStats stats)
    {
        while (Stopwatch.GetTimestamp() < deadline)
        {
            var started = Stopwatch.GetTimestamp();
            try
            {
                var response = await connection.SendAsync(ActionNames.SysPing, null, null);
                var ms = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                if (response.Ok == true)
                {
                    stats.AddSuccess(ms);
                }
                else
                {
                    stats.AddError();
                }
            }
            catch (ApiException)
            {
                stats.AddError();
                if (!connection.IsConnected)
                {
                    return;
                }
            }

            var rest = IntervalMs - Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if (rest > 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(rest));
            }
        }
    }

    private sealed class LoadStats
    {
        private readonly object _lock = new();
        private long _success;
        private long _errors;
        private double _totalMs;
        private double _maxMs;

        public long Success { get { lock (_lock) { return _success; } } }

        public long Errors { get { lock (_lock) { return _errors; } } }

        public double MaxMs { get { lock (_lock) { return _maxMs; } } }

        public double AverageMs
        {
            get
            {
                lock (_lock)
                {
                    return _success == 0 ? 0 : _totalMs / _success;
                }
            }
        }

        public void AddSuccess(double ms)
        {
            lock (_lock)
            {
                _success++;
                _totalMs += ms;
                if (ms > _maxMs)
                {
                    _maxMs = ms;
                }
            }
        }

        public void AddError()
        {
            lock (_lock)
            {
                _errors++;
            }
        }
    }
}
