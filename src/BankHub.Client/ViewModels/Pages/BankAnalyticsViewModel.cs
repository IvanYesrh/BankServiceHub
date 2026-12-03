using System.Windows.Input;
using BankHub.Client.Controls;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Аналитика банка» оператора и администратора (расширение S17): клиенты по статусу проверки,
/// заявки, операции по дням и видам, доходы от сервисов и активные подключения.
/// Данные считает сервер (analytics.bank); страница только рисует графики.
/// </summary>
public sealed class BankAnalyticsViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Аналитика банка";

    private const int DefaultPeriodDays = 30;

    private readonly AsyncRelayCommand _refreshCommand;
    private readonly RelayCommand _weekCommand;
    private readonly RelayCommand _monthCommand;
    private readonly RelayCommand _quarterCommand;
    private readonly RelayCommand _yearCommand;

    private DateTime? _fromDate = CalendarDate.DaysAgo(DefaultPeriodDays - 1);
    private DateTime? _toDate = CalendarDate.Today;
    private string _periodText = string.Empty;
    private string _clientsText = "0";
    private string _verifiedText = "0";
    private string _pendingText = "0";
    private string _operationsText = "0";
    private string _rejectedText = "0";
    private string _turnoverText = "0,00 BYN";
    private string _revenueText = "0,00 BYN";
    private string _connectionsText = "0";
    private string _suspendedText = "0";
    private IReadOnlyList<ChartSeries> _operationsByDaySeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _revenueSeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _clientsSeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _applicationsSeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _connectionsSeries = Array.Empty<ChartSeries>();
    private IReadOnlyList<ChartSeries> _typesSeries = Array.Empty<ChartSeries>();

    /// <summary>Создаёт страницу; по умолчанию выбраны последние 30 дней.</summary>
    public BankAnalyticsViewModel()
    {
        _refreshCommand = new AsyncRelayCommand(_ => RefreshAsync());
        _weekCommand = new RelayCommand(_ => ApplyPeriod(7));
        _monthCommand = new RelayCommand(_ => ApplyPeriod(30));
        _quarterCommand = new RelayCommand(_ => ApplyPeriod(90));
        _yearCommand = new RelayCommand(_ => ApplyPeriod(365));
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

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

    /// <summary>Плитка «Клиентов».</summary>
    public string ClientsText
    {
        get => _clientsText;
        private set => SetProperty(ref _clientsText, value);
    }

    /// <summary>Плитка «Проверены».</summary>
    public string VerifiedText
    {
        get => _verifiedText;
        private set => SetProperty(ref _verifiedText, value);
    }

    /// <summary>Плитка «Ожидают проверки».</summary>
    public string PendingText
    {
        get => _pendingText;
        private set => SetProperty(ref _pendingText, value);
    }

    /// <summary>Плитка «Успешных операций».</summary>
    public string OperationsText
    {
        get => _operationsText;
        private set => SetProperty(ref _operationsText, value);
    }

    /// <summary>Плитка «Отклонённых».</summary>
    public string RejectedText
    {
        get => _rejectedText;
        private set => SetProperty(ref _rejectedText, value);
    }

    /// <summary>Плитка «Оборот в BYN».</summary>
    public string TurnoverText
    {
        get => _turnoverText;
        private set => SetProperty(ref _turnoverText, value);
    }

    /// <summary>Плитка «Доход банка».</summary>
    public string RevenueText
    {
        get => _revenueText;
        private set => SetProperty(ref _revenueText, value);
    }

    /// <summary>Плитка «Активных подключений».</summary>
    public string ConnectionsText
    {
        get => _connectionsText;
        private set => SetProperty(ref _connectionsText, value);
    }

    /// <summary>Плитка «Приостановлено».</summary>
    public string SuspendedText
    {
        get => _suspendedText;
        private set => SetProperty(ref _suspendedText, value);
    }

    /// <summary>Успешные операции по дням (столбцы).</summary>
    public IReadOnlyList<ChartSeries> OperationsByDaySeries
    {
        get => _operationsByDaySeries;
        private set => SetProperty(ref _operationsByDaySeries, value);
    }

    /// <summary>Доходы от сервисов (столбцы).</summary>
    public IReadOnlyList<ChartSeries> RevenueSeries
    {
        get => _revenueSeries;
        private set => SetProperty(ref _revenueSeries, value);
    }

    /// <summary>Клиенты по статусу проверки (кольцевая диаграмма).</summary>
    public IReadOnlyList<ChartSeries> ClientsSeries
    {
        get => _clientsSeries;
        private set => SetProperty(ref _clientsSeries, value);
    }

    /// <summary>Заявки по статусам (кольцевая диаграмма).</summary>
    public IReadOnlyList<ChartSeries> ApplicationsSeries
    {
        get => _applicationsSeries;
        private set => SetProperty(ref _applicationsSeries, value);
    }

    /// <summary>Активные подключения по сервисам (столбцы).</summary>
    public IReadOnlyList<ChartSeries> ConnectionsSeries
    {
        get => _connectionsSeries;
        private set => SetProperty(ref _connectionsSeries, value);
    }

    /// <summary>Операции по видам (кольцевая диаграмма по числу операций).</summary>
    public IReadOnlyList<ChartSeries> TypesSeries
    {
        get => _typesSeries;
        private set => SetProperty(ref _typesSeries, value);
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

    /// <summary>Строит аналитику за период по умолчанию.</summary>
    public override async Task LoadAsync()
    {
        await RefreshAsync();
    }

    // Ошибки показываются тостом, признак занятости снимается в любом случае
    private async Task RefreshAsync()
    {
        if (!TryGetPeriod(out var from, out var to))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var data = await AppState.Api.AnalyticsBankAsync(new AnalyticsRequest { From = from, To = to });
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

    private void Apply(BankAnalyticsDto data)
    {
        PeriodText = $"Период: {LocalDateConverter.Format(data.From, dateOnly: true)}"
                     + $" — {LocalDateConverter.Format(data.To, dateOnly: true)}";
        ClientsText = data.ClientsTotal.ToString();
        VerifiedText = data.ClientsVerified.ToString();
        PendingText = data.ClientsPending.ToString();
        OperationsText = data.OperationsCount.ToString();
        RejectedText = data.RejectedCount.ToString();
        TurnoverText = MoneyConverter.Format(data.TurnoverByn, "BYN");
        RevenueText = MoneyConverter.Format(data.RevenueByn, "BYN");
        ConnectionsText = data.ActiveConnections.ToString();
        SuspendedText = data.SuspendedConnections.ToString();

        OperationsByDaySeries = new List<ChartSeries>
        {
            new()
            {
                Name = "Операции",
                Points = data.OperationsByDay.Select(day => new ChartPoint
                {
                    Label = LocalDateConverter.Format(day.Date, dateOnly: true),
                    Value = day.Count,
                    Tooltip = $"{LocalDateConverter.Format(day.Date, dateOnly: true)}: операций {day.Count}"
                }).ToList()
            }
        };

        RevenueSeries = new List<ChartSeries>
        {
            new()
            {
                Name = "Доходы от сервисов",
                Points = data.RevenueByService.Select((row, index) => new ChartPoint
                {
                    Label = row.ServiceName,
                    Value = (double)row.Total,
                    Color = ChartPalette.Brush(index),
                    Tooltip = $"{row.ServiceName}: {MoneyConverter.Format(row.Total, "BYN")}, начислений: {row.ChargesCount}"
                }).ToList()
            }
        };

        ClientsSeries = Counts("Клиенты", data.ClientsByStatus);
        ApplicationsSeries = Counts("Заявки", data.ApplicationsByStatus);
        ConnectionsSeries = Counts("Подключения", data.ConnectionsByService);

        TypesSeries = new List<ChartSeries>
        {
            new()
            {
                Name = "Виды операций",
                Points = data.OperationsByType.Select((point, index) => new ChartPoint
                {
                    Label = point.Label,
                    Value = point.Count,
                    Color = ChartPalette.Brush(index),
                    Tooltip = $"{point.Label}: {point.Count} операций на {MoneyConverter.Format(point.Amount, "BYN")}"
                }).ToList()
            }
        };
    }

    // Кольцевая диаграмма и столбцы по парам «название — количество»: подсказку с долей строит сам график
    private static IReadOnlyList<ChartSeries> Counts(string name, IEnumerable<NamedCount> rows)
    {
        return new List<ChartSeries>
        {
            new()
            {
                Name = name,
                Points = rows.Select((row, index) => new ChartPoint
                {
                    Label = row.Name,
                    Value = row.Count,
                    Color = ChartPalette.Brush(index)
                }).ToList()
            }
        };
    }
}
