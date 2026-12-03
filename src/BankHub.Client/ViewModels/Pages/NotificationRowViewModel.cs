using System.Windows;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Карточка уведомления на странице «Уведомления» (п. 10.4 ТЗ): глиф по типу, заголовок,
/// текст, дата и признак непрочитанного.
/// </summary>
public sealed class NotificationRowViewModel : ViewModelBase
{
    private bool _isRead;

    /// <summary>Создаёт карточку по данным сервера.</summary>
    public NotificationRowViewModel(NotificationDto notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        Id = notification.Id;
        Type = notification.Type;
        Title = notification.Title ?? string.Empty;
        Message = notification.Message ?? string.Empty;
        _isRead = notification.IsRead;
        CreatedText = LocalDateConverter.Format(notification.CreatedAt);
        Icon = IconOf(notification.Type);
    }

    /// <summary>Идентификатор уведомления (для notifications.markRead).</summary>
    public int Id { get; }

    /// <summary>Тип уведомления.</summary>
    public NotificationType Type { get; }

    /// <summary>Заголовок.</summary>
    public string Title { get; }

    /// <summary>Текст уведомления.</summary>
    public string Message { get; }

    /// <summary>Дата и время в локальной зоне: «02.12.2026 14:35».</summary>
    public string CreatedText { get; }

    /// <summary>Глиф из Icons.xaml, подобранный по типу уведомления.</summary>
    public string Icon { get; }

    /// <summary>Признак прочитанного уведомления (после markRead становится true).</summary>
    public bool IsRead
    {
        get => _isRead;
        private set
        {
            if (SetProperty(ref _isRead, value))
            {
                OnPropertyChanged(nameof(HasUnread));
            }
        }
    }

    /// <summary>Уведомление не прочитано: заголовок полужирный, карточка подсвечена, видна точка.</summary>
    public bool HasUnread => !_isRead;

    /// <summary>Отмечает уведомление прочитанным без запроса к серверу (после notifications.markRead).</summary>
    public void MarkRead()
    {
        IsRead = true;
    }

    // Глиф по типу уведомления (п. 10.4 ТЗ: «иконка по типу»); ключи — из Icons.xaml
    private static string IconOf(NotificationType type)
    {
        var key = type switch
        {
            NotificationType.ApplicationStatus => "IconDocument",
            NotificationType.TransferIn => "IconSend",
            NotificationType.Deposit => "IconBank",
            NotificationType.ServiceFee => "IconBank",
            _ => "IconBell"
        };

        return Application.Current?.TryFindResource(key) as string ?? string.Empty;
    }
}
