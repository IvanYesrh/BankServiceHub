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
/// <param name="Icon">Глиф из Icons.xaml.</param>
/// <param name="CreatePage">Создаёт страницу пункта (вызывается один раз при построении меню).</param>
/// <param name="Badge">Счётчик справа от подписи.</param>
internal sealed record MenuItemDefinition(string Title, string Icon, Func<PageViewModel> CreatePage, MenuBadge Badge = MenuBadge.None);

/// <summary>
/// Каталог пунктов бокового меню по ролям в порядке п. 10.3 ТЗ.
/// По правилу п. 10.3 пункт добавляется в том подэтапе, в котором появляется его страница:
/// сейчас страниц нет, поэтому списки пустые, и оболочка S8d показывает только шапку и боковую панель.
/// </summary>
internal static class MenuCatalog
{
    // Клиент: Главная (S9b), Счета и операции (S9c), Перевод (S9d), Сервисы (S9e),
    // Мои заявки (S9f), Уведомления (S12a), Профиль (S9a)
    private static readonly IReadOnlyList<MenuItemDefinition> Customer = [];

    // Оператор: Заявки (S10c), Клиенты (S10b), Операции (S12b), Отчёты (S13), Профиль (S9a)
    private static readonly IReadOnlyList<MenuItemDefinition> Operator = [];

    // Администратор: Обзор (S12d), Пользователи (S11a), Каталог сервисов (S12c),
    // Журнал аудита (S11b), Профиль (S9a)
    private static readonly IReadOnlyList<MenuItemDefinition> Administrator = [];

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
}
