using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Главная страница клиента (п. 10.4 ТЗ): приветствие по времени суток, карточки счетов,
/// последние операции и последние уведомления. Push-события balance.changed и notification.new
/// обновляют данные без перезагрузки страницы.
/// </summary>
public sealed class DashboardViewModel : PageViewModel
{
    private const int RecentOperationsCount = 5;
    private const int RecentNotificationsCount = 3;

    private string _greeting = string.Empty;
    private int _unreadCount;

    /// <summary>Создаёт главную страницу клиента.</summary>
    public DashboardViewModel()
    {
        Accounts = [];
        RecentOperations = [];
        RecentNotifications = [];
        OpenAccountsCommand = new RelayCommand(OpenAccounts);
        OpenNotificationsCommand = new RelayCommand(OpenNotifications);
    }

    /// <summary>Заголовок страницы в шапке окна.</summary>
    public override string Title => "Главная";

    /// <summary>Счета клиента (карточки в ряд).</summary>
    public ObservableCollection<AccountDto> Accounts { get; }

    /// <summary>Пять последних операций по всем счетам клиента.</summary>
    public ObservableCollection<OperationRowViewModel> RecentOperations { get; }

    /// <summary>Три последних уведомления.</summary>
    public ObservableCollection<NotificationDto> RecentNotifications { get; }

    /// <summary>Клик по карточке счёта: переход на «Счета и операции» с выбранным счётом (п. 10.4 ТЗ).</summary>
    public ICommand OpenAccountsCommand { get; }

    /// <summary>Ссылка «Все» в карточке уведомлений: переход на страницу «Уведомления» (п. 10.4 ТЗ).</summary>
    public ICommand OpenNotificationsCommand { get; }

    /// <summary>Приветствие: «Доброе утро, Иван Иванович» и т. п.</summary>
    public string Greeting
    {
        get => _greeting;
        private set => SetProperty(ref _greeting, value);
    }

    /// <summary>Число непрочитанных уведомлений.</summary>
    public int UnreadCount
    {
        get => _unreadCount;
        private set
        {
            if (SetProperty(ref _unreadCount, value))
            {
                OnPropertyChanged(nameof(HasUnread));
            }
        }
    }

    /// <summary>Есть ли непрочитанные уведомления (бейдж-счётчик в карточке).</summary>
    public bool HasUnread => _unreadCount > 0;

    /// <summary>Есть ли счета для карточек.</summary>
    public bool HasAccounts => Accounts.Count > 0;

    /// <summary>Есть ли операции для ленты.</summary>
    public bool HasOperations => RecentOperations.Count > 0;

    /// <summary>Есть ли уведомления для списка.</summary>
    public bool HasNotifications => RecentNotifications.Count > 0;

    /// <summary>
    /// Загружает счета, последние операции и уведомления; подписывается на push-события.
    /// Вызывается при каждом открытии страницы.
    /// </summary>
    public override async Task LoadAsync()
    {
        Greeting = BuildGreeting();

        // Подписки идемпотентны: страница создаётся один раз и переиспользуется
        AppState.Api.BalanceChanged -= OnBalanceChanged;
        AppState.Api.BalanceChanged += OnBalanceChanged;
        AppState.Api.NotificationReceived -= OnNotificationReceived;
        AppState.Api.NotificationReceived += OnNotificationReceived;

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

    /// <summary>Отписывается от push-событий при уходе со страницы.</summary>
    public override void OnLeave()
    {
        AppState.Api.BalanceChanged -= OnBalanceChanged;
        AppState.Api.NotificationReceived -= OnNotificationReceived;
    }

    private async Task ReloadAsync()
    {
        var accounts = await AppState.Api.AccountsMyAsync();
        var ownNumbers = accounts.Select(a => a.Number).ToHashSet(StringComparer.Ordinal);

        var transactions = await AppState.Api.AccountsTransactionsAsync(new TransactionsQuery
        {
            Page = 1,
            PageSize = RecentOperationsCount
        });

        var notifications = await AppState.Api.NotificationsListAsync(new NotificationsQuery
        {
            Page = 1,
            PageSize = RecentNotificationsCount
        });

        var unread = await AppState.Api.NotificationsUnreadCountAsync();

        Fill(Accounts, accounts);
        Fill(RecentOperations, transactions.Items.Select(t => OperationRowViewModel.From(t, ownNumbers)));
        Fill(RecentNotifications, notifications.Items);

        UnreadCount = unread;
        NotifyCollections();
    }

    // Страницы создаются один раз вместе с меню, поэтому переходим командой пункта меню,
    // а выбранный счёт передаём странице через AccountsViewModel.RequestAccount
    private static void OpenAccounts(object? parameter)
    {
        if (parameter is AccountDto account)
        {
            AccountsViewModel.RequestAccount(account.Id);
        }

        foreach (var item in ShellViewModel.Current.MenuItems)
        {
            if (item.Title == AccountsViewModel.MenuTitle)
            {
                item.Command.Execute(null);
                return;
            }
        }
    }

    private static void OpenNotifications(object? parameter)
    {
        foreach (var item in ShellViewModel.Current.MenuItems)
        {
            if (item.Title == NotificationsViewModel.MenuTitle)
            {
                item.Command.Execute(null);
                return;
            }
        }
    }

    // Push приходит в UI-потоке; данные перезапрашиваются, потому что событие несёт только новый остаток
    private void OnBalanceChanged(BalanceChangedEvent e)
    {
        _ = RefreshAsync();
    }

    private void OnNotificationReceived(NotificationDto notification)
    {
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        try
        {
            await ReloadAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    private static void Fill<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    private void NotifyCollections()
    {
        OnPropertyChanged(nameof(HasAccounts));
        OnPropertyChanged(nameof(HasOperations));
        OnPropertyChanged(nameof(HasNotifications));
    }

    private static string BuildGreeting()
    {
        var partOfDay = DateTime.Now.Hour switch
        {
            < 12 => "Доброе утро",
            < 18 => "Добрый день",
            _ => "Добрый вечер"
        };

        var name = ShortName(AppState.CurrentUser?.FullName ?? string.Empty);
        return name.Length == 0 ? partOfDay : $"{partOfDay}, {name}";
    }

    // Имя и отчество без фамилии — как в приветствии п. 10.3 и 10.4
    private static string ShortName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => string.Empty,
            1 => parts[0],
            2 => parts[1],
            _ => $"{parts[1]} {parts[2]}"
        };
    }
}
