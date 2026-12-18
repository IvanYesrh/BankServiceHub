using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using BankHub.Shared;

namespace BankHub.Client.Infrastructure;

/// <summary>Общие помощники конвертеров.</summary>
internal static class ConverterHelper
{
    /// <summary>Параметр "invert" переворачивает результат конвертера видимости.</summary>
    public static bool IsInverse(object? parameter)
    {
        return parameter is string text && text.Equals("invert", StringComparison.OrdinalIgnoreCase);
    }

    public static Visibility ToVisibility(bool visible, object? parameter)
    {
        return visible != IsInverse(parameter) ? Visibility.Visible : Visibility.Collapsed;
    }
}

/// <summary>true — Visible, иначе Collapsed; параметр "invert" переворачивает результат.</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public static readonly BoolToVisibilityConverter Instance = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return ConverterHelper.ToVisibility(value is true, parameter);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return (value is Visibility.Visible) != ConverterHelper.IsInverse(parameter);
    }
}

/// <summary>Логическое отрицание (null считается false).</summary>
public sealed class InverseBoolConverter : IValueConverter
{
    public static readonly InverseBoolConverter Instance = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is not true;
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is not true;
    }
}

/// <summary>null — Collapsed, иначе Visible; параметр "invert" переворачивает результат.</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public static readonly NullToVisibilityConverter Instance = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return ConverterHelper.ToVisibility(value is not null, parameter);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}

/// <summary>Пустая строка или null — Collapsed, иначе Visible; параметр "invert" переворачивает результат.</summary>
public sealed class StringEmptyToVisibilityConverter : IValueConverter
{
    public static readonly StringEmptyToVisibilityConverter Instance = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return ConverterHelper.ToVisibility(value is string { Length: > 0 }, parameter);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}

/// <summary>Сумма в формате «1 234,50» (ru-RU); строковый параметр добавляется как валюта: «1 234,50 BYN».</summary>
public sealed class MoneyConverter : IValueConverter
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public static readonly MoneyConverter Instance = new();

    /// <summary>Форматирует сумму; currency необязателен.</summary>
    public static string Format(decimal amount, string? currency = null)
    {
        var text = amount.ToString("N2", Ru);
        return string.IsNullOrEmpty(currency) ? text : $"{text} {currency}";
    }

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        decimal? amount = value switch
        {
            decimal m => m,
            double d => (decimal)d,
            int i => i,
            long l => l,
            _ => null
        };
        return amount is null ? string.Empty : Format(amount.Value, parameter as string);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string text)
        {
            return Binding.DoNothing;
        }

        // Разделитель групп в ru-RU — неразрывный пробел, поэтому убираем любые пробельные символы
        var compact = new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray()).Replace('.', ',');
        var styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        return decimal.TryParse(compact, styles, Ru, out var amount) ? amount : Binding.DoNothing;
    }
}

/// <summary>Дата UTC в локальном времени: «dd.MM.yyyy HH:mm»; параметр "d" — только дата.</summary>
public sealed class LocalDateConverter : IValueConverter
{
    public static readonly LocalDateConverter Instance = new();

