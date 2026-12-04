using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Заявки» оператора (п. 10.5 ТЗ, мастер-деталь): фильтр статуса, поиск, список заявок
/// слева и карточка выбранной заявки справа — взятие в работу, одобрение и отклонение с комментарием,
/// переход в карточку клиента. Новая заявка приходит push-событием application.created.
/// Класс partial: действия по заявке вынесены в QueueViewModel.Decisions.cs.
/// </summary>
public sealed partial class QueueViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Заявки";

    private const int PageSize = 20;

    private readonly AsyncRelayCommand _refreshCommand;
    private readonly AsyncRelayCommand _takeCommand;
    private readonly AsyncRelayCommand _approveCommand;
    private readonly AsyncRelayCommand _rejectCommand;
    private readonly AsyncRelayCommand _releaseCommand;
    private readonly AsyncRelayCommand _openClientCommand;
    private string _search = string.Empty;
    private int _statusIndex;
    private QueueItemViewModel? _selectedItem;

    /// <summary>Создаёт страницу заявок; данные загружаются при открытии.</summary>
    public QueueViewModel()
    {
        Items = [];
        StatusFilters = ["Все", "Новые", "В работе", "Одобренные", "Отклонённые", "Отозванные"];
        _refreshCommand = new AsyncRelayCommand(_ => RefreshAsync());
        _takeCommand = new AsyncRelayCommand(_ => TakeInReviewAsync());
        _approveCommand = new AsyncRelayCommand(_ => DecideAsync(approve: true));
        _rejectCommand = new AsyncRelayCommand(_ => DecideAsync(approve: false));
        _releaseCommand = new AsyncRelayCommand(_ => ReleaseAsync());
        _openClientCommand = new AsyncRelayCommand(_ => OpenClientAsync());
        Pager = new PagerViewModel(ReloadForPagerAsync, PageSize);
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Заявки для текущей страницы пагинатора.</summary>
    public ObservableCollection<QueueItemViewModel> Items { get; }

    /// <summary>Варианты фильтра по статусу (первый — «Все»).</summary>
    public ObservableCollection<string> StatusFilters { get; }

    /// <summary>Пагинатор очереди (размер страницы 20).</summary>
    public PagerViewModel Pager { get; }

    /// <summary>Строка поиска по ФИО клиента и названию сервиса.</summary>
    public string Search
    {
        get => _search;
        set
        {
            if (!SetProperty(ref _search, value ?? string.Empty))
            {
                return;
            }

            Pager.Reset();
            _ = ReloadQuietlyAsync();
        }
    }

    /// <summary>Индекс фильтра по статусу: 0 — все, 1 — новые, 2 — в работе, 3 — одобренные, 4 — отклонённые, 5 — отозванные.</summary>
    public int StatusIndex
    {
        get => _statusIndex;
        set
        {
            if (!SetProperty(ref _statusIndex, value))
            {
                return;
            }

            Pager.Reset();
            _ = ReloadQuietlyAsync();
        }
    }

    /// <summary>Выбранная заявка; её показывает карточка справа.</summary>
    public QueueItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set
        {
            var previous = _selectedItem;
            if (!SetProperty(ref _selectedItem, value))
            {
                return;
            }

            // Черновик комментария относится к конкретной заявке — при смене выбора он сбрасывается
            if (previous is not null && !ReferenceEquals(previous, value))
            {
                previous.ClearComment();
            }

            OnPropertyChanged(nameof(HasSelection));
        }
    }

    /// <summary>Есть ли заявки в текущей странице списка.</summary>
    public bool HasItems => Items.Count > 0;

    /// <summary>Выбрана ли заявка (иначе в правой колонке пустое состояние).</summary>
    public bool HasSelection => _selectedItem is not null;

    /// <summary>Кнопка «Обновить» — перезагрузка очереди с текущими фильтрами.</summary>
    public ICommand RefreshCommand => _refreshCommand;

    /// <summary>Кнопка «Взять в работу» (только для новой заявки).</summary>
    public ICommand TakeInReviewCommand => _takeCommand;

    /// <summary>Кнопка «Одобрить» (SuccessButton).</summary>
    public ICommand ApproveCommand => _approveCommand;

    /// <summary>Кнопка «Отклонить» (DangerButton, комментарий обязателен).</summary>
    public ICommand RejectCommand => _rejectCommand;

    /// <summary>Кнопка «Вернуть в очередь» для заявки в работе у текущего оператора (расширение S17).</summary>
    public ICommand ReleaseCommand => _releaseCommand;

    /// <summary>Кнопка «Карточка клиента» — ClientDetailDialog для клиента заявки.</summary>
    public ICommand OpenClientCommand => _openClientCommand;

    /// <summary>Загружает первую страницу очереди и подписывается на push application.created.</summary>
    public override async Task LoadAsync()
    {
        AppState.Api.ApplicationCreated -= OnApplicationCreated;
        AppState.Api.ApplicationCreated += OnApplicationCreated;
        AppState.Api.ApplicationChanged -= OnApplicationChanged;
        AppState.Api.ApplicationChanged += OnApplicationChanged;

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

    /// <summary>Отписывается от push-событий при уходе со страницы.</summary>
    public override void OnLeave()
    {
        AppState.Api.ApplicationCreated -= OnApplicationCreated;
        AppState.Api.ApplicationChanged -= OnApplicationChanged;
    }

    // Статус заявки изменился на сервере (возврат в очередь, отзыв клиентом): строка обновляется
    private void OnApplicationChanged(ApplicationChangedEvent e)
    {
        _ = RefreshRowAsync(e.ApplicationId);
    }

    // Новая заявка от клиента: строка добавляется в начало, если подходит под фильтр (п. 10.5 ТЗ)
    private void OnApplicationCreated(ApplicationDto application)
    {
        if (!Fits(application))
        {
            return;
        }

        // Приоритетные заявки остаются первыми: новая обычная заявка встаёт после них
        var position = Items.TakeWhile(i => i.IsPriority).Count();
        Items.Insert(position, new QueueItemViewModel(application, CurrentOperatorId));
        if (Items.Count > PageSize)
        {
            Items.RemoveAt(Items.Count - 1);
        }

        Pager.TotalCount += 1;
        OnPropertyChanged(nameof(HasItems));
    }

    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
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

    private async Task LoadPageAsync()
    {
        var result = await AppState.Api.ApplicationsQueueAsync(new ApplicationsQuery
        {
            Page = Pager.Page,
            PageSize = Pager.PageSize,
            Status = SelectedStatus,
            Search = string.IsNullOrWhiteSpace(_search) ? null : _search.Trim()
        });

        Items.Clear();
        foreach (var item in result.Items)
        {
            Items.Add(new QueueItemViewModel(item, CurrentOperatorId));
        }

        Pager.TotalCount = result.TotalCount;
        OnPropertyChanged(nameof(HasItems));
        SelectedItem = Items.FirstOrDefault();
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

    private static int CurrentOperatorId => AppState.CurrentUser?.Id ?? 0;

    private ApplicationStatus? SelectedStatus => _statusIndex switch
    {
        1 => ApplicationStatus.New,
        2 => ApplicationStatus.InReview,
        3 => ApplicationStatus.Approved,
        4 => ApplicationStatus.Rejected,
        5 => ApplicationStatus.Cancelled,
        _ => null
    };
}
