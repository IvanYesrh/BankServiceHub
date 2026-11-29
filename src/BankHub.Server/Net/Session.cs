using BankHub.Shared;

namespace BankHub.Server.Net;

/// <summary>Сессия авторизованного пользователя, привязанная к одному TCP-соединению.</summary>
public sealed class Session
{
    /// <summary>Токен сессии (GUID в формате "N").</summary>
    public required string Token { get; init; }

    /// <summary>Идентификатор пользователя.</summary>
    public required int UserId { get; init; }

    /// <summary>Логин пользователя.</summary>
    public required string Login { get; init; }

    /// <summary>Роль пользователя.</summary>
    public required Role Role { get; init; }

    /// <summary>ФИО пользователя.</summary>
    public required string FullName { get; init; }

    /// <summary>Идентификатор профиля клиента (только для роли Customer).</summary>
    public int? ClientId { get; init; }

    /// <summary>Соединение, которому принадлежит сессия.</summary>
    public required ClientConnection Connection { get; init; }

    /// <summary>Время создания сессии (UTC).</summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>Время последнего запроса (UTC); sys.ping не обновляет.</summary>
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
}
