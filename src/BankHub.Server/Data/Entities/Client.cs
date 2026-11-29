using System.ComponentModel.DataAnnotations;

namespace BankHub.Server.Data.Entities;

/// <summary>Профиль клиента банка.</summary>
public class Client
{
    public int Id { get; set; }

    public int UserId { get; set; }

    [MaxLength(9)]
    public string Passport { get; set; } = string.Empty;

    public DateTime BirthDate { get; set; }

    [MaxLength(13)]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Address { get; set; }

    public DateTime CreatedAt { get; set; }

    public User User { get; set; } = null!;

    public List<Account> Accounts { get; set; } = [];

    public List<Application> Applications { get; set; } = [];

    public List<ClientService> ClientServices { get; set; } = [];
}
