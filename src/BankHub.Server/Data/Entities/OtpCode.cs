using System.ComponentModel.DataAnnotations;

namespace BankHub.Server.Data.Entities;

/// <summary>
/// Одноразовый код подтверждения операции (расширение S16f). Код живёт ограниченное время,
/// используется один раз и блокируется после нескольких неверных вводов; действующим считается
/// только последний выданный код пользователя по этому назначению.
/// </summary>
public class OtpCode
{
    public int Id { get; set; }

    /// <summary>Пользователь, которому выдан код.</summary>
    public int UserId { get; set; }

    /// <summary>Код из шести цифр (хранится как строка, чтобы сохранялись ведущие нули).</summary>
    [MaxLength(6)]
    public string Code { get; set; } = string.Empty;

    /// <summary>Назначение кода: подтверждение перевода (значение TRANSFER).</summary>
    [MaxLength(16)]
    public string Purpose { get; set; } = string.Empty;

    /// <summary>Сумма операции, для которой выдан код: код нельзя применить к другой сумме.</summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Получатель операции, для которой выдан код (счёт получателя, поставщик и лицевой счёт, карта):
    /// код нельзя применить к переводу или платежу в пользу другого получателя (расширение S17).
    /// </summary>
    [MaxLength(64)]
    public string Target { get; set; } = string.Empty;

    /// <summary>Число неверных вводов кода.</summary>
    public int Attempts { get; set; }

    /// <summary>Код использован, просрочен или заблокирован.</summary>
    public bool IsUsed { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Момент, после которого код недействителен.</summary>
    public DateTime ExpiresAt { get; set; }

    public User User { get; set; } = null!;
}
