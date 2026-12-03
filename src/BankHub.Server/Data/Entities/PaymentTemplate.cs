using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data.Entities;

/// <summary>
/// Шаблон платежа клиента (расширение S16h): поставщик и лицевой счёт запоминаются после платежа,
/// чтобы следующий платёж выполнялся в один клик.
/// </summary>
public class PaymentTemplate
{
    public int Id { get; set; }

    public int ClientId { get; set; }

    public int PayeeId { get; set; }

    /// <summary>Лицевой счёт плательщика у поставщика (номер договора, счёта, квартиры).</summary>
    [MaxLength(30)]
    public string PayerAccount { get; set; } = string.Empty;

    /// <summary>Сумма последнего платежа по шаблону (подставляется в форму).</summary>
    [Precision(18, 2)]
    public decimal? Amount { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Client Client { get; set; } = null!;

    public Payee Payee { get; set; } = null!;
}
