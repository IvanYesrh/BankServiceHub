using System.ComponentModel.DataAnnotations;
using BankHub.Shared;

namespace BankHub.Server.Data.Entities;

/// <summary>Пользователь системы: клиент, оператор или администратор.</summary>
public class User
{
    public int Id { get; set; }

    [MaxLength(20)]
    public string Login { get; set; } = string.Empty;

    [MaxLength(200)]
    public string PasswordHash { get; set; } = string.Empty;

    public Role Role { get; set; }

    public UserStatus Status { get; set; } = UserStatus.Active;

    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    public int FailedAttempts { get; set; }

    public DateTime? LockedUntil { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LastLoginAt { get; set; }

    /// <summary>Профиль клиента (только для роли Customer).</summary>
    public Client? Client { get; set; }

    public List<Notification> Notifications { get; set; } = [];
}
