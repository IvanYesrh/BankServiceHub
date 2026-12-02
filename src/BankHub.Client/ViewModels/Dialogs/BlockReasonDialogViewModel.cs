using BankHub.Client.Infrastructure;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог блокировки и разблокировки (п. 10.5 и 10.6 ТЗ): причина обязательна (не менее 5 символов)
/// только при блокировке. Действие выполняет вызывающая страница — она передаёт его делегатом,
/// потому что блокироваться могут и клиент (clients.setBlocked), и пользователь (users.setBlocked).
/// </summary>
public sealed class BlockReasonDialogViewModel : DialogViewModel
{
    private readonly string _title;
    private readonly bool _isBlocking;
    private readonly Func<string?, Task> _applyAsync;
    private string _reason = string.Empty;
    private string? _reasonError;

    /// <summary>Создаёт диалог: title — заголовок окна, subject — кого блокируют, applyAsync — действие.</summary>
    public BlockReasonDialogViewModel(string title, string subject, bool isBlocking, Func<string?, Task> applyAsync)
    {
        ArgumentNullException.ThrowIfNull(applyAsync);
        _title = title ?? string.Empty;
        _isBlocking = isBlocking;
        _applyAsync = applyAsync;
        SubjectText = subject ?? string.Empty;
        HintText = isBlocking
            ? "Причина блокировки: не менее 5 символов"
            : "Причина разблокировки: необязательно";
    }

    /// <inheritdoc />
    public override string Title => _title;

    /// <inheritdoc />
    public override string ConfirmText => _isBlocking ? "Заблокировать" : "Разблокировать";

    /// <inheritdoc />
    public override bool IsDanger => _isBlocking;

    /// <summary>Надпись о том, кого касается действие (ФИО и логин).</summary>
    public string SubjectText { get; }

    /// <summary>Подсказка под полем причины.</summary>
    public string HintText { get; }

    /// <summary>Причина блокировки (обязательна при блокировке, иначе необязательна).</summary>
    public string Reason
    {
        get => _reason;
        set => SetProperty(ref _reason, value ?? string.Empty);
    }

    /// <summary>Ошибка под полем причины.</summary>
    public string? ReasonError
    {
        get => _reasonError;
        private set
        {
            if (SetProperty(ref _reasonError, value))
            {
                OnPropertyChanged(nameof(HasReasonError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем причины.</summary>
    public bool HasReasonError => !string.IsNullOrEmpty(_reasonError);

    /// <summary>
    /// Проверяет причину (при блокировке — по Validators.Reason, как сервер) и выполняет действие
    /// страницы. Ошибку сервера в плашку окна переводит DialogHostViewModel.
    /// </summary>
    public override async Task<bool> ConfirmAsync()
    {
        var reason = string.IsNullOrWhiteSpace(_reason) ? null : _reason.Trim();
        if (_isBlocking && Validators.Reason(reason) is { } error)
        {
            ReasonError = error;
            return false;
        }

        ReasonError = null;
        await _applyAsync(reason);
        return true;
    }
}
