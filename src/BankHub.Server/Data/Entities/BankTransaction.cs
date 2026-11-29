using System.ComponentModel.DataAnnotations;
using BankHub.Shared;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data.Entities;

/// <summary>Операция по счетам: перевод или пополнение (таблица Transactions).</summary>
public class BankTransaction
{
    public int Id { get; set; }

    public TransactionType Type { get; set; }

    public int? FromAccountId { get; set; }

    public int? ToAccountId { get; set; }

    [Precision(18, 2)]
    public decimal Amount { get; set; }

    [MaxLength(3)]
    public string Currency { get; set; } = string.Empty;

    [MaxLength(140)]
    public string? Purpose { get; set; }

    public TransactionStatus Status { get; set; }

    [MaxLength(100)]
    public string? RejectReason { get; set; }

    [Precision(18, 2)]
    public decimal? FromBalanceAfter { get; set; }

    [Precision(18, 2)]
    public decimal? ToBalanceAfter { get; set; }

    public int InitiatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; }

    public Account? FromAccount { get; set; }

    public Account? ToAccount { get; set; }

    public User InitiatedByUser { get; set; } = null!;
}
