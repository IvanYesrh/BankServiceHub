using System.Net.Sockets;
using BankHub.Server.Config;
using BankHub.Server.Logging;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Net;

/// <summary>Одно TCP-соединение с клиентом: чтение кадров-запросов, передача их обработчику, запись ответов и push.</summary>
public sealed class ClientConnection
{
    private const string TypeRequest = "req";

    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly Func<Frame, ClientConnection, Task<Frame>> _handler;
    private readonly ServerStats _stats;
    private readonly ServerSection _settings;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly CancellationTokenSource _cts = new();
    private long _lastReceivedTicks = DateTime.UtcNow.Ticks;
    private int _closed;

    /// <summary>Создаёт соединение поверх принятого сокета и включает NoDelay и KeepAlive.</summary>
    /// <param name="client">Принятый TcpClient.</param>
    /// <param name="handler">Обработчик кадра-запроса (Dispatcher.HandleAsync); передаётся делегатом, чтобы не создавать циклической зависимости.</param>
    /// <param name="stats">Счётчики сервера.</param>
    /// <param name="settings">Сетевые настройки (ReadTimeoutSeconds).</param>
    public ClientConnection(
        TcpClient client,
        Func<Frame, ClientConnection, Task<Frame>> handler,
        ServerStats stats,
        ServerSection settings)
    {
        _client = client;
        _handler = handler;
        _stats = stats;
        _settings = settings;

        client.NoDelay = true;
        client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        _stream = client.GetStream();

        // Адрес запоминается сразу: после закрытия сокета RemoteEndPoint недоступен
        RemoteAddress = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
        Id = Guid.NewGuid().ToString("N")[..8];
    }

    /// <summary>Вызывается один раз в конце RunAsync (TcpServer удаляет сессию и пишет аудит DISCONNECT).</summary>
    public Func<ClientConnection, Task>? OnClosed { get; set; }

    /// <summary>Короткий идентификатор соединения для логов.</summary>
    public string Id { get; }

    /// <summary>Адрес клиента в формате "ip:port".</summary>
    public string RemoteAddress { get; }

    /// <summary>Сессия, созданная на этом соединении (null до входа).</summary>
    public Session? Session { get; set; }

    /// <summary>Время получения последнего кадра (UTC).</summary>
    public DateTime LastReceivedAt => new(Interlocked.Read(ref _lastReceivedTicks), DateTimeKind.Utc);

    /// <summary>Отправляет кадр под блокировкой записи; в закрытое соединение запись молча пропускается.</summary>
    public async Task SendAsync(Frame frame, CancellationToken ct = default)
    {
        if (Volatile.Read(ref _closed) == 1)
        {
            return;
        }

        await _writeLock.WaitAsync(ct);
        try
        {
            if (Volatile.Read(ref _closed) == 1)
            {
                return;
            }

            var written = await FrameCodec.WriteFrameAsync(_stream, frame, ct);
            _stats.AddBytesSent(written);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Цикл обработки: читает кадры, запросы передаёт обработчику и пишет ответы. Запросы одного соединения
    /// обрабатываются последовательно. Любая ошибка ввода-вывода или протокола закрывает соединение.
    /// </summary>
    public async Task RunAsync(CancellationToken ct)
    {
        _stats.ConnectionOpened();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token);
        try
        {
            while (!linked.IsCancellationRequested)
            {
                var frame = await ReadWithTimeoutAsync(linked.Token);
                if (frame is null)
                {
                    break;
                }

                Interlocked.Exchange(ref _lastReceivedTicks, DateTime.UtcNow.Ticks);
                if (frame.Type != TypeRequest)
                {
                    continue;
                }

                var response = await HandleSafeAsync(frame);
                _stats.RequestHandled(response.Ok != true);
                await SendAsync(response, linked.Token);
            }
        }
        catch (OperationCanceledException)
        {
            if (!linked.IsCancellationRequested)
            {
                Log.Info($"[{Id}] {RemoteAddress}: нет данных {_settings.ReadTimeoutSeconds} с, соединение закрыто");
            }
        }
        catch (InvalidDataException ex)
        {
            Log.Warn($"[{Id}] {RemoteAddress}: некорректный кадр ({ex.Message}), соединение закрыто");
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            Log.Info($"[{Id}] {RemoteAddress}: соединение разорвано ({ex.Message})");
        }
        catch (Exception ex)
        {
            Log.Error($"[{Id}] {RemoteAddress}: ошибка соединения", ex);
        }
        finally
        {
            Close();
            _stats.ConnectionClosed();
            await NotifyClosedAsync();
        }
    }

    /// <summary>Закрывает соединение; повторные вызовы безопасны.</summary>
    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1)
        {
            return;
        }

        // _cts не освобождается: у него нет таймеров, а Cancel после Dispose бросал бы исключение
        _cts.Cancel();
        try
        {
            _client.Close();
        }
        catch (Exception ex)
        {
            Log.Warn($"[{Id}] Ошибка при закрытии сокета: {ex.Message}");
        }
    }

    // Ожидание следующего кадра ограничено ReadTimeoutSeconds
    private async Task<Frame?> ReadWithTimeoutAsync(CancellationToken ct)
    {
        using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        readCts.CancelAfter(TimeSpan.FromSeconds(_settings.ReadTimeoutSeconds));
        return await FrameCodec.ReadFrameAsync(_stream, n => _stats.AddBytesReceived(n), readCts.Token);
    }

    private async Task<Frame> HandleSafeAsync(Frame request)
    {
        try
        {
            return await _handler(request, this);
        }
        catch (Exception ex)
        {
            Log.Error($"[{Id}] Необработанная ошибка запроса {request.Action}", ex);
            return Frame.CreateError(request.Id ?? string.Empty, ErrorCodes.InternalError, "Внутренняя ошибка сервера");
        }
    }

    private async Task NotifyClosedAsync()
    {
        var onClosed = OnClosed;
        if (onClosed is null)
        {
            return;
        }

        try
        {
            await onClosed(this);
        }
        catch (Exception ex)
        {
            Log.Error($"[{Id}] Ошибка при обработке закрытия соединения", ex);
        }
    }
}
