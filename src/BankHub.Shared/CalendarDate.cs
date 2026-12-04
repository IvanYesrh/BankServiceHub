namespace BankHub.Shared;

/// <summary>
/// Календарная дата без часового пояса для полей «С» и «По» в запросах периодов.
/// </summary>
/// <remarks>
/// DatePicker и <see cref="DateTime.Today"/> дают дату с Kind = Local. Сериализатор переводит Local в UTC,
/// поэтому 03.12 00:00 (UTC+3) уходит как 02.12 21:00Z, и сервер считает периодом предыдущий день.
/// Дата периода — это именно календарная дата, поэтому перед отправкой она приводится к Unspecified:
/// сервер читает её как дату без сдвига.
/// </remarks>
public static class CalendarDate
{
    /// <summary>Приводит дату к календарной (без времени и без часового пояса).</summary>
    public static DateTime Normalize(DateTime value)
    {
        return DateTime.SpecifyKind(value.Date, DateTimeKind.Unspecified);
    }

    /// <summary>Сегодняшняя календарная дата клиента.</summary>
    public static DateTime Today => Normalize(DateTime.Today);

    /// <summary>Календарная дата N дней назад.</summary>
    public static DateTime DaysAgo(int days)
    {
        return Normalize(DateTime.Today.AddDays(-days));
    }
}
