using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Счета и операции» (п. 10.4 ТЗ): список счетов клиента, карточка выбранного счёта
/// с расходом за сутки и история операций выбранного счёта (фильтры и пагинация — в части 2).
/// </summary>
public sealed partial class AccountsViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню; по нему главная находит пункт для перехода.</summary>
    public const string MenuTitle = "Счета и операции";

    private const int HistoryPageSize = 20;

    // Счёт, выбранный на главной: страница создаётся один раз вместе с меню, поэтому выбор передаётся здесь
    private static int? _pendingAccountId;

    private readonly RelayCommand _copyNumberCommand;
    private AccountDto? _selectedAccount;
    private bool _isUpdatingAccounts;

    /// <summary>Создаёт страницу счетов; данные загружаются при открытии.</summary>
    public AccountsViewModel()
    {
        Accounts = [];
        Operations = [];
        _copyNumberCommand = new RelayCommand(_ => CopyNumber(), _ => _selectedAccount is not null);
        ApplyFiltersCommand = new AsyncRelayCommand(_ => ApplyFiltersAsync());
        ResetFiltersCommand = new AsyncRelayCommand(_ => ResetFiltersAsync());
        Pager = new PagerViewModel(ReloadHistoryForPagerAsync, HistoryPageSize);
    }

    /// <summary>Счета клиента (компактные карточки слева).</summary>
    public ObservableCollection<AccountDto> Accounts { get; }

    /// <summary>Операции выбранного счёта для текущей страницы пагинатора.</summary>
    public ObservableCollection<TransactionRowViewModel> Operations { get; }

    /// <summary>Пагинатор истории операций (размер страницы 20 по п. 10.4 ТЗ).</summary>
    public PagerViewModel Pager { get; }

    /// <summary>Кнопка «Копировать» рядом с номером счёта.</summary>
    public ICommand CopyNumberCommand => _copyNumberCommand;

    /// <summary>Кнопка «Применить» панели фильтров.</summary>
    public ICommand ApplyFiltersCommand { get; }

    /// <summary>Кнопка «Сбросить» панели фильтров.</summary>
    public ICommand ResetFiltersCommand { get; }

    /// <summary>Заголовок страницы в шапке окна.</summary>
    public override string Title => MenuTitle;

    /// <summary>Выбранный счёт: подсвечен в списке, для него показываются карточка и история.</summary>
    public AccountDto? SelectedAccount
    {
        get => _selectedAccount;
        set
        {
            if (!SetProperty(ref _selectedAccount, value))
            {
                return;
            }

            NotifySelectedAccount();
            if (_isUpdatingAccounts)
            {
                return;
            }

            Pager.Reset();
            _ = ReloadHistorySafeAsync();
        }
    }

    /// <summary>Есть ли счета (иначе показывается пустое состояние слева).</summary>
    public bool HasAccounts => Accounts.Count > 0;

    /// <summary>Есть ли выбранный счёт (иначе карточка счёта показывает прочерки).</summary>
    public bool HasSelectedAccount => _selectedAccount is not null;

    /// <summary>Есть ли операции в текущей странице истории.</summary>
    public bool HasOperations => Operations.Count > 0;

    /// <summary>Номер выбранного счёта группами по 4 символа.</summary>
    public string NumberText => _selectedAccount is { } account
        ? AccountNumberFormatter.Format(account.Number)
        : "—";

    /// <summary>Валюта выбранного счёта.</summary>
    public string CurrencyText => _selectedAccount?.Currency ?? "—";

    /// <summary>Баланс выбранного счёта: «2 500,00 BYN».</summary>
    public string BalanceText => _selectedAccount is { } account
        ? MoneyConverter.Format(account.Balance, account.Currency)
        : "—";

    /// <summary>Расход за сутки по п. 10.4: «Потрачено сегодня 1 000,00 из 5 000,00 BYN».</summary>
    public string SpentText => _selectedAccount is { } account
        ? $"Потрачено сегодня {MoneyConverter.Format(account.SpentToday, account.Currency)}"
          + $" из {MoneyConverter.Format(account.DailyLimit, account.Currency)}"
        : "Потрачено сегодня —";

    /// <summary>Заполнение полосы суточного лимита в процентах (0…100).</summary>
    public double LimitPercent => _selectedAccount is { DailyLimit: > 0 } account
        ? Math.Clamp((double)(account.SpentToday / account.DailyLimit) * 100d, 0d, 100d)
        : 0d;

    /// <summary>Уровень лимита для цвета полосы: 0 — обычный, 1 — больше 80 %, 2 — исчерпан.</summary>
    public int LimitLevel => LimitPercent switch
    {
        >= 100d => 2,
        > 80d => 1,
        _ => 0
    };

    /// <summary>
    /// Просит страницу открыть конкретный счёт (переход с главной по карточке, п. 10.4 ТЗ).
    /// Значение забирает ближайший <see cref="LoadAsync"/>.
    /// </summary>
    public static void RequestAccount(int accountId)
    {
        _pendingAccountId = accountId;
    }

    /// <summary>Загружает счета и историю; подписывается на push-событие balance.changed.</summary>
    public override async Task LoadAsync()
    {
        AppState.Api.BalanceChanged -= OnBalanceChanged;
        AppState.Api.BalanceChanged += OnBalanceChanged;

        var pending = _pendingAccountId;
        _pendingAccountId = null;

        IsBusy = true;
        try
        {
            await LoadAccountsAsync(pending);
            Pager.Reset();
            await LoadHistoryAsync();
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

    // Новый остаток приходит push-событием: перезапрашиваем счета и текущую страницу истории
    private void OnBalanceChanged(BalanceChangedEvent e)
    {
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        try
        {
            await LoadAccountsAsync();
            await LoadHistoryAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    // preferAccountId — счёт, выбранный на главной; иначе сохраняется текущий выбор, затем первый счёт
    private async Task LoadAccountsAsync(int? preferAccountId = null)
    {
        var accounts = await AppState.Api.AccountsMyAsync();
        var keepId = preferAccountId ?? _selectedAccount?.Id;

        _isUpdatingAccounts = true;
        try
        {
            Accounts.Clear();
            foreach (var account in accounts)
            {
                Accounts.Add(account);
            }

            SelectedAccount = Accounts.FirstOrDefault(a => a.Id == keepId) ?? Accounts.FirstOrDefault();
        }
        finally
        {
            _isUpdatingAccounts = false;
        }

        OnPropertyChanged(nameof(HasAccounts));
    }

    private void CopyNumber()
    {
        if (_selectedAccount is not { } account)
        {
            return;
        }

        try
        {
            Clipboard.SetText(account.Number);
            ToastService.Instance.Success("Номер скопирован", account.Number);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            // Буфер обмена занят другим приложением или недоступен
            ToastService.Instance.Error("Не удалось скопировать", ex.Message);
        }
    }

    private void NotifySelectedAccount()
    {
        OnPropertyChanged(nameof(HasSelectedAccount));
        OnPropertyChanged(nameof(NumberText));
        OnPropertyChanged(nameof(CurrencyText));
        OnPropertyChanged(nameof(BalanceText));
        OnPropertyChanged(nameof(SpentText));
        OnPropertyChanged(nameof(LimitPercent));
        OnPropertyChanged(nameof(LimitLevel));
        _copyNumberCommand.RaiseCanExecuteChanged();
    }
}
