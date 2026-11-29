using System.Globalization;
using System.Text;

namespace BankHub.Server.Logging;

/// <summary>Потокобезопасный журнал сервера: цветной вывод в консоль и запись в файл logs/server-yyyyMMdd.log.</summary>
public static class Log
{
    private static readonly object _sync = new();
    private static readonly string _logDirectory = Path.Combine(AppContext.BaseDirectory, "logs");
    private static bool _fileFailed;

    /// <summary>Информационное сообщение.</summary>
    public static void Info(string text)
    {
        Write("INFO", text, ConsoleColor.Gray);
    }

    /// <summary>Предупреждение.</summary>
    public static void Warn(string text)
    {
        Write("WARN", text, ConsoleColor.Yellow);
    }

    /// <summary>Ошибка; если передано исключение, его текст со стеком добавляется к сообщению.</summary>
    public static void Error(string text, Exception? ex = null)
    {
        var message = ex is null ? text : text + Environment.NewLine + ex;
        Write("ERROR", message, ConsoleColor.Red);
    }

    private static void Write(string level, string text, ConsoleColor color)
    {
        var time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var line = $"[{time}] [{level}] {text}";

        lock (_sync)
        {
            var previous = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine(line);
            Console.ForegroundColor = previous;

            WriteToFile(line);
        }
    }

    // Вызывается под lock; сбой записи в файл не должен ронять сервер
    private static void WriteToFile(string line)
    {
        if (_fileFailed)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_logDirectory);
            var fileName = "server-" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".log";
            File.AppendAllText(Path.Combine(_logDirectory, fileName), line + Environment.NewLine, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _fileFailed = true;
            Console.WriteLine($"[WARN] Запись журнала в файл отключена: {ex.Message}");
        }
    }
}
