using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data.Entities;

/// <summary>Онлайн-сервис банка из каталога.</summary>
public class Service
{
    public int Id { get; set; }

    [MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Category { get; set; } = string.Empty;

    [Precision(10, 2)]
    public decimal MonthlyFee { get; set; }

    [MaxLength(300)]
    public string? Requirements { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public List<ClientService> ClientServices { get; set; } = [];

    public List<Application> Applications { get; set; } = [];
}
