using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка таблицы «по валютам» на странице «Отчёты» (п. 10.5 ТЗ): количество и сумма
/// успешных переводов и пополнений в одной валюте.
/// </summary>
public sealed class CurrencySumRowViewModel
{
    /// <summary>Создаёт строку по сумме из reports.operations.</summary>
    public CurrencySumRowViewModel(CurrencySum sum)
    {
        ArgumentNullException.ThrowIfNull(sum);

        Currency = sum.Currency;
        TransfersCount = sum.TransfersCount;
        TransfersSumText = MoneyConverter.Format(sum.TransfersSum, sum.Currency);
        DepositsCount = sum.DepositsCount;
        DepositsSumText = MoneyConverter.Format(sum.DepositsSum, sum.Currency);
        FeesCount = sum.FeesCount;
        FeesSumText = MoneyConverter.Format(sum.FeesSum, sum.Currency);
        PaymentsCount = sum.PaymentsCount;
        PaymentsSumText = MoneyConverter.Format(sum.PaymentsSum, sum.Currency);
    }

    /// <summary>Код валюты: BYN, USD или EUR.</summary>
    public string Currency { get; }

    /// <summary>Число успешных переводов.</summary>
    public int TransfersCount { get; }

    /// <summary>Сумма переводов с валютой: «1 200,50 BYN».</summary>
    public string TransfersSumText { get; }

    /// <summary>Число пополнений.</summary>
    public int DepositsCount { get; }

    /// <summary>Сумма пополнений с валютой.</summary>
    public string DepositsSumText { get; }

    /// <summary>Число списаний платы за услуги (расширение S16b).</summary>
    public int FeesCount { get; }

    /// <summary>Сумма платы за услуги с валютой.</summary>
    public string FeesSumText { get; }

    /// <summary>Число платежей в пользу поставщиков услуг (расширение S16h).</summary>
    public int PaymentsCount { get; }

    /// <summary>Сумма платежей с валютой.</summary>
    public string PaymentsSumText { get; }
}
