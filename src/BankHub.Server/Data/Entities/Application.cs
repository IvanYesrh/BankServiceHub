using System.ComponentModel.DataAnnotations;
using BankHub.Shared;

namespace BankHub.Server.Data.Entities;

/// <summary>Заявка клиента на подключение сервиса или открытие счёта.</summary>
public class Application
{
    public int Id { get; set; }

    public int ClientId { get; set; }

    public ApplicationType Type { get; set; }

    public int? ServiceId { get; set; }

    [MaxLength(3)]
    public string? Currency { get; set; }

    [MaxLength(300)]
    public string? ClientComment { get; set; }

    public ApplicationStatus Status { get; set; } = ApplicationStatus.New;

    public int? OperatorId { get; set; }

    [MaxLength(300)]
    public string? OperatorComment { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? DecidedAt { get; set; }

    public Client Client { get; set; } = null!;

    public Service? Service { get; set; }

    /// <summary>Оператор, взявший заявку в работу или принявший решение.</summary>
    public User? Operator { get; set; }
}
