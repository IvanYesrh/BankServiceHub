using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Перевод» (п. 8.3 и 10.4 ТЗ): перевод между своими счетами и другому клиенту,
/// подтверждение, панель успеха. Поля ввода и их ошибки — в части 2, отправка — в части 3.
/// </summary>
public sealed partial class TransferViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Перевод";

    private readonly AsyncRelayCommand _executeCommand;
    private readonly RelayCommand _newTransferCommand;
    private readonly RelayCommand _openHistoryCommand;

    private AccountDto? _selectedAccount;
    private AccountDto? _selectedTargetAccount;
    private bool _isOwnTransfer = true;
    private bool _isCompleted;
    private string _completedAmountText = string.Empty;
    private string _completedRecipientText = string.Empty;
    private string _completedBalanceText = string.Empty;

    /// <summary>Создаёт страницу перевода; счета загружаются при открытии.</summary>
    public TransferViewModel()
    {
        Accounts = [];
        TargetAccounts = [];
        _executeCommand = new AsyncRelayCommand(_ => ExecuteAsync());
        _newTransferCommand = new RelayCommand(_ => ResetForm());
        _openHistoryCommand = new RelayCommand(_ => OpenHistory());
    }

    /// <summary>Заголовок страницы в шапке окна.</summary>
    public override string Title => MenuTitle;

    /// <summary>Счета клиента (источник перевода).</summary>
    public ObservableCollection<AccountDto> Accounts { get; }

    /// <summary>Свои счета той же валюты без счёта-источника (для перевода между своими).</summary>
    public ObservableCollection<AccountDto> TargetAccounts { get; }

    /// <summary>Счёт-источник.</summary>
    public AccountDto? SelectedAccount
    {
        get => _selectedAccount;
        set
        {
            if (!SetProperty(ref _selectedAccount, value))
            {
                return;
            }

            RefreshTargets();
            NotifyAccountFields();
        }
    }

    /// <summary>Счёт получателя при переводе между своими счетами.</summary>
    public AccountDto? SelectedTargetAccount
    {
        get => _selectedTargetAccount;
        set => SetProperty(ref _selectedTargetAccount, value);
    }

    /// <summary>Вкладка «Между своими счетами» (иначе — «Другому клиенту»).</summary>
    public bool IsOwnTransfer
    {
        get => _isOwnTransfer;
        set
        {
            if (!SetProperty(ref _isOwnTransfer, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsExternalTransfer));
            ClearErrors();
        }
    }

    /// <summary>Вкладка «Другому клиенту»; запись true переключает вкладку, запись false игнорируется.</summary>
    public bool IsExternalTransfer
    {
        get => !_isOwnTransfer;
        set
        {
            if (value)
            {
                IsOwnTransfer = false;
            }
        }
    }

    /// <summary>Валюта выбранного счёта — суффикс поля «Сумма».</summary>
    public string CurrencyText => _selectedAccount?.Currency ?? string.Empty;

    /// <summary>Подсказка под суммой: «Доступно: X · Остаток суточного лимита: Y» (п. 10.4 ТЗ).</summary>
    public string AvailableText => _selectedAccount is { } account
        ? $"Доступно: {MoneyConverter.Format(account.Balance, account.Currency)}"
          + $" · Остаток суточного лимита: {MoneyConverter.Format(Math.Max(0m, account.DailyLimit - account.SpentToday), account.Currency)}"
        : "Доступно: —";

    /// <summary>Есть ли счета той же валюты для перевода между своими (иначе показывается подсказка).</summary>
    public bool HasTargetAccounts => TargetAccounts.Count > 0;

    /// <summary>Перевод выполнен: форма заменяется панелью успеха.</summary>
    public bool IsCompleted
    {
        get => _isCompleted;
        private set
        {
            if (SetProperty(ref _isCompleted, value))
            {
                OnPropertyChanged(nameof(IsFormVisible));
                OnPropertyChanged(nameof(CanSubmit));
            }
        }
    }

    /// <summary>Показывать ли форму (пока перевод не выполнен).</summary>
    public bool IsFormVisible => !_isCompleted;

    /// <summary>Кнопка «Выполнить перевод» доступна, когда выбран счёт-источник.</summary>
    public bool CanSubmit => !_isCompleted && _selectedAccount is not null;

    /// <summary>Сумма выполненного перевода для панели успеха.</summary>
    public string CompletedAmountText
    {
        get => _completedAmountText;
        private set => SetProperty(ref _completedAmountText, value);
    }

    /// <summary>Получатель выполненного перевода для панели успеха.</summary>
    public string CompletedRecipientText
    {
        get => _completedRecipientText;
        private set => SetProperty(ref _completedRecipientText, value);
    }

    /// <summary>Новый остаток счёта-источника для панели успеха.</summary>
    public string CompletedBalanceText
    {
        get => _completedBalanceText;
        private set => SetProperty(ref _completedBalanceText, value);
    }

    /// <summary>Кнопка «Выполнить перевод».</summary>
    public ICommand ExecuteCommand => _executeCommand;

    /// <summary>Кнопка «Новый перевод» на панели успеха.</summary>
    public ICommand NewTransferCommand => _newTransferCommand;

    /// <summary>Кнопка «К истории» на панели успеха: открывает счета с этим счётом.</summary>
    public ICommand OpenHistoryCommand => _openHistoryCommand;

    /// <summary>Загружает свои счета; подписывается на push-событие balance.changed.</summary>
    public override async Task LoadAsync()
    {
        AppState.Api.BalanceChanged -= OnBalanceChanged;
        AppState.Api.BalanceChanged += OnBalanceChanged;

        IsBusy = true;
        try
        {
            await LoadAccountsAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Отписывается от push-событий при уходе со страницы.</summary>
    public override void OnLeave()
    {
        AppState.Api.BalanceChanged -= OnBalanceChanged;
    }

    // Остаток мог измениться на другой странице: обновляем «Доступно» и остаток лимита
    private void OnBalanceChanged(BalanceChangedEvent e)
    {
        _ = ReloadAccountsQuietlyAsync();
    }

    private async Task ReloadAccountsQuietlyAsync()
    {
        try
        {
            await LoadAccountsAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    // Выбор счёта сохраняется по Id: после перезагрузки список приходит новыми объектами
    private async Task LoadAccountsAsync()
    {
        var accounts = await AppState.Api.AccountsMyAsync();
        var keepId = _selectedAccount?.Id;

        Accounts.Clear();
        foreach (var account in accounts)
        {
            Accounts.Add(account);
        }

        _selectedAccount = Accounts.FirstOrDefault(a => a.Id == keepId) ?? Accounts.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedAccount));
        RefreshTargets();
        NotifyAccountFields();
    }

    // Получатели — свои счета той же валюты, кроме источника (п. 10.4 ТЗ)
    private void RefreshTargets()
    {
        var keepId = _selectedTargetAccount?.Id;
        TargetAccounts.Clear();

        if (_selectedAccount is { } source)
        {
            foreach (var account in Accounts)
            {
                if (account.Id != source.Id && account.Currency == source.Currency)
                {
                    TargetAccounts.Add(account);
                }
            }
        }

        SelectedTargetAccount = TargetAccounts.FirstOrDefault(a => a.Id == keepId) ?? TargetAccounts.FirstOrDefault();
        OnPropertyChanged(nameof(HasTargetAccounts));
    }

    private void NotifyAccountFields()
    {
        OnPropertyChanged(nameof(CurrencyText));
        OnPropertyChanged(nameof(AvailableText));
        OnPropertyChanged(nameof(CanSubmit));
    }
}
