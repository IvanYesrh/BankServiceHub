using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Операции» оператора (п. 10.5 ТЗ): журнал всех операций банка с фильтрами
/// по периоду, типу, статусу и части номера счёта, постраничной навигацией (размер 20)
/// и полными именами отправителя, получателя и инициатора.
/// </summary>
public sealed class OperationsViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Операции";

    private const int PageSize = 20;

    // Задержка ввода номера счёта: запрос уходит, когда оператор перестал печатать
    private const int SearchDelayMs = 300;

    private readonly RelayCommand _resetCommand;
    private CancellationTokenSource? _numberCts;
    private string _accountNumber = string.Empty;
    private DateTime? _fromDate;
    private DateTime? _toDate;
    private int _typeIndex;
    private int _statusIndex;

    /// <summary>Создаёт страницу операций; данные загружаются при открытии.</summary>
    public OperationsViewModel()
    {
        Operations = [];
        TypeFilters = ["Все", "Перевод", "Пополнение", "Плата за услугу", "Комиссия", "Платёж"];
        StatusFilters = ["Все", "Успешно", "Отклонена"];
        _resetCommand = new RelayCommand(_ => ResetFilters());
        Pager = new PagerViewModel(ReloadForPagerAsync, PageSize);
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Операции текущей страницы пагинатора.</summary>
    public ObservableCollection<OperationJournalRowViewModel> Operations { get; }

    /// <summary>Варианты фильтра по типу (первый — «Все»).</summary>
    public ObservableCollection<string> TypeFilters { get; }

    /// <summary>Варианты фильтра по статусу (первый — «Все»).</summary>
    public ObservableCollection<string> StatusFilters { get; }

    /// <summary>Пагинатор журнала (размер страницы 20).</summary>
    public PagerViewModel Pager { get; }

    /// <summary>Начало периода; null — без ограничения.</summary>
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

    /// <summary>Конец периода (день включается); null — без ограничения.</summary>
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

    /// <summary>Индекс фильтра типа: 0 — все, 1 — перевод, 2 — пополнение.</summary>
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

    /// <summary>Индекс фильтра статуса: 0 — все, 1 — успешно, 2 — отклонена.</summary>
    public int StatusIndex
    {
        get => _statusIndex;
        set
        {
            if (SetProperty(ref _statusIndex, value))
            {
                ReloadFromFirstPage();
            }
        }
    }

    /// <summary>Часть номера счёта отправителя или получателя; поиск с задержкой 300 мс.</summary>
    public string AccountNumber
    {
        get => _accountNumber;
        set
        {
            if (!SetProperty(ref _accountNumber, value ?? string.Empty))
            {
                return;
            }

            Pager.Reset();
            _ = DebounceReloadAsync();
        }
    }

    /// <summary>Есть ли операции в текущей странице журнала.</summary>
    public bool HasOperations => Operations.Count > 0;

    /// <summary>Кнопка «Сбросить»: все фильтры возвращаются к исходным значениям.</summary>
    public ICommand ResetCommand => _resetCommand;

    /// <summary>Загружает первую страницу журнала операций.</summary>
    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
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

    /// <summary>Сбрасывает задержку поиска при уходе со страницы.</summary>
    public override void OnLeave()
    {
        _numberCts?.Cancel();
        _numberCts?.Dispose();
        _numberCts = null;
    }

    private async Task LoadPageAsync()
    {
        var result = await AppState.Api.OperationsListAsync(new TransactionsQuery
        {
            Page = Pager.Page,
            PageSize = Pager.PageSize,
            From = _fromDate is { } from ? CalendarDate.Normalize(from) : null,
            To = _toDate is { } to ? CalendarDate.Normalize(to) : null,
            Type = SelectedType,
            Status = SelectedStatus,
            AccountNumber = string.IsNullOrWhiteSpace(_accountNumber) ? null : _accountNumber.Trim()
        });

        Operations.Clear();
        foreach (var item in result.Items)
        {
            Operations.Add(new OperationJournalRowViewModel(item));
        }

        Pager.TotalCount = result.TotalCount;
        OnPropertyChanged(nameof(HasOperations));
    }

    // Фильтры-списки и период применяются сразу: страница возвращается на первую
    private void ReloadFromFirstPage()
    {
        Pager.Reset();
        _ = ReloadQuietlyAsync();
    }

    // Поиск по номеру с задержкой: предыдущий запрос отменяется, уходит только последний ввод
    private async Task DebounceReloadAsync()
    {
        _numberCts?.Cancel();
        _numberCts?.Dispose();
        var cts = new CancellationTokenSource();
        _numberCts = cts;

        try
        {
            await Task.Delay(SearchDelayMs, cts.Token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (!cts.IsCancellationRequested)
        {
            await ReloadQuietlyAsync();
        }
    }

    // Сброс меняет все фильтры сразу и делает один запрос; поля обновляются без перезагрузки на каждое
    private void ResetFilters()
    {
        _fromDate = null;
        _toDate = null;
        _typeIndex = 0;
        _statusIndex = 0;
        _accountNumber = string.Empty;

        OnPropertyChanged(nameof(FromDate));
        OnPropertyChanged(nameof(ToDate));
        OnPropertyChanged(nameof(TypeIndex));
        OnPropertyChanged(nameof(StatusIndex));
        OnPropertyChanged(nameof(AccountNumber));

        Pager.Reset();
        _ = ReloadQuietlyAsync();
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
        1 => TransactionType.Transfer,
        2 => TransactionType.Deposit,
        3 => TransactionType.ServiceFee,
        4 => TransactionType.Commission,
        5 => TransactionType.Payment,
        _ => null
    };

    private TransactionStatus? SelectedStatus => _statusIndex switch
    {
        1 => TransactionStatus.Success,
        2 => TransactionStatus.Rejected,
        _ => null
    };
}
