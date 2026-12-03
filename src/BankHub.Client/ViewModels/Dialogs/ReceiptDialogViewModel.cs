using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Квитанция по выполненному платежу (расширение S16h): номер операции, дата, поставщик, лицевой счёт,
/// назначение, сумма и остаток. Данные берутся из ответа payments.execute — отдельный запрос не нужен.
/// </summary>
public sealed class ReceiptDialogViewModel : DialogViewModel
{
    /// <summary>Создаёт квитанцию по операции, вернувшейся из payments.execute.</summary>
    public ReceiptDialogViewModel(TransactionDto payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        Payment = payment;
    }

    /// <summary>Выполненный платёж.</summary>
    public TransactionDto Payment { get; }

    /// <inheritdoc />
    public override string Title => "Квитанция о платеже";

    /// <inheritdoc />
    public override string ConfirmText => "Закрыть";

    /// <summary>Номер операции банка.</summary>
    public string NumberText => $"Операция №{Payment.Id}";

    /// <summary>Дата и время операции в местном времени.</summary>
    public string DateText => $"Дата: {LocalDateConverter.Format(Payment.CreatedAt)}";

    /// <summary>Поставщик услуг.</summary>
    public string PayeeText => Payment.PayeeName ?? "—";

    /// <summary>Категория поставщика.</summary>
    public string CategoryText => Payment.PayeeCategory ?? "—";

    /// <summary>Лицевой счёт плательщика у поставщика.</summary>
    public string PayerAccountText => string.IsNullOrWhiteSpace(Payment.PayerAccount) ? "—" : Payment.PayerAccount;

    /// <summary>Назначение платежа.</summary>
    public string PurposeText => string.IsNullOrWhiteSpace(Payment.Purpose) ? "—" : Payment.Purpose;

    /// <summary>Сумма платежа с валютой.</summary>
    public string AmountText => MoneyConverter.Format(Payment.Amount, Payment.Currency);

    /// <summary>Счёт списания в формате «…0001 · BYN».</summary>
    public string AccountText => $"…{Tail(Payment.FromAccountNumber)} · {Payment.Currency}";

    /// <summary>Остаток счёта после платежа.</summary>
    public string BalanceText => Payment.BalanceAfter is { } balance
        ? MoneyConverter.Format(balance, Payment.Currency)
        : "—";

    /// <summary>Кто выполнил платёж.</summary>
    public string InitiatedByText => string.IsNullOrWhiteSpace(Payment.InitiatedBy) ? "—" : Payment.InitiatedBy;

    /// <summary>Квитанция только для чтения: подтверждение закрывает окно.</summary>
    public override Task<bool> ConfirmAsync()
    {
        return Task.FromResult(true);
    }

    private static string Tail(string? number)
    {
        return number is { Length: > 4 } ? number[^4..] : number ?? "—";
    }
}
