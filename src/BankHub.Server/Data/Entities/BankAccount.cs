using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data.Entities;

/// <summary>
/// Счёт банка в одной валюте (расширение S18). Это собственные средства банка: с него пополняются счета
/// клиентов, на него поступают комиссии за переводы и плата за подключённые сервисы. Остаток может быть
/// отрицательным (овердрафт): вклады клиентов — обязательства банка, а не его собственные средства.
/// </summary>
public class BankAccount
{
    public int Id { get; set; }

    [MaxLength(24)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(3)]
    public string Currency { get; set; } = string.Empty;

    [Precision(18, 2)]
    public decimal Balance { get; set; }

    public DateTime OpenedAt { get; set; }

    /// <summary>Версия строки для обнаружения параллельных изменений.</summary>
    public byte[] RowVersion { get; set; } = [];

    public List<BankTransaction> OutgoingTransactions { get; set; } = [];

    public List<BankTransaction> IncomingTransactions { get; set; } = [];
}
