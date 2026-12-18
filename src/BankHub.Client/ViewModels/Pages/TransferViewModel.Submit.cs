using System.Globalization;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Часть 2 страницы «Перевод»: проверка полей, подтверждение, отправка transfers.execute,
/// панель успеха и переход к истории операций. Вынесена отдельным файлом по п. 11.1 ТЗ.
/// </summary>
public sealed partial class TransferViewModel
{
    private async Task ExecuteAsync()
    {
        ClearErrors();

        if (!TryBuildRequest(out var request, out var summary))
        {
            return;
        }

        var confirmed = await DialogService.Instance.ConfirmAsync("Подтверждение перевода", summary, "Перевести");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await SubmitAsync(request, summary);
            if (result is not null)
            {
                ShowSuccess(result);
            }
        }
        catch (ApiException ex)
        {
            // Бизнес-ошибки сервера показываются плашкой над кнопкой, форма не сбрасывается (п. 10.4 ТЗ)
            FormError = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    // S16f: сервер требует одноразовый код и отвечает OTP_REQUIRED, выдавая код в «СМС-центр».
    // С расширения S18 код нужен для любой суммы, а вводится он в отдельном окне, которое не блокирует меню.
    private async Task<TransactionDto?> SubmitAsync(TransferRequest request, string summary)
    {
        // Одно подтверждение за раз: новый запрос обесценил бы код уже открытой операции
        if (DialogService.Instance.HasPendingConfirmation)
        {
            DialogService.Instance.ActivatePendingConfirmation();
            FormError = "Сначала завершите или отмените подтверждение в открытом окне.";
            return null;
        }

        try
        {
            return await AppState.Api.TransfersExecuteAsync(request);
        }
        catch (ApiException ex) when (ex.Code == ErrorCodes.OtpRequired)
        {
            var dialog = OtpDialogViewModel.ForTransfer(request, summary);
            if (await DialogService.Instance.ShowNonModalAsync(dialog))
            {
                return dialog.TransactionResult;
            }

            // Окно закрыто отменой или бизнес-ошибкой, не связанной с кодом (средства, лимит)
            if (dialog.FailureMessage is { } failure)
            {
                FormError = failure;
            }

            return null;
        }
    }

    // Проверка полей теми же Validators, что и на сервере (п. 11 ТЗ: сервер проверяет независимо)
    private bool TryBuildRequest(out TransferRequest request, out string summary)
    {
        request = new TransferRequest();
        summary = string.Empty;

        if (_selectedAccount is not { } source)
        {
            FormError = "Выберите счёт, с которого выполняется перевод.";
            return false;
        }

        var parsed = MoneyConverter.Instance.ConvertBack(_amountText, typeof(decimal), null, CultureInfo.InvariantCulture);
        if (parsed is not decimal amount)
        {
            AmountError = "Введите сумму";
            return false;
        }

        if (Validators.Amount(amount) is { } amountError)
        {
            AmountError = amountError;
            return false;
        }

        if (Validators.Purpose(_purpose) is { } purposeError)
        {
            PurposeError = purposeError;
            return false;
        }

        if (!TryResolveRecipient(source, out var recipientNumber, out var recipientText))
        {
            return false;
        }

        var purpose = string.IsNullOrWhiteSpace(_purpose) ? null : _purpose.Trim();
        request = new TransferRequest
        {
            FromAccountId = source.Id,
            ToAccountNumber = recipientNumber,
            Amount = amount,
            Purpose = purpose,
            // Один ключ на попытку перевода: повтор с тем же ключом не создаст вторую операцию (S17)
            RequestId = Guid.NewGuid().ToString("N")
        };

        // Комиссия (S16c) показывается в подтверждении вместе с итогом к списанию
        var commission = CommissionFor(amount);
        var commissionLine = commission > 0m
            ? $"Комиссия: {MoneyConverter.Format(commission, source.Currency)}\n"
              + $"Итого к списанию: {MoneyConverter.Format(amount + commission, source.Currency)}\n"
            : string.Empty;

        summary = $"Счёт-источник: {AccountNumberFormatter.Format(source.Number)}\n"
                  + $"Получатель: {recipientText}\n"
                  + $"Сумма: {MoneyConverter.Format(amount, source.Currency)}\n"
                  + commissionLine
                  + $"Назначение: {purpose ?? "—"}";
        return true;
    }

    // Получатель: свой счёт из списка или введённый номер другого клиента
    private bool TryResolveRecipient(AccountDto source, out string number, out string text)
    {
        number = string.Empty;
        text = string.Empty;

        if (_isOwnTransfer)
        {
            if (_selectedTargetAccount is not { } target)
            {
                RecipientError = "Выберите счёт получателя";
                return false;
            }

            number = target.Number;
            text = $"свой счёт {AccountNumberFormatter.Format(target.Number)}";
            return true;
        }

        var entered = _recipientNumber.Trim();
        if (Validators.AccountNumber(entered) is { } numberError)
        {
            RecipientError = numberError;
            return false;
        }

        if (string.Equals(entered, source.Number, StringComparison.Ordinal))
        {
            RecipientError = "Нельзя переводить на тот же счёт";
            return false;
        }

        number = entered;
        text = AccountNumberFormatter.Format(entered);
        return true;
    }

    private void ShowSuccess(TransactionDto result)
    {
        CompletedAmountText = MoneyConverter.Format(result.Amount, result.Currency);
        CompletedRecipientText = $"Получатель: {result.ToClientName ?? "—"} · {AccountNumberFormatter.Format(result.ToAccountNumber)}";
        CompletedBalanceText = result.BalanceAfter is { } balance
            ? $"Новый остаток: {MoneyConverter.Format(balance, result.Currency)}"
            : string.Empty;
        CompletedCommissionText = result.Commission > 0m
            ? $"Комиссия: {MoneyConverter.Format(result.Commission, result.Currency)}"
            : string.Empty;
        OnPropertyChanged(nameof(HasCompletedCommission));
        IsCompleted = true;
    }

    private void ResetForm()
    {
        IsCompleted = false;
        CompletedCommissionText = string.Empty;
        OnPropertyChanged(nameof(HasCompletedCommission));
        AmountText = string.Empty;
        Purpose = string.Empty;
        RecipientNumber = string.Empty;
        ClearErrors();
        _ = ReloadAccountsQuietlyAsync();
    }

    // «К истории» открывает «Счета и операции» с этим счётом — тем же приёмом, что и главная
    private void OpenHistory()
    {
        if (_selectedAccount is { } account)
        {
            AccountsViewModel.RequestAccount(account.Id);
        }

        foreach (var item in ShellViewModel.Current.MenuItems)
        {
            if (item.Title == AccountsViewModel.MenuTitle)
            {
                item.Command.Execute(null);
                return;
            }
        }
    }
}
