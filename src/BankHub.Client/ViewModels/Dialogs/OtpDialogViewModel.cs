using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог подтверждения операции одноразовым кодом (расширение S16f). Открывается, когда сервер ответил
/// OTP_REQUIRED: код уже лежит в «СМС-центре», клиент вводит его здесь, а диалог сам повторяет операцию
/// с кодом. С расширения S17 диалог общий для перевода, платежа и оплаты с карты: повторяемое действие
/// передаётся функцией. Неверный код показывается под полем, прочие бизнес-ошибки — плашкой.
/// </summary>
public sealed class OtpDialogViewModel : DialogViewModel
{
    private readonly Func<string, Task<TransactionDto>> _submit;
    private string _code = string.Empty;
    private string? _codeError;
    private string? _failureMessage;

    /// <summary>Создаёт диалог для операции, которую сервер не выполнил без кода.</summary>
    /// <param name="submit">Повторяет операцию с введённым кодом и возвращает результат.</param>
    /// <param name="summary">Параметры операции одной строкой (счёт, получатель, сумма).</param>
    public OtpDialogViewModel(Func<string, Task<TransactionDto>> submit, string summary)
    {
        ArgumentNullException.ThrowIfNull(submit);
        _submit = submit;
        SummaryText = summary ?? string.Empty;
    }

    /// <summary>Диалог для перевода: запрос повторяется с кодом и тем же ключом идемпотентности.</summary>
    public static OtpDialogViewModel ForTransfer(TransferRequest request, string summary)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OtpDialogViewModel(
            code => AppState.Api.TransfersExecuteAsync(new TransferRequest
            {
                FromAccountId = request.FromAccountId,
                ToAccountNumber = request.ToAccountNumber,
                Amount = request.Amount,
                Purpose = request.Purpose,
                Code = code,
                RequestId = request.RequestId
            }),
            summary);
    }

    /// <summary>Диалог для платежа в пользу поставщика услуг (расширение S17).</summary>
    public static OtpDialogViewModel ForPayment(PaymentRequest request, string summary)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OtpDialogViewModel(
            code => AppState.Api.PaymentsExecuteAsync(new PaymentRequest
            {
                AccountId = request.AccountId,
                PayeeId = request.PayeeId,
                PayerAccount = request.PayerAccount,
                Amount = request.Amount,
                Purpose = request.Purpose,
                SaveTemplate = request.SaveTemplate,
                RepeatDays = request.RepeatDays,
                Code = code,
                RequestId = request.RequestId
            }),
            summary);
    }

    /// <summary>Диалог для оплаты с виртуальной карты (расширение S17).</summary>
    public static OtpDialogViewModel ForCardPay(CardPayRequest request, string summary)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OtpDialogViewModel(
            code => AppState.Api.CardsPayAsync(new CardPayRequest
            {
                CardId = request.CardId,
                Cvv = request.Cvv,
                PayeeId = request.PayeeId,
                PayerAccount = request.PayerAccount,
                Amount = request.Amount,
                Purpose = request.Purpose,
                Code = code,
                RequestId = request.RequestId
            }),
            summary);
    }

    /// <inheritdoc />
    public override string Title => "Подтверждение операции";

    /// <inheritdoc />
    public override string ConfirmText => "Подтвердить";

    /// <inheritdoc />
    public override string CancelText => "Отмена";

    /// <summary>Параметры подтверждаемой операции.</summary>
    public string SummaryText { get; }

    /// <summary>Пояснение: откуда взять код и сколько он действует.</summary>
    public string HintText =>
        $"Код из {Constants.OtpCodeLength} цифр отправлен в «СМС-центр» "
        + $"и действует {Constants.OtpTtlMinutes} мин. Попыток ввода: {Constants.OtpMaxAttempts}.";

    /// <summary>Правило ввода кода под полем.</summary>
    public string CodeHintText => $"Цифры из SMS, {Constants.OtpCodeLength} символов";

    /// <summary>Выполненная операция; заполняется после успешной проверки кода.</summary>
    public TransactionDto? Result { get; private set; }

    /// <summary>Введённый код: только цифры, не длиннее допустимого.</summary>
    public string Code
    {
        get => _code;
        set
        {
            var text = new string((value ?? string.Empty).Where(char.IsDigit).Take(Constants.OtpCodeLength).ToArray());
            SetProperty(ref _code, text);
        }
    }

    /// <summary>Ошибка под полем кода: неверный, просроченный или заблокированный код.</summary>
    public string? CodeError
    {
        get => _codeError;
        private set
        {
            if (SetProperty(ref _codeError, value))
            {
                OnPropertyChanged(nameof(HasCodeError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем кода.</summary>
    public bool HasCodeError => !string.IsNullOrEmpty(_codeError);

    /// <summary>Бизнес-ошибка сервера, не связанная с кодом (нехватка средств, лимит).</summary>
    public string? FailureMessage
    {
        get => _failureMessage;
        private set
        {
            if (SetProperty(ref _failureMessage, value))
            {
                OnPropertyChanged(nameof(HasFailure));
            }
        }
    }

    /// <summary>Есть ли плашка бизнес-ошибки в диалоге.</summary>
    public bool HasFailure => !string.IsNullOrEmpty(_failureMessage);

    /// <summary>
    /// Проверяет формат кода и повторяет операцию с кодом. Неверный код оставляет диалог открытым
    /// с ошибкой под полем; остальные ошибки — плашкой, а на странице — над кнопкой или тостом.
    /// </summary>
    public override async Task<bool> ConfirmAsync()
    {
        var code = _code.Trim();
        if (code.Length != Constants.OtpCodeLength)
        {
            CodeError = $"Введите код из {Constants.OtpCodeLength} цифр";
            return false;
        }

        CodeError = null;
        FailureMessage = null;

        try
        {
            Result = await _submit(code);
            return true;
        }
        catch (ApiException ex) when (ex.Code is ErrorCodes.Validation or ErrorCodes.OtpRequired)
        {
            // Попытки и срок действия кода считает сервер: его текст и показывается под полем
            CodeError = ex.Message;
            return false;
        }
        catch (ApiException ex) when (ex.Code is not (ErrorCodes.NetworkError or ErrorCodes.NetworkTimeout))
        {
            // Средства, лимит и прочие проверки: диалог остаётся открытым, текст виден и здесь, и на странице
            FailureMessage = ex.Message;
            return false;
        }
    }
}
