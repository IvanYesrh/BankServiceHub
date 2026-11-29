using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data.Entities;

/// <summary>Банковский счёт клиента.</summary>
public class Account
{
    public int Id { get; set; }

    public int ClientId { get; set; }

    [MaxLength(24)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(3)]
    public string Currency { get; set; } = string.Empty;

    [Precision(18, 2)]
    public decimal Balance { get; set; }

    [Precision(18, 2)]
    public decimal DailyLimit { get; set; }

    public DateTime OpenedAt { get; set; }

    /// <summary>Версия строки для обнаружения параллельных изменений.</summary>
    public byte[] RowVersion { get; set; } = [];

    public Client Client { get; set; } = null!;

    public List<BankTransaction> OutgoingTransactions { get; set; } = [];

    public List<BankTransaction> IncomingTransactions { get; set; } = [];
}
