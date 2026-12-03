namespace BankHub.Shared.Dto;

/// <summary>Уведомление пользователю.</summary>
public class NotificationDto
{
    public int Id { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Канал доставки (S16d): InApp — карточка в приложении, Sms — запись «СМС-центра».</summary>
    public NotificationChannel Channel { get; set; } = NotificationChannel.InApp;

    /// <summary>Телефон получателя; заполняется только для SMS-сообщений (S16d).</summary>
    public string? Phone { get; set; }
}

/// <summary>Запрос списка уведомлений.</summary>
public class NotificationsQuery : PageRequest
{
    public bool OnlyUnread { get; set; }

    /// <summary>
    /// Канал доставки (S16d): не задан — уведомления в приложении (InApp), Sms — журнал «СМС-центра».
    /// </summary>
    public NotificationChannel? Channel { get; set; }
}

/// <summary>Данные push-события session.terminated.</summary>
public class SessionTerminatedEvent
{
    public string Reason { get; set; } = string.Empty;
}

/// <summary>Данные push-события balance.changed.</summary>
public class BalanceChangedEvent
{
    public int AccountId { get; set; }
    public decimal Balance { get; set; }
}

/// <summary>Данные push-события application.changed.</summary>
public class ApplicationChangedEvent
{
    public int ApplicationId { get; set; }
    public ApplicationStatus Status { get; set; }
}
