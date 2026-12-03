using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data.Entities;

/// <summary>
/// Автоплатёж клиента по расписанию (расширение S16i): поставщик, лицевой счёт, сумма и счёт списания
/// запоминаются один раз, а серверный планировщик повторяет платёж каждые N дней. Расписание — это
/// обязательство клиента, поэтому оно не удаляется вместе с шаблоном: клиент выключает или удаляет его сам.
/// </summary>
public class AutoPayment
{
    public int Id { get; set; }

    public int ClientId { get; set; }

    /// <summary>Счёт списания: автоплатёж всегда идёт с того счёта, который выбрал клиент.</summary>
    public int AccountId { get; set; }

    public int PayeeId { get; set; }

    /// <summary>Лицевой счёт плательщика у поставщика (номер договора, квартиры, карты).</summary>
    [MaxLength(30)]
    public string PayerAccount { get; set; } = string.Empty;

    /// <summary>Сумма одного списания.</summary>
    [Precision(18, 2)]
    public decimal Amount { get; set; }

    /// <summary>Период между платежами в днях (Constants.AutoPaymentPeriods).</summary>
    public int PeriodDays { get; set; }

    /// <summary>Дата ближайшего списания; после неудачи сдвигается на Constants.AutoPaymentRetryHours.</summary>
    public DateTime NextRunAt { get; set; }

    /// <summary>Дата последнего исполнения; null — автоплатёж ещё не выполнялся.</summary>
    public DateTime? LastRunAt { get; set; }

    /// <summary>Результат последнего исполнения: «Успешно» или причина отказа.</summary>
    [MaxLength(100)]
    public string? LastResult { get; set; }

    /// <summary>Автоплатёж включён: планировщик его выполняет.</summary>
    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public Client Client { get; set; } = null!;

    public Account Account { get; set; } = null!;

    public Payee Payee { get; set; } = null!;
}
