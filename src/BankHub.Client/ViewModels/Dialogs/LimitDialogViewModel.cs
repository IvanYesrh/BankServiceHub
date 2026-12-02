using System.Globalization;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог изменения суточного лимита счёта (п. 8.5 и 10.5 ТЗ): новый лимит и вызов accounts.setLimit.
/// Открывается из карточки клиента (S10b).
/// </summary>
public sealed class LimitDialogViewModel : DialogViewModel
{
    private readonly AccountDto _account;
    private string _limitText;
    private string? _limitError;

    /// <summary>Создаёт диалог для выбранного счёта; в поле подставляется текущий лимит.</summary>
    public LimitDialogViewModel(AccountDto account)
    {
        ArgumentNullException.ThrowIfNull(account);
        _account = account;
        AccountText = $"{AccountNumberFormatter.Format(account.Number)} · {account.Currency}";
        CurrentLimitText = $"Текущий лимит: {MoneyConverter.Format(account.DailyLimit, account.Currency)}"
                           + $" · потрачено сегодня: {MoneyConverter.Format(account.SpentToday, account.Currency)}";
        LimitRangeText = $"От 1 до {MoneyConverter.Format(Constants.MaxDailyLimit, account.Currency)}";
        _limitText = account.DailyLimit.ToString("0.##", CultureInfo.GetCultureInfo("ru-RU"));
    }

    /// <inheritdoc />
    public override string Title => "Суточный лимит";

    /// <inheritdoc />
    public override string ConfirmText => "Сохранить";

    /// <summary>Номер и валюта счёта одной строкой.</summary>
    public string AccountText { get; }

    /// <summary>Текущий лимит и расход за сегодня.</summary>
    public string CurrentLimitText { get; }

    /// <summary>Допустимый диапазон лимита (подсказка под полем).</summary>
    public string LimitRangeText { get; }

    /// <summary>Валюта счёта — суффикс поля «Новый лимит».</summary>
    public string CurrencyText => _account.Currency;

    /// <summary>Новый лимит строкой: разбор и проверка при нажатии «Сохранить».</summary>
    public string LimitText
    {
        get => _limitText;
        set => SetProperty(ref _limitText, value ?? string.Empty);
    }

    /// <summary>Ошибка под полем «Новый лимит».</summary>
    public string? LimitError
    {
        get => _limitError;
        private set
        {
            if (SetProperty(ref _limitError, value))
            {
                OnPropertyChanged(nameof(HasLimitError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем «Новый лимит».</summary>
    public bool HasLimitError => !string.IsNullOrEmpty(_limitError);

    /// <summary>
    /// Проверяет лимит по тем же правилам, что сервер (от 1 до Constants.MaxDailyLimit, не больше
    /// двух знаков после запятой), и вызывает accounts.setLimit.
    /// </summary>
    public override async Task<bool> ConfirmAsync()
    {
        var parsed = MoneyConverter.Instance.ConvertBack(_limitText, typeof(decimal), null, CultureInfo.InvariantCulture);
        if (parsed is not decimal limit)
        {
            LimitError = "Введите лимит";
            return false;
        }

        if (limit < 1m || limit > Constants.MaxDailyLimit || decimal.Round(limit, 2) != limit)
        {
            LimitError = $"Лимит: от 1 до {Constants.MaxDailyLimit:N0}";
            return false;
        }

        LimitError = null;
        await AppState.Api.AccountsSetLimitAsync(new SetLimitRequest
        {
            AccountId = _account.Id,
            DailyLimit = limit
        });
        return true;
    }
}
