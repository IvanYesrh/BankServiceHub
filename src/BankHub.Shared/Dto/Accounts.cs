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
}

/// <summary>Запрос перевода.</summary>
public class TransferRequest
{
    public int FromAccountId { get; set; }
    public string ToAccountNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Purpose { get; set; }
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
