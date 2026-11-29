using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using BankHub.Server.Config;
using BankHub.Server.Logging;
using BankHub.Shared;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Net;

/// <summary>TCP-сервер: приём подключений, создание ClientConnection, очистка простаивающих сессий, остановка.</summary>
public sealed class TcpServer
{
    private static readonly TimeSpan IdleCheckInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(5);

    private readonly ServerServices _services;
    private readonly Dispatcher _dispatcher;
    private readonly ConcurrentDictionary<string, ClientConnection> _connections = new();
    private readonly CancellationTokenSource _connectionsCts = new();

    /// <summary>Создаёт сервер; запросы соединений обрабатывает диспетчер.</summary>
    public TcpServer(ServerServices services, Dispatcher dispatcher)
    {
        _services = services;
        _dispatcher = dispatcher;
    }

    /// <summary>
    /// Принимает подключения до отмены ct и раз в 30 с завершает простаивающие сессии.
    /// Соединения работают независимо от ct: их закрывает StopAsync (чтобы клиенты успели получить push «Сервер остановлен»).
    /// </summary>
    public async Task RunAsync(CancellationToken ct)
    {
        var settings = _services.Settings.Server;
        var listener = CreateListener(settings);
        listener.Start();
        Log.Info($"Сервер запущен на {settings.Host}:{settings.Port}");

        using var loopCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var idleTask = IdleSessionsLoopAsync(loopCts.Token);
        try
        {
            await AcceptLoopAsync(listener, settings, ct);
        }
        finally
        {
            listener.Stop();
            loopCts.Cancel();
            await idleTask;
        }
    }

    /// <summary>Шлёт всем сессиям push «Сервер остановлен», закрывает соединения и ждёт их завершения (до 5 с).</summary>
    public async Task StopAsync()
    {
        Log.Info("Остановка сервера: завершение сессий и закрытие соединений");
        try
        {
            await _services.Sessions.TerminateAllAsync("Сервер остановлен");
        }
        catch (Exception ex)
        {
            Log.Warn($"Ошибка при завершении сессий: {ex.Message}");
        }

        foreach (var connection in _connections.Values)
        {
            connection.Close();
        }

        _connectionsCts.Cancel();

        var deadline = DateTime.UtcNow + StopWait;
        while (!_connections.IsEmpty && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50);
        }

        if (!_connections.IsEmpty)
        {
            Log.Warn($"Не все соединения закрылись за {StopWait.TotalSeconds:0} с: осталось {_connections.Count}");
        }
    }

    // "::" — IPv6Any с DualMode (IPv4 и IPv6 одновременно); иначе явный IP-адрес
    private static TcpListener CreateListener(ServerSection settings)
    {
        if (settings.Host == "::")
        {
            var dual = new TcpListener(IPAddress.IPv6Any, settings.Port);
            dual.Server.DualMode = true;
            return dual;
        }

        if (!IPAddress.TryParse(settings.Host, out var address))
        {
            throw new InvalidDataException($"Некорректный адрес Server.Host: {settings.Host}");
        }

        return new TcpListener(address, settings.Port);
    }

    private async Task AcceptLoopAsync(TcpListener listener, ServerSection settings, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex)
            {
                Log.Warn($"Ошибка приёма подключения: {ex.Message}");
                await DelayQuietAsync(TimeSpan.FromMilliseconds(200), ct);
                continue;
            }

            if (_connections.Count >= settings.MaxConnections)
            {
                Log.Warn($"Достигнут MaxConnections ({settings.MaxConnections}): подключение отклонено");
                client.Close();
                continue;
            }

            StartConnection(client, settings);
        }
    }

    private void StartConnection(TcpClient client, ServerSection settings)
    {
        ClientConnection connection;
        try
        {
            connection = new ClientConnection(client, _dispatcher.HandleAsync, _services.Stats, settings);
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось начать обслуживание подключения: {ex.Message}");
            client.Close();
            return;
        }

        connection.OnClosed = OnConnectionClosedAsync;
        _connections[connection.Id] = connection;
        Log.Info($"[{connection.Id}] Подключение {connection.RemoteAddress}");

        // RunAsync сам перехватывает все ошибки; задача не отслеживается, завершение видно по _connections
        _ = Task.Run(() => connection.RunAsync(_connectionsCts.Token));
    }

    private async Task OnConnectionClosedAsync(ClientConnection connection)
    {
        _connections.TryRemove(connection.Id, out _);

        // Remove обнуляет connection.Session, поэтому сессия запоминается заранее
        var session = connection.Session;
        if (session is null)
        {
            Log.Info($"[{connection.Id}] Отключение {connection.RemoteAddress}");
            return;
        }

        _services.Sessions.Remove(session);
        Log.Info($"[{connection.Id}] Отключение {connection.RemoteAddress} ({session.Login})");
        await _services.Audit.WriteAsync(
            session.UserId,
            session.Login,
            AuditActions.Disconnect,
            null,
            null,
            "Соединение закрыто",
            AuditResult.Success,
            connection.RemoteAddress);
    }

    private async Task IdleSessionsLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(IdleCheckInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                await CloseIdleSessionsAsync();
            }
        }
        catch (OperationCanceledException)
        {
            Log.Info("Проверка простаивающих сессий остановлена");
        }
    }

    // sys.ping LastActivityAt не обновляет, поэтому «пингующий» клиент без действий тоже считается простаивающим
    private async Task CloseIdleSessionsAsync()
    {
        try
        {
            var limit = TimeSpan.FromMinutes(_services.Settings.Server.IdleSessionMinutes);
            var now = DateTime.UtcNow;
            foreach (var session in _services.Sessions.All())
            {
                if (now - session.LastActivityAt <= limit)
                {
                    continue;
                }

                Log.Info($"Сессия {session.Login} завершена по неактивности");
                await _services.Sessions.TerminateAsync(
                    session,
                    "Сессия завершена из-за неактивности",
                    AuditActions.SessionTimeout);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Ошибка при очистке простаивающих сессий", ex);
        }
    }

    private static async Task DelayQuietAsync(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, ct);
        }
        catch (OperationCanceledException)
        {
            Log.Info("Ожидание прервано остановкой сервера");
        }
    }
}
