using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Отчёты» оператора (п. 10.5 ТЗ): период с быстрыми кнопками, сводка по заявкам
/// (плитки, таблица по типам и по дням) и по операциям (плитки, таблица по валютам и по дням).
/// Графиков нет. Данные берутся двумя запросами — reports.applications и reports.operations.
/// </summary>
public sealed class ReportsViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Отчёты";

    private const int DefaultPeriodDays = 7;

    // Подписи статусов, которые присылает сервер (ReportHandlers.StatusName), для подсчёта плиток
    private const string StatusNew = "Новая";
    private const string StatusInReview = "На рассмотрении";
    private const string StatusApproved = "Одобрена";
    private const string StatusRejected = "Отклонена";

    private readonly AsyncRelayCommand _generateCommand;
    private readonly RelayCommand _lastWeekCommand;
    private readonly RelayCommand _lastMonthCommand;
    private readonly RelayCommand _thisMonthCommand;
    private DateTime? _fromDate = DateTime.Today.AddDays(-(DefaultPeriodDays - 1));
    private DateTime? _toDate = DateTime.Today;
    private string _periodText = string.Empty;
    private string _applicationsTotalText = "0";
    private string _applicationsApprovedText = "0";
    private string _applicationsRejectedText = "0";
    private string _applicationsInWorkText = "0";
    private string _operationsTransfersText = "0";
    private string _operationsDepositsText = "0";
    private string _operationsRejectedText = "0";
    private string _servicesRevenueText = "0,00 BYN";
    private string _commissionsText = string.Empty;

    /// <summary>Создаёт страницу отчётов; по умолчанию выбраны последние 7 дней.</summary>
    public ReportsViewModel()
    {
        ApplicationsByType = [];
        ApplicationsByDay = [];
        OperationsByCurrency = [];
        OperationsByDay = [];
        ServicesRevenue = [];
        _generateCommand = new AsyncRelayCommand(_ => GenerateAsync());
        _lastWeekCommand = new RelayCommand(_ => ApplyPeriod(7));
        _lastMonthCommand = new RelayCommand(_ => ApplyPeriod(30));
        _thisMonthCommand = new RelayCommand(_ => ApplyThisMonth());
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Заявки по типам (Название, Количество).</summary>
    public ObservableCollection<CountRowViewModel> ApplicationsByType { get; }

    /// <summary>Заявки по дням (Дата, Количество).</summary>
    public ObservableCollection<CountRowViewModel> ApplicationsByDay { get; }

    /// <summary>Операции по валютам (Валюта, Переводов, Сумма, Пополнений, Сумма).</summary>
    public ObservableCollection<CurrencySumRowViewModel> OperationsByCurrency { get; }

    /// <summary>Операции по дням (Дата, Количество).</summary>
    public ObservableCollection<CountRowViewModel> OperationsByDay { get; }

    /// <summary>Доходы от услуг за период (Сервис, Начислений, Сумма) — расширение S16b.</summary>
    public ObservableCollection<ServiceRevenueRowViewModel> ServicesRevenue { get; }

    /// <summary>Начало периода отчёта.</summary>
    public DateTime? FromDate
    {
        get => _fromDate;
        set => SetProperty(ref _fromDate, value);
    }

    /// <summary>Конец периода отчёта (день включается).</summary>
    public DateTime? ToDate
    {
        get => _toDate;
        set => SetProperty(ref _toDate, value);
    }

    /// <summary>Период, за который построены показанные отчёты.</summary>
    public string PeriodText
    {
        get => _periodText;
        private set => SetProperty(ref _periodText, value);
    }

    /// <summary>Плитка заявок «Всего».</summary>
    public string ApplicationsTotalText
    {
        get => _applicationsTotalText;
        private set => SetProperty(ref _applicationsTotalText, value);
    }

    /// <summary>Плитка заявок «Одобрено».</summary>
    public string ApplicationsApprovedText
    {
        get => _applicationsApprovedText;
        private set => SetProperty(ref _applicationsApprovedText, value);
    }

    /// <summary>Плитка заявок «Отклонено».</summary>
    public string ApplicationsRejectedText
    {
        get => _applicationsRejectedText;
        private set => SetProperty(ref _applicationsRejectedText, value);
    }

    /// <summary>Плитка заявок «В обработке» (новые и на рассмотрении).</summary>
    public string ApplicationsInWorkText
    {
        get => _applicationsInWorkText;
        private set => SetProperty(ref _applicationsInWorkText, value);
    }

    /// <summary>Плитка операций «Успешных переводов».</summary>
    public string OperationsTransfersText
    {
        get => _operationsTransfersText;
        private set => SetProperty(ref _operationsTransfersText, value);
    }

    /// <summary>Плитка операций «Пополнений».</summary>
    public string OperationsDepositsText
    {
        get => _operationsDepositsText;
        private set => SetProperty(ref _operationsDepositsText, value);
    }

    /// <summary>Плитка операций «Отклонённых».</summary>
    public string OperationsRejectedText
    {
        get => _operationsRejectedText;
        private set => SetProperty(ref _operationsRejectedText, value);
    }

    /// <summary>Комиссии банка за переводы за период (S16c): подпись под таблицей по валютам.</summary>
    public string CommissionsText
    {
        get => _commissionsText;
        private set => SetProperty(ref _commissionsText, value);
    }

    /// <summary>Плитка «Доходы от услуг»: сумма успешных начислений за период.</summary>
    public string ServicesRevenueText
    {
        get => _servicesRevenueText;
        private set => SetProperty(ref _servicesRevenueText, value);
    }

    /// <summary>Кнопка «Сформировать».</summary>
    public ICommand GenerateCommand => _generateCommand;

    /// <summary>Быстрая кнопка «7 дней»: сегодня и шесть предыдущих.</summary>
    public ICommand LastWeekCommand => _lastWeekCommand;

    /// <summary>Быстрая кнопка «30 дней».</summary>
    public ICommand LastMonthCommand => _lastMonthCommand;

    /// <summary>Быстрая кнопка «Этот месяц»: с первого числа по сегодня.</summary>
    public ICommand ThisMonthCommand => _thisMonthCommand;

    /// <summary>Строит отчёт за период по умолчанию (последние 7 дней).</summary>
    public override async Task LoadAsync()
    {
        await GenerateAsync();
    }

    // Оформление ошибок одно и то же при загрузке, быстрых кнопках и «Сформировать»:
    // ApiException показывается тостом, признак занятости снимается в любом случае
    private async Task GenerateAsync()
    {
        if (!TryGetPeriod(out var from, out var to))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var applicationsTask = AppState.Api.ReportsApplicationsAsync(new PeriodRequest { From = from, To = to });
            var operationsTask = AppState.Api.ReportsOperationsAsync(new PeriodRequest { From = from, To = to });
            await Task.WhenAll(applicationsTask, operationsTask);

            Apply(applicationsTask.Result, operationsTask.Result);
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

    // Быстрые кнопки сразу меняют период и строят отчёт заново
    private void ApplyPeriod(int days)
    {
        var to = DateTime.Today;
        _fromDate = to.AddDays(-(days - 1));
        _toDate = to;
        OnPropertyChanged(nameof(FromDate));
        OnPropertyChanged(nameof(ToDate));
        _ = GenerateAsync();
    }

    private void ApplyThisMonth()
    {
        var today = DateTime.Today;
        _fromDate = new DateTime(today.Year, today.Month, 1);
        _toDate = today;
        OnPropertyChanged(nameof(FromDate));
        OnPropertyChanged(nameof(ToDate));
        _ = GenerateAsync();
    }

    // Проверки периода те же, что на сервере: даты заданы, порядок верный, не длиннее ReportMaxDays
    private bool TryGetPeriod(out DateTime from, out DateTime to)
    {
        // Даты периода — календарные: без нормализации Local-дата ушла бы в UTC со сдвигом на сутки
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
            ToastService.Instance.Warning("Проверьте период", $"Период отчёта не более {Constants.ReportMaxDays} дней.");
            return false;
        }

        return true;
    }

    private void Apply(ApplicationsReportDto applications, OperationsReportDto operations)
    {
        PeriodText = $"Период: {LocalDateConverter.Format(applications.From, dateOnly: true)}"
                     + $" — {LocalDateConverter.Format(applications.To, dateOnly: true)}";

        ApplicationsTotalText = applications.Total.ToString();
        ApplicationsApprovedText = StatusCount(applications, StatusApproved).ToString();
        ApplicationsRejectedText = StatusCount(applications, StatusRejected).ToString();
        ApplicationsInWorkText = (StatusCount(applications, StatusNew) + StatusCount(applications, StatusInReview)).ToString();

        Fill(ApplicationsByType, applications.ByType.Select(row => new CountRowViewModel(row.Name, row.Count)));
        Fill(ApplicationsByDay, applications.ByDay.Select(ToDayRow));

        OperationsTransfersText = operations.ByCurrency.Sum(row => row.TransfersCount).ToString();
        OperationsDepositsText = operations.ByCurrency.Sum(row => row.DepositsCount).ToString();
        OperationsRejectedText = operations.RejectedCount.ToString();
        ServicesRevenueText = MoneyConverter.Format(operations.Services.Sum(row => row.Total), "BYN");

        Fill(OperationsByCurrency, operations.ByCurrency.Select(row => new CurrencySumRowViewModel(row)));
        Fill(OperationsByDay, operations.ByDay.Select(ToDayRow));
        Fill(ServicesRevenue, operations.Services.Select(row => new ServiceRevenueRowViewModel(row)));
        CommissionsText = BuildCommissionsText(operations.ByCurrency);
    }

    // Комиссии берутся в валюте перевода, поэтому по каждой валюте с начислениями выводится своя пара чисел
    private static string BuildCommissionsText(IEnumerable<CurrencySum> rows)
    {
        var parts = rows
            .Where(row => row.CommissionsCount > 0)
            .Select(row => $"{row.Currency}: {row.CommissionsCount} на {MoneyConverter.Format(row.CommissionsSum, row.Currency)}")
            .ToList();
        return parts.Count == 0
            ? "Комиссии за переводы за период не начислялись"
            : $"Комиссии за переводы — {string.Join("; ", parts)}";
    }

    private static int StatusCount(ApplicationsReportDto report, string statusName)
    {
        return report.ByStatus.FirstOrDefault(row => row.Name == statusName)?.Count ?? 0;
    }

    private static CountRowViewModel ToDayRow(DayValue day)
    {
        return new CountRowViewModel(LocalDateConverter.Format(day.Date, dateOnly: true), day.Count);
    }

    private static void Fill<T>(ObservableCollection<T> target, IEnumerable<T> rows)
    {
        target.Clear();
        foreach (var row in rows)
        {
            target.Add(row);
        }
    }
}
