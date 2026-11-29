using System.ComponentModel.DataAnnotations;
using BankHub.Shared;

namespace BankHub.Server.Data.Entities;

/// <summary>Запись журнала аудита.</summary>
public class AuditLog
{
    public long Id { get; set; }

    public int? UserId { get; set; }

    /// <summary>Снимок логина на момент события.</summary>
    [MaxLength(20)]
    public string? Login { get; set; }

    [MaxLength(40)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? Entity { get; set; }

    [MaxLength(30)]
    public string? EntityId { get; set; }

    [MaxLength(500)]
    public string? Details { get; set; }

    public AuditResult Result { get; set; }

    [MaxLength(45)]
    public string IpAddress { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public User? User { get; set; }
}
