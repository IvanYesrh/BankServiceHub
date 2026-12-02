using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка списка «Пользователи» (п. 10.6 ТЗ): логин, ФИО, роль и статус для бейджей, даты
/// и признаки для колонки действий — действия над собой скрыты.
/// </summary>
public sealed class UserRowViewModel
{
    private const string Empty = "—";

    /// <summary>Создаёт строку по пользователю из users.list.</summary>
    public UserRowViewModel(UserDto user)
    {
        ArgumentNullException.ThrowIfNull(user);
        User = user;
        IsSelf = AppState.CurrentUser?.Id == user.Id;
        IsStaff = user.Role != Role.Customer;
    }

    /// <summary>Пользователь целиком: из него берутся данные для диалогов.</summary>
    public UserDto User { get; }

    /// <summary>Идентификатор пользователя (передаётся в users.*).</summary>
    public int Id => User.Id;

    /// <summary>Логин.</summary>
    public string Login => User.Login;

    /// <summary>ФИО.</summary>
    public string FullName => User.FullName;

    /// <summary>Роль.</summary>
    public Role Role => User.Role;

    /// <summary>Роль по-русски для бейджа.</summary>
    public string RoleText => EnumRuConverter.Translate(User.Role);

    /// <summary>Администратор — бейдж роли выделяется другим цветом.</summary>
    public bool IsAdministrator => User.Role == Role.Administrator;

    /// <summary>Статус учётной записи — для бейджа.</summary>
    public UserStatus Status => User.Status;

    /// <summary>Статус по-русски для бейджа.</summary>
    public string StatusText => EnumRuConverter.Translate(User.Status);

    /// <summary>Пользователь заблокирован — кнопка действия разблокирует.</summary>
    public bool IsBlocked => User.Status == UserStatus.Blocked;

    /// <summary>Подсказка кнопки блокировки.</summary>
    public string BlockText => IsBlocked ? "Разблокировать" : "Заблокировать";

    /// <summary>Это текущий пользователь: действия над собой скрыты (п. 10.6 ТЗ).</summary>
    public bool IsSelf { get; }

    /// <summary>Сотрудник (оператор или администратор): только их можно изменять.</summary>
    public bool IsStaff { get; }

    /// <summary>Кнопка «Изменить» доступна только для сотрудников.</summary>
    public bool CanEdit => IsStaff && !IsSelf;

    /// <summary>Дата создания учётной записи.</summary>
    public string CreatedText => LocalDateConverter.Format(User.CreatedAt, dateOnly: true);

    /// <summary>Последний вход в локальном времени; «—», если входа ещё не было.</summary>
    public string LastLoginText => User.LastLoginAt is { } lastLogin
        ? LocalDateConverter.Format(lastLogin)
        : Empty;
}
