namespace BankHub.Shared.Dto;

/// <summary>Запись журнала аудита.</summary>
public class AuditLogDto
{
    public long Id { get; set; }
    public string? UserLogin { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Entity { get; set; }
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public AuditResult Result { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

/// <summary>Запрос журнала аудита с фильтрами.</summary>
public class AuditQuery : PageRequest
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? UserLogin { get; set; }
    public string? Action { get; set; }
    public AuditResult? Result { get; set; }
}
