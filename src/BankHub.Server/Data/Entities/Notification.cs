using System.ComponentModel.DataAnnotations;
using BankHub.Shared;

namespace BankHub.Server.Data.Entities;

/// <summary>Уведомление пользователю.</summary>
public class Notification
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public NotificationType Type { get; set; }

    [MaxLength(100)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(400)]
    public string Message { get; set; } = string.Empty;

    public bool IsRead { get; set; }

    /// <summary>Канал доставки (S16d): InApp — карточка в приложении, Sms — отправленное SMS.</summary>
    public NotificationChannel Channel { get; set; } = NotificationChannel.InApp;

    public DateTime CreatedAt { get; set; }

    public User User { get; set; } = null!;
}
