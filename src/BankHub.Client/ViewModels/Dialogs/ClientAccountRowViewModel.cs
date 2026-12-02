using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Строка таблицы «Счета» в карточке клиента (п. 10.5 ТЗ): номер, валюта, баланс, лимит и расход
/// за сегодня, плюс счёт целиком — его передают в диалоги пополнения и лимита.
/// </summary>
public sealed class ClientAccountRowViewModel
{
    /// <summary>Создаёт строку по счёту из clients.get.</summary>
    public ClientAccountRowViewModel(AccountDto account)
    {
        ArgumentNullException.ThrowIfNull(account);
        Account = account;
    }

    /// <summary>Счёт целиком (параметр команд «Пополнить» и «Лимит»).</summary>
    public AccountDto Account { get; }

    /// <summary>Номер счёта группами по 4 символа.</summary>
    public string NumberText => AccountNumberFormatter.Format(Account.Number);

    /// <summary>Валюта счёта.</summary>
    public string CurrencyText => Account.Currency;

    /// <summary>Баланс: «1 234,50 BYN».</summary>
    public string BalanceText => MoneyConverter.Format(Account.Balance, Account.Currency);

    /// <summary>Суточный лимит: «5 000,00 BYN».</summary>
    public string LimitText => MoneyConverter.Format(Account.DailyLimit, Account.Currency);

    /// <summary>Израсходовано за сегодня: «0,00 BYN».</summary>
    public string SpentText => $"потрачено сегодня: {MoneyConverter.Format(Account.SpentToday, Account.Currency)}";
}
