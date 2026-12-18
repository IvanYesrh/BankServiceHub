using System.ComponentModel.DataAnnotations;
using BankHub.Shared;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data.Entities;

/// <summary>Операция по счетам: перевод, пополнение, платёж, комиссия или плата за сервис (таблица Transactions).</summary>
public class BankTransaction
{
    public int Id { get; set; }

    public TransactionType Type { get; set; }

    public int? FromAccountId { get; set; }

    public int? ToAccountId { get; set; }

    /// <summary>Счёт банка — источник пополнения счёта клиента (расширение S18).</summary>
    public int? FromBankAccountId { get; set; }

    /// <summary>Счёт банка — получатель комиссии или платы за сервис (расширение S18).</summary>
    public int? ToBankAccountId { get; set; }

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

    /// <summary>Поставщик услуг — только у платежей (расширение S16h).</summary>
    public int? PayeeId { get; set; }

    /// <summary>Лицевой счёт плательщика у поставщика — только у платежей (расширение S16h).</summary>
    [MaxLength(30)]
    public string? PayerAccount { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Ключ идемпотентности клиентского запроса (расширение S17): повтор перевода или платежа с тем же
    /// ключом возвращает уже созданную операцию. null — операция создана не клиентским запросом.
    /// </summary>
    [MaxLength(64)]
    public string? RequestKey { get; set; }

    public Account? FromAccount { get; set; }

    public Account? ToAccount { get; set; }

    public BankAccount? FromBankAccount { get; set; }

    public BankAccount? ToBankAccount { get; set; }

    public User InitiatedByUser { get; set; } = null!;

    public Payee? Payee { get; set; }
}
