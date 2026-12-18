using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Pages;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Окно подтверждения операции одноразовым кодом (расширение S16f). Открывается, когда сервер ответил
/// OTP_REQUIRED: код уже лежит в «СМС-центре», клиент вводит его здесь, а окно само повторяет операцию
/// с кодом. С расширения S17 окно общее для перевода, платежа и оплаты с карты: повторяемое действие
/// передаётся функцией. С расширения S18 окно показывается отдельно от главного и не блокирует меню:
/// клиент может открыть «СМС-центр», посмотреть код и вернуться к вводу. Неверный код показывается
/// под полем, прочие бизнес-ошибки — плашкой.
/// </summary>
public sealed class OtpDialogViewModel : DialogViewModel
{
    private readonly Func<string, Task<object?>> _submit;
    private readonly RelayCommand _openSmsCenterCommand;
    private string _code = string.Empty;
    private string? _codeError;
    private string? _failureMessage;

    /// <summary>Создаёт окно для операции, которую сервер не выполнил без кода.</summary>
    /// <param name="submit">Повторяет операцию с введённым кодом и возвращает её результат.</param>
    /// <param name="summary">Параметры операции одной строкой (счёт, получатель, сумма).</param>
    private OtpDialogViewModel(Func<string, Task<object?>> submit, string summary)
    {
        ArgumentNullException.ThrowIfNull(submit);
        _submit = submit;
        SummaryText = summary ?? string.Empty;
        _openSmsCenterCommand = new RelayCommand(_ => OpenSmsCenter());
    }

    /// <summary>Окно для перевода: запрос повторяется с кодом и тем же ключом идемпотентности.</summary>
    public static OtpDialogViewModel ForTransfer(TransferRequest request, string summary)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OtpDialogViewModel(
            async code => await AppState.Api.TransfersExecuteAsync(new TransferRequest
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

    /// <summary>Окно для платежа в пользу поставщика услуг (расширение S17).</summary>
    public static OtpDialogViewModel ForPayment(PaymentRequest request, string summary)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OtpDialogViewModel(
            async code => await AppState.Api.PaymentsExecuteAsync(new PaymentRequest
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

    /// <summary>Окно для оплаты с виртуальной карты (расширение S17).</summary>
    public static OtpDialogViewModel ForCardPay(CardPayRequest request, string summary)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OtpDialogViewModel(
            async code => await AppState.Api.CardsPayAsync(new CardPayRequest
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

    /// <summary>Окно для запроса нового CVV карты в SMS (расширение S18).</summary>
    public static OtpDialogViewModel ForCardCvv(CardCvvRequest request, string summary)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new OtpDialogViewModel(
            async code => await AppState.Api.CardsCvvRequestAsync(new CardCvvRequest
            {
                CardId = request.CardId,
                Code = code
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

    /// <summary>Пояснение: откуда взять код, сколько он действует и что окно не мешает меню.</summary>
    public string HintText =>
        $"Код из {Constants.OtpCodeLength} цифр отправлен в «СМС-центр» и действует {Constants.OtpTtlMinutes} мин. "
        + $"Попыток ввода: {Constants.OtpMaxAttempts}. Окно не блокирует меню: можно открыть «СМС-центр», "
        + "посмотреть код и вернуться к вводу.";

    /// <summary>Правило ввода кода под полем.</summary>
    public string CodeHintText => $"Цифры из SMS, {Constants.OtpCodeLength} символов";

    /// <summary>Кнопка «Открыть «СМС-центр»»: переводит главное окно на страницу журнала SMS.</summary>
    public ICommand OpenSmsCenterCommand => _openSmsCenterCommand;

    /// <summary>Результат выполненной операции: <see cref="TransactionDto"/> или <see cref="CardCvvResultDto"/>.</summary>
    public object? Result { get; private set; }

    /// <summary>Выполненная денежная операция; заполняется после успешной проверки кода.</summary>
    public TransactionDto? TransactionResult => Result as TransactionDto;

    /// <summary>Результат отправки нового CVV; заполняется после успешной проверки кода.</summary>
    public CardCvvResultDto? CvvResult => Result as CardCvvResultDto;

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

    /// <summary>Есть ли плашка бизнес-ошибки в окне.</summary>
    public bool HasFailure => !string.IsNullOrEmpty(_failureMessage);

    /// <summary>
    /// Проверяет формат кода и повторяет операцию с кодом. Неверный код оставляет окно открытым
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
            // Средства, лимит и прочие проверки: окно остаётся открытым, текст виден и здесь, и на странице
            FailureMessage = ex.Message;
            return false;
        }
    }

    // Переход на «СМС-центр» тем же пунктом меню, что и у страницы «Перевод» (переход к истории)
    private void OpenSmsCenter()
    {
        foreach (var item in ShellViewModel.Current.MenuItems)
        {
            if (item.Title == SmsCenterViewModel.MenuTitle)
            {
                item.Command.Execute(null);
                return;
            }
        }
    }
}
