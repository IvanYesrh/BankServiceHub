using System.Globalization;
using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог пополнения счёта оператором (п. 8.5 и 10.5 ТЗ): сумма, примечание и вызов accounts.deposit.
/// Открывается из карточки клиента (S10b).
/// </summary>
public sealed class DepositDialogViewModel : DialogViewModel
{
    private readonly AccountDto _account;
    private string _amountText = string.Empty;
    private string _note = string.Empty;
    private string? _amountError;
    private string? _noteError;

    /// <summary>Создаёт диалог для выбранного счёта клиента.</summary>
    public DepositDialogViewModel(AccountDto account)
    {
        ArgumentNullException.ThrowIfNull(account);
        _account = account;
        AccountText = $"{AccountNumberFormatter.Format(account.Number)} · {account.Currency}";
        BalanceText = $"Текущий баланс: {MoneyConverter.Format(account.Balance, account.Currency)}";
    }

    /// <inheritdoc />
    public override string Title => "Пополнение счёта";

    /// <inheritdoc />
    public override string ConfirmText => "Пополнить";

    /// <summary>Номер и валюта счёта одной строкой.</summary>
    public string AccountText { get; }

    /// <summary>Текущий баланс счёта.</summary>
    public string BalanceText { get; }

    /// <summary>Валюта счёта — суффикс поля «Сумма».</summary>
    public string CurrencyText => _account.Currency;

    /// <summary>Введённая сумма строкой: разбор и проверка при нажатии «Пополнить».</summary>
    public string AmountText
    {
        get => _amountText;
        set => SetProperty(ref _amountText, value ?? string.Empty);
    }

    /// <summary>Примечание к пополнению (необязательно, до 140 символов).</summary>
    public string Note
    {
        get => _note;
        set => SetProperty(ref _note, value ?? string.Empty);
    }

    /// <summary>Ошибка под полем «Сумма».</summary>
    public string? AmountError
    {
        get => _amountError;
        private set
        {
            if (SetProperty(ref _amountError, value))
            {
                OnPropertyChanged(nameof(HasAmountError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем «Сумма».</summary>
    public bool HasAmountError => !string.IsNullOrEmpty(_amountError);

    /// <summary>Ошибка под полем «Примечание».</summary>
    public string? NoteError
    {
        get => _noteError;
        private set
        {
            if (SetProperty(ref _noteError, value))
            {
                OnPropertyChanged(nameof(HasNoteError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем «Примечание».</summary>
    public bool HasNoteError => !string.IsNullOrEmpty(_noteError);

    /// <summary>
    /// Проверяет сумму и примечание теми же Validators, что сервер, и вызывает accounts.deposit.
    /// Ошибку сервера в плашку окна переводит DialogHostViewModel.
    /// </summary>
    public override async Task<bool> ConfirmAsync()
    {
        var parsed = MoneyConverter.Instance.ConvertBack(_amountText, typeof(decimal), null, CultureInfo.InvariantCulture);
        if (parsed is not decimal amount)
        {
            AmountError = "Введите сумму";
            return false;
        }

        if (Validators.Amount(amount) is { } amountError)
        {
            AmountError = amountError;
            return false;
        }

        var note = string.IsNullOrWhiteSpace(_note) ? null : _note.Trim();
        if (Validators.Purpose(note) is { } noteError)
        {
            NoteError = noteError;
            return false;
        }

        AmountError = null;
        NoteError = null;
        await AppState.Api.AccountsDepositAsync(new DepositRequest
        {
            AccountId = _account.Id,
            Amount = amount,
            Note = note
        });
        return true;
    }
}
