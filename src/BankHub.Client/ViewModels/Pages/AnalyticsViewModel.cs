using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Controls;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>Счёт клиента для выбора в списке: «BY11 BSHB 1000 0000 0000 0001 · BYN».</summary>
public sealed class AccountChoiceViewModel
{
    /// <summary>Создаёт элемент списка для счёта.</summary>
    public AccountChoiceViewModel(AccountDto account)
    {
        ArgumentNullException.ThrowIfNull(account);
        Account = account;
    }

    /// <summary>Счёт.</summary>
    public AccountDto Account { get; }

    /// <summary>Подпись для списка.</summary>
    public string Text => $"{AccountNumberFormatter.Format(Account.Number)} · {Account.Currency}";

    /// <inheritdoc />
    public override string ToString()
    {
        return Text;
    }
}

/// <summary>
/// Страница «Аналитика» клиента (расширение S17): доходы и расходы по выбранному счёту за период,
/// их динамика по дням, структура по видам операций, крупнейшие поставщики и получатели, остатки по счетам.
/// Все суммы считает сервер (analytics.personal) в валюте счёта; страница только рисует графики.
/// </summary>
public sealed class AnalyticsViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Аналитика";

    private const int DefaultPeriodDays = 30;

    private readonly AsyncRelayCommand _refreshCommand;
    private readonly RelayCommand _weekCommand;
    private readonly RelayCommand _monthCommand;
    private readonly RelayCommand _quarterCommand;
    private readonly RelayCommand _yearCommand;

    private AccountChoiceViewModel? _selectedAccount;
    private DateTime? _fromDate = CalendarDate.DaysAgo(DefaultPeriodDays - 1);
    private DateTime? _toDate = CalendarDate.Today;
    private string _periodText = string.Empty;
    private string _currencyText = string.Empty;
    private string _incomeText = "0,00";
    private string _expenseText = "0,00";
    private string _netText = "0,00";
    private string _countText = "0";
    private IReadOnlyList<ChartSeries> _cashflowSeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _expenseSeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _incomeSeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _payeeSeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _recipientSeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _balanceSeries = Array.Empty<ChartSeries>();

    /// <summary>Создаёт страницу аналитики; по умолчанию выбраны последние 30 дней.</summary>
    public AnalyticsViewModel()
    {
        Accounts = [];
        _refreshCommand = new AsyncRelayCommand(_ => RefreshAsync());
        _weekCommand = new RelayCommand(_ => ApplyPeriod(7));
        _monthCommand = new RelayCommand(_ => ApplyPeriod(30));
        _quarterCommand = new RelayCommand(_ => ApplyPeriod(90));
        _yearCommand = new RelayCommand(_ => ApplyPeriod(365));
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Счета клиента для выбора.</summary>
    public ObservableCollection<AccountChoiceViewModel> Accounts { get; }

    /// <summary>Выбранный счёт; при смене аналитика пересчитывается.</summary>
    public AccountChoiceViewModel? SelectedAccount
    {
        get => _selectedAccount;
        set
        {
            if (SetProperty(ref _selectedAccount, value) && value is not null)
            {
                _ = RefreshAsync();
            }
        }
    }

    /// <summary>Начало периода.</summary>
    public DateTime? FromDate
    {
        get => _fromDate;
        set => SetProperty(ref _fromDate, value);
    }

    /// <summary>Конец периода (день включается).</summary>
    public DateTime? ToDate
    {
        get => _toDate;
        set => SetProperty(ref _toDate, value);
    }

    /// <summary>Период, за который построена аналитика.</summary>
    public string PeriodText
    {
        get => _periodText;
        private set => SetProperty(ref _periodText, value);
    }

    /// <summary>Валюта счёта.</summary>
    public string CurrencyText
    {
        get => _currencyText;
        private set => SetProperty(ref _currencyText, value);
    }

    /// <summary>Плитка «Доходы».</summary>
    public string IncomeText
    {
        get => _incomeText;
        private set => SetProperty(ref _incomeText, value);
    }

    /// <summary>Плитка «Расходы».</summary>
    public string ExpenseText
    {
        get => _expenseText;
        private set => SetProperty(ref _expenseText, value);
    }

    /// <summary>Плитка «Сальдо».</summary>
    public string NetText
    {
        get => _netText;
        private set => SetProperty(ref _netText, value);
    }

    /// <summary>Плитка «Операций».</summary>
    public string CountText
    {
        get => _countText;
        private set => SetProperty(ref _countText, value);
    }

    /// <summary>Динамика по дням: две линии — доходы и расходы.</summary>
    public IReadOnlyList<ChartSeries> CashflowSeries
    {
        get => _cashflowSeries;
        private set => SetProperty(ref _cashflowSeries, value);
    }

    /// <summary>Структура расходов по видам операций (кольцевая диаграмма).</summary>
    public IReadOnlyList<ChartSeries> ExpenseSeries
    {
        get => _expenseSeries;
        private set => SetProperty(ref _expenseSeries, value);
    }

    /// <summary>Структура доходов по видам операций (кольцевая диаграмма).</summary>
    public IReadOnlyList<ChartSeries> IncomeSeries
    {
        get => _incomeSeries;
        private set => SetProperty(ref _incomeSeries, value);
    }

    /// <summary>Поставщики услуг с наибольшими платежами (столбцы).</summary>
    public IReadOnlyList<ChartSeries> PayeeSeries
    {
        get => _payeeSeries;
        private set => SetProperty(ref _payeeSeries, value);
    }

    /// <summary>Клиенты, которым переводили больше всего (столбцы).</summary>
    public IReadOnlyList<ChartSeries> RecipientSeries
    {
        get => _recipientSeries;
        private set => SetProperty(ref _recipientSeries, value);
    }

    /// <summary>Остатки по всем счетам клиента (столбцы).</summary>
    public IReadOnlyList<ChartSeries> BalanceSeries
    {
        get => _balanceSeries;
        private set => SetProperty(ref _balanceSeries, value);
    }

    /// <summary>Кнопка «Показать».</summary>
    public ICommand RefreshCommand => _refreshCommand;

    /// <summary>Быстрая кнопка «7 дней».</summary>
    public ICommand WeekCommand => _weekCommand;

    /// <summary>Быстрая кнопка «30 дней».</summary>
    public ICommand MonthCommand => _monthCommand;

    /// <summary>Быстрая кнопка «90 дней».</summary>
    public ICommand QuarterCommand => _quarterCommand;

    /// <summary>Быстрая кнопка «Год».</summary>
    public ICommand YearCommand => _yearCommand;

    /// <summary>Загружает счета клиента (один раз) и строит аналитику по выбранному счёту.</summary>
    public override async Task LoadAsync()
    {
        if (Accounts.Count == 0)
        {
            try
            {
                var accounts = await AppState.Api.AccountsMyAsync();
                foreach (var account in accounts)
                {
                    Accounts.Add(new AccountChoiceViewModel(account));
                }

                var preferred = Accounts.FirstOrDefault(a => a.Account.Currency == "BYN") ?? Accounts.FirstOrDefault();
                if (preferred is not null)
                {
                    _selectedAccount = preferred;
                    OnPropertyChanged(nameof(SelectedAccount));
                }
            }
            catch (ApiException ex)
            {
                ToastService.Instance.Error("Ошибка", ex.Message);
                return;
            }
        }

        await RefreshAsync();
    }

    // Ошибки показываются тостом, признак занятости снимается в любом случае
    private async Task RefreshAsync()
    {
        if (_selectedAccount is not { } account || !TryGetPeriod(out var from, out var to))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var data = await AppState.Api.AnalyticsPersonalAsync(new AnalyticsRequest
            {
                AccountId = account.Account.Id,
                From = from,
                To = to
            });
            Apply(data);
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

    // Быстрые кнопки сразу меняют период и пересчитывают аналитику
    private void ApplyPeriod(int days)
    {
        _toDate = CalendarDate.Today;
        _fromDate = CalendarDate.DaysAgo(days - 1);
        OnPropertyChanged(nameof(FromDate));
        OnPropertyChanged(nameof(ToDate));
        _ = RefreshAsync();
    }

    // Проверки периода те же, что на сервере: даты заданы, порядок верный, не длиннее ReportMaxDays
    private bool TryGetPeriod(out DateTime from, out DateTime to)
    {
        from = _fromDate is { } fromValue ? CalendarDate.Normalize(fromValue) : default;
        to = _toDate is { } toValue ? CalendarDate.Normalize(toValue) : default;

        if (_fromDate is null || _toDate is null)
        {
            ToastService.Instance.Warning("Проверьте период", "Укажите даты «С» и «По».");
            return false;
        }

        if (from > to)
        {
            ToastService.Instance.Warning("Проверьте период", "Дата «С» позже даты «По».");
            return false;
        }

        if ((to - from).TotalDays + 1 > Constants.ReportMaxDays)
        {
            ToastService.Instance.Warning("Проверьте период", $"Период аналитики не более {Constants.ReportMaxDays} дней.");
            return false;
        }

        return true;
    }

    private void Apply(PersonalAnalyticsDto data)
    {
        CurrencyText = data.Currency;
        PeriodText = $"Период: {LocalDateConverter.Format(data.From, dateOnly: true)}"
                     + $" — {LocalDateConverter.Format(data.To, dateOnly: true)}";
        IncomeText = MoneyConverter.Format(data.Income);
        ExpenseText = MoneyConverter.Format(data.Expense);
        NetText = MoneyConverter.Format(data.Net);
        CountText = data.OperationsCount.ToString();

        CashflowSeries = new List<ChartSeries>
        {
            new()
            {
                Name = "Доходы",
                Color = ChartPalette.Income,
                Points = data.ByDay.Select(day => new ChartPoint
                {
                    Label = LocalDateConverter.Format(day.Date, dateOnly: true),
                    Value = (double)day.Income,
                    Tooltip = $"{LocalDateConverter.Format(day.Date, dateOnly: true)}: доходы "
                              + $"{MoneyConverter.Format(day.Income, data.Currency)}"
                }).ToList()
            },
            new()
            {
                Name = "Расходы",
                Color = ChartPalette.Expense,
                Points = data.ByDay.Select(day => new ChartPoint
                {
                    Label = LocalDateConverter.Format(day.Date, dateOnly: true),
                    Value = (double)day.Expense,
                    Tooltip = $"{LocalDateConverter.Format(day.Date, dateOnly: true)}: расходы "
                              + $"{MoneyConverter.Format(day.Expense, data.Currency)}"
                }).ToList()
            }
        };

        ExpenseSeries = OneSeries("Расходы", data.ExpensesByType, data.Currency);
        IncomeSeries = OneSeries("Доходы", data.IncomesByType, data.Currency);
        PayeeSeries = OneSeries("Поставщики", data.TopPayees, data.Currency);
        RecipientSeries = OneSeries("Получатели", data.TopRecipients, data.Currency);
        BalanceSeries = OneSeries("Остатки", data.Balances, data.Currency);
    }

    // Одна серия с цветами из палитры: подсказка показывает сумму и число операций
    private static IReadOnlyList<ChartSeries> OneSeries(string name, IEnumerable<AnalyticsPoint> points, string currency)
    {
        return new List<ChartSeries>
        {
            new()
            {
                Name = name,
                Points = points.Select((point, index) => new ChartPoint
                {
                    Label = point.Label,
                    Value = (double)point.Amount,
                    Color = ChartPalette.Brush(index),
                    Tooltip = $"{point.Label}: {MoneyConverter.Format(point.Amount, currency)}"
                              + (point.Count > 0 ? $", операций: {point.Count}" : string.Empty)
                }).ToList()
            }
        };
    }
}
