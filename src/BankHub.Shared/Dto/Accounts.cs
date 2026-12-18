namespace BankHub.Shared.Dto;

/// <summary>Банковский счёт клиента.</summary>
public class AccountDto
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public string Number { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public decimal DailyLimit { get; set; }
    public decimal SpentToday { get; set; }
    public DateTime OpenedAt { get; set; }
}

/// <summary>Операция по счёту (перевод или пополнение).</summary>
public class TransactionDto
{
    public int Id { get; set; }
    public TransactionType Type { get; set; }
    public TransactionStatus Status { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string? Purpose { get; set; }
    public string? RejectReason { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? FromAccountNumber { get; set; }
    public string? ToAccountNumber { get; set; }
    public string? FromClientName { get; set; }
    public string? ToClientName { get; set; }

    /// <summary>"In" или "Out"; заполняется только если запрос задан по AccountId.</summary>
    public string? Direction { get; set; }

    /// <summary>Остаток после операции; заполняется только если запрос задан по AccountId.</summary>
    public decimal? BalanceAfter { get; set; }

    public string InitiatedBy { get; set; } = string.Empty;

    /// <summary>Комиссия банка за перевод (расширение S16c), списанная дополнительно к сумме перевода.</summary>
    public decimal Commission { get; set; }

    /// <summary>Поставщик услуг, в пользу которого выполнен платёж (расширение S16h); null у переводов.</summary>
    public string? PayeeName { get; set; }

    /// <summary>Категория поставщика услуг (расширение S16h).</summary>
    public string? PayeeCategory { get; set; }

    /// <summary>Лицевой счёт плательщика у поставщика (расширение S16h).</summary>
    public string? PayerAccount { get; set; }
}

/// <summary>Запрос списка операций с фильтрами.</summary>
public class TransactionsQuery : PageRequest
{
    public int? AccountId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public TransactionType? Type { get; set; }
    public TransactionStatus? Status { get; set; }
    public string? AccountNumber { get; set; }
}

/// <summary>Запрос выписки по счёту за период.</summary>
public class StatementQuery
{
    public int AccountId { get; set; }
    public DateTime From { get; set; }
    public DateTime To { get; set; }

    /// <summary>
    /// Выписка запрашивается для сохранения в файл (CSV или HTML). Экспорт доступен только
    /// при активном подключении сервиса «Электронные выписки» (расширение S17).
    /// </summary>
    public bool ForExport { get; set; }
}

/// <summary>
/// Выписка по счёту как документ (расширение S16e): операции периода, остаток на начало и на конец,
/// обороты за период. Возвращается действием accounts.statement.
/// </summary>
public class StatementDto
{
    public int AccountId { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;

    /// <summary>Первый день периода (как передан в запросе).</summary>
    public DateTime From { get; set; }

    /// <summary>Последний день периода включительно (как передан в запросе).</summary>
    public DateTime To { get; set; }

    /// <summary>Остаток на начало периода.</summary>
    public decimal OpeningBalance { get; set; }

    /// <summary>Остаток на конец периода: OpeningBalance + IncomeSum − OutcomeSum.</summary>
    public decimal ClosingBalance { get; set; }

    /// <summary>Оборот по приходу (поступления на счёт) за период — только успешные операции.</summary>
    public decimal IncomeSum { get; set; }

    /// <summary>Оборот по расходу (списания со счёта) за период — только успешные операции.</summary>
    public decimal OutcomeSum { get; set; }

    /// <summary>Число операций в выписке (включая отклонённые: они не влияют на обороты и остатки).</summary>
    public int Count { get; set; }

    /// <summary>Операции периода по возрастанию даты.</summary>
    public List<TransactionDto> Items { get; set; } = new();
}

/// <summary>Запрос перевода.</summary>
public class TransferRequest
{
    public int FromAccountId { get; set; }
    public string ToAccountNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Purpose { get; set; }

    /// <summary>
    /// Одноразовый код подтверждения (расширение S16f). Обязателен, если сумма перевода не меньше
    /// порога из настроек сервера; при пустом коде сервер выдаёт новый код и отвечает OTP_REQUIRED.
    /// </summary>
    public string? Code { get; set; }

    /// <summary>
    /// Ключ идемпотентности (расширение S17): клиент создаёт его на одну попытку перевода и повторяет
    /// с тем же ключом после обрыва связи или ввода кода. Повтор с тем же ключом не создаёт вторую операцию.
    /// </summary>
    public string? RequestId { get; set; }
}

/// <summary>Запрос пополнения счёта оператором.</summary>
public class DepositRequest
{
    public int AccountId { get; set; }
    public decimal Amount { get; set; }
    public string? Note { get; set; }
}

/// <summary>Запрос изменения суточного лимита счёта.</summary>
public class SetLimitRequest
{
    public int AccountId { get; set; }
    public decimal DailyLimit { get; set; }
}
