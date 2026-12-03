using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>Консольная утилита проверки протокола: работает без WPF-клиента, только поверх Shared.</summary>
internal static class Program
{
    private const int MaxBufferedPush = 1000;
    private const int MaxLoadConnections = 1000;
    private const int MaxLoadSeconds = 600;

    private static readonly ConcurrentQueue<Frame> _pushBuffer = new();
    private static readonly JsonSerializerOptions _printOptions = new(Serializer.Options) { WriteIndented = true };
    private static string _host = "127.0.0.1";
    private static int _port = Constants.DefaultPort;
    private static TesterConnection? _connection;
    private static string? _token;
    private static volatile bool _pushLive;
    private static bool _smokeFailed;

    /// <summary>Точка входа. Параметры: --host, --port.</summary>
    internal static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        _host = GetOption(args, "--host") ?? _host;
        var portText = GetOption(args, "--port");
        if (portText is not null && (!int.TryParse(portText, out _port) || _port is < 1 or > 65535))
        {
            Console.WriteLine("Некорректный порт. Пример: --port 5050");
            return 1;
        }

        Console.WriteLine($"ProtocolTester. Сервер {_host}:{_port}. Команда help — список команд.");
        if (!await TryConnectAsync())
        {
            return 1;
        }

        while (true)
        {
            Console.Write("> ");
            var line = Console.ReadLine();
            if (line is null || !await ExecuteAsync(line.Trim()))
            {
                break;
            }
        }

