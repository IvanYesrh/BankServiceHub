namespace BankHub.Shared.Dto;

/// <summary>
/// Счёт банка в одной валюте (расширение S18): собственные средства, из которых пополняются счета клиентов
/// и на которые поступают комиссии и плата за сервисы. Остаток может быть отрицательным (овердрафт).
/// </summary>
public class BankAccountDto
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public DateTime OpenedAt { get; set; }
}

/// <summary>Запрос операций по счёту банка: период, тип и страница.</summary>
public class BankTransactionsQuery : PageRequest
{
    public int BankAccountId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public TransactionType? Type { get; set; }
}
