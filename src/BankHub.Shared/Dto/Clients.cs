namespace BankHub.Shared.Dto;

/// <summary>Запрос поиска клиентов (оператор).</summary>
public class ClientsQuery : PageRequest
{
    public string? Search { get; set; }
    public UserStatus? Status { get; set; }

    /// <summary>Фильтр по статусу проверки клиента (расширение S16g).</summary>
    public ClientStatus? Verification { get; set; }
}

/// <summary>Строка списка клиентов.</summary>
public class ClientListItemDto
{
    public int ClientId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Login { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Passport { get; set; } = string.Empty;
    public UserStatus Status { get; set; }

    /// <summary>Статус проверки клиента банком (расширение S16g).</summary>
    public ClientStatus Verification { get; set; }
    public int AccountsCount { get; set; }
    public int ServicesCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Карточка клиента: профиль, счета и сервисы.</summary>
public class ClientDetailDto
{
    public ClientDto Client { get; set; } = new();
    public List<AccountDto> Accounts { get; set; } = new();
    public List<ClientServiceDto> Services { get; set; } = new();
}

/// <summary>Запрос блокировки или разблокировки (Id — ClientId для клиентов, UserId для пользователей).</summary>
public class SetBlockedRequest
{
    public int Id { get; set; }
    public bool Blocked { get; set; }
    public string? Reason { get; set; }
}
