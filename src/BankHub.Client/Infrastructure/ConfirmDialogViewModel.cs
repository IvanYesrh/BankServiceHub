namespace BankHub.Client.Infrastructure;

/// <summary>Диалог подтверждения для DialogService.ConfirmAsync: заголовок, текст вопроса и основная кнопка.</summary>
internal sealed class ConfirmDialogViewModel : DialogViewModel
{
    private readonly string _title;
    private readonly string _confirmText;
    private readonly bool _isDanger;

    public ConfirmDialogViewModel(string title, string message, string confirmText, bool isDanger)
    {
        _title = title;
        _confirmText = confirmText;
        _isDanger = isDanger;
        Message = message;
    }

    /// <summary>Текст вопроса (показывается шаблоном из Templates.xaml).</summary>
    public string Message { get; }

    /// <inheritdoc />
    public override string Title => _title;

    /// <inheritdoc />
    public override string ConfirmText => _confirmText;

    /// <inheritdoc />
    public override bool IsDanger => _isDanger;

    /// <inheritdoc />
    public override Task<bool> ConfirmAsync()
    {
        return Task.FromResult(true);
    }
}
