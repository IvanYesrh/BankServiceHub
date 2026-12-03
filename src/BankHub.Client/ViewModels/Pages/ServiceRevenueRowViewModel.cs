using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка таблицы «Доходы от услуг» на странице «Отчёты» (расширение S16b): сколько раз
/// списывалась ежемесячная плата за сервис за период и на какую сумму.
/// </summary>
public sealed class ServiceRevenueRowViewModel
{
    /// <summary>Создаёт строку по доходу из блока Services отчёта reports.operations.</summary>
    public ServiceRevenueRowViewModel(ServiceRevenueDto revenue)
    {
        ArgumentNullException.ThrowIfNull(revenue);

        ServiceName = revenue.ServiceName;
        ChargesCount = revenue.ChargesCount;
        TotalText = MoneyConverter.Format(revenue.Total, "BYN");
    }

    /// <summary>Название сервиса.</summary>
    public string ServiceName { get; }

    /// <summary>Сколько успешных начислений за период.</summary>
    public int ChargesCount { get; }

    /// <summary>Сумма начислений: «7,50 BYN».</summary>
    public string TotalText { get; }
}
