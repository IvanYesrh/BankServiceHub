using System.Collections.Concurrent;
using BankHub.Server.Logging;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Net;

/// <summary>Хранилище активных сессий (одна сессия на пользователя) и рассылка push-событий.</summary>
public sealed class SessionManager
{
    private readonly ConcurrentDictionary<string, Session> _byToken = new();
    private readonly ConcurrentDictionary<int, Session> _byUserId = new();
    private readonly AuditService _audit;

    /// <summary>Создаёт менеджер; сервис аудита нужен для записи причин завершения сессий.</summary>
    public SessionManager(AuditService audit)
    {
        _audit = audit;
    }

    /// <summary>Число активных сессий.</summary>
    public int Count => _byToken.Count;

    /// <summary>
    /// Создаёт сессию и привязывает её к соединению. Прежняя сессия этого пользователя и сессия, уже связанная
    /// с этим соединением, удаляются без push (push о замене отправляет вызывающий код до вызова Create).
    /// </summary>
    public Session Create(int userId, string login, Role role, string fullName, int? clientId, ClientConnection connection)
    {
        if (_byUserId.TryGetValue(userId, out var previous))
        {
            Remove(previous);
        }

        if (connection.Session is { } own)
        {
            Remove(own);
        }

        var session = new Session
        {
            Token = Guid.NewGuid().ToString("N"),
            UserId = userId,
            Login = login,
            Role = role,
            FullName = fullName,
            ClientId = clientId,
            Connection = connection
        };

        _byToken[session.Token] = session;
        _byUserId[userId] = session;
        connection.Session = session;
        return session;
    }

    /// <summary>Находит сессию по токену; null, если такой нет.</summary>
    public Session? GetByToken(string token)
    {
        return _byToken.TryGetValue(token, out var session) ? session : null;
    }

    /// <summary>Находит сессию пользователя; null, если он не в сети.</summary>
    public Session? GetByUserId(int userId)
    {
        return _byUserId.TryGetValue(userId, out var session) ? session : null;
    }

    /// <summary>Снимок всех активных сессий.</summary>
    public IReadOnlyCollection<Session> All()
    {
        return _byToken.Values.ToArray();
    }

    /// <summary>Удаляет сессию из хранилища и отвязывает её от соединения.</summary>
    public void Remove(Session session)
    {
        _byToken.TryRemove(session.Token, out _);
        _byUserId.TryRemove(new KeyValuePair<int, Session>(session.UserId, session));
        if (ReferenceEquals(session.Connection.Session, session))
        {
            session.Connection.Session = null;
        }
    }

    /// <summary>
    /// Завершает сессию: удаляет её, шлёт push session.terminated, пишет аудит (если auditAction не null).
    /// Соединение не закрывается, кроме случая closeConnection = true.
    /// </summary>
    public async Task TerminateAsync(Session session, string reason, string? auditAction, bool closeConnection = false)
    {
        Remove(session);
        await SafeSendAsync(session, Frame.CreatePush(EventNames.SessionTerminated, new SessionTerminatedEvent { Reason = reason }));

        if (auditAction is not null)
        {
            await _audit.WriteAsync(
                session.UserId,
                session.Login,
                auditAction,
                null,
                null,
                reason,
                AuditResult.Success,
                session.Connection.RemoteAddress);
        }

        if (closeConnection)
        {
            session.Connection.Close();
        }
    }

    /// <summary>Завершает сессию пользователя, если он в сети.</summary>
    public async Task TerminateUserAsync(int userId, string reason, string? auditAction)
    {
        var session = GetByUserId(userId);
        if (session is not null)
        {
            await TerminateAsync(session, reason, auditAction);
        }
    }

    /// <summary>Отправляет push пользователю; если он не в сети, ничего не делает.</summary>
    public async Task SendToUserAsync(int userId, string eventName, object payload)
    {
        var session = GetByUserId(userId);
        if (session is not null)
        {
            await SafeSendAsync(session, Frame.CreatePush(eventName, payload));
        }
    }

    /// <summary>Отправляет push всем онлайн-пользователям указанной роли.</summary>
    public Task SendToRoleAsync(Role role, string eventName, object payload)
    {
        var frame = Frame.CreatePush(eventName, payload);
        var tasks = _byToken.Values
            .Where(s => s.Role == role)
            .Select(s => SafeSendAsync(s, frame))
            .ToArray();
        return Task.WhenAll(tasks);
    }

    /// <summary>Завершает все сессии с закрытием соединений (для команды stop).</summary>
    public Task TerminateAllAsync(string reason)
    {
        var tasks = All()
            .Select(s => TerminateAsync(s, reason, null, closeConnection: true))
            .ToArray();
        return Task.WhenAll(tasks);
    }

    // Сбой отправки одному получателю не должен мешать остальным
    private static async Task SafeSendAsync(Session session, Frame frame)
    {
        try
        {
            await session.Connection.SendAsync(frame);
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось отправить {frame.Event} пользователю {session.Login}: {ex.Message}");
        }
    }
}
