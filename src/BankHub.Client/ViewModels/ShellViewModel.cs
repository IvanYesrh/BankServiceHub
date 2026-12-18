using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels;

/// <summary>
/// Оболочка приложения: пользователь, меню по роли, текущая страница, счётчики уведомлений и заявок,
/// признак потери соединения и выход из системы (разделы 9.2 и 10.3 ТЗ).
/// </summary>
public sealed class ShellViewModel : ViewModelBase
{
    private static readonly CultureInfo RuCulture = CultureInfo.GetCultureInfo("ru-RU");

    private readonly List<(MenuItemViewModel Item, PageViewModel Page)> _entries = [];
    private PageViewModel? _currentPage;
    private MenuItemViewModel? _notificationsItem;
    private MenuItemViewModel? _queueItem;
    private int _unreadCount;
    private int _newApplicationsCount;
    private bool _isConnectionLost;

    /// <summary>
    /// Создаёт оболочку для вошедшего пользователя, строит меню по его роли
    /// и подписывается на push-события.
    /// </summary>
    public ShellViewModel()
    {
        Current = this;
        MenuItems = [];
        LogoutCommand = new AsyncRelayCommand(_ => LogoutAsync());
        ReturnToLoginCommand = new RelayCommand(_ => ReturnToLoginRequested?.Invoke());
        OpenNotificationsCommand = new AsyncRelayCommand(_ => OpenNotificationsAsync());

        BuildMenu();

        AppState.Api.NotificationReceived += OnNotificationReceived;
        AppState.Api.ApplicationCreated += OnApplicationCreated;
        AppState.Network.Disconnected += OnDisconnected;
    }

    /// <summary>Текущая оболочка — для перехода на страницу из кода страницы (п. 10.1 ТЗ).</summary>
    public static ShellViewModel Current { get; private set; } = null!;

    /// <summary>
    /// Возникает по кнопке «Выйти» и по кнопке «Вернуться ко входу» на панели потери соединения:
    /// окна переключает App (закрывает оболочку и открывает окно входа).
    /// </summary>
    public event Action? ReturnToLoginRequested;

    /// <summary>Пункты меню текущей роли (порядок — п. 10.3 ТЗ).</summary>
    public ObservableCollection<MenuItemViewModel> MenuItems { get; }

    /// <summary>Открытая страница; null, пока ни одна страница не открыта.</summary>
    public PageViewModel? CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    /// <summary>Кнопка «Выйти»: отправляет auth.logout и просит App вернуться ко входу.</summary>
    public ICommand LogoutCommand { get; }

    /// <summary>Кнопка «Вернуться ко входу» на панели потери соединения.</summary>
    public ICommand ReturnToLoginCommand { get; }

    /// <summary>Колокольчик в шапке (уведомления клиента).</summary>
    public ICommand OpenNotificationsCommand { get; }

    /// <summary>ФИО вошедшего пользователя.</summary>
    public string UserFullName => AppState.CurrentUser?.FullName ?? string.Empty;

    /// <summary>Инициалы для аватара (первые буквы фамилии и имени).</summary>
    public string UserInitials => InitialsConverter.Initials(UserFullName);

    /// <summary>Роль вошедшего пользователя по-русски.</summary>
    public string UserRoleText => EnumRuConverter.Translate(AppState.CurrentUser?.Role);

    /// <summary>Текст индикатора подключения (п. 10.3 ТЗ).</summary>
    public string ConnectionText => $"Подключено к {AppState.Host}:{AppState.Port}";

    /// <summary>Сегодняшняя дата в шапке: «24 ноября 2026».</summary>
    public string TodayText => DateTime.Today.ToString("d MMMM yyyy", RuCulture);

    /// <summary>Есть ли колокольчик: он появляется вместе со страницей уведомлений (S12a).</summary>
    public bool ShowNotifications => AppState.CurrentUser?.Role == Role.Customer && _notificationsItem is not null;

    /// <summary>Число непрочитанных уведомлений (колокольчик и пункт меню).</summary>
    public int UnreadCount
    {
        get => _unreadCount;
        set
        {
            if (!SetProperty(ref _unreadCount, value))
            {
                return;
            }

            OnPropertyChanged(nameof(HasUnread));
            if (_notificationsItem is not null)
            {
                _notificationsItem.Badge = value;
            }
        }
    }

    /// <summary>Есть ли непрочитанные уведомления (счётчик на колокольчике).</summary>
    public bool HasUnread => _unreadCount > 0;

    /// <summary>Число новых заявок в очереди (пункт меню оператора).</summary>
    public int NewApplicationsCount
    {
        get => _newApplicationsCount;
        set
        {
            if (SetProperty(ref _newApplicationsCount, value) && _queueItem is not null)
            {
                _queueItem.Badge = value;
            }
        }
    }

    /// <summary>Признак потери соединения: поверх окна показывается панель с кнопкой «Вернуться ко входу».</summary>
    public bool IsConnectionLost
    {
        get => _isConnectionLost;
        set
        {
            if (SetProperty(ref _isConnectionLost, value))
            {
                OnPropertyChanged(nameof(IsConnected));
            }
        }
    }

