using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Каталог сервисов» администратора (п. 10.6 ТЗ): поиск, добавление и изменение
/// сервисов в диалоге, смена активности. сервер отдаёт администратору полный каталог
/// (в том числе неактивные сервисы), поэтому список показывается целиком, без страниц.
/// </summary>
public sealed class ServicesAdminViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Каталог сервисов";

    // Задержка поиска: запрос уходит, когда пользователь перестал печатать
    private const int SearchDelayMs = 300;

    private readonly AsyncRelayCommand _addCommand;
    private readonly AsyncRelayCommand _editCommand;
    private readonly AsyncRelayCommand _toggleCommand;
    private CancellationTokenSource? _searchCts;
    private string _search = string.Empty;

    /// <summary>Создаёт страницу каталога; данные загружаются при открытии.</summary>
    public ServicesAdminViewModel()
    {
        Services = [];
        _addCommand = new AsyncRelayCommand(_ => AddAsync());
        _editCommand = new AsyncRelayCommand(row => EditAsync(row as ServiceRowViewModel));
        _toggleCommand = new AsyncRelayCommand(row => ToggleAsync(row as ServiceRowViewModel));
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Сервисы каталога (все — по фильтру поиска).</summary>
    public ObservableCollection<ServiceRowViewModel> Services { get; }

    /// <summary>Строка поиска по названию и описанию (задержка 300 мс).</summary>
    public string Search
    {
        get => _search;
        set
        {
            if (!SetProperty(ref _search, value ?? string.Empty))
            {
                return;
            }

            _ = DebounceSearchAsync();
        }
    }

    /// <summary>Есть ли сервисы в списке.</summary>
    public bool HasServices => Services.Count > 0;

    /// <summary>Кнопка «Добавить сервис».</summary>
    public ICommand AddCommand => _addCommand;

    /// <summary>Кнопка «Изменить» в строке (параметр — строка каталога).</summary>
    public ICommand EditCommand => _editCommand;

    /// <summary>Кнопка «Активировать/Деактивировать» в строке.</summary>
    public ICommand ToggleCommand => _toggleCommand;

    /// <summary>Загружает полный каталог сервисов.</summary>
    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            await LoadServicesAsync();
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

    /// <summary>Отменяет отложенный поиск при уходе со страницы.</summary>
    public override void OnLeave()
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = null;
    }

    private async Task LoadServicesAsync()
    {
        // Администратору нужны и неактивные сервисы, поэтому OnlyActive не задаётся
        var services = await AppState.Api.ServicesListAsync(new ServicesQuery
        {
            Search = string.IsNullOrWhiteSpace(_search) ? null : _search.Trim()
        });

        Services.Clear();
        foreach (var service in services)
        {
            Services.Add(new ServiceRowViewModel(service));
        }

        OnPropertyChanged(nameof(HasServices));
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

        await ReloadQuietlyAsync();
    }

    private async Task AddAsync()
    {
        await OpenEditorAsync(null);
    }

    private async Task EditAsync(ServiceRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        await OpenEditorAsync(row.Service);
    }

    private async Task OpenEditorAsync(ServiceDto? service)
    {
        var dialog = new ServiceEditDialogViewModel(service);
        var saved = await DialogService.Instance.ShowAsync(dialog);
        if (!saved)
        {
            return;
        }

        ToastService.Instance.Success(dialog.IsCreate ? "Сервис добавлен" : "Сервис изменён", dialog.Result?.Name);
        await ReloadQuietlyAsync();
    }

    // Активация и деактивация — та же services.save с обратным IsActive, но с подтверждением
    private async Task ToggleAsync(ServiceRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        var activate = !row.IsActive;
        var confirmed = await DialogService.Instance.ConfirmAsync(
            activate ? "Активировать сервис" : "Деактивировать сервис",
            activate
                ? $"Сервис «{row.Name}» снова появится в каталоге клиентов."
                : $"Сервис «{row.Name}» исчезнет из каталога клиентов; у тех, кто уже подключён, он останется.",
            activate ? "Активировать" : "Деактивировать",
            isDanger: !activate);

        if (!confirmed)
        {
            return;
        }

        await AppState.Api.ServicesSaveAsync(new ServiceEditRequest
        {
            Id = row.Service.Id,
            Name = row.Service.Name,
            Description = row.Service.Description,
            Category = row.Service.Category,
            MonthlyFee = row.Service.MonthlyFee,
            Requirements = row.Service.Requirements,
            IsActive = activate
        });

        ToastService.Instance.Success(activate ? "Сервис активирован" : "Сервис деактивирован", row.Name);
        await ReloadQuietlyAsync();
    }

    private async Task ReloadQuietlyAsync()
    {
        try
        {
            await LoadServicesAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }
}
