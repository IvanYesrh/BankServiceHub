using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Мои заявки» (п. 8.4 и 10.4 ТЗ): список заявок клиента с фильтром по статусу,
/// подача заявки на открытие счёта и переход на каталог сервисов. Строка обновляется
/// push-событием application.changed.
/// </summary>
public sealed class MyApplicationsViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Мои заявки";

    private const int PageSize = 20;

    private readonly AsyncRelayCommand _openAccountCommand;
    private readonly RelayCommand _connectServiceCommand;
    private readonly AsyncRelayCommand _cancelCommand;
    private int _statusIndex;

    /// <summary>Создаёт страницу заявок; данные загружаются при открытии.</summary>
    public MyApplicationsViewModel()
    {
        Applications = [];
        StatusFilters = ["Все", "Новая", "На рассмотрении", "Одобрена", "Отклонена", "Отозвана"];
        _openAccountCommand = new AsyncRelayCommand(_ => OpenAccountAsync());
        _connectServiceCommand = new RelayCommand(_ => OpenServicesCatalog());
        _cancelCommand = new AsyncRelayCommand(parameter => CancelAsync(parameter as ApplicationRowViewModel));
        Pager = new PagerViewModel(ReloadForPagerAsync, PageSize);
    }

    /// <summary>Заголовок страницы в шапке окна.</summary>
    public override string Title => MenuTitle;

    /// <summary>Заявки клиента для текущей страницы пагинатора.</summary>
    public ObservableCollection<ApplicationRowViewModel> Applications { get; }

    /// <summary>Варианты фильтра по статусу (первый — «Все»).</summary>
    public ObservableCollection<string> StatusFilters { get; }

    /// <summary>Пагинатор списка заявок (размер страницы 20).</summary>
    public PagerViewModel Pager { get; }

    /// <summary>Индекс фильтра по статусу: 0 — все, 1 — новая, 2 — на рассмотрении, 3 — одобрена, 4 — отклонена, 5 — отозвана.</summary>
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

    /// <summary>Есть ли заявки в текущей странице списка.</summary>
    public bool HasApplications => Applications.Count > 0;

    /// <summary>Кнопка «Открыть счёт» — диалог заявки на открытие счёта.</summary>
    public ICommand OpenAccountCommand => _openAccountCommand;

    /// <summary>Кнопка «Подключить сервис» — переход на каталог «Сервисов».</summary>
    public ICommand ConnectServiceCommand => _connectServiceCommand;

    /// <summary>Кнопка «Отозвать» в строке новой заявки (расширение S17).</summary>
    public ICommand CancelCommand => _cancelCommand;

    /// <summary>Загружает заявки; подписывается на push-событие application.changed.</summary>
    public override async Task LoadAsync()
    {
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
        AppState.Api.ApplicationChanged -= OnApplicationChanged;
    }

    // Статус заявки изменил оператор: обновляем одну строку, не перезагружая страницу (п. 10.4 ТЗ)
    private void OnApplicationChanged(ApplicationChangedEvent e)
    {
        _ = RefreshRowAsync(e.ApplicationId);
    }

    private async Task RefreshRowAsync(int applicationId)
    {
        try
        {
            var row = Applications.FirstOrDefault(a => a.Id == applicationId);
            if (row is null)
            {
                await LoadPageAsync();
                return;
            }

            var updated = await AppState.Api.ApplicationsGetAsync(new IdRequest { Id = applicationId });
            Applications[Applications.IndexOf(row)] = new ApplicationRowViewModel(updated);
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    private async Task LoadPageAsync()
    {
        var result = await AppState.Api.ApplicationsMyAsync(new ApplicationsQuery
        {
            Page = Pager.Page,
            PageSize = Pager.PageSize,
            Status = SelectedStatus
        });

        Applications.Clear();
        foreach (var item in result.Items)
        {
            Applications.Add(new ApplicationRowViewModel(item));
        }

        Pager.TotalCount = result.TotalCount;
        OnPropertyChanged(nameof(HasApplications));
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

    private async Task OpenAccountAsync()
    {
        var dialog = new OpenAccountDialogViewModel();
        if (!await DialogService.Instance.ShowAsync(dialog))
        {
            return;
        }

        ToastService.Instance.Success("Заявка отправлена", "Заявка на открытие счёта — на рассмотрении.");
        await ReloadQuietlyAsync();
    }

    // Отзыв заявки клиентом: доступен, пока заявку не взяли в работу
    private async Task CancelAsync(ApplicationRowViewModel? row)
    {
        if (row is null || !row.CanCancel)
        {
            return;
        }

        var confirmed = await DialogService.Instance.ConfirmAsync(
            "Отзыв заявки",
            $"Отозвать заявку №{row.Id} ({row.ObjectText})? Она будет снята с рассмотрения. "
            + "Если заявка уже взята в работу, отозвать её нельзя.",
            "Отозвать",
            isDanger: true);
        if (!confirmed)
        {
            return;
        }

        try
        {
            await AppState.Api.ApplicationsCancelAsync(new CancelApplicationRequest { Id = row.Id });
            ToastService.Instance.Success("Заявка отозвана", $"Заявка №{row.Id}");
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }

        await ReloadQuietlyAsync();
    }

    private void OpenServicesCatalog()
    {
        ServicesViewModel.RequestCatalog();
        OpenMenu(ServicesViewModel.MenuTitle);
    }

    // Страницы создаются один раз внутри меню, поэтому переход — команда нужного пункта
    private static void OpenMenu(string title)
    {
        foreach (var item in ShellViewModel.Current.MenuItems)
        {
            if (item.Title == title)
            {
                item.Command.Execute(null);
                return;
            }
        }
    }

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
