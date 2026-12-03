using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог подтверждения перевода одноразовым кодом (расширение S16f). Открывается, когда сервер ответил
/// OTP_REQUIRED: код уже лежит в «СМС-центре», клиент вводит его здесь, а диалог сам повторяет перевод
/// с кодом. Неверный код показывается под полем, прочие бизнес-ошибки — плашкой и на странице перевода.
/// </summary>
public sealed class OtpDialogViewModel : DialogViewModel
{
    private readonly TransferRequest _request;
    private string _code = string.Empty;
    private string? _codeError;
    private string? _failureMessage;

    /// <summary>Создаёт диалог для перевода, который сервер не выполнил без кода.</summary>
    /// <param name="request">Запрос перевода без кода: остальные поля повторяются как есть.</param>
    /// <param name="summary">Параметры операции одной строкой (счёт, получатель, сумма).</param>
    public OtpDialogViewModel(TransferRequest request, string summary)
    {
        ArgumentNullException.ThrowIfNull(request);
        _request = request;
        SummaryText = summary ?? string.Empty;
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

    /// <summary>Выполненный перевод; заполняется после успешной проверки кода.</summary>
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
    /// Проверяет формат кода и повторяет transfers.execute с кодом. Неверный код оставляет диалог
    /// открытым с ошибкой под полем; остальные ошибки — плашкой, а на странице перевода — над кнопкой.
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
            Result = await AppState.Api.TransfersExecuteAsync(new TransferRequest
            {
                FromAccountId = _request.FromAccountId,
                ToAccountNumber = _request.ToAccountNumber,
                Amount = _request.Amount,
                Purpose = _request.Purpose,
                Code = code
            });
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
