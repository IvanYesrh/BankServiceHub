using System.Text.RegularExpressions;

namespace BankHub.Shared.Validation;

/// <summary>Валидаторы полей. Возвращают текст ошибки или null, если значение корректно. Используются клиентом и сервером.</summary>
public static class Validators
{
    private static readonly Regex LoginRegex = new(@"^[a-zA-Z0-9_]{4,20}\z", RegexOptions.CultureInvariant);
    private static readonly Regex PassportRegex = new(@"^[A-Z]{2}[0-9]{7}\z", RegexOptions.CultureInvariant);
    private static readonly Regex PhoneRegex = new(@"^\+375(25|29|33|44)[0-9]{7}\z", RegexOptions.CultureInvariant);
    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+\z", RegexOptions.CultureInvariant);
    private static readonly Regex AccountNumberRegex = new(@"^BY[0-9]{2}BSHB[0-9]{16}\z", RegexOptions.CultureInvariant);

    /// <summary>Логин: 4–20 символов, латиница, цифры, подчёркивание.</summary>
    public static string? Login(string? value)
    {
        return value is not null && LoginRegex.IsMatch(value)
            ? null
            : "Логин: 4–20 символов, латиница, цифры, _";
    }

    /// <summary>Пароль: 8–64 символа, есть буква и цифра.</summary>
    public static string? Password(string? value)
    {
        var valid = value is not null
            && value.Length is >= 8 and <= 64
            && value.Any(char.IsLetter)
            && value.Any(char.IsDigit);
        return valid ? null : "Пароль: минимум 8 символов, буква и цифра";
    }

    /// <summary>ФИО: 5–100 символов, минимум два слова, без цифр.</summary>
    public static string? FullName(string? value)
    {
        var text = value?.Trim() ?? string.Empty;
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var valid = text.Length is >= 5 and <= 100
            && words.Length >= 2
            && !text.Any(char.IsDigit);
        return valid ? null : "Введите ФИО полностью";
    }

    /// <summary>Дата рождения: возраст не менее 18 лет, дата не в будущем.</summary>
    public static string? BirthDate(DateTime value)
    {
        var birth = value.Date;
        var today = DateTime.Today;
        var valid = birth.Year >= 1900 && birth <= today.AddYears(-18);
        return valid ? null : "Регистрация доступна с 18 лет";
    }

    /// <summary>Паспорт: две заглавные латинские буквы и семь цифр.</summary>
    public static string? Passport(string? value)
    {
        return value is not null && PassportRegex.IsMatch(value)
            ? null
            : "Паспорт: 2 заглавные латинские буквы и 7 цифр";
    }

    /// <summary>Телефон в формате +375XXXXXXXXX (коды 25, 29, 33, 44).</summary>
    public static string? Phone(string? value)
    {
        return value is not null && PhoneRegex.IsMatch(value)
            ? null
            : "Телефон в формате +375XXXXXXXXX";
    }

    /// <summary>Email: простая проверка формата, не длиннее 100 символов.</summary>
    public static string? Email(string? value)
    {
        return value is not null && value.Length <= 100 && EmailRegex.IsMatch(value)
            ? null
            : "Некорректный email";
    }

    /// <summary>Адрес: необязателен, не длиннее 200 символов.</summary>
    public static string? Address(string? value)
    {
        return value is null || value.Length <= 200
            ? null
            : "Адрес не длиннее 200 символов";
    }

    /// <summary>Сумма: больше нуля, не более двух знаков после запятой, не больше Constants.MaxTransferAmount.</summary>
    public static string? Amount(decimal value)
    {
        var valid = value > 0
            && value <= Constants.MaxTransferAmount
            && decimal.Round(value, 2) == value;
        return valid ? null : "Некорректная сумма";
    }

    /// <summary>Назначение платежа: необязательно, не длиннее 140 символов.</summary>
    public static string? Purpose(string? value)
    {
        return value is null || value.Length <= 140
            ? null
            : "Назначение не длиннее 140 символов";
    }

    /// <summary>Комментарий: необязателен, не длиннее 300 символов.</summary>
    public static string? Comment(string? value)
    {
        return value is null || value.Length <= 300
            ? null
            : "Комментарий не длиннее 300 символов";
    }

    /// <summary>Причина: не менее 5 символов после удаления пробелов по краям.</summary>
    public static string? Reason(string? value)
    {
        return value is not null && value.Trim().Length >= 5
            ? null
            : "Укажите причину (не менее 5 символов)";
    }

    /// <summary>Название сервиса: 3–80 символов.</summary>
    public static string? ServiceName(string? value)
    {
        return value is not null && value.Trim().Length is >= 3 and <= 80
            ? null
            : "Название: 3–80 символов";
    }

    /// <summary>Описание сервиса: 10–500 символов.</summary>
    public static string? ServiceDescription(string? value)
    {
        return value is not null && value.Trim().Length is >= 10 and <= 500
            ? null
            : "Описание: 10–500 символов";
    }

    /// <summary>Ежемесячная плата: от 0 до 1000, не более двух знаков после запятой.</summary>
    public static string? MonthlyFee(decimal value)
    {
        var valid = value is >= 0m and <= 1000m && decimal.Round(value, 2) == value;
        return valid ? null : "Плата: от 0 до 1000";
    }

    /// <summary>Номер счёта: BY, две цифры, BSHB, шестнадцать цифр.</summary>
    public static string? AccountNumber(string? value)
    {
        return value is not null && AccountNumberRegex.IsMatch(value)
            ? null
            : "Некорректный номер счёта";
    }

    /// <summary>
    /// Лицевой счёт у поставщика услуг (расширение S16h): 1–30 символов — буквы, цифры, пробел,
    /// дефис, плюс, точка и косая черта (в лицевых счетах встречаются номера договоров и телефонов).
    /// </summary>
    public static string? PayerAccount(string? value)
    {
        if (value is null)
        {
            return "Укажите лицевой счёт";
        }

        var trimmed = value.Trim();
        return trimmed.Length is >= 1 and <= Constants.PayerAccountMaxLength
               && trimmed.All(ch => char.IsLetterOrDigit(ch) || ch is '-' or ' ' or '+' or '.' or '/')
            ? null
            : $"Лицевой счёт: до {Constants.PayerAccountMaxLength} символов, буквы, цифры, пробел, дефис, плюс, точка или косая черта";
    }

    /// <summary>Валюта: одна из Constants.Currencies.</summary>
    public static string? Currency(string? value)
    {
        return value is not null && Constants.Currencies.Contains(value)
            ? null
            : "Недопустимая валюта";
    }
}
