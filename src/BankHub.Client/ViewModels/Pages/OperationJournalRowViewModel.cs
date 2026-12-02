using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка журнала операций оператора (п. 10.5 ТЗ): дата, тип, отправитель и получатель
/// (ФИО и номер счёта), сумма с валютой, статус, причина отказа и инициатор.
/// </summary>
public sealed class OperationJournalRowViewModel
{
    private const string Empty = "—";

    /// <summary>Создаёт строку по операции из operations.list (имена приходят полными).</summary>
    public OperationJournalRowViewModel(TransactionDto operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        Id = operation.Id;
        Type = operation.Type;
        TypeText = EnumRuConverter.Translate(operation.Type);
        CreatedText = LocalDateConverter.Format(operation.CreatedAt);
        AmountText = MoneyConverter.Format(operation.Amount, operation.Currency);

        SenderName = Text(operation.FromClientName);
        SenderAccount = Number(operation.FromAccountNumber);
        ReceiverName = Text(operation.ToClientName);
        ReceiverAccount = Number(operation.ToAccountNumber);

        Status = operation.Status;
        StatusText = EnumRuConverter.Translate(operation.Status);
        RejectReasonText = Text(operation.RejectReason);
        InitiatorText = Text(operation.InitiatedBy);
    }

    /// <summary>Идентификатор операции.</summary>
    public int Id { get; }

    /// <summary>Тип операции (бейджу не нужен, но полезен для сортировки и фильтров).</summary>
    public TransactionType Type { get; }

    /// <summary>Название типа по-русски: «Перевод» или «Пополнение».</summary>
    public string TypeText { get; }

    /// <summary>Дата и время в локальной зоне: «02.12.2026 14:35».</summary>
    public string CreatedText { get; }

    /// <summary>ФИО отправителя; «—» у пополнения (отправителя нет).</summary>
    public string SenderName { get; }

    /// <summary>Номер счёта отправителя группами по 4 символа; «—», если счёта нет.</summary>
    public string SenderAccount { get; }

    /// <summary>ФИО получателя.</summary>
    public string ReceiverName { get; }

    /// <summary>Номер счёта получателя группами по 4 символа; «—», если счёта нет.</summary>
    public string ReceiverAccount { get; }

    /// <summary>Сумма с валютой: «2 500,00 BYN».</summary>
    public string AmountText { get; }

    /// <summary>Статус операции: по нему красятся бейдж и подпись.</summary>
    public TransactionStatus Status { get; }

    /// <summary>Статус по-русски: «Успешно» или «Отклонена».</summary>
    public string StatusText { get; }

    /// <summary>Причина отказа; «—» у успешной операции.</summary>
    public string RejectReasonText { get; }

    /// <summary>Кто начал операцию: ФИО клиента или сотрудника банка.</summary>
    public string InitiatorText { get; }

    // Пустые значения показываются прочерком: у пополнения нет отправителя, у успешной операции — причины отказа
    private static string Text(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? Empty : value.Trim();
    }

    private static string Number(string? value)
    {
        var formatted = AccountNumberFormatter.Format(value);
        return formatted.Length == 0 ? Empty : formatted;
    }
}
