using BankHub.Client.Network;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.Infrastructure;

/// <summary>
/// Общее состояние клиента на время работы приложения. Network и Api создаются один раз и переиспользуются
/// между входами: подписки на события Api остаются действительными, а NetworkClient можно подключать повторно.
/// Не сохраняйте AppState.Api и AppState.Network в полях долгоживущих объектов, всегда обращайтесь к ним через AppState.
/// </summary>
public static class AppState
{
    /// <summary>Сетевое соединение с сервером.</summary>
    public static NetworkClient Network { get; set; } = new();

    /// <summary>Типизированные вызовы сервера и push-события (работает поверх Network).</summary>
    public static ApiClient Api { get; set; } = new(Network);

    /// <summary>Вошедший пользователь; null до входа.</summary>
    public static UserDto? CurrentUser { get; set; }

    /// <summary>Токен сессии; null до входа.</summary>
    public static string? Token { get; set; }

    /// <summary>Адрес сервера (IP или DNS-имя); при запуске заменяется значением из client.settings.json.</summary>
    public static string Host { get; set; } = "127.0.0.1";

    /// <summary>Порт сервера.</summary>
    public static int Port { get; set; } = Constants.DefaultPort;

    /// <summary>Время предыдущего входа (из LoginResult); null, если вход первый.</summary>
    public static DateTime? PreviousLoginAt { get; set; }

    /// <summary>Сброс при выходе: закрывает соединение, очищает пользователя и токен; Host и Port сохраняются.</summary>
    public static void Reset()
    {
        Network.Close();
        CurrentUser = null;
        Token = null;
        PreviousLoginAt = null;
    }
}
