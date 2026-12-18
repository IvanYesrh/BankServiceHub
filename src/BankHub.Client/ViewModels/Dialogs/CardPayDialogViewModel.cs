using System.Globalization;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Pages;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог оплаты с виртуальной карты (cards.pay, расширение S17): поставщик услуг, лицевой счёт,
/// сумма и CVV. Диалог только проверяет поля — запрос отправляет страница «Карты», она же открывает
/// окно одноразового кода, если сервер его требует (с расширения S18 — для любой суммы).
/// </summary>
public sealed class CardPayDialogViewModel : DialogViewModel
{
    private readonly CardRowViewModel _card;
    private PayeeDto? _selectedPayee;
    private string _payerAccount = string.Empty;
    private string _amountText = string.Empty;
    private string _cvv = string.Empty;
    private string _purpose = string.Empty;
    private string? _payerAccountError;
    private string? _amountError;
    private string? _purposeError;
    private string? _cvvError;
    private decimal _amount;
    private string _otpHintText =
        "Деньги списываются со счёта, к которому привязана карта. "
        + "Платёж подтверждается одноразовым кодом из «СМС-центра».";

    /// <summary>Создаёт диалог для карты и справочника поставщиков.</summary>
    public CardPayDialogViewModel(CardRowViewModel card, IReadOnlyList<PayeeDto> payees)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(payees);
        _card = card;
        Payees = payees;
        _selectedPayee = payees.Count > 0 ? payees[0] : null;
        _ = LoadOtpHintAsync();
    }

    /// <inheritdoc />
    public override string Title => "Оплата с карты";

    /// <inheritdoc />
    public override string ConfirmText => "Оплатить";

    /// <summary>
    /// Подсказка о подтверждении кодом: порог суммы берётся из настроек сервера (sys.ping),
    /// поэтому подсказка не расходится с правилом, которое применит сервер; порог 0 — код для любой суммы.
    /// </summary>
    public string OtpHintText
    {
        get => _otpHintText;
        private set => SetProperty(ref _otpHintText, value);
    }

    /// <summary>Карта, с которой выполняется оплата.</summary>
    public CardRowViewModel Card => _card;

    /// <summary>Поставщики услуг из справочника.</summary>
    public IReadOnlyList<PayeeDto> Payees { get; }

    /// <summary>Выбранный поставщик.</summary>
    public PayeeDto? SelectedPayee
    {
        get => _selectedPayee;
        set => SetProperty(ref _selectedPayee, value);
    }

    /// <summary>Лицевой счёт плательщика у поставщика.</summary>
    public string PayerAccount
    {
        get => _payerAccount;
        set => SetProperty(ref _payerAccount, value ?? string.Empty);
    }

    /// <summary>Сумма оплаты.</summary>
    public string AmountText
    {
        get => _amountText;
        set => SetProperty(ref _amountText, value ?? string.Empty);
    }

    /// <summary>CVV карты: только цифры, не длиннее трёх.</summary>
    public string Cvv
    {
        get => _cvv;
        set
        {
            var text = new string((value ?? string.Empty).Where(char.IsDigit).Take(3).ToArray());
            SetProperty(ref _cvv, text);
        }
    }

    /// <summary>Назначение платежа (необязательно).</summary>
    public string Purpose
    {
        get => _purpose;
        set => SetProperty(ref _purpose, value ?? string.Empty);
    }

    /// <summary>Ошибка под полем лицевого счёта.</summary>
    public string? PayerAccountError
    {
        get => _payerAccountError;
        private set
        {
            if (SetProperty(ref _payerAccountError, value))
            {
                OnPropertyChanged(nameof(HasPayerAccountError));
            }
        }
    }

    /// <summary>Есть ли ошибка лицевого счёта.</summary>
    public bool HasPayerAccountError => !string.IsNullOrEmpty(_payerAccountError);

    /// <summary>Ошибка под полем суммы.</summary>
    public string? AmountError
    {
        get => _amountError;
        private set
        {
            if (SetProperty(ref _amountError, value))
            {
                OnPropertyChanged(nameof(HasAmountError));
            }
        }
    }

    /// <summary>Есть ли ошибка суммы.</summary>
    public bool HasAmountError => !string.IsNullOrEmpty(_amountError);

    /// <summary>Ошибка под полем назначения.</summary>
    public string? PurposeError
    {
        get => _purposeError;
        private set
        {
            if (SetProperty(ref _purposeError, value))
            {
                OnPropertyChanged(nameof(HasPurposeError));
            }
        }
    }

    /// <summary>Есть ли ошибка назначения.</summary>
    public bool HasPurposeError => !string.IsNullOrEmpty(_purposeError);

    /// <summary>Ошибка под полем CVV.</summary>
    public string? CvvError
    {
        get => _cvvError;
        private set
        {
            if (SetProperty(ref _cvvError, value))
            {
                OnPropertyChanged(nameof(HasCvvError));
            }
        }
    }

    /// <summary>Есть ли ошибка CVV.</summary>
    public bool HasCvvError => !string.IsNullOrEmpty(_cvvError);

    /// <summary>Проверяет поля теми же правилами, что и сервер; true — можно отправлять запрос.</summary>
    public override Task<bool> ConfirmAsync()
    {
        var parsed = MoneyConverter.Instance.ConvertBack(_amountText, typeof(decimal), null, CultureInfo.InvariantCulture);
        if (parsed is not decimal amount)
        {
            AmountError = "Введите сумму";
            amount = 0m;
        }
        else
        {
            AmountError = Validators.Amount(amount);
        }

        _amount = amount;
        PayerAccountError = Validators.PayerAccount(_payerAccount.Trim());
        PurposeError = Validators.Purpose(string.IsNullOrWhiteSpace(_purpose) ? null : _purpose.Trim());
        CvvError = _cvv.Length == 3 ? null : "CVV — три цифры с оборота карты";
        if (_selectedPayee is null)
        {
            ServerError = "Выберите поставщика услуг";
            return Task.FromResult(false);
        }

        ServerError = null;
        var valid = AmountError is null && PayerAccountError is null && PurposeError is null && CvvError is null;
        return Task.FromResult(valid);
    }

    // Порог подтверждения приходит в sys.ping; сбой запроса не мешает оплате — решение принимает сервер
    private async Task LoadOtpHintAsync()
    {
        try
        {
            var ping = await AppState.Api.SysPingAsync();
            var threshold = ping.OtpThreshold;
            OtpHintText = threshold > 0m
                ? "Деньги списываются со счёта, к которому привязана карта. "
                  + $"От {MoneyConverter.Format(threshold, "BYN")} платёж подтверждается одноразовым кодом "
                  + "из «СМС-центра»."
                : "Деньги списываются со счёта, к которому привязана карта. "
                  + "Платёж подтверждается одноразовым кодом из «СМС-центра».";
        }
        catch (ApiException)
        {
            // Подсказка остаётся общей: окончательное решение принимает сервер
        }
    }

    /// <summary>Собирает запрос оплаты с карты; вызывается после успешной проверки полей.</summary>
    public CardPayRequest BuildRequest()
    {
        return new CardPayRequest
        {
            CardId = _card.Id,
            Cvv = _cvv,
            PayeeId = _selectedPayee?.Id ?? 0,
            PayerAccount = _payerAccount.Trim(),
            Amount = _amount,
            Purpose = string.IsNullOrWhiteSpace(_purpose) ? null : _purpose.Trim(),
            // Один ключ на попытку оплаты: повтор с тем же ключом не создаст вторую операцию
            RequestId = Guid.NewGuid().ToString("N")
        };
    }
}
