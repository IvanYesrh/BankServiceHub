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

    /// <summary>
    /// Период автоплатежа в днях (расширение S16i): 0 — платёж разовый, иначе после успешного платежа
    /// создаётся или обновляется расписание с этим периодом.
    /// </summary>
    public int RepeatDays { get; set; }

    /// <summary>
    /// Одноразовый код подтверждения (расширение S17). Обязателен, если сумма платежа не меньше порога;
    /// при пустом коде сервер выдаёт новый код и отвечает OTP_REQUIRED.
    /// </summary>
    public string? Code { get; set; }

    /// <summary>
    /// Ключ идемпотентности (расширение S17): повтор запроса с тем же ключом не создаёт второй платёж.
    /// </summary>
    public string? RequestId { get; set; }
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

/// <summary>Автоплатёж клиента по расписанию (payments.schedules, расширение S16i).</summary>
public class AutoPaymentDto
{
    public int Id { get; set; }

    /// <summary>Счёт списания.</summary>
    public int AccountId { get; set; }

    /// <summary>Номер счёта списания для показа: «BY11 BSHB …0001».</summary>
    public string AccountNumber { get; set; } = string.Empty;

    public int PayeeId { get; set; }
    public string PayeeName { get; set; } = string.Empty;
    public string PayeeCategory { get; set; } = string.Empty;

    /// <summary>Лицевой счёт плательщика у поставщика.</summary>
    public string PayerAccount { get; set; } = string.Empty;

    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;

    /// <summary>Период между платежами в днях.</summary>
    public int PeriodDays { get; set; }

    /// <summary>Дата ближайшего списания.</summary>
    public DateTime NextRunAt { get; set; }

    /// <summary>Дата последнего списания; null — автоплатёж ещё не выполнялся.</summary>
    public DateTime? LastRunAt { get; set; }

    /// <summary>Результат последнего исполнения: «Успешно» или причина отказа.</summary>
    public string? LastResult { get; set; }

    /// <summary>Автоплатёж включён: планировщик его выполняет.</summary>
    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Создание или изменение автоплатежа (payments.scheduleSave, расширение S16i). При Id = 0 автоплатёж
/// создаётся по шаблону (TemplateId) или по паре «поставщик + лицевой счёт».
/// </summary>
public class AutoPaymentRequest
{
    /// <summary>Идентификатор автоплатежа; 0 — создание.</summary>
    public int Id { get; set; }

    /// <summary>Шаблон платежа, из которого создаётся расписание (необязательно).</summary>
    public int TemplateId { get; set; }

    public int AccountId { get; set; }

    public int PayeeId { get; set; }

    public string PayerAccount { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    /// <summary>Период в днях из Constants.AutoPaymentPeriods.</summary>
    public int PeriodDays { get; set; }

    /// <summary>Включить или выключить автоплатёж.</summary>
    public bool IsActive { get; set; }
}
