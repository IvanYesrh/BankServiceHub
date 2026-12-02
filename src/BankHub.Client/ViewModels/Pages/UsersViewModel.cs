using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Пользователи» администратора (п. 10.6 ТЗ): поиск, фильтры роли и статуса, создание
/// сотрудника, изменение ФИО и роли, блокировка с причиной и сброс пароля. Действия над собой
/// скрыты в списке.
/// </summary>
public sealed class UsersViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Пользователи";

    private const int PageSize = 20;

    private readonly AsyncRelayCommand _addCommand;
    private readonly AsyncRelayCommand _editCommand;
    private readonly AsyncRelayCommand _blockCommand;
    private readonly AsyncRelayCommand _resetPasswordCommand;
    private string _search = string.Empty;
    private int _roleIndex;
    private int _statusIndex;

    /// <summary>Создаёт страницу пользователей; данные загружаются при открытии.</summary>
    public UsersViewModel()
    {
        Users = [];
        RoleFilters = ["Все", "Клиенты", "Операторы", "Администраторы"];
        StatusFilters = ["Все", "Активные", "Заблокированные"];
        _addCommand = new AsyncRelayCommand(_ => AddAsync());
        _editCommand = new AsyncRelayCommand(parameter => EditAsync(parameter as UserRowViewModel));
        _blockCommand = new AsyncRelayCommand(parameter => BlockAsync(parameter as UserRowViewModel));
        _resetPasswordCommand = new AsyncRelayCommand(parameter => ResetPasswordAsync(parameter as UserRowViewModel));
        Pager = new PagerViewModel(ReloadForPagerAsync, PageSize);
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Пользователи для текущей страницы пагинатора.</summary>
    public ObservableCollection<UserRowViewModel> Users { get; }

    /// <summary>Варианты фильтра по роли (первый — «Все»).</summary>
    public ObservableCollection<string> RoleFilters { get; }

    /// <summary>Варианты фильтра по статусу (первый — «Все»).</summary>
    public ObservableCollection<string> StatusFilters { get; }

    /// <summary>Пагинатор списка пользователей (размер страницы 20).</summary>
    public PagerViewModel Pager { get; }

    /// <summary>Строка поиска по логину и ФИО.</summary>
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

    /// <summary>Индекс фильтра по роли: 0 — все, 1 — клиенты, 2 — операторы, 3 — администраторы.</summary>
    public int RoleIndex
    {
        get => _roleIndex;
        set
        {
            if (!SetProperty(ref _roleIndex, value))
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

    /// <summary>Есть ли пользователи в текущей странице списка.</summary>
    public bool HasUsers => Users.Count > 0;

    /// <summary>Кнопка «Добавить сотрудника» — диалог создания.</summary>
    public ICommand AddCommand => _addCommand;

    /// <summary>Кнопка «Изменить» в строке сотрудника.</summary>
    public ICommand EditCommand => _editCommand;

    /// <summary>Кнопка «Заблокировать»/«Разблокировать» в строке.</summary>
    public ICommand BlockCommand => _blockCommand;

    /// <summary>Кнопка «Сбросить пароль» в строке.</summary>
    public ICommand ResetPasswordCommand => _resetPasswordCommand;

    /// <summary>Загружает первую страницу списка пользователей.</summary>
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

    private async Task AddAsync()
    {
        var dialog = new UserEditDialogViewModel();
        if (!await DialogService.Instance.ShowAsync(dialog))
        {
            return;
        }

        ToastService.Instance.Success("Сотрудник создан", dialog.Result?.FullName);
        await ReloadQuietlyAsync();
    }

    private async Task EditAsync(UserRowViewModel? row)
    {
        if (row is null || !row.CanEdit)
        {
            return;
        }

        var dialog = new UserEditDialogViewModel(row.User);
        if (!await DialogService.Instance.ShowAsync(dialog))
        {
            return;
        }

        // При смене роли сервер завершает сессии сотрудника — предупреждаем администратора
        var roleChanged = dialog.Result is { } updated && updated.Role != row.Role;
        ToastService.Instance.Success(
            "Данные сохранены",
            roleChanged ? $"{row.Login}: роль изменена, сотруднику нужно войти заново" : row.Login);
        await ReloadQuietlyAsync();
    }

    private async Task BlockAsync(UserRowViewModel? row)
    {
        if (row is null || row.IsSelf)
        {
            return;
        }

        var blocking = !row.IsBlocked;
        var dialog = new BlockReasonDialogViewModel(
            blocking ? "Блокировка пользователя" : "Разблокировка пользователя",
            $"{row.FullName} ({row.Login})",
            blocking,
            reason => AppState.Api.UsersSetBlockedAsync(new SetBlockedRequest
            {
                Id = row.Id,
                Blocked = blocking,
                Reason = reason
            }));

        if (!await DialogService.Instance.ShowAsync(dialog))
        {
            return;
        }

        ToastService.Instance.Success(
            blocking ? "Пользователь заблокирован" : "Пользователь разблокирован",
            row.Login);
        await ReloadQuietlyAsync();
    }

    private async Task ResetPasswordAsync(UserRowViewModel? row)
    {
        if (row is null || row.IsSelf)
        {
            return;
        }

        var dialog = new ResetPasswordDialogViewModel(row.User);
        if (!await DialogService.Instance.ShowAsync(dialog))
        {
            return;
        }

        ToastService.Instance.Success(
            "Пароль сброшен",
            $"{row.Login}: сотруднику нужно войти заново");
        await ReloadQuietlyAsync();
    }

    private async Task LoadPageAsync()
    {
        var result = await AppState.Api.UsersListAsync(new UsersQuery
        {
            Page = Pager.Page,
            PageSize = Pager.PageSize,
            Search = string.IsNullOrWhiteSpace(_search) ? null : _search.Trim(),
            Role = SelectedRole,
            Status = SelectedStatus
        });

        Users.Clear();
        foreach (var item in result.Items)
        {
            Users.Add(new UserRowViewModel(item));
        }

        Pager.TotalCount = result.TotalCount;
        OnPropertyChanged(nameof(HasUsers));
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

    private Role? SelectedRole => _roleIndex switch
    {
        1 => Role.Customer,
        2 => Role.Operator,
        3 => Role.Administrator,
        _ => null
    };

    private UserStatus? SelectedStatus => _statusIndex switch
    {
        1 => UserStatus.Active,
        2 => UserStatus.Blocked,
        _ => null
    };
}
