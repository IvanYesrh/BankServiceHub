using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Сервисы» (п. 8.4 и 10.4 ТЗ): каталог с поиском и категорией, подача заявки
/// через диалог и список подключённых сервисов с отключением.
/// </summary>
public sealed class ServicesViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Сервисы";

    // Задержка поиска по п. 10.4 ТЗ: запрос уходит, когда пользователь перестал печатать
    private const int SearchDelayMs = 300;

    // Переход с «Моих заявок» просит открыть каталог: страница создаётся один раз вместе с меню
    private static bool _catalogRequested;

    private readonly AsyncRelayCommand _connectCommand;
    private readonly AsyncRelayCommand _disconnectCommand;
    private CancellationTokenSource? _searchCts;
    private bool _isCatalogTab = true;
    private string _search = string.Empty;
    private int _categoryIndex;

    /// <summary>Создаёт страницу сервисов; данные загружаются при открытии.</summary>
    public ServicesViewModel()
    {
        Catalog = [];
        MyServices = [];
        Categories = ["Все", .. Constants.ServiceCategories];
        _connectCommand = new AsyncRelayCommand(p => ConnectAsync(p as ServiceCardViewModel));
        _disconnectCommand = new AsyncRelayCommand(p => DisconnectAsync(p as ClientServiceDto));
    }

    /// <summary>Заголовок страницы в шапке окна.</summary>
    public override string Title => MenuTitle;

    /// <summary>Карточки каталога (активные сервисы по фильтру).</summary>
    public ObservableCollection<ServiceCardViewModel> Catalog { get; }

    /// <summary>Подключения клиента (вкладка «Мои сервисы»).</summary>
    public ObservableCollection<ClientServiceDto> MyServices { get; }

    /// <summary>Категории фильтра: «Все» и пять категорий из Constants (п. 10.4 ТЗ).</summary>
    public ObservableCollection<string> Categories { get; }

    /// <summary>Открыта вкладка «Каталог».</summary>
    public bool IsCatalogTab
    {
        get => _isCatalogTab;
        set
        {
            if (!SetProperty(ref _isCatalogTab, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsMyServicesTab));
            if (value)
            {
                _ = ReloadCatalogQuietlyAsync();
            }
            else
            {
                _ = ReloadMyServicesQuietlyAsync();
            }
        }
    }

    /// <summary>Открыта вкладка «Мои сервисы»; запись true переключает вкладку, false игнорируется.</summary>
    public bool IsMyServicesTab
    {
        get => !_isCatalogTab;
        set
        {
            if (value)
            {
                IsCatalogTab = false;
            }
        }
    }

    /// <summary>Строка поиска по названию и описанию (ввод с задержкой 300 мс).</summary>
    public string Search
    {
        get => _search;
        set
        {
            if (SetProperty(ref _search, value ?? string.Empty))
            {
                _ = DebounceSearchAsync();
            }
        }
    }

    /// <summary>Индекс категории в <see cref="Categories"/>: 0 — «Все».</summary>
    public int CategoryIndex
    {
        get => _categoryIndex;
        set
        {
            if (SetProperty(ref _categoryIndex, value))
            {
                _ = ReloadCatalogQuietlyAsync();
            }
        }
    }

    /// <summary>Есть ли карточки каталога (иначе пустое состояние).</summary>
    public bool HasCatalog => Catalog.Count > 0;

    /// <summary>Есть ли подключённые сервисы (иначе пустое состояние).</summary>
    public bool HasMyServices => MyServices.Count > 0;

    /// <summary>Кнопка «Подать заявку» на карточке каталога.</summary>
    public ICommand ConnectCommand => _connectCommand;

    /// <summary>Кнопка «Отключить» в строке «Моих сервисов».</summary>
    public ICommand DisconnectCommand => _disconnectCommand;

    /// <summary>Просит открыть вкладку «Каталог» при следующем открытии страницы (кнопка «Подключить сервис»).</summary>
    public static void RequestCatalog()
    {
        _catalogRequested = true;
    }

    /// <summary>Загружает каталог и подключения клиента.</summary>
    public override async Task LoadAsync()
    {
        if (_catalogRequested)
        {
            // Поле меняем напрямую: сеттер свойства запустил бы лишнюю перезагрузку каталога
            _catalogRequested = false;
            _isCatalogTab = true;
            OnPropertyChanged(nameof(IsCatalogTab));
            OnPropertyChanged(nameof(IsMyServicesTab));
        }

        IsBusy = true;
        try
        {
            await ReloadAsync();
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

    private async Task ReloadAsync()
    {
        await ReloadCatalogAsync();
        await ReloadMyServicesAsync();
    }

    private async Task ReloadCatalogAsync()
    {
        var category = CategoryIndex > 0 ? Categories[CategoryIndex] : null;
        var services = await AppState.Api.ServicesListAsync(new ServicesQuery
        {
            Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim(),
            Category = category,
            OnlyActive = true
        });

        Catalog.Clear();
        foreach (var service in services)
        {
            Catalog.Add(new ServiceCardViewModel(service));
        }

        OnPropertyChanged(nameof(HasCatalog));
    }

    private async Task ReloadMyServicesAsync()
    {
        var services = await AppState.Api.ServicesMyAsync();

        MyServices.Clear();
        foreach (var service in services)
        {
            MyServices.Add(service);
        }

        OnPropertyChanged(nameof(HasMyServices));
    }

    private async Task ReloadCatalogQuietlyAsync()
    {
        try
        {
            await ReloadCatalogAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    private async Task ReloadMyServicesQuietlyAsync()
    {
        try
        {
            await ReloadMyServicesAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    // Поиск с задержкой: предыдущий запрос отменяется, уходит только последний ввод
    private async Task DebounceSearchAsync()
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        var cts = new CancellationTokenSource();
        _searchCts = cts;

        try
        {
            await Task.Delay(SearchDelayMs, cts.Token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested)
        {
            return;
        }

        await ReloadCatalogQuietlyAsync();
    }

    private async Task ConnectAsync(ServiceCardViewModel? card)
    {
        if (card is null)
        {
            return;
        }

        var dialog = new ConnectServiceDialogViewModel(card.Service);
        if (!await DialogService.Instance.ShowAsync(dialog))
        {
            return;
        }

        ToastService.Instance.Success("Заявка отправлена", $"Сервис «{card.Name}» — на рассмотрении.");
        await ReloadCatalogQuietlyAsync();
    }

    private async Task DisconnectAsync(ClientServiceDto? service)
    {
        if (service is null)
        {
            return;
        }

        var confirmed = await DialogService.Instance.ConfirmAsync(
            "Отключение сервиса",
            $"Отключить сервис «{service.ServiceName}»? Услуга перестанет быть доступной.",
            "Отключить",
            isDanger: true);
        if (!confirmed)
        {
            return;
        }

        try
        {
            await AppState.Api.ServicesDisconnectAsync(new IdRequest { Id = service.Id });
            ToastService.Instance.Success("Сервис отключён", service.ServiceName);
            await ReloadAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }
}
