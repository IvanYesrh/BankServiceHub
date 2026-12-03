namespace BankHub.Shared.Dto;

/// <summary>Поставщик услуг для платежей (справочник, расширение S16h).</summary>
public class PayeeDto
{
    public int Id { get; set; }

    /// <summary>Код поставщика в системе расчётов (как код услуги в ЕРИП).</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>Запрос справочника поставщиков: поиск по названию и коду, фильтр по категории.</summary>
public class PayeesQuery
{
    public string? Search { get; set; }
    public string? Category { get; set; }
}

/// <summary>Запрос платежа в пользу поставщика (payments.execute, расширение S16h).</summary>
public class PaymentRequest
{
    /// <summary>Счёт списания клиента.</summary>
    public int AccountId { get; set; }

    /// <summary>Поставщик услуг из справочника.</summary>
    public int PayeeId { get; set; }

    /// <summary>Лицевой счёт плательщика у поставщика (номер договора, счёта, квартиры).</summary>
    public string PayerAccount { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    /// <summary>Назначение платежа; пусто — формируется из названия поставщика.</summary>
    public string? Purpose { get; set; }

    /// <summary>Сохранить платёж как шаблон (расширение S16h): повторные платежи в один клик.</summary>
    public bool SaveTemplate { get; set; }
}

/// <summary>Сохранённый шаблон платежа клиента.</summary>
public class PaymentTemplateDto
{
    public int Id { get; set; }
    public int PayeeId { get; set; }
    public string PayeeName { get; set; } = string.Empty;
    public string PayeeCategory { get; set; } = string.Empty;
    public string PayerAccount { get; set; } = string.Empty;

    /// <summary>Сумма последнего платежа по шаблону; null — сумма не запоминалась.</summary>
    public decimal? Amount { get; set; }

    public DateTime CreatedAt { get; set; }
}
