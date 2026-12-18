using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Счёт банка» оператора и администратора (расширение S18): собственные средства банка по валютам
/// и операции, которые проходят через счёт банка, — пополнения счетов клиентов, комиссии за переводы и плата
/// за сервисы. Остаток счёта банка может быть отрицательным (овердрафт).
/// </summary>
public sealed class BankAccountViewModel : PageViewModel
{
    /// <summary>Подпись пункта меню и заголовок страницы.</summary>
    public const string MenuTitle = "Счёт банка";

    private const int PageSize = 20;

    private readonly AsyncRelayCommand _refreshCommand;
    private readonly RelayCommand _selectCommand;
    private readonly RelayCommand _resetCommand;
    private BankAccountRowViewModel? _selectedAccount;
    private DateTime? _fromDate;
    private DateTime? _toDate;
    private int _typeIndex;

    /// <summary>Создаёт страницу; счета и операции загружаются при открытии.</summary>
    public BankAccountViewModel()
    {
        Accounts = [];
        Operations = [];
        TypeFilters = ["Все", "Пополнение", "Комиссия", "Плата за услугу"];
        _refreshCommand = new AsyncRelayCommand(_ => LoadAsync());
        _selectCommand = new RelayCommand(parameter => Select(parameter as BankAccountRowViewModel));
        _resetCommand = new RelayCommand(_ => ResetFilters());
        Pager = new PagerViewModel(ReloadForPagerAsync, PageSize);
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Пояснение, что такое счёт банка.</summary>
    public string HintText =>
        "Счёт банка — собственные средства банка в каждой валюте. С него пополняются счета клиентов, "
        + "на него поступают комиссии за переводы и плата за подключённые сервисы. "
        + "Остаток может быть отрицательным: тогда банк пользуется овердрафтом.";

    /// <summary>Счета банка по валютам.</summary>
    public ObservableCollection<BankAccountRowViewModel> Accounts { get; }

    /// <summary>Операции по выбранному счёту, новые сверху.</summary>
    public ObservableCollection<BankOperationRowViewModel> Operations { get; }

    /// <summary>Фильтр по виду операции.</summary>
    public ObservableCollection<string> TypeFilters { get; }

    /// <summary>Пагинатор операций.</summary>
    public PagerViewModel Pager { get; }

    /// <summary>Есть ли счета банка.</summary>
    public bool HasAccounts => Accounts.Count > 0;

    /// <summary>Есть ли операции по выбранному счёту.</summary>
    public bool HasOperations => Operations.Count > 0;

    /// <summary>Счёт, операции по которому показаны в таблице.</summary>
    public BankAccountRowViewModel? SelectedAccount
    {
        get => _selectedAccount;
        private set
        {
            if (!SetProperty(ref _selectedAccount, value))
            {
                return;
            }

            foreach (var row in Accounts)
            {
                row.IsSelected = ReferenceEquals(row, value);
            }

            OnPropertyChanged(nameof(SelectedText));
        }
    }

    /// <summary>Подпись над таблицей: по какому счёту показаны операции.</summary>
    public string SelectedText => _selectedAccount is { } account
        ? $"Операции по счёту {account.NumberText} · {account.Currency}"
        : "Выберите счёт банка, чтобы увидеть операции по нему";

    /// <summary>Начало периода (день включается).</summary>
    public DateTime? FromDate
    {
        get => _fromDate;
        set
        {
            if (SetProperty(ref _fromDate, value))
            {
                ReloadFromFirstPage();
            }
        }
    }

    /// <summary>Конец периода (день включается).</summary>
    public DateTime? ToDate
    {
        get => _toDate;
        set
        {
            if (SetProperty(ref _toDate, value))
            {
                ReloadFromFirstPage();
            }
        }
    }

    /// <summary>Индекс выбранного вида операции в <see cref="TypeFilters"/>.</summary>
    public int TypeIndex
    {
        get => _typeIndex;
        set
        {
            if (SetProperty(ref _typeIndex, value))
            {
                ReloadFromFirstPage();
            }
        }
    }

    /// <summary>Кнопка «Обновить»: остатки и операции загружаются заново.</summary>
    public ICommand RefreshCommand => _refreshCommand;

    /// <summary>Кнопка «Показать операции» на карточке счёта.</summary>
    public ICommand SelectCommand => _selectCommand;

    /// <summary>Кнопка «Сбросить» у фильтров.</summary>
    public ICommand ResetCommand => _resetCommand;

    /// <inheritdoc />
    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var accounts = await AppState.Api.BankAccountsAsync();
            var keepId = _selectedAccount?.Id;
            Accounts.Clear();
            foreach (var account in accounts)
            {
                Accounts.Add(new BankAccountRowViewModel(account));
            }

            OnPropertyChanged(nameof(HasAccounts));
            SelectedAccount = Accounts.FirstOrDefault(a => a.Id == keepId) ?? Accounts.FirstOrDefault();
            Pager.Reset();
            await LoadPageAsync();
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

    // Выбор счёта сразу перезагружает таблицу операций
    private void Select(BankAccountRowViewModel? row)
    {
        if (row is null || ReferenceEquals(row, _selectedAccount))
        {
            return;
        }

        SelectedAccount = row;
        Pager.Reset();
        _ = ReloadQuietlyAsync();
    }

    private async Task LoadPageAsync()
    {
        if (_selectedAccount is not { } account)
        {
            Operations.Clear();
            Pager.TotalCount = 0;
            OnPropertyChanged(nameof(HasOperations));
            return;
        }

        var result = await AppState.Api.BankTransactionsAsync(new BankTransactionsQuery
        {
            BankAccountId = account.Id,
            Page = Pager.Page,
            PageSize = Pager.PageSize,
            From = _fromDate is { } from ? CalendarDate.Normalize(from) : null,
            To = _toDate is { } to ? CalendarDate.Normalize(to) : null,
            Type = SelectedType
        });
        Operations.Clear();
        foreach (var item in result.Items)
        {
            Operations.Add(new BankOperationRowViewModel(item));
        }

        Pager.TotalCount = result.TotalCount;
        OnPropertyChanged(nameof(HasOperations));
    }

    // Фильтры периода и вида применяются сразу: таблица возвращается на первую страницу
    private void ReloadFromFirstPage()
    {
        Pager.Reset();
        _ = ReloadQuietlyAsync();
    }

    // Сброс меняет все фильтры сразу и делает один запрос
    private void ResetFilters()
    {
        _fromDate = null;
        _toDate = null;
        _typeIndex = 0;
        OnPropertyChanged(nameof(FromDate));
        OnPropertyChanged(nameof(ToDate));
        OnPropertyChanged(nameof(TypeIndex));
        ReloadFromFirstPage();
    }

    // Загрузка для пагинатора: тост показываем сами, исключение пробрасываем, чтобы вернуть страницу
    private async Task ReloadForPagerAsync()
    {
        try
        {
            await LoadPageAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            throw;
        }
    }

    private async Task ReloadQuietlyAsync()
    {
        try
        {
            await LoadPageAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    private TransactionType? SelectedType => _typeIndex switch
    {
        1 => TransactionType.Deposit,
        2 => TransactionType.Commission,
        3 => TransactionType.ServiceFee,
        _ => null
    };
}
