using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Клиенты» (п. 10.5 ТЗ): поиск по ФИО, логину, телефону и паспорту, фильтры статуса
/// учётной записи и статуса проверки (S16g), список клиентов, проверка клиента одной кнопкой
/// и открытие карточки, из которой выполняются пополнение, смена лимита и блокировка.
/// </summary>
public sealed class ClientsViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Клиенты";

    private const int PageSize = 20;

    private readonly AsyncRelayCommand _openCommand;
    private readonly AsyncRelayCommand _refreshCommand;
    private readonly AsyncRelayCommand _verifyCommand;
    private string _search = string.Empty;
    private int _statusIndex;
    private int _verificationIndex;
    private ClientRowViewModel? _selectedClient;

    /// <summary>Создаёт страницу клиентов; данные загружаются при открытии.</summary>
    public ClientsViewModel()
    {
        Clients = [];
        StatusFilters = ["Все", "Активные", "Заблокированные"];
        VerificationFilters = ["Все", "На проверке", "Проверенные"];
        // Команда доступна всегда: двойной щелчок по строке тоже её вызывает, а строку мог ещё не выделить
        _openCommand = new AsyncRelayCommand(parameter => OpenAsync(parameter as ClientRowViewModel ?? SelectedClient));
        _refreshCommand = new AsyncRelayCommand(_ => RefreshAsync());
        _verifyCommand = new AsyncRelayCommand(_ => VerifyAsync(), _ => CanVerifySelected);
        Pager = new PagerViewModel(ReloadForPagerAsync, PageSize);
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Клиенты для текущей страницы пагинатора.</summary>
    public ObservableCollection<ClientRowViewModel> Clients { get; }

    /// <summary>Варианты фильтра по статусу (первый — «Все»).</summary>
    public ObservableCollection<string> StatusFilters { get; }

    /// <summary>Варианты фильтра по статусу проверки клиента (S16g): «Все», «На проверке», «Проверенные».</summary>
    public ObservableCollection<string> VerificationFilters { get; }

    /// <summary>Пагинатор списка клиентов (размер страницы 20).</summary>
    public PagerViewModel Pager { get; }

    /// <summary>Строка поиска: ФИО, логин, телефон или паспорт.</summary>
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

    /// <summary>Индекс фильтра по статусу: 0 — все, 1 — активные, 2 — заблокированные.</summary>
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

    /// <summary>Индекс фильтра по проверке клиента: 0 — все, 1 — на проверке, 2 — проверенные.</summary>
    public int VerificationIndex
    {
        get => _verificationIndex;
        set
        {
            if (!SetProperty(ref _verificationIndex, value))
            {
                return;
            }

            Pager.Reset();
            _ = ReloadQuietlyAsync();
        }
    }

    /// <summary>Выбранный клиент; двойной щелчок и кнопка «Открыть» показывают его карточку.</summary>
    public ClientRowViewModel? SelectedClient
    {
        get => _selectedClient;
        set
        {
            if (!SetProperty(ref _selectedClient, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CanVerifySelected));
            _verifyCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>Кнопка «Проверить» активна, когда выбран клиент, ожидающий проверки.</summary>
    public bool CanVerifySelected => _selectedClient?.IsPending == true;

    /// <summary>Есть ли клиенты в текущей странице списка.</summary>
    public bool HasClients => Clients.Count > 0;

    /// <summary>Кнопка «Открыть» — карточка выбранного клиента.</summary>
    public ICommand OpenCommand => _openCommand;

    /// <summary>Кнопка «Обновить» — перезагрузка списка без смены фильтров.</summary>
    public ICommand RefreshCommand => _refreshCommand;

    /// <summary>Кнопка «Проверить» — подтверждение данных выбранного клиента (clients.verify, S16g).</summary>
    public ICommand VerifyCommand => _verifyCommand;

    /// <summary>Загружает первую страницу списка клиентов.</summary>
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

    private async Task OpenAsync(ClientRowViewModel? row)
    {
        if (row is null)
        {
            ToastService.Instance.Info("Клиент не выбран", "Выберите строку или дважды щёлкните по ней.");
            return;
        }

        ClientDetailDto detail;
        try
        {
            detail = await AppState.Api.ClientsGetAsync(new IdRequest { Id = row.ClientId });
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            return;
        }

        SelectedClient = row;
        await DialogService.Instance.ShowAsync(new ClientDetailDialogViewModel(detail));
        await ReloadQuietlyAsync();
    }

    // Проверка клиента: одно действие сервера, после него клиенту открываются денежные операции
    private async Task VerifyAsync()
    {
        var row = _selectedClient;
        if (row is null)
        {
            ToastService.Instance.Info("Клиент не выбран", "Выберите строку со статусом «На проверке».");
            return;
        }

        try
        {
            await AppState.Api.ClientsVerifyAsync(new IdRequest { Id = row.ClientId });
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            return;
        }

        ToastService.Instance.Success("Клиент проверен", $"{row.FullName}: операции по счетам разрешены");
        await ReloadQuietlyAsync();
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
        var result = await AppState.Api.ClientsSearchAsync(new ClientsQuery
        {
            Page = Pager.Page,
            PageSize = Pager.PageSize,
            Search = string.IsNullOrWhiteSpace(_search) ? null : _search.Trim(),
            Status = SelectedStatus,
            Verification = SelectedVerification
        });

        Clients.Clear();
        foreach (var item in result.Items)
        {
            Clients.Add(new ClientRowViewModel(item));
        }

        Pager.TotalCount = result.TotalCount;
        OnPropertyChanged(nameof(HasClients));

        // Выбранная строка могла уйти из списка после смены фильтра
        var selected = _selectedClient;
        if (selected is not null && Clients.All(c => c.ClientId != selected.ClientId))
        {
            SelectedClient = null;
        }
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

    private UserStatus? SelectedStatus => _statusIndex switch
    {
        1 => UserStatus.Active,
        2 => UserStatus.Blocked,
        _ => null
    };

    private ClientStatus? SelectedVerification => _verificationIndex switch
    {
        1 => ClientStatus.Pending,
        2 => ClientStatus.Verified,
        _ => null
    };
}
