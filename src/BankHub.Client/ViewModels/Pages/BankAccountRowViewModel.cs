using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Карточка счёта банка на странице «Счёт банка» (расширение S18): номер, валюта, остаток и состояние.
/// Отрицательный остаток — овердрафт: он показывается отдельно, потому что означает, что банк выдал
/// клиентам больше, чем имел собственных средств.
/// </summary>
public sealed class BankAccountRowViewModel : ViewModelBase
{
    private bool _isSelected;

    /// <summary>Создаёт карточку по счёту из bank.accounts.</summary>
    public BankAccountRowViewModel(BankAccountDto item)
    {
        ArgumentNullException.ThrowIfNull(item);
        Item = item;
    }

    /// <summary>Счёт с сервера.</summary>
    public BankAccountDto Item { get; }

    /// <summary>Идентификатор счёта (для bank.transactions).</summary>
    public int Id => Item.Id;

    /// <summary>Номер счёта группами по 4 символа.</summary>
    public string NumberText => AccountNumberFormatter.Format(Item.Number);

    /// <summary>Валюта счёта.</summary>
    public string Currency => Item.Currency;

    /// <summary>Остаток счёта банка.</summary>
    public string BalanceText => MoneyConverter.Format(Item.Balance, Item.Currency);

    /// <summary>Остаток отрицательный: банк пользуется овердрафтом.</summary>
    public bool IsOverdraft => Item.Balance < 0m;

    /// <summary>Состояние счёта словами.</summary>
    public string StateText => IsOverdraft ? "Овердрафт" : "Собственные средства";

    /// <summary>Дата открытия счёта.</summary>
    public string OpenedText => $"Открыт {LocalDateConverter.Format(Item.OpenedAt, dateOnly: true)}";

    /// <summary>По этому счёту показаны операции в таблице ниже.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
