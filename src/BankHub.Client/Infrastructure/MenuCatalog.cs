using System.Windows;
using BankHub.Client.ViewModels.Pages;
using BankHub.Shared;

namespace BankHub.Client.Infrastructure;

/// <summary>Счётчик, который показывается справа от пункта меню (п. 10.3 ТЗ).</summary>
internal enum MenuBadge
{
    /// <summary>Счётчика нет.</summary>
    None,

    /// <summary>Непрочитанные уведомления (клиент).</summary>
    UnreadNotifications,

    /// <summary>Новые заявки в очереди (оператор).</summary>
    NewApplications
}

/// <summary>Описание пункта меню: подпись, глиф, создание страницы и вид счётчика.</summary>
/// <param name="Title">Подпись пункта (как в п. 10.3 ТЗ).</param>
/// <param name="Icon">Глиф, полученный из Icons.xaml по ключу.</param>
/// <param name="CreatePage">Создаёт страницу пункта (вызывается один раз при построении меню).</param>
/// <param name="Badge">Счётчик справа от подписи.</param>
internal sealed record MenuItemDefinition(string Title, string Icon, Func<PageViewModel> CreatePage, MenuBadge Badge = MenuBadge.None);

/// <summary>
/// Каталог пунктов бокового меню по ролям в порядке п. 10.3 ТЗ.
/// По правилу п. 10.3 пункт добавляется в том подэтапе, в котором появляется его страница,
/// поэтому сейчас у клиента одиннадцать пунктов («Главная», «Счета и операции», «Перевод», «Платежи» (S16h),
/// «Карты» (S16j), «Аналитика» (S17), «Сервисы», «Мои заявки», «Уведомления» со счётчиком непрочитанных,
/// «СМС-центр», «Профиль»), у оператора — «Заявки» (со счётчиком новых), «Клиенты», «Операции», «Отчёты»,
/// «Аналитика банка» (S17), «Счёт банка» (S18) и «Профиль», у администратора — «Обзор», «Аналитика банка» (S17),
/// «Счёт банка» (S18), «Пользователи», «Каталог сервисов», «Журнал аудита» и «Профиль».
/// </summary>
internal static class MenuCatalog
{
    // Клиент: Главная (S9b), Счета и операции (S9c), Перевод (S9d), Платежи (S16h), Карты (S16j), Сервисы (S9e),
    // Мои заявки (S9f), Уведомления (S12a, Badge = UnreadNotifications), СМС-центр (S16d),
    // Профиль (S9a)
    // Первый пункт списка открывается сразу после входа, поэтому у клиента это «Главная»
    private static readonly IReadOnlyList<MenuItemDefinition> Customer =
    [
        new("Главная", Icon("IconHome"), () => new DashboardViewModel()),
        new(AccountsViewModel.MenuTitle, Icon("IconBank"), () => new AccountsViewModel()),
        new(TransferViewModel.MenuTitle, Icon("IconSend"), () => new TransferViewModel()),
        new(PaymentsViewModel.MenuTitle, Icon("IconDownload"), () => new PaymentsViewModel()),
        new(CardsViewModel.MenuTitle, Icon("IconCard"), () => new CardsViewModel()),
        new(AnalyticsViewModel.MenuTitle, Icon("IconChart"), () => new AnalyticsViewModel()),
        new(ServicesViewModel.MenuTitle, Icon("IconServices"), () => new ServicesViewModel()),
        new(MyApplicationsViewModel.MenuTitle, Icon("IconDocument"), () => new MyApplicationsViewModel()),
        new(NotificationsViewModel.MenuTitle, Icon("IconBell"), () => new NotificationsViewModel(), MenuBadge.UnreadNotifications),
        new(SmsCenterViewModel.MenuTitle, Icon("IconMail"), () => new SmsCenterViewModel()),
        new("Профиль", Icon("IconUser"), () => new ProfileViewModel())
    ];

    // Оператор: Заявки (S10c, Badge = NewApplications), Клиенты (S10b), Операции (S12b),
    // Отчёты (S13), Аналитика банка (S17), Счёт банка (S18), Профиль (S9a)
    private static readonly IReadOnlyList<MenuItemDefinition> Operator =
    [
        new(QueueViewModel.MenuTitle, Icon("IconDocument"), () => new QueueViewModel(), MenuBadge.NewApplications),
        new(ClientsViewModel.MenuTitle, Icon("IconUsers"), () => new ClientsViewModel()),
        new(OperationsViewModel.MenuTitle, Icon("IconClock"), () => new OperationsViewModel()),
        new(ReportsViewModel.MenuTitle, Icon("IconChart"), () => new ReportsViewModel()),
        new(BankAnalyticsViewModel.MenuTitle, Icon("IconChart"), () => new BankAnalyticsViewModel()),
        new(BankAccountViewModel.MenuTitle, Icon("IconBank"), () => new BankAccountViewModel()),
        new("Профиль", Icon("IconUser"), () => new ProfileViewModel())
    ];

    // Администратор: Обзор (S12d), Аналитика банка (S17), Счёт банка (S18), Пользователи (S11a),
    // Каталог сервисов (S12c), Журнал аудита (S11b), Профиль (S9a)
    // Первый пункт открывается сразу после входа, поэтому у администратора это «Обзор»
    private static readonly IReadOnlyList<MenuItemDefinition> Administrator =
    [
        new(AdminDashboardViewModel.MenuTitle, Icon("IconHome"), () => new AdminDashboardViewModel()),
        new(BankAnalyticsViewModel.MenuTitle, Icon("IconChart"), () => new BankAnalyticsViewModel()),
        new(BankAccountViewModel.MenuTitle, Icon("IconBank"), () => new BankAccountViewModel()),
        new(UsersViewModel.MenuTitle, Icon("IconUsers"), () => new UsersViewModel()),
        new(ServicesAdminViewModel.MenuTitle, Icon("IconServices"), () => new ServicesAdminViewModel()),
        new(AuditViewModel.MenuTitle, Icon("IconDocument"), () => new AuditViewModel()),
        new("Профиль", Icon("IconUser"), () => new ProfileViewModel())
    ];

    /// <summary>Возвращает пункты меню для роли в порядке ТЗ.</summary>
    public static IReadOnlyList<MenuItemDefinition> For(Role role)
    {
        return role switch
        {
            Role.Customer => Customer,
            Role.Operator => Operator,
            Role.Administrator => Administrator,
            _ => []
        };
    }

    // Глифы меню берутся из словаря Icons.xaml по ключу: меню строится уже после старта приложения
    private static string Icon(string key)
    {
        return Application.Current?.TryFindResource(key) as string ?? string.Empty;
    }
}
