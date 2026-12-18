using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка операции по счёту банка (расширение S18): дата, вид операции, назначение, контрагент-клиент,
/// сумма с направлением и остаток счёта банка после операции. Данные приходят из bank.transactions.
/// </summary>
public sealed class BankOperationRowViewModel
{
    private const string Empty = "—";

    /// <summary>Создаёт строку по операции сервера.</summary>
    public BankOperationRowViewModel(TransactionDto operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        Id = operation.Id;
        CreatedText = LocalDateConverter.Format(operation.CreatedAt);
        TypeText = EnumRuConverter.Translate(operation.Type);
        PurposeText = Text(operation.Purpose);
        IsIncome = string.Equals(operation.Direction, "In", StringComparison.Ordinal);
        AmountText = $"{(IsIncome ? "+" : "−")} {MoneyConverter.Format(operation.Amount, operation.Currency)}";
        BalanceAfterText = operation.BalanceAfter is { } balance
            ? MoneyConverter.Format(balance, operation.Currency)
            : Empty;
        // Контрагент — вторая сторона операции: при зачислении на счёт банка это отправитель, при списании — получатель
        CounterpartyText = IsIncome
            ? Party(operation.FromClientName, operation.FromAccountNumber)
            : Party(operation.ToClientName, operation.ToAccountNumber);
        InitiatorText = Text(operation.InitiatedBy);
    }

    /// <summary>Идентификатор операции.</summary>
    public int Id { get; }

    /// <summary>Дата и время операции в локальной зоне.</summary>
    public string CreatedText { get; }

    /// <summary>Вид операции по-русски: «Пополнение», «Комиссия», «Плата за услугу».</summary>
    public string TypeText { get; }

    /// <summary>Назначение платежа.</summary>
    public string PurposeText { get; }

    /// <summary>Сумма зачислена на счёт банка (комиссия, плата за сервис).</summary>
    public bool IsIncome { get; }

    /// <summary>Сумма со знаком направления: «+ 1,00 BYN» или «− 500,00 BYN».</summary>
    public string AmountText { get; }

    /// <summary>Остаток счёта банка после операции.</summary>
    public string BalanceAfterText { get; }

    /// <summary>Клиент и его счёт — вторая сторона операции.</summary>
    public string CounterpartyText { get; }

    /// <summary>Кто инициировал операцию.</summary>
    public string InitiatorText { get; }

    private static string Text(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? Empty : value.Trim();
    }

    private static string Party(string? name, string? number)
    {
        var account = AccountNumberFormatter.Format(number);
        var client = string.IsNullOrWhiteSpace(name) ? Empty : name.Trim();
        return account.Length == 0 ? client : $"{client} · {account}";
    }
}
