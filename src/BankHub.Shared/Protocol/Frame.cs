using System.Text.Json;
using System.Text.Json.Serialization;

namespace BankHub.Shared.Protocol;

/// <summary>Единый кадр протокола: запрос (req), ответ (res) или push-событие сервера (push).</summary>
public sealed class Frame
{
    private const string TypeRequest = "req";
    private const string TypeResponse = "res";
    private const string TypePush = "push";

    /// <summary>Тип кадра: "req", "res", "push".</summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    /// <summary>Идентификатор запроса; в ответе совпадает с идентификатором запроса.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>Имя действия (только в запросе).</summary>
    [JsonPropertyName("action")]
    public string? Action { get; set; }

    /// <summary>Имя события (только в push).</summary>
    [JsonPropertyName("event")]
    public string? Event { get; set; }

    /// <summary>Токен сессии (только в запросе, кроме auth.login, auth.register, sys.ping).</summary>
    [JsonPropertyName("token")]
    public string? Token { get; set; }

    /// <summary>Признак успеха (только в ответе).</summary>
    [JsonPropertyName("ok")]
    public bool? Ok { get; set; }

    /// <summary>Код ошибки (только в ответе при ok=false).</summary>
    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; set; }

    /// <summary>Сообщение об ошибке на русском.</summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    /// <summary>Данные: параметры запроса, результат или данные события.</summary>
    [JsonPropertyName("payload")]
    public JsonElement? Payload { get; set; }

    /// <summary>Создаёт кадр-запрос с новым идентификатором.</summary>
    public static Frame CreateRequest(string action, object? payload, string? token)
    {
        return new Frame
        {
            Type = TypeRequest,
            Id = Guid.NewGuid().ToString("N"),
            Action = action,
            Token = token,
            Payload = ToPayload(payload)
        };
    }

    /// <summary>Создаёт успешный ответ на запрос с указанным идентификатором.</summary>
    public static Frame CreateOk(string id, object? payload)
    {
        return new Frame
        {
            Type = TypeResponse,
            Id = id,
            Ok = true,
            Payload = ToPayload(payload)
        };
    }

    /// <summary>Создаёт ответ с ошибкой на запрос с указанным идентификатором.</summary>
    public static Frame CreateError(string id, string errorCode, string message)
    {
        return new Frame
        {
            Type = TypeResponse,
            Id = id,
            Ok = false,
            ErrorCode = errorCode,
            Message = message
        };
    }

    /// <summary>Создаёт push-кадр с данными события.</summary>
    public static Frame CreatePush(string eventName, object? payload)
    {
        return new Frame
        {
            Type = TypePush,
            Event = eventName,
            Payload = ToPayload(payload)
        };
    }

    private static JsonElement? ToPayload(object? payload)
    {
        return payload is null ? null : Serializer.ToElement(payload);
    }
}
