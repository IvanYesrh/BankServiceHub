using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог заявки на открытие счёта (п. 8.4 и 10.4 ТЗ): выбор валюты BYN/USD/EUR,
/// необязательный комментарий до 300 символов и подача заявки через applications.create.
/// </summary>
public sealed class OpenAccountDialogViewModel : DialogViewModel
{
    private int _currencyIndex;
    private string _comment = string.Empty;
    private string? _commentError;

    /// <inheritdoc />
    public override string Title => "Открытие счёта";

    /// <inheritdoc />
    public override string ConfirmText => "Подать заявку";

    /// <summary>Валюты нового счёта в порядке п. 8.4 ТЗ.</summary>
    public IReadOnlyList<string> Currencies { get; } = ["BYN", "USD", "EUR"];

    /// <summary>Индекс выбранной валюты.</summary>
    public int CurrencyIndex
    {
        get => _currencyIndex;
        set
        {
            if (SetProperty(ref _currencyIndex, value))
            {
                OnPropertyChanged(nameof(CurrencyText));
            }
        }
    }

    /// <summary>Выбранная валюта.</summary>
    public string CurrencyText => Currencies[Math.Clamp(_currencyIndex, 0, Currencies.Count - 1)];

    /// <summary>Комментарий клиента к заявке (необязателен, до 300 символов).</summary>
    public string Comment
    {
        get => _comment;
        set => SetProperty(ref _comment, value ?? string.Empty);
    }

    /// <summary>Ошибка под полем комментария.</summary>
    public string? CommentError
    {
        get => _commentError;
        private set
        {
            if (SetProperty(ref _commentError, value))
            {
                OnPropertyChanged(nameof(HasCommentError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем комментария.</summary>
    public bool HasCommentError => !string.IsNullOrEmpty(_commentError);

    /// <summary>
    /// Проверяет комментарий и подаёт заявку на открытие счёта. Ошибки сервера
    /// (лимит счетов, повторная заявка) уходят в плашку окна через DialogHostViewModel.
    /// </summary>
    public override async Task<bool> ConfirmAsync()
    {
        var error = Validators.Comment(string.IsNullOrWhiteSpace(_comment) ? null : _comment.Trim());
        if (error is not null)
        {
            CommentError = error;
            return false;
        }

        CommentError = null;
        await AppState.Api.ApplicationsCreateAsync(new CreateApplicationRequest
        {
            Type = ApplicationType.OpenAccount,
            Currency = CurrencyText,
            Comment = string.IsNullOrWhiteSpace(_comment) ? null : _comment.Trim()
        });
        return true;
    }
}
