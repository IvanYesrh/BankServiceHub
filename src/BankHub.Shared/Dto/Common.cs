namespace BankHub.Shared.Dto;

/// <summary>Базовый запрос со списком и постраничной выдачей.</summary>
public class PageRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = Constants.DefaultPageSize;

    /// <summary>Приводит номер страницы к значению не меньше 1, а размер страницы к диапазону 1…MaxPageSize.</summary>
    public void Normalize()
    {
        if (Page < 1)
        {
            Page = 1;
        }

        if (PageSize < 1)
        {
            PageSize = Constants.DefaultPageSize;
        }
        else if (PageSize > Constants.MaxPageSize)
        {
            PageSize = Constants.MaxPageSize;
        }
    }
}

/// <summary>Страница результатов списка.</summary>
public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
}

/// <summary>Запрос с идентификатором объекта.</summary>
public class IdRequest
{
    public int Id { get; set; }
}

/// <summary>
/// Результат sys.ping: время сервера (UTC) и правила комиссии за перевод (расширение S16c).
/// Правила передаются клиенту, чтобы сумму комиссии можно было показать до отправки перевода;
/// расчёт на клиенте и на сервере идёт одним и тем же CommissionCalculator.
/// </summary>
public class PingResult
{
    public DateTime Time { get; set; }

    /// <summary>Ставка комиссии в процентах от суммы перевода (0 — комиссия не берётся).</summary>
    public decimal CommissionPercent { get; set; }

    /// <summary>Минимальная комиссия в валюте перевода.</summary>
    public decimal CommissionMin { get; set; }

    /// <summary>Максимальная комиссия в валюте перевода.</summary>
    public decimal CommissionMax { get; set; }

    /// <summary>
    /// Порог суммы операции в BYN, от которого требуется одноразовый код (расширение S16f);
    /// с расширения S18 порог 0 означает, что код нужен для любой суммы.
    /// </summary>
    public decimal OtpThreshold { get; set; }

    /// <summary>
    /// Порог для счетов в иностранной валюте (USD, EUR): в BYN и в валюте пороги разные,
    /// чтобы 1000 USD не подтверждались так же, как 1000 BYN (расширение S17); 0 — код для любой суммы.
    /// </summary>
    public decimal OtpForeignThreshold { get; set; }

    /// <summary>Порог подтверждения для валюты счёта; 0 — подтверждается любая сумма.</summary>
    public decimal ThresholdFor(string currency)
    {
        return string.Equals(currency, "BYN", StringComparison.OrdinalIgnoreCase)
            ? OtpThreshold
            : OtpForeignThreshold;
    }

    /// <summary>Нужен ли код подтверждения для суммы в указанной валюте (расширение S18).</summary>
    public bool RequiresCode(decimal amount, string currency)
    {
        var threshold = ThresholdFor(currency);
        return threshold <= 0m || amount >= threshold;
    }
}