    /// <summary>Форматирует дату; Unspecified считается UTC (как в сериализаторе).</summary>
    public static string Format(DateTime value, bool dateOnly = false)
    {
        var local = value.Kind == DateTimeKind.Local
            ? value
            : DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime();
        return local.ToString(dateOnly ? "dd.MM.yyyy" : "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var dateOnly = parameter is string text && text.Equals("d", StringComparison.OrdinalIgnoreCase);
        return value is DateTime date ? Format(date, dateOnly) : string.Empty;
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}

/// <summary>Русские названия перечислений (п. 10.1 ТЗ); неизвестное значение — имя элемента.</summary>
public sealed class EnumRuConverter : IValueConverter
{
    public static readonly EnumRuConverter Instance = new();

    /// <summary>Возвращает русское название значения перечисления.</summary>
    public static string Translate(object? value)
    {
        return value switch
        {
            null => string.Empty,
            ApplicationStatus.New => "Новая",
            ApplicationStatus.InReview => "На рассмотрении",
            ApplicationStatus.Approved => "Одобрена",
            ApplicationStatus.Rejected => "Отклонена",
            ApplicationStatus.Cancelled => "Отозвана",
            ApplicationType.ConnectService => "Подключение сервиса",
            ApplicationType.OpenAccount => "Открытие счёта",
            NotificationChannel.InApp => "В приложении",
            NotificationChannel.Sms => "SMS",
            TransactionType.Transfer => "Перевод",
            TransactionType.Deposit => "Пополнение",
            TransactionType.ServiceFee => "Плата за услугу",
            TransactionType.Commission => "Комиссия",
            TransactionType.Payment => "Платёж",
            TransactionStatus.Success => "Успешно",
            TransactionStatus.Rejected => "Отклонена",
            UserStatus.Active => "Активен",
            UserStatus.Blocked => "Заблокирован",
            ClientStatus.Pending => "На проверке",
            ClientStatus.Verified => "Проверен",
            ClientStatus.Rejected => "Проверка отклонена",
            ClientServiceStatus.Active => "Подключена",
            ClientServiceStatus.Suspended => "Приостановлена",
            ClientServiceStatus.Disconnected => "Отключена",
            CardStatus.Active => "Действует",
            CardStatus.Blocked => "Заблокирована",
            CardStatus.Expired => "Истекла",
            Role.Customer => "Клиент",
            Role.Operator => "Оператор",
            Role.Administrator => "Администратор",
            AuditResult.Success => "Успешно",
            AuditResult.Failure => "Ошибка",
            _ => value.ToString() ?? string.Empty
        };
    }

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Translate(value);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}

/// <summary>Цвета бейджей по статусу (п. 10.1): берутся из ресурсов приложения.</summary>
internal static class StatusPalette
{
    private enum Tone { Blue, Yellow, Green, Red, Gray }

    public static Brush Background(object? status)
    {
        return Lookup(ToneOf(status) switch
        {
            Tone.Blue => "PrimaryLightBrush",
            Tone.Yellow => "WarningBgBrush",
            Tone.Green => "SuccessBgBrush",
            Tone.Red => "DangerBgBrush",
            _ => "MutedBgBrush"
        });
    }

    public static Brush Foreground(object? status)
    {
        return Lookup(ToneOf(status) switch
        {
            Tone.Blue => "PrimaryDarkBrush",
            Tone.Yellow => "WarningBrush",
            Tone.Green => "SuccessBrush",
            Tone.Red => "DangerBrush",
            _ => "MutedBrush"
        });
    }

    private static Tone ToneOf(object? status)
    {
        return status switch
        {
            ApplicationStatus.New => Tone.Blue,
            ClientStatus.Pending => Tone.Yellow,
            ClientStatus.Verified => Tone.Green,
            ClientStatus.Rejected => Tone.Red,
            ApplicationStatus.InReview or ClientServiceStatus.Suspended => Tone.Yellow,
            ApplicationStatus.Approved or TransactionStatus.Success or UserStatus.Active
                or ClientServiceStatus.Active or AuditResult.Success => Tone.Green,
            ApplicationStatus.Rejected or TransactionStatus.Rejected or UserStatus.Blocked
                or AuditResult.Failure => Tone.Red,
            // Отозванная клиентом заявка — не ошибка, поэтому нейтральный серый (S17)
            ApplicationStatus.Cancelled => Tone.Gray,
            _ => Tone.Gray
        };
    }

    private static Brush Lookup(string key)
    {
        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Transparent;
    }
}

/// <summary>Фон бейджа по статусу (заявка, операция, пользователь, подключение, результат аудита).</summary>
public sealed class StatusBackgroundConverter : IValueConverter
{
    public static readonly StatusBackgroundConverter Instance = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return StatusPalette.Background(value);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}

/// <summary>Цвет текста бейджа по статусу.</summary>
public sealed class StatusForegroundConverter : IValueConverter
{
    public static readonly StatusForegroundConverter Instance = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return StatusPalette.Foreground(value);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}

/// <summary>Номер счёта группами по 4 символа через пробел.</summary>
public sealed class AccountNumberFormatter : IValueConverter
{
    public static readonly AccountNumberFormatter Instance = new();

    /// <summary>Форматирует номер: «BY11 BSHB 1000 0000 0000 0001».</summary>
    public static string Format(string? number)
    {
        if (string.IsNullOrWhiteSpace(number))
        {
            return string.Empty;
        }

        var compact = number.Replace(" ", string.Empty);
        var builder = new StringBuilder(compact.Length + (compact.Length / 4));
        for (var i = 0; i < compact.Length; i++)
        {
            if (i > 0 && i % 4 == 0)
            {
                builder.Append(' ');
            }

            builder.Append(compact[i]);
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Format(value as string);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is string text ? text.Replace(" ", string.Empty) : Binding.DoNothing;
    }
}

/// <summary>Инициалы для аватара: первые буквы фамилии и имени («Иванов Иван Иванович» → «ИИ»).</summary>
public sealed class InitialsConverter : IValueConverter
{
    public static readonly InitialsConverter Instance = new();

    /// <summary>Возвращает до двух заглавных букв; для пустого имени — пустую строку.</summary>
    public static string Initials(string? fullName)
    {
        var words = (fullName ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(words.Take(2).Select(w => char.ToUpper(w[0], CultureInfo.CurrentCulture)));
    }

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Initials(value as string);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
