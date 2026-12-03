using System.ComponentModel.DataAnnotations;
using BankHub.Shared;

namespace BankHub.Server.Data.Entities;

/// <summary>Профиль клиента банка.</summary>
public class Client
{
    public int Id { get; set; }

    public int UserId { get; set; }

    [MaxLength(9)]
    public string Passport { get; set; } = string.Empty;

    public DateTime BirthDate { get; set; }

    [MaxLength(13)]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Address { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Статус проверки клиента банком (KYC, расширение S16g): до проверки операции запрещены.</summary>
    public ClientStatus Verification { get; set; }

    /// <summary>Когда и кем клиент проверен (пусто, пока проверки не было).</summary>
    public DateTime? VerifiedAt { get; set; }

    /// <summary>Оператор, проверивший клиента.</summary>
    public int? VerifiedByUserId { get; set; }

    public User User { get; set; } = null!;

    /// <summary>Оператор, проверивший клиента (расширение S16g).</summary>
    public User? VerifiedBy { get; set; }

    public List<Account> Accounts { get; set; } = [];

    public List<Application> Applications { get; set; } = [];

    public List<ClientService> ClientServices { get; set; } = [];

    /// <summary>Шаблоны платежей клиента (расширение S16h).</summary>
    public List<PaymentTemplate> PaymentTemplates { get; set; } = [];

    /// <summary>Автоплатежи по расписанию (расширение S16i).</summary>
    public List<AutoPayment> AutoPayments { get; set; } = [];

    /// <summary>Виртуальные карты клиента (расширение S16j).</summary>
    public List<Card> Cards { get; set; } = [];
}
