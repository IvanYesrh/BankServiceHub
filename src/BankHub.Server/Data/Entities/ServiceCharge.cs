using System.ComponentModel.DataAnnotations;
using BankHub.Shared;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data.Entities;

/// <summary>
/// Ежемесячное начисление за подключённый сервис (расширение S16b): период, сумма,
/// результат и ссылка на операцию списания при успехе.
/// </summary>
public class ServiceCharge
{
    public int Id { get; set; }

    public int ClientServiceId { get; set; }

    [Precision(18, 2)]
    public decimal Amount { get; set; }

    [MaxLength(3)]
    public string Currency { get; set; } = "BYN";

    public DateTime PeriodStart { get; set; }

    public DateTime PeriodEnd { get; set; }

    public ServiceChargeStatus Status { get; set; }

    [MaxLength(100)]
    public string? FailureReason { get; set; }

    public int? TransactionId { get; set; }

    public DateTime CreatedAt { get; set; }

    public ClientService ClientService { get; set; } = null!;

    public BankTransaction? Transaction { get; set; }
}
