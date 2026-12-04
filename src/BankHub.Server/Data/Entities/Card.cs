using System.ComponentModel.DataAnnotations;
using BankHub.Shared;

namespace BankHub.Server.Data.Entities;

/// <summary>
/// Виртуальная карта клиента (расширение S16j): привязана к счёту, имеет 16-значный номер и срок
/// действия. В списке карт в протокол уходит только маска; полный номер владелец получает отдельным
/// действием cards.reveal, а CVV — один раз при выпуске (расширение S17).
/// Блокировка не удаляет карту: она остаётся в списке со статусом Blocked, а после разблокировки
/// снова действует до истечения срока.
/// </summary>
public class Card
{
    public int Id { get; set; }

    public int ClientId { get; set; }

    /// <summary>Счёт, к которому привязана карта: валюта карты — валюта счёта.</summary>
    public int AccountId { get; set; }

    /// <summary>Полный 16-значный номер (учебный, с контрольной цифрой по алгоритму Луна).</summary>
    [MaxLength(16)]
    public string Number { get; set; } = string.Empty;

    /// <summary>Держатель карты — ФИО клиента на момент выпуска.</summary>
    [MaxLength(100)]
    public string HolderName { get; set; } = string.Empty;

    /// <summary>Последний день срока действия; после него карта считается истёкшей.</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Хранимый статус: Active или Blocked (Expired вычисляется по ExpiresAt).</summary>
    public CardStatus Status { get; set; }

    /// <summary>Причина блокировки, если карту заблокировал клиент.</summary>
    [MaxLength(100)]
    public string? BlockReason { get; set; }

    /// <summary>
    /// Хеш CVV (PBKDF2 с солью): сам код на сервере не хранится и показывается клиенту один раз —
    /// сразу после выпуска карты (расширение S17).
    /// </summary>
    [MaxLength(200)]
    public string CvvHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public Client Client { get; set; } = null!;

    public Account Account { get; set; } = null!;
}