    /// <summary>Признак живого соединения для индикатора в боковой панели.</summary>
    public bool IsConnected => AppState.Network.IsConnected && !_isConnectionLost;

    /// <summary>
    /// Загружает счётчики и открывает первую страницу меню (п. 10.3 ТЗ: «первая страница
    /// открывается сразу после входа»). Вызывает App после показа окна.
    /// </summary>
    public async Task InitializeAsync()
    {
        await LoadCountersAsync();

        if (_entries.Count == 0)
        {
            return;
        }

        try
        {
            await NavigateAsync(_entries[0].Page);
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    /// <summary>
    /// Переходит на страницу: вызывает OnLeave() у прежней, отмечает пункт меню и загружает данные новой.
    /// </summary>
    public async Task NavigateAsync(PageViewModel page)
    {
        ArgumentNullException.ThrowIfNull(page);

        CurrentPage?.OnLeave();

        foreach (var (item, entryPage) in _entries)
        {
            item.IsSelected = ReferenceEquals(entryPage, page) || entryPage.GetType() == page.GetType();
        }

        CurrentPage = page;
        await page.LoadAsync();
    }

    /// <summary>
    /// Отписывается от push-событий и уведомляет текущую страницу об уходе;
    /// вызывается App при закрытии оболочки (выход, завершение сессии, возврат ко входу).
    /// </summary>
    public void Close()
    {
        // Окно подтверждения кодом не должно пережить сессию: без неё код уже не проверить
        DialogService.Instance.CloseNonModal();
        AppState.Api.NotificationReceived -= OnNotificationReceived;
        AppState.Api.ApplicationCreated -= OnApplicationCreated;
        AppState.Network.Disconnected -= OnDisconnected;

        CurrentPage?.OnLeave();
        CurrentPage = null;
    }

    // Пункты меню строятся один раз: описания берутся из каталога по роли пользователя
    private void BuildMenu()
    {
        var role = AppState.CurrentUser?.Role ?? Role.Customer;
        foreach (var definition in MenuCatalog.For(role))
        {
            var page = definition.CreatePage();
            var item = new MenuItemViewModel(definition.Title, definition.Icon, new AsyncRelayCommand(_ => NavigateAsync(page)));
            MenuItems.Add(item);
            _entries.Add((item, page));

            switch (definition.Badge)
            {
                case MenuBadge.UnreadNotifications:
                    _notificationsItem = item;
                    item.Badge = _unreadCount;
                    break;
                case MenuBadge.NewApplications:
                    _queueItem = item;
                    item.Badge = _newApplicationsCount;
                    break;
            }
        }

        OnPropertyChanged(nameof(ShowNotifications));
    }

    // Начальные значения счётчиков: непрочитанные уведомления клиента и новые заявки оператора
    private async Task LoadCountersAsync()
    {
        var user = AppState.CurrentUser;
        if (user is null)
        {
            return;
        }

        try
        {
            if (user.Role == Role.Customer)
            {
                UnreadCount = await AppState.Api.NotificationsUnreadCountAsync();
            }
            else if (user.Role == Role.Operator)
            {
                var queue = await AppState.Api.ApplicationsQueueAsync(new ApplicationsQuery
                {
                    Status = ApplicationStatus.New,
                    PageSize = 1
                });
                NewApplicationsCount = queue.TotalCount;
            }
        }
        catch (ApiException)
        {
            // Счётчики не критичны: при ошибке остаются нулевыми, данные загрузят сами страницы
        }
    }

    private async Task OpenNotificationsAsync()
    {
        var entry = _entries.FirstOrDefault(e => ReferenceEquals(e.Item, _notificationsItem));
        if (entry.Page is not null)
        {
            await NavigateAsync(entry.Page);
        }
    }

    private async Task LogoutAsync()
    {
        try
        {
            if (AppState.Network.IsConnected)
            {
                await AppState.Api.AuthLogoutAsync();
            }
        }
        catch (ApiException)
        {
            // Сессия могла быть уже завершена: выход выполняется в любом случае
        }

        ReturnToLoginRequested?.Invoke();
    }

    private void OnNotificationReceived(NotificationDto notification)
    {
        if (AppState.CurrentUser?.Role != Role.Customer)
        {
            return;
        }

        UnreadCount = _unreadCount + 1;
        ToastService.Instance.Info(notification.Title, notification.Message);
    }

    private void OnApplicationCreated(ApplicationDto application)
    {
        if (AppState.CurrentUser?.Role != Role.Operator)
        {
            return;
        }

        NewApplicationsCount = _newApplicationsCount + 1;
        ToastService.Instance.Info($"Новая заявка №{application.Id} от {application.ClientName}");
    }

    private void OnDisconnected()
    {
        IsConnectionLost = true;
        // Соединение потеряно: подтвердить операцию кодом уже нельзя, окно закрывается
        DialogService.Instance.CloseNonModal();
    }
}
