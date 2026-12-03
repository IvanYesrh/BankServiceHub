using System.ComponentModel.DataAnnotations;

namespace BankHub.Server.Data.Entities;

/// <summary>
/// Поставщик услуг для платежей (расширение S16h): справочник в духе ЕРИП — код услуги, название,
/// категория. Деньги уходят из банка поставщику, поэтому счёт получателя в системе не создаётся.
/// </summary>
public class Payee
{
    public int Id { get; set; }

    /// <summary>Код поставщика в системе расчётов (до 10 символов, как код услуги в ЕРИП).</summary>
    [MaxLength(10)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Category { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Description { get; set; }

    /// <summary>Поставщик доступен для выбора в справочнике клиента.</summary>
    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<PaymentTemplate> Templates { get; set; } = [];

    /// <summary>Автоплатежи в пользу этого поставщика (расширение S16i).</summary>
    public List<AutoPayment> AutoPayments { get; set; } = [];
}
