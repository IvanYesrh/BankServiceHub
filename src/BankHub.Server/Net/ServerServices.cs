using BankHub.Server.Config;
using BankHub.Server.Data;
using BankHub.Server.Services;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Net;

/// <summary>Единый объект зависимостей сервера (замена DI-контейнера).</summary>
public sealed class ServerServices
{
    /// <summary>Настройки из appsettings.json.</summary>
    public required ServerSettings Settings { get; init; }

    /// <summary>Хранилище сессий и рассылка push.</summary>
    public required SessionManager Sessions { get; init; }

    /// <summary>Журнал аудита.</summary>
    public required AuditService Audit { get; init; }

    /// <summary>Создание уведомлений.</summary>
    public required NotificationService Notifications { get; init; }

    /// <summary>Счётчики работы сервера.</summary>
    public required ServerStats Stats { get; init; }

    /// <summary>Параметры подключения к БД для создания контекстов.</summary>
    public required DbContextOptions<BankDbContext> DbOptions { get; init; }

    /// <summary>Создаёт новый контекст БД; вызывающий освобождает его (using).</summary>
    public BankDbContext NewDb()
    {
        return new BankDbContext(DbOptions);
    }
}
