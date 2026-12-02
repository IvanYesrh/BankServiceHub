using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Windows;
using BankHub.Shared;
using BankHub.Shared.Protocol;

namespace BankHub.Client.Network;

/// <summary>
/// Одно TCP-соединение клиента с сервером: фоновое чтение кадров, сопоставление ответов по id,
/// sys.ping каждые 30 с. События поднимаются в UI-потоке. После Close() объект можно подключать заново.
/// </summary>
public sealed class NetworkClient : IDisposable
{
    private const string TypeResponse = "res";
    private const string TypePush = "push";
    private const string LostMessage = "Соединение с сервером потеряно";
    private const string TimeoutMessage = "Сервер не отвечает";

    private ConnectionState? _state;

    /// <summary>Признак живого соединения.</summary>
    public bool IsConnected => Volatile.Read(ref _state) is { IsAlive: true };

    /// <summary>Push-кадр сервера (в UI-потоке).</summary>
    public event Action<Frame>? PushReceived;

    /// <summary>Соединение оборвано не по инициативе клиента (в UI-потоке). После Close() не возникает.</summary>
    public event Action? Disconnected;

    /// <summary>
    /// Подключается к серверу (IP-адрес или DNS-имя) с таймаутом Constants.ConnectTimeoutSeconds;
    /// прежнее соединение закрывается без события Disconnected.
    /// </summary>
    /// <exception cref="ApiException">NETWORK_TIMEOUT или NETWORK_ERROR с текстом «Не удалось подключиться к серверу host:port».</exception>
    public async Task ConnectAsync(string host, int port)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new ApiException(ErrorCodes.NetworkError, "Не указан адрес сервера");
        }

        if (port is < 1 or > 65535)
        {
            throw new ApiException(ErrorCodes.NetworkError, "Некорректный порт сервера");
        }

        host = host.Trim();
        Close();

        var failure = $"Не удалось подключиться к серверу {host}:{port}";
        var client = new TcpClient();
        ConnectionState state;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(Constants.ConnectTimeoutSeconds));
            await client.ConnectAsync(host, port, timeout.Token);
            client.NoDelay = true;
            client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            state = new ConnectionState(client);
        }
        catch (OperationCanceledException)
        {
            client.Dispose();
            throw new ApiException(ErrorCodes.NetworkTimeout, failure);
        }
        catch (Exception ex) when (ex is SocketException or ArgumentException or IOException or InvalidOperationException)
        {
            Debug.WriteLine($"Подключение к {host}:{port}: {ex.Message}");
            client.Dispose();
            throw new ApiException(ErrorCodes.NetworkError, failure);
        }

        var previous = Interlocked.Exchange(ref _state, state);
        if (previous is not null)
        {
            Abort(previous, byUser: true);
        }

        _ = Task.Run(() => ReadLoopAsync(state));
        _ = Task.Run(() => PingLoopAsync(state));
    }

    /// <summary>Отправляет запрос и ждёт ответ до Constants.RequestTimeoutSeconds; возвращает кадр-ответ как есть (ok и errorCode не разбираются).</summary>
    /// <exception cref="ApiException">NETWORK_TIMEOUT («Сервер не отвечает»), NETWORK_ERROR («Соединение с сервером потеряно»).</exception>
    public Task<Frame> SendAsync(string action, object? payload, string? token)
    {
        var state = Volatile.Read(ref _state);
        if (state is null || !state.IsAlive)
        {
            return Task.FromException<Frame>(new ApiException(ErrorCodes.NetworkError, LostMessage));
        }

        return SendCoreAsync(state, action, payload, token);
    }

    /// <summary>Закрывает соединение без события Disconnected; ожидающие запросы завершаются NETWORK_ERROR.</summary>
    public void Close()
    {
        var state = Interlocked.Exchange(ref _state, null);
        if (state is not null)
        {
            Abort(state, byUser: true);
        }
    }

    /// <summary>Закрывает соединение (то же, что Close).</summary>
    public void Dispose()
    {
        Close();
    }

    private async Task<Frame> SendCoreAsync(ConnectionState state, string action, object? payload, string? token)
    {
        var frame = Frame.CreateRequest(action, payload, token);
        var id = frame.Id!;
        var tcs = new TaskCompletionSource<Frame>(TaskCreationOptions.RunContinuationsAsynchronously);
        state.Pending[id] = tcs;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(Constants.RequestTimeoutSeconds));
        try
        {
            // Проверка после регистрации в Pending: иначе запрос мог бы повиснуть на уже закрытом соединении
            if (!state.IsAlive)
            {
                throw new ApiException(ErrorCodes.NetworkError, LostMessage);
            }

            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, state.Cts.Token))
            {
                await WriteAsync(state, frame, linked.Token);
            }

            using var registration = timeout.Token.Register(
                () => tcs.TrySetException(new ApiException(ErrorCodes.NetworkTimeout, TimeoutMessage)));
            return await tcs.Task;
        }
        catch (OperationCanceledException)
        {
            // Отмена посреди записи оставляет в потоке неполный кадр, поэтому соединение закрывается
            Abort(state, byUser: false);
            throw timeout.IsCancellationRequested
                ? new ApiException(ErrorCodes.NetworkTimeout, TimeoutMessage)
                : new ApiException(ErrorCodes.NetworkError, LostMessage);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            Abort(state, byUser: false);
            throw new ApiException(ErrorCodes.NetworkError, LostMessage);
        }
        catch (InvalidOperationException)
        {
            // FrameCodec отклоняет слишком большой кадр до записи в поток, соединение остаётся рабочим
            throw new ApiException(ErrorCodes.Validation, "Размер запроса превышает допустимый");
        }
        finally
        {
            state.Pending.TryRemove(id, out _);
        }
    }

    private static async Task WriteAsync(ConnectionState state, Frame frame, CancellationToken ct)
    {
        await state.WriteLock.WaitAsync(ct);
        try
        {
            await FrameCodec.WriteFrameAsync(state.Stream, frame, ct);
        }
        finally
        {
            state.WriteLock.Release();
        }
    }

    private async Task ReadLoopAsync(ConnectionState state)
    {
        try
        {
            while (!state.Cts.IsCancellationRequested)
            {
                var frame = await FrameCodec.ReadFrameAsync(state.Stream, null, state.Cts.Token);
                if (frame is null)
                {
                    break;
                }

                Handle(state, frame);
            }
        }
        catch (Exception ex)
        {
            // Обрыв, закрытие клиентом и битый кадр завершают цикл одинаково
            Debug.WriteLine($"Чтение остановлено: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            OnConnectionEnded(state);
        }
    }

    private void Handle(ConnectionState state, Frame frame)
    {
        if (frame.Type == TypeResponse && frame.Id is not null)
        {
            if (state.Pending.TryGetValue(frame.Id, out var tcs))
            {
                tcs.TrySetResult(frame);
            }
        }
        else if (frame.Type == TypePush)
        {
            RaiseOnUi(() => InvokeSafely(() => PushReceived?.Invoke(frame)));
        }
    }

    private void OnConnectionEnded(ConnectionState state)
    {
        // Порядок важен: сначала соединение помечается закрытым, затем завершаются ожидающие запросы
        Abort(state, byUser: false);
        var lost = new ApiException(ErrorCodes.NetworkError, LostMessage);
        foreach (var pending in state.Pending.Values)
        {
            pending.TrySetException(lost);
        }

        Interlocked.CompareExchange(ref _state, null, state);
        if (!state.ClosedByUser)
        {
            RaiseOnUi(() => InvokeSafely(() => Disconnected?.Invoke()));
        }
    }

    private async Task PingLoopAsync(ConnectionState state)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Constants.PingIntervalSeconds));
        try
        {
            while (await timer.WaitForNextTickAsync(state.Cts.Token))
            {
                if (!state.IsAlive)
                {
                    break;
                }

                try
                {
                    await SendCoreAsync(state, ActionNames.SysPing, null, null);
                }
                catch (ApiException ex)
                {
                    Debug.WriteLine($"sys.ping: {ex.Code}: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            Debug.WriteLine("Цикл sys.ping остановлен: соединение закрыто");
        }
    }

    // Идемпотентно; byUser выставляется до закрытия, чтобы цикл чтения не поднял Disconnected
    private static void Abort(ConnectionState state, bool byUser)
    {
        if (byUser)
        {
            state.ClosedByUser = true;
        }

        if (!state.TryClose())
        {
            return;
        }

        state.Cts.Cancel();
        state.Client.Dispose();
    }

    private static void RaiseOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            action();
            return;
        }

        if (!dispatcher.HasShutdownStarted)
        {
            dispatcher.BeginInvoke(action);
        }
    }

    // Исключение подписчика не должно ронять UI-поток
    private static void InvokeSafely(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка в обработчике события сети: {ex}");
        }
    }

    // CancellationTokenSource и SemaphoreSlim намеренно не освобождаются: ими могут пользоваться незавершённые запросы
    private sealed class ConnectionState
    {
        private int _closed;

        public ConnectionState(TcpClient client)
        {
            Client = client;
            Stream = client.GetStream();
        }

        public TcpClient Client { get; }

        public NetworkStream Stream { get; }

        public CancellationTokenSource Cts { get; } = new();

        public SemaphoreSlim WriteLock { get; } = new(1, 1);

        public ConcurrentDictionary<string, TaskCompletionSource<Frame>> Pending { get; } = new();

        public bool ClosedByUser { get; set; }

        public bool IsAlive => Volatile.Read(ref _closed) == 0;

        // true только для первого вызова
        public bool TryClose()
        {
            return Interlocked.Exchange(ref _closed, 1) == 0;
        }
    }
}
