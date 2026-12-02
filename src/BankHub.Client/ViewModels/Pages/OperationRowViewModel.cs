using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка ленты операций: подпись, дата и сумма со знаком по п. 10.4 ТЗ
/// (знак «+», если получатель — свой счёт, а отправитель чужой или отсутствует;
/// иначе «−»). Используется на главной клиента и на странице «Счета и операции».
/// </summary>
public sealed class OperationRowViewModel
{
    private OperationRowViewModel(string title, string dateText, string amountText, bool isIncome, bool isRejected)
    {
        Title = title;
        DateText = dateText;
        AmountText = amountText;
        IsIncome = isIncome;
        IsRejected = isRejected;
    }

    /// <summary>Назначение операции (при пустом назначении — название типа операции).</summary>
    public string Title { get; }

    /// <summary>Дата операции в локальном времени: «dd.MM.yyyy HH:mm».</summary>
    public string DateText { get; }

    /// <summary>Сумма со знаком: «+ 1 500,00» или «− 250,00».</summary>
    public string AmountText { get; }

    /// <summary>Операция пополнила счёт клиента (сумма показывается зелёной).</summary>
    public bool IsIncome { get; }

    /// <summary>Операция отклонена (сумма показывается серой и зачёркнутой).</summary>
    public bool IsRejected { get; }

    /// <summary>Создаёт строку по операции; ownAccountNumbers — номера счетов клиента.</summary>
    public static OperationRowViewModel From(TransactionDto transaction, IReadOnlySet<string> ownAccountNumbers)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(ownAccountNumbers);

        var toOwn = transaction.ToAccountNumber is { } to && ownAccountNumbers.Contains(to);
        var fromOwn = transaction.FromAccountNumber is { } from && ownAccountNumbers.Contains(from);
        var isIncome = toOwn && !fromOwn;

        var title = string.IsNullOrWhiteSpace(transaction.Purpose)
            ? EnumRuConverter.Translate(transaction.Type)
            : transaction.Purpose.Trim();

        return new OperationRowViewModel(
            title,
            LocalDateConverter.Format(transaction.CreatedAt),
            $"{(isIncome ? "+" : "−")} {MoneyConverter.Format(transaction.Amount)}",
            isIncome,
            transaction.Status == TransactionStatus.Rejected);
    }
}
