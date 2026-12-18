using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог выпуска виртуальной карты (расширение S16j): клиент выбирает счёт, к которому привязывается
/// карта, и подтверждает выпуск (cards.issue). Срок действия и лимит карт заданы правилами банка.
/// </summary>
public sealed class IssueCardDialogViewModel : DialogViewModel
{
    private AccountDto? _selectedAccount;

    /// <summary>Создаёт диалог со списком счетов клиента.</summary>
    public IssueCardDialogViewModel(IReadOnlyList<AccountDto> accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        Accounts = accounts;
        _selectedAccount = accounts.Count > 0 ? accounts[0] : null;
    }

    /// <inheritdoc />
    public override string Title => "Выпуск виртуальной карты";

    /// <inheritdoc />
    public override string ConfirmText => "Выпустить";

    /// <summary>Счета клиента: карта выпускается к счёту в его валюте.</summary>
    public IReadOnlyList<AccountDto> Accounts { get; }

    /// <summary>Выбранный счёт.</summary>
    public AccountDto? SelectedAccount
    {
        get => _selectedAccount;
        set => SetProperty(ref _selectedAccount, value);
    }

    /// <summary>Выпущенная карта и её CVV; заполняется после успешного выпуска.</summary>
    public IssueCardResult? Result { get; private set; }

    /// <summary>Подсказка о правилах выпуска.</summary>
    public string RulesText =>
        $"Одна карта на счёт. Срок действия — {Constants.CardValidityYears} года, "
        + $"не больше {Constants.MaxCardsPerClient} карт у клиента.";

    /// <inheritdoc />
    public override async Task<bool> ConfirmAsync()
    {
        if (SelectedAccount is null)
        {
            ServerError = "Выберите счёт для карты";
            return false;
        }

        Result = await AppState.Api.CardsIssueAsync(new IssueCardRequest { AccountId = SelectedAccount.Id });
        return true;
    }
}
