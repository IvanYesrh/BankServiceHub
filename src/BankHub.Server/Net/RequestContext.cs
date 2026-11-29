using System.Text.Json;
using BankHub.Shared.Protocol;

namespace BankHub.Server.Net;

/// <summary>Контекст одного запроса: кадр, соединение, сервисы и сессия (null для анонимных действий).</summary>
public sealed class RequestContext
{
    /// <summary>Исходный кадр-запрос.</summary>
    public required Frame Request { get; init; }

    /// <summary>Соединение, по которому пришёл запрос.</summary>
    public required ClientConnection Connection { get; init; }

    /// <summary>Сервисы сервера.</summary>
    public required ServerServices Services { get; init; }

    /// <summary>Сессия пользователя; null для анонимных действий.</summary>
    public Session? Session { get; init; }

    /// <summary>Адрес клиента "ip:port".</summary>
    public string Ip => Connection.RemoteAddress;

    /// <summary>
    /// Десериализует payload запроса в тип T. Если payload отсутствует, возвращает new T().
    /// При некорректных данных бросает ApiException(BadRequest).
    /// </summary>
    public T Payload<T>() where T : class, new()
    {
        try
        {
            return Serializer.FromElement<T>(Request.Payload) ?? new T();
        }
        catch (JsonException)
        {
            throw new ApiException(ErrorCodes.BadRequest, "Некорректные данные запроса");
        }
    }

    /// <summary>Возвращает сессию; для авторизованных действий она всегда есть, иначе UNAUTHORIZED.</summary>
    public Session RequireSession()
    {
        return Session ?? throw new ApiException(ErrorCodes.Unauthorized, "Требуется вход в систему");
    }
}
