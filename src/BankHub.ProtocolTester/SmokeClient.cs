using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>Соединение smoke-сценария с запомненным токеном: типизированные вызовы действий протокола.</summary>
internal sealed class SmokeClient : IDisposable
{
    private readonly TesterConnection _connection = new();

    /// <summary>Создаёт клиента; имя печатается в таблице проверок доступа.</summary>
    public SmokeClient(string name)
    {
        Name = name;
    }

    /// <summary>Имя клиента для вывода (ivanov, operator, admin, temp).</summary>
    public string Name { get; }

    /// <summary>Токен сессии после успешного входа; null — входа не было.</summary>
    public string? Token { get; private set; }

    /// <summary>Подключается к серверу (таймаут и ошибки — как в TesterConnection).</summary>
    public Task ConnectAsync(string host, int port)
    {
        return _connection.ConnectAsync(host, port);
    }

    /// <summary>Отправляет запрос и возвращает кадр-ответ как есть. Без входа и без anonymous шаг помечается как пропущенный.</summary>
    public Task<Frame> SendAsync(string action, object? payload = null, bool anonymous = false)
    {
        if (!anonymous && Token is null)
        {
            throw SmokeReport.Skip($"нет входа {Name}");
        }

        return _connection.SendAsync(action, payload, anonymous ? null : Token);
    }

    /// <summary>Вызывает действие и возвращает результат; ok=false превращается в ApiException.</summary>
    public async Task<T> CallAsync<T>(string action, object? payload = null, bool anonymous = false)
    {
        var frame = await SendAsync(action, payload, anonymous);
        return Unwrap<T>(frame);
    }

    /// <summary>Вызывает действие без результата; ok=false превращается в ApiException.</summary>
    public async Task CallAsync(string action, object? payload = null)
    {
        var frame = await SendAsync(action, payload);
        EnsureOk(frame);
    }

    /// <summary>Выполняет auth.login и запоминает токен.</summary>
    public async Task<LoginResult> LoginAsync(string login, string password)
    {
        var request = new LoginRequest { Login = login, Password = password };
        var result = await CallAsync<LoginResult>(ActionNames.AuthLogin, request, anonymous: true);
        Token = result.Token;
        return result;
    }

    /// <summary>Бросает ApiException, если кадр — ответ с ошибкой.</summary>
    public static void EnsureOk(Frame frame)
    {
        if (frame.Ok != true)
        {
            throw new ApiException(frame.ErrorCode ?? ErrorCodes.InternalError, frame.Message ?? "Ошибка сервера");
        }
    }

    /// <summary>Проверяет успех ответа и десериализует payload.</summary>
    public static T Unwrap<T>(Frame frame)
    {
        EnsureOk(frame);
        if (frame.Payload is null)
        {
            throw new ApiException(ErrorCodes.BadRequest, "Ответ сервера не содержит данных");
        }

        return Serializer.FromElement<T>(frame.Payload)!;
    }

    /// <summary>Закрывает соединение.</summary>
    public void Dispose()
    {
        _connection.Dispose();
    }
}
