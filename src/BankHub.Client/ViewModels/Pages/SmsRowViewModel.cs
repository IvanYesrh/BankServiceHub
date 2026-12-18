using System.Windows;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка журнала «СМС-центра» (расширение S16d): дата, номер получателя, событие,
/// текст сообщения и статус доставки. Данные приходят из notifications.list с каналом Sms.
/// </summary>
public sealed class SmsRowViewModel
{
    /// <summary>Создаёт строку журнала по записи сервера.</summary>
    public SmsRowViewModel(NotificationDto notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        Id = notification.Id;
        Phone = string.IsNullOrWhiteSpace(notification.Phone) ? "—" : notification.Phone!;
        EventText = EventOf(notification.Type);
        Message = notification.Message ?? string.Empty;
        CreatedText = LocalDateConverter.Format(notification.CreatedAt);
        Icon = IconOf(notification.Type);
    }

    /// <summary>Идентификатор записи в БД (для сопоставления с уведомлением в приложении).</summary>
    public int Id { get; }

    /// <summary>Номер телефона получателя из профиля клиента.</summary>
    public string Phone { get; }

    /// <summary>Событие, о котором сообщила SMS: «Входящий перевод», «Пополнение», «Плата за услугу».</summary>
    public string EventText { get; }

    /// <summary>Текст отправленного сообщения (до 160 символов).</summary>
    public string Message { get; }

    /// <summary>Дата и время отправки в локальной зоне: «02.12.2026 14:35».</summary>
    public string CreatedText { get; }

    /// <summary>Статус доставки: в демо-режиме доставка считается мгновенной.</summary>
    public string StatusText => "Доставлено";

    /// <summary>Глиф из Icons.xaml, подобранный по типу события.</summary>
    public string Icon { get; }

    // Название события для журнала: SMS отправляется только по движениям по счёту (S16d)
    private static string EventOf(NotificationType type)
    {
        return type switch
        {
            NotificationType.TransferIn => "Входящий перевод",
            NotificationType.Deposit => "Пополнение счёта",
            NotificationType.ServiceFee => "Плата за услугу",
            NotificationType.Otp => "Код подтверждения",
            NotificationType.Payment => "Платёж",
            NotificationType.Card => "Карта",
            NotificationType.CardSecurityCode => "CVV карты",
            _ => "Сообщение банка"
        };
    }

    // Глиф по типу события; ключи — из Icons.xaml
    private static string IconOf(NotificationType type)
    {
        var key = type switch
        {
            NotificationType.TransferIn => "IconSend",
            NotificationType.Deposit => "IconBank",
            NotificationType.ServiceFee => "IconBank",
            NotificationType.Otp => "IconLock",
            NotificationType.Payment => "IconSend",
            NotificationType.Card => "IconCard",
            NotificationType.CardSecurityCode => "IconCard",
            _ => "IconMail"
        };

        return Application.Current?.TryFindResource(key) as string ?? string.Empty;
    }
}
