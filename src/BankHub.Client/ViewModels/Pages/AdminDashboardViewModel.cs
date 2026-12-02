using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Обзор» администратора (п. 10.6 ТЗ): плитки со сводными числами банка
/// и три таблицы — операции за семь дней, заявки по статусам и пользователи по ролям.
/// Данные берутся одним запросом reports.adminStats, автообновления по таймеру нет.
/// </summary>
public sealed class AdminDashboardViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Обзор";

    private readonly AsyncRelayCommand _refreshCommand;
    private string _usersText = "0";
    private string _clientsText = "0";
    private string _blockedText = "0";
    private string _servicesText = "0";
    private string _sessionsText = "0";

    /// <summary>Создаёт страницу обзора; данные загружаются при открытии.</summary>
    public AdminDashboardViewModel()
    {
        UsersByRole = [];
        ApplicationsByStatus = [];
        OperationsByDay = [];
        _refreshCommand = new AsyncRelayCommand(_ => RefreshAsync());
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Пользователи по ролям (Название, Количество).</summary>
    public ObservableCollection<CountRowViewModel> UsersByRole { get; }

    /// <summary>Заявки по статусам (Название, Количество).</summary>
    public ObservableCollection<CountRowViewModel> ApplicationsByStatus { get; }

    /// <summary>Операции за последние семь дней (Дата, Количество).</summary>
    public ObservableCollection<CountRowViewModel> OperationsByDay { get; }

    /// <summary>Плитка «Пользователей»: сумма по ролям.</summary>
    public string UsersText
    {
        get => _usersText;
        private set => SetProperty(ref _usersText, value);
    }

    /// <summary>Плитка «Клиентов».</summary>
    public string ClientsText
    {
        get => _clientsText;
        private set => SetProperty(ref _clientsText, value);
    }

    /// <summary>Плитка «Заблокировано» (пользователи в статусе Blocked).</summary>
    public string BlockedText
    {
        get => _blockedText;
        private set => SetProperty(ref _blockedText, value);
    }

    /// <summary>Плитка «Сервисов»: «активных из всего».</summary>
    public string ServicesText
    {
        get => _servicesText;
        private set => SetProperty(ref _servicesText, value);
    }

    /// <summary>Плитка «Онлайн-сессий».</summary>
    public string SessionsText
    {
        get => _sessionsText;
        private set => SetProperty(ref _sessionsText, value);
    }

    /// <summary>Кнопка «Обновить» — повторный запрос статистики (автообновления нет).</summary>
    public ICommand RefreshCommand => _refreshCommand;

    /// <summary>Загружает сводную статистику при открытии страницы.</summary>
    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            await LoadStatsAsync();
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

    private async Task LoadStatsAsync()
    {
        var stats = await AppState.Api.ReportsAdminStatsAsync();

        Fill(UsersByRole, stats.UsersByRole.Select(row => new CountRowViewModel(row.Name, row.Count)));
        Fill(ApplicationsByStatus, stats.ApplicationsByStatus.Select(row => new CountRowViewModel(row.Name, row.Count)));
        Fill(OperationsByDay, stats.OperationsLast7Days.Select(row => new CountRowViewModel(LocalDateConverter.Format(row.Date, dateOnly: true), row.Count)));

        UsersText = stats.UsersByRole.Sum(row => row.Count).ToString();
        ClientsText = stats.ClientsCount.ToString();
        BlockedText = stats.BlockedUsers.ToString();
        ServicesText = $"{stats.ServicesActive} из {stats.ServicesTotal}";
        SessionsText = stats.OnlineSessions.ToString();
    }

    private static void Fill(ObservableCollection<CountRowViewModel> target, IEnumerable<CountRowViewModel> rows)
    {
        target.Clear();
        foreach (var row in rows)
        {
            target.Add(row);
        }
    }

    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            await LoadStatsAsync();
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
}
