using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Services;

/// <summary>Создание уведомлений в БД и отправка push notification.new владельцу.</summary>
public sealed class NotificationService
{
    private readonly DbContextOptions<BankDbContext> _dbOptions;
    private readonly SessionManager _sessions;

    /// <summary>Создаёт сервис с параметрами БД и менеджером сессий (для push).</summary>
    public NotificationService(DbContextOptions<BankDbContext> dbOptions, SessionManager sessions)
    {
        _dbOptions = dbOptions;
        _sessions = sessions;
    }

    /// <summary>Создаёт Notification в БД (своим контекстом), затем шлёт push notification.new владельцу; возвращает DTO.</summary>
    public async Task<NotificationDto> NotifyAsync(int userId, NotificationType type, string title, string message)
    {
        var entity = new Notification
        {
            UserId = userId,
            Type = type,
            Title = Truncate(title, 100),
            Message = Truncate(message, 400),
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        await using (var db = new BankDbContext(_dbOptions))
        {
            db.Notifications.Add(entity);
            await db.SaveChangesAsync();
        }

        var dto = new NotificationDto
        {
            Id = entity.Id,
            Type = entity.Type,
            Title = entity.Title,
            Message = entity.Message,
            IsRead = entity.IsRead,
            CreatedAt = entity.CreatedAt
        };

        // Если пользователь не в сети, push молча пропускается; сбой отправки логирует SessionManager
        await _sessions.SendToUserAsync(userId, EventNames.NotificationNew, dto);
        return dto;
    }

    // Строки усекаются по длине столбцов, чтобы запись не отклонялась БД
    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
