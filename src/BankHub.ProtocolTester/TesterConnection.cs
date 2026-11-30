using System.Collections.Concurrent;
using System.Net.Sockets;
using BankHub.Shared;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>Одно TCP-соединение тестера: фоновое чтение кадров, сопоставление ответов по id, приём push.</summary>
internal sealed class TesterConnection : IDisposable
{
    private const string TypeResponse = "res";
    private const string TypePush = "push";

    private readonly TcpClient _client = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<Frame>> _pending = new();
    private readonly CancellationTokenSource _cts = new();
    private NetworkStream? _stream;
    private volatile bool _isConnected;
    private volatile bool _disposed;

    /// <summary>Признак живого соединения (становится false при обрыве или закрытии).</summary>
    public bool IsConnected => _isConnected;

    /// <summary>Вызывается из фонового потока при получении push-кадра.</summary>
    public event Action<Frame>? PushReceived;

    /// <summary>Вызывается из фонового потока при закрытии соединения (кроме закрытия через Dispose); параметр — причина.</summary>
    public event Action<string>? Closed;

    /// <summary>Подключается к серверу с таймаутом ConnectTimeoutSeconds и запускает фоновое чтение.</summary>
    public async Task ConnectAsync(string host, int port)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(Constants.ConnectTimeoutSeconds));
        try
        {
            await _client.ConnectAsync(host, port, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            throw new ApiException(ErrorCodes.NetworkTimeout, $"Сервер {host}:{port} не отвечает на подключение");
        }
        catch (SocketException ex)
        {
            throw new ApiException(ErrorCodes.NetworkError, $"Не удалось подключиться к серверу {host}:{port}: {ex.Message}");
        }

        _client.NoDelay = true;
        _client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        _stream = _client.GetStream();
        _isConnected = true;
        _ = Task.Run(ReadLoopAsync);
    }

    /// <summary>Отправляет запрос и ждёт ответ до RequestTimeoutSeconds.</summary>
    /// <exception cref="ApiException">NETWORK_TIMEOUT, NETWORK_ERROR.</exception>
    public async Task<Frame> SendAsync(string action, object? payload, string? token)
    {
        if (!_isConnected || _stream is null)
        {
            throw new ApiException(ErrorCodes.NetworkError, "Соединение с сервером потеряно");
        }

        var frame = Frame.CreateRequest(action, payload, token);
        var id = frame.Id!;
        var tcs = new TaskCompletionSource<Frame>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;
        try
        {
            await _writeLock.WaitAsync();
            try
            {
                await FrameCodec.WriteFrameAsync(_stream, frame);
            }
            finally
            {
                _writeLock.Release();
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(Constants.RequestTimeoutSeconds));
            using var registration = timeout.Token.Register(() =>
                tcs.TrySetException(new ApiException(ErrorCodes.NetworkTimeout, "Сервер не отвечает")));
            return await tcs.Task;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            throw new ApiException(ErrorCodes.NetworkError, $"Ошибка передачи данных: {ex.Message}");
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    /// <summary>Закрывает соединение без вызова события Closed.</summary>
    public void Dispose()
    {
        _disposed = true;
        _isConnected = false;
        _cts.Cancel();
        _client.Dispose();
        _writeLock.Dispose();
        _cts.Dispose();
    }

    private async Task ReadLoopAsync()
    {
        var reason = "Сервер закрыл соединение";
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var frame = await FrameCodec.ReadFrameAsync(_stream!, null, _cts.Token);
                if (frame is null)
                {
                    break;
                }

                if (frame.Type == TypeResponse && frame.Id is not null)
                {
                    if (_pending.TryGetValue(frame.Id, out var tcs))
                    {
                        tcs.TrySetResult(frame);
                    }
                }
                else if (frame.Type == TypePush)
                {
                    PushReceived?.Invoke(frame);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException
                                       or OperationCanceledException or SocketException)
        {
            reason = ex is OperationCanceledException
                ? "Соединение закрыто тестером"
                : $"Соединение прервано: {ex.Message}";
        }
        finally
        {
            _isConnected = false;
            var error = new ApiException(ErrorCodes.NetworkError, "Соединение с сервером потеряно");
            foreach (var tcs in _pending.Values)
            {
                tcs.TrySetException(error);
            }

            if (!_disposed)
            {
                Closed?.Invoke(reason);
            }
        }
    }
}