        _connection?.Dispose();
        return _smokeFailed ? 1 : 0;
    }

    private static string? GetOption(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static async Task<bool> ExecuteAsync(string line)
    {
        var parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return true;
        }

        var rest = parts.Length > 1 ? parts[1] : string.Empty;
        try
        {
            switch (parts[0].ToLowerInvariant())
            {
                case "help":
                    PrintHelp();
                    break;
                case "ping":
                    await PingAsync();
                    break;
                case "login":
                    await LoginAsync(rest);
                    break;
                case "send":
                    await SendRawAsync(rest);
                    break;
                case "push":
                    TogglePush();
                    break;
                case "load":
                    await LoadAsync(rest);
                    break;
                case "smoke":
                    await SmokeAsync();
                    break;
                case "exit":
                    return false;
                default:
                    Console.WriteLine("Неизвестная команда. help — список команд.");
                    break;
            }
        }
        catch (ApiException ex)
        {
            Console.WriteLine($"Ошибка {ex.Code}: {ex.Message}");
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"Некорректный JSON: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Непредвиденная ошибка: {ex.Message}");
        }

        return true;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Команды:");
        Console.WriteLine("  ping                      sys.ping, время ответа");
        Console.WriteLine("  login <логин> <пароль>    auth.login, токен запоминается");
        Console.WriteLine("  send <action> [json]      произвольный запрос с запомненным токеном");
        Console.WriteLine("  push                      вкл/выкл печать push-кадров (накопленные печатаются сразу)");
        Console.WriteLine("  load <соединений> <сек>   нагрузочный тест: sys.ping каждые 100 мс");
        Console.WriteLine("  smoke                     все действия протокола и проверка доступа (временные клиент и сотрудник)");
        Console.WriteLine("  exit                      выход (код 1, если последний smoke завершился с ошибками)");
    }

    private static async Task PingAsync()
    {
        var started = Stopwatch.GetTimestamp();
        var frame = await RequestAsync(ActionNames.SysPing, null, useToken: false);
        var ms = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        var result = Unwrap<PingResult>(frame);
        Console.WriteLine($"pong: время сервера {result.Time:O}, задержка {ms:F1} мс");
    }

    private static async Task LoginAsync(string rest)
    {
        var parts = rest.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            Console.WriteLine("Использование: login <логин> <пароль>");
            return;
        }

        var request = new LoginRequest { Login = parts[0], Password = parts[1] };
        var frame = await RequestAsync(ActionNames.AuthLogin, request, useToken: false);
        var result = Unwrap<LoginResult>(frame);
        _token = result.Token;
        Console.WriteLine($"Вход выполнен: {result.User.Login} ({result.User.Role}), {result.User.FullName}. Токен сохранён.");
        if (result.PreviousLoginAt is not null)
        {
            Console.WriteLine($"Предыдущий вход: {result.PreviousLoginAt:O}");
        }
    }

    private static async Task SendRawAsync(string rest)
    {
        var parts = rest.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            Console.WriteLine("Использование: send <action> [json]");
            return;
        }

        object? payload = null;
        if (parts.Length > 1)
        {
            using var document = JsonDocument.Parse(parts[1]);
            payload = document.RootElement.Clone();
        }

        var frame = await RequestAsync(parts[0], payload, useToken: true);
        Console.WriteLine(JsonSerializer.Serialize(frame, _printOptions));
    }

    private static void TogglePush()
    {
        _pushLive = !_pushLive;
        if (!_pushLive)
        {
            Console.WriteLine("Печать push-кадров выключена; кадры накапливаются.");
            return;
        }

        Console.WriteLine("Печать push-кадров включена.");
        while (_pushBuffer.TryDequeue(out var frame))
        {
            PrintPush(frame);
        }
    }

    private static async Task LoadAsync(string rest)
    {
        var parts = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2
            || !int.TryParse(parts[0], out var connections)
            || !int.TryParse(parts[1], out var seconds)
            || connections is < 1 or > MaxLoadConnections
            || seconds is < 1 or > MaxLoadSeconds)
        {
            Console.WriteLine($"Использование: load <соединений 1–{MaxLoadConnections}> <секунд 1–{MaxLoadSeconds}>");
            return;
        }

        await LoadTest.RunAsync(_host, _port, connections, seconds);
    }

    // Smoke использует собственные соединения и не трогает текущую сессию тестера
    private static async Task SmokeAsync()
    {
        _smokeFailed = !await SmokeTest.RunAsync(_host, _port);
    }

    private static async Task<Frame> RequestAsync(string action, object? payload, bool useToken)
    {
        var connection = await EnsureConnectedAsync();
        return await connection.SendAsync(action, payload, useToken ? _token : null);
    }

    private static async Task<TesterConnection> EnsureConnectedAsync()
    {
        if (_connection is { IsConnected: true })
        {
            return _connection;
        }

        Console.WriteLine("Соединения нет, переподключение...");
        if (!await TryConnectAsync() || _connection is null)
        {
            throw new ApiException(ErrorCodes.NetworkError, "Нет соединения с сервером");
        }

        return _connection;
    }

    // Токен привязан к соединению, поэтому при новом подключении он сбрасывается
    private static async Task<bool> TryConnectAsync()
    {
        _connection?.Dispose();
        _connection = null;
        _token = null;

        var connection = new TesterConnection();
        connection.PushReceived += OnPush;
        connection.Closed += reason => Console.WriteLine($"{Environment.NewLine}[соединение закрыто] {reason}");
        try
        {
            await connection.ConnectAsync(_host, _port);
        }
        catch (ApiException ex)
        {
            Console.WriteLine($"Ошибка: {ex.Message}");
            connection.Dispose();
            return false;
        }

        _connection = connection;
        Console.WriteLine("Подключено.");
        return true;
    }

    private static void OnPush(Frame frame)
    {
        if (_pushLive)
        {
            PrintPush(frame);
            return;
        }

        _pushBuffer.Enqueue(frame);
        while (_pushBuffer.Count > MaxBufferedPush)
        {
            _pushBuffer.TryDequeue(out _);
        }
    }

    private static void PrintPush(Frame frame)
    {
        Console.WriteLine($"[push] {JsonSerializer.Serialize(frame, _printOptions)}");
    }

    private static T Unwrap<T>(Frame frame) where T : class
    {
        if (frame.Ok != true)
        {
            throw new ApiException(frame.ErrorCode ?? ErrorCodes.InternalError, frame.Message ?? "Ошибка сервера");
        }

        return Serializer.FromElement<T>(frame.Payload)
               ?? throw new ApiException(ErrorCodes.BadRequest, "Ответ сервера не содержит данных");
    }
}
