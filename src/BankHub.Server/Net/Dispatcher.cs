using System.Reflection;
using BankHub.Server.Logging;
using BankHub.Shared;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Net;

/// <summary>Диспетчер запросов: проверяет действие, токен и роль, вызывает обработчик и формирует ответ.</summary>
public sealed class Dispatcher
{
    private readonly ServerServices _services;
    private readonly Dictionary<string, Route> _routes = new(StringComparer.Ordinal);

    /// <summary>Создаёт диспетчер; сервисы передаются обработчикам и контексту запроса.</summary>
    public Dispatcher(ServerServices services)
    {
        _services = services;
    }

    /// <summary>Регистрирует действие. roles = null — анонимный доступ (токен не проверяется).</summary>
    /// <exception cref="InvalidOperationException">Действие уже зарегистрировано.</exception>
    public void Register(string action, Role[]? roles, Func<RequestContext, Task<object?>> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentNullException.ThrowIfNull(handler);

        if (!_routes.TryAdd(action, new Route(roles, handler)))
        {
            throw new InvalidOperationException($"Действие уже зарегистрировано: {action}");
        }
    }

    /// <summary>Находит в сборке все IHandlerGroup, создаёт их через Activator и регистрирует действия.</summary>
    public void RegisterAll(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        var types = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IHandlerGroup).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToArray();

        foreach (var type in types)
        {
            var group = Activator.CreateInstance(type, _services) as IHandlerGroup
                        ?? throw new InvalidOperationException($"Не удалось создать группу обработчиков {type.Name}");
            group.Register(this);
        }

        Log.Info($"Групп обработчиков: {types.Length}, действий: {_routes.Count}");
    }

    /// <summary>
    /// Обрабатывает запрос и всегда возвращает кадр-ответ (res). Порядок проверок: действие известно,
    /// токен принадлежит этому соединению, роль допустима. Ошибки обработчика превращаются в ответ ok=false.
    /// </summary>
    public async Task<Frame> HandleAsync(Frame request, ClientConnection connection)
    {
        var id = request.Id ?? string.Empty;
        try
        {
            if (string.IsNullOrEmpty(request.Action) || !_routes.TryGetValue(request.Action, out var route))
            {
                throw new ApiException(ErrorCodes.BadRequest, "Неизвестное действие");
            }

            Session? session = null;
            if (route.Roles is not null)
            {
                session = Authenticate(request, connection);
                await CheckRoleAsync(session, route.Roles, request.Action, connection);
                session.LastActivityAt = DateTime.UtcNow;
            }

            var context = new RequestContext
            {
                Request = request,
                Connection = connection,
                Services = _services,
                Session = session
            };

            var result = await route.Handler(context);
            return Frame.CreateOk(id, result);
        }
        catch (ApiException ex)
        {
            return Frame.CreateError(id, ex.Code, ex.Message);
        }
        catch (Exception ex)
        {
            Log.Error($"[{connection.Id}] Ошибка обработки действия {request.Action}", ex);
            return Frame.CreateError(id, ErrorCodes.InternalError, "Внутренняя ошибка сервера");
        }
    }

    // Токен должен существовать и принадлежать именно этому соединению
    private Session Authenticate(Frame request, ClientConnection connection)
    {
        if (string.IsNullOrEmpty(request.Token))
        {
            throw new ApiException(ErrorCodes.Unauthorized, "Требуется вход в систему");
        }

        var session = _services.Sessions.GetByToken(request.Token);
        if (session is null || !ReferenceEquals(session.Connection, connection))
        {
            throw new ApiException(ErrorCodes.Unauthorized, "Сессия недействительна. Войдите заново");
        }

        return session;
    }

    private async Task CheckRoleAsync(Session session, Role[] roles, string action, ClientConnection connection)
    {
        if (Array.IndexOf(roles, session.Role) >= 0)
        {
            return;
        }

        await _services.Audit.WriteAsync(
            session.UserId,
            session.Login,
            AuditActions.AccessDenied,
            null,
            null,
            $"Действие {action}, роль {session.Role}",
            AuditResult.Failure,
            connection.RemoteAddress);
        throw new ApiException(ErrorCodes.Forbidden, "Недостаточно прав для выполнения действия");
    }

    private sealed record Route(Role[]? Roles, Func<RequestContext, Task<object?>> Handler);
}
