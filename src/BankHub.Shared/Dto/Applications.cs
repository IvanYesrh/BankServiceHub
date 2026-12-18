namespace BankHub.Shared.Dto;

/// <summary>Заявка клиента на подключение сервиса или открытие счёта.</summary>
public class ApplicationDto
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public ApplicationType Type { get; set; }
    public int? ServiceId { get; set; }
    public string? ServiceName { get; set; }
    public string? Currency { get; set; }
    public string? ClientComment { get; set; }
    public ApplicationStatus Status { get; set; }
    public int? OperatorId { get; set; }
    public string? OperatorName { get; set; }
    public string? OperatorComment { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }

    /// <summary>Плата за первый месяц по заявке на подключение сервиса, BYN; 0 — сервис бесплатный (S16a).</summary>
    public decimal Fee { get; set; }

    /// <summary>
    /// Заявка клиента с активным сервисом «Премиум-поддержка 24/7»: оператор видит её первой в очереди
    /// (расширение S17).
    /// </summary>
    public bool IsPriority { get; set; }
}

/// <summary>Запрос создания заявки.</summary>
public class CreateApplicationRequest
{
    public ApplicationType Type { get; set; }
    public int? ServiceId { get; set; }
    public string? Currency { get; set; }
    public string? Comment { get; set; }
}

/// <summary>Запрос решения оператора по заявке.</summary>
public class DecideApplicationRequest
{
    public int Id { get; set; }
    public bool Approve { get; set; }
    public string? Comment { get; set; }
}

/// <summary>Отзыв заявки клиентом (applications.cancel, расширение S17): доступен, пока заявка не взята в работу.</summary>
public class CancelApplicationRequest
{
    public int Id { get; set; }

    /// <summary>Причина отзыва (необязательно).</summary>
    public string? Reason { get; set; }
}

/// <summary>Запрос списка заявок с фильтрами.</summary>
public class ApplicationsQuery : PageRequest
{
    public ApplicationStatus? Status { get; set; }
    public ApplicationType? Type { get; set; }
    public string? Search { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}
