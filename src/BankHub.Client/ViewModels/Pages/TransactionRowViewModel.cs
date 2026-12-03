using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка истории операций (п. 10.4 ТЗ): дата, тип, описание с контрагентом, сумма со знаком,
/// остаток после операции и статус. Используется страницей «Счета и операции».
/// </summary>
public sealed class TransactionRowViewModel
{
    private const string DirectionIn = "In";
    private const string DirectionOut = "Out";

    private TransactionRowViewModel(
        TransactionType type,
        TransactionStatus status,
        string dateText,
        string descriptionText,
        string purposeText,
        string amountText,
        bool isIncome,
        string balanceAfterText)
    {
        Type = type;
        Status = status;
        DateText = dateText;
        TypeText = EnumRuConverter.Translate(type);
        DescriptionText = descriptionText;
        PurposeText = purposeText;
        AmountText = amountText;
        IsIncome = isIncome;
        IsRejected = status == TransactionStatus.Rejected;
        BalanceAfterText = balanceAfterText;
    }

    /// <summary>Тип операции (для фильтров и сортировки не используется, но нужен бейджу).</summary>
    public TransactionType Type { get; }

    /// <summary>Статус операции: по нему красятся бейдж и сумма.</summary>
    public TransactionStatus Status { get; }

    /// <summary>Дата операции в локальном времени: «dd.MM.yyyy HH:mm».</summary>
    public string DateText { get; }

    /// <summary>Название типа по-русски: «Перевод» или «Пополнение».</summary>
    public string TypeText { get; }

    /// <summary>Описание по п. 10.4: «→ Получатель · …0003», «← Отправитель» или «Пополнение счёта».</summary>
    public string DescriptionText { get; }

    /// <summary>Назначение операции; показывается серым под описанием.</summary>
    public string PurposeText { get; }

    /// <summary>Сумма со знаком и валютой: «+ 1 234,50 BYN» или «− 250,00 BYN».</summary>
    public string AmountText { get; }

    /// <summary>Операция пополнила счёт клиента (сумма показывается зелёной).</summary>
    public bool IsIncome { get; }

    /// <summary>Операция отклонена (сумма показывается серой и зачёркнутой).</summary>
    public bool IsRejected { get; }

    /// <summary>Остаток по счёту после операции; «—», если сервер его не прислал.</summary>
    public string BalanceAfterText { get; }

    /// <summary>Статус по-русски: «Успешно» или «Отклонена» (колонка выписки, расширение S16e).</summary>
    public string StatusText => EnumRuConverter.Translate(Status);

    /// <summary>Создаёт строку по операции из accounts.transactions (запрос всегда по счёту).</summary>
    public static TransactionRowViewModel From(TransactionDto transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var isIncome = transaction.Direction == DirectionIn;
        var isOutgoing = transaction.Direction == DirectionOut;

        var description = transaction.Type switch
        {
            TransactionType.Deposit => "Пополнение счёта",
            TransactionType.ServiceFee => "Плата за услугу",
            TransactionType.Commission => "Комиссия за перевод",
            TransactionType.Payment => string.IsNullOrEmpty(transaction.PayeeName)
                ? "Платёж поставщику"
                : $"Платёж: {transaction.PayeeName}",
            _ => isOutgoing
                ? $"→ {transaction.ToClientName ?? "—"} · …{Tail(transaction.ToAccountNumber)}"
                : $"← {transaction.FromClientName ?? "—"}"
        };

        var amount = $"{(isIncome ? "+" : "−")} {MoneyConverter.Format(transaction.Amount, transaction.Currency)}";
        var balanceAfter = transaction.BalanceAfter is { } balance
            ? MoneyConverter.Format(balance, transaction.Currency)
            : "—";

        return new TransactionRowViewModel(
            transaction.Type,
            transaction.Status,
            LocalDateConverter.Format(transaction.CreatedAt),
            description,
            transaction.Purpose?.Trim() ?? string.Empty,
            amount,
            isIncome,
            balanceAfter);
    }

    // Последние 4 цифры номера счёта — так контрагент виден в списке, а номер не раскрывается целиком
    private static string Tail(string? number)
    {
        if (string.IsNullOrWhiteSpace(number))
        {
            return "—";
        }

        return number.Length <= 4 ? number : number[^4..];
    }
}
