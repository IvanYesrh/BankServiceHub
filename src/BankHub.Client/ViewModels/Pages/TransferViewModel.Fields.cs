using System.Globalization;
using BankHub.Client.Infrastructure;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Часть 2 страницы «Перевод»: поля ввода (номер получателя, сумма, назначение) и ошибки под ними,
/// включая красную плашку серверной бизнес-ошибки. Вынесена отдельным файлом по п. 11.1 ТЗ.
/// </summary>
public sealed partial class TransferViewModel
{
    private string _recipientNumber = string.Empty;
    private string _amountText = string.Empty;
    private string _purpose = string.Empty;
    private string? _formError;
    private string? _amountError;
    private string? _recipientError;
    private string? _purposeError;

    /// <summary>Номер счёта получателя (хранится в верхнем регистре).</summary>
    public string RecipientNumber
    {
        get => _recipientNumber;
        set => SetProperty(ref _recipientNumber, (value ?? string.Empty).ToUpperInvariant());
    }

    /// <summary>Введённая сумма строкой: разбор и проверка — при нажатии «Выполнить перевод».</summary>
    public string AmountText
    {
        get => _amountText;
        set
        {
            if (SetProperty(ref _amountText, value ?? string.Empty))
            {
                // Комиссия пересчитывается на лету: пользователь видит итог до подтверждения (S16c)
                RefreshCommissionPreview();
            }
        }
    }

    /// <summary>Назначение платежа (необязательно, до 140 символов).</summary>
    public string Purpose
    {
        get => _purpose;
        set => SetProperty(ref _purpose, value ?? string.Empty);
    }

    /// <summary>Ошибка под полем «Сумма».</summary>
    public string? AmountError
    {
        get => _amountError;
        private set => SetError(ref _amountError, value, nameof(AmountError), nameof(HasAmountError));
    }

    /// <summary>Есть ли ошибка под полем «Сумма».</summary>
    public bool HasAmountError => !string.IsNullOrEmpty(_amountError);

    /// <summary>Ошибка под полем получателя (номер счёта или выбор счёта).</summary>
    public string? RecipientError
    {
        get => _recipientError;
        private set => SetError(ref _recipientError, value, nameof(RecipientError), nameof(HasRecipientError));
    }

    /// <summary>Есть ли ошибка под полем получателя.</summary>
    public bool HasRecipientError => !string.IsNullOrEmpty(_recipientError);

    /// <summary>Ошибка под полем «Назначение».</summary>
    public string? PurposeError
    {
        get => _purposeError;
        private set => SetError(ref _purposeError, value, nameof(PurposeError), nameof(HasPurposeError));
    }

    /// <summary>Есть ли ошибка под полем «Назначение».</summary>
    public bool HasPurposeError => !string.IsNullOrEmpty(_purposeError);

    /// <summary>Бизнес-ошибка сервера: красная плашка над кнопкой (п. 10.4 ТЗ).</summary>
    public string? FormError
    {
        get => _formError;
        private set => SetError(ref _formError, value, nameof(FormError), nameof(HasFormError));
    }

    /// <summary>Есть ли бизнес-ошибка для плашки.</summary>
    public bool HasFormError => !string.IsNullOrEmpty(_formError);

    // Показывает ошибку поля и обновляет признак Has...Error для красной границы и видимости текста
    private void SetError(ref string? field, string? value, string errorName, string hasName)
    {
        if (SetProperty(ref field, value, errorName))
        {
            OnPropertyChanged(hasName);
        }
    }

    // Разбор введённой суммы тем же конвертером, что и при отправке формы
    private bool TryParseAmount(out decimal amount)
    {
        amount = 0m;
        var parsed = MoneyConverter.Instance.ConvertBack(_amountText, typeof(decimal), null, CultureInfo.InvariantCulture);
        if (parsed is not decimal value || value <= 0m)
        {
            return false;
        }

        amount = value;
        return true;
    }

    private void ClearErrors()
    {
        AmountError = null;
        RecipientError = null;
        PurposeError = null;
        FormError = null;
    }
}
