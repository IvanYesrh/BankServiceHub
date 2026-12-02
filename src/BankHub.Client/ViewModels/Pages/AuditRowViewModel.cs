using System.Globalization;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка журнала аудита (п. 10.6 ТЗ): время в локальной зоне, пользователь, действие, объект,
/// детали, результат для бейджа и IP-адрес.
/// </summary>
public sealed class AuditRowViewModel
{
    private const string Empty = "—";

    /// <summary>Создаёт строку по записи из audit.list.</summary>
    public AuditRowViewModel(AuditLogDto log)
    {
        ArgumentNullException.ThrowIfNull(log);
        Log = log;
        TimeText = FormatTime(log.CreatedAt);
    }

    /// <summary>Запись журнала целиком.</summary>
    public AuditLogDto Log { get; }

    /// <summary>Время события в локальной зоне с секундами.</summary>
    public string TimeText { get; }

    /// <summary>Логин пользователя; «—», если действие анонимное.</summary>
    public string UserText => TextOrEmpty(Log.UserLogin);

    /// <summary>Код действия из п. 8.7 ТЗ.</summary>
    public string ActionText => TextOrEmpty(Log.Action);

    /// <summary>Объект действия в виде «{Entity} #{EntityId}»; «—», если объект не указан.</summary>
    public string EntityText => Log.Entity switch
    {
        null or "" => Empty,
        _ => string.IsNullOrWhiteSpace(Log.EntityId) ? Log.Entity : $"{Log.Entity} #{Log.EntityId}"
    };

    /// <summary>Детали события; «—», если их нет.</summary>
    public string DetailsText => TextOrEmpty(Log.Details);

    /// <summary>Результат — для бейджа.</summary>
    public AuditResult Result => Log.Result;

    /// <summary>Результат по-русски для бейджа.</summary>
    public string ResultText => EnumRuConverter.Translate(Log.Result);

    /// <summary>IP-адрес клиента.</summary>
    public string IpText => TextOrEmpty(Log.IpAddress);

    // В журнале важны секунды, а общий LocalDateConverter их не выводит; его файл выдан ранее и не переписывается
    private static string FormatTime(DateTime value)
    {
        var local = value.Kind == DateTimeKind.Local
            ? value
            : DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime();
        return local.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
    }

    private static string TextOrEmpty(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? Empty : text;
    }
}
