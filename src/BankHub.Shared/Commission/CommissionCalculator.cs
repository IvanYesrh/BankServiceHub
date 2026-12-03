using System.Globalization;

namespace BankHub.Shared;

/// <summary>
/// Расчёт комиссии банка за перевод другому клиенту (расширение S16c). Один и тот же расчёт
/// выполняют сервер (списание) и клиент (предупреждение с суммой до отправки), поэтому формула
/// живёт в Shared: процент от суммы с нижней и верхней границей.
/// </summary>
public static class CommissionCalculator
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    /// <summary>
    /// Комиссия за перевод: percent % от amount, но не меньше min и не больше max.
    /// Границы заданы в валюте перевода (курсовых пересчётов в учебной системе нет).
    /// Нулевая ставка, нулевая сумма перевода или нулевые границы означают «без комиссии».
    /// </summary>
    public static decimal Calculate(decimal amount, decimal percent, decimal min, decimal max)
    {
        if (amount <= 0m || percent <= 0m)
        {
            return 0m;
        }

        var commission = Math.Round(amount * percent / 100m, 2, MidpointRounding.AwayFromZero);
        if (min > 0m && commission < min)
        {
            commission = min;
        }

        if (max > 0m && commission > max)
        {
            commission = max;
        }

        return commission;
    }

    /// <summary>Итог к списанию со счёта отправителя: сумма перевода и комиссия.</summary>
    public static decimal TotalDebit(decimal amount, decimal commission)
    {
        return amount + commission;
    }

    /// <summary>Описание правила для пользователя: «1 % от суммы, но не менее 0,50 и не более 50,00».</summary>
    public static string Describe(decimal percent, decimal min, decimal max)
    {
        if (percent <= 0m)
        {
            return "Комиссия за перевод не взимается";
        }

        var rate = percent.ToString("0.##", Ru);
        var text = $"Комиссия {rate} % от суммы";
        if (min > 0m && max > 0m)
        {
            return $"{text}, но не менее {min.ToString("0.00", Ru)} и не более {max.ToString("0.00", Ru)}";
        }

        if (min > 0m)
        {
            return $"{text}, но не менее {min.ToString("0.00", Ru)}";
        }

        return max > 0m ? $"{text}, но не более {max.ToString("0.00", Ru)}" : text;
    }
}
