using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Уведомления» клиента (п. 10.4 ТЗ): переключатель «Только непрочитанные»,
/// кнопка «Отметить все прочитанными», список карточек с отметкой прочитанным по клику
/// и пагинация (размер 20). Push notification.new добавляет карточку в начало первой страницы,
/// а счётчики меню и шапки обновляет <see cref="ShellViewModel"/>.
/// </summary>
public sealed class NotificationsViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Уведомления";

    private const int PageSize = 20;

    private readonly AsyncRelayCommand _markReadCommand;
    private readonly AsyncRelayCommand _markAllReadCommand;
    private bool _onlyUnread;
    private int _unreadTotal;

    /// <summary>Создаёт страницу уведомлений; данные загружаются при открытии.</summary>
    public NotificationsViewModel()
    {
        Items = [];
        _markReadCommand = new AsyncRelayCommand(row => MarkReadAsync(row as NotificationRowViewModel));
        _markAllReadCommand = new AsyncRelayCommand(_ => MarkAllReadAsync());
        Pager = new PagerViewModel(ReloadForPagerAsync, PageSize);
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Уведомления текущей страницы пагинатора.</summary>
    public ObservableCollection<NotificationRowViewModel> Items { get; }

    /// <summary>Пагинатор списка (размер страницы 20).</summary>
    public PagerViewModel Pager { get; }

    /// <summary>Переключатель «Только непрочитанные»: смена значения возвращает на первую страницу.</summary>
    public bool OnlyUnread
    {
        get => _onlyUnread;
        set
        {
            if (!SetProperty(ref _onlyUnread, value))
            {
                return;
            }

            OnPropertyChanged(nameof(EmptyText));
            Pager.Reset();
            _ = ReloadQuietlyAsync();
        }
    }

    /// <summary>Текст пустого состояния: он зависит от включённого фильтра.</summary>
    public string EmptyText => _onlyUnread ? "Непрочитанных уведомлений нет" : "Уведомлений пока нет";

    /// <summary>Есть ли уведомления в текущей странице списка.</summary>
    public bool HasItems => Items.Count > 0;

    /// <summary>Есть ли у клиента непрочитанные уведомления (кнопка «Отметить все прочитанными»).</summary>
    public bool HasUnread => _unreadTotal > 0;

    /// <summary>Клик по непрочитанному уведомлению — notifications.markRead.</summary>
    public ICommand MarkReadCommand => _markReadCommand;

    /// <summary>Кнопка «Отметить все прочитанными» — notifications.markAllRead.</summary>
    public ICommand MarkAllReadCommand => _markAllReadCommand;

    /// <summary>Загружает первую страницу и подписывается на push notification.new.</summary>
    public override async Task LoadAsync()
    {
        // Подписка идемпотентна: страница создаётся один раз вместе с меню и переиспользуется
        AppState.Api.NotificationReceived -= OnNotificationReceived;
        AppState.Api.NotificationReceived += OnNotificationReceived;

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
        AppState.Api.NotificationReceived -= OnNotificationReceived;
    }

    private async Task LoadPageAsync()
    {
        var result = await AppState.Api.NotificationsListAsync(new NotificationsQuery
        {
            Page = Pager.Page,
            PageSize = Pager.PageSize,
            OnlyUnread = _onlyUnread
        });

        Items.Clear();
        foreach (var item in result.Items)
        {
            Items.Add(new NotificationRowViewModel(item));
        }

        Pager.TotalCount = result.TotalCount;
        OnPropertyChanged(nameof(HasItems));

        await SyncUnreadAsync();
    }

    // Число непрочитанных берётся с сервера: оно же обновляет счётчики меню и колокольчика
    private async Task SyncUnreadAsync()
    {
        var unread = await AppState.Api.NotificationsUnreadCountAsync();
        SetUnreadTotal(unread);
    }

    private void SetUnreadTotal(int value)
    {
        _unreadTotal = value;
        OnPropertyChanged(nameof(HasUnread));
        ShellViewModel.Current.UnreadCount = value;
    }

    private async Task MarkReadAsync(NotificationRowViewModel? row)
    {
        // Клик по уже прочитанному уведомлению ничего не делает (п. 10.4 ТЗ)
        if (row is null || row.IsRead)
        {
            return;
        }

        await AppState.Api.NotificationsMarkReadAsync(new IdRequest { Id = row.Id });
        row.MarkRead();
        SetUnreadTotal(Math.Max(0, _unreadTotal - 1));

        // В режиме «только непрочитанные» прочитанная карточка уходит из списка
        if (_onlyUnread)
        {
            await ReloadQuietlyAsync();
        }
    }

    private async Task MarkAllReadAsync()
    {
        await AppState.Api.NotificationsMarkAllReadAsync();

        foreach (var row in Items)
        {
            row.MarkRead();
        }

        SetUnreadTotal(0);
        ToastService.Instance.Success("Все уведомления прочитаны");

        if (_onlyUnread)
        {
            await ReloadQuietlyAsync();
        }
    }

    // Новое уведомление: карточка добавляется в начало первой страницы (п. 10.4 ТЗ),
    // тост и счётчики меню и шапки показывает ShellViewModel
    private void OnNotificationReceived(NotificationDto notification)
    {
        SetUnreadTotal(_unreadTotal + 1);
        Pager.TotalCount += 1;

        if (Pager.Page != 1)
        {
            return;
        }

        Items.Insert(0, new NotificationRowViewModel(notification));
        if (Items.Count > Pager.PageSize)
        {
            Items.RemoveAt(Items.Count - 1);
        }

        OnPropertyChanged(nameof(HasItems));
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
}
