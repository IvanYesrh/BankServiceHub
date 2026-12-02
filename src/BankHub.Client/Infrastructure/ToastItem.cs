namespace BankHub.Client.Infrastructure;

/// <summary>Вид тоста: определяет цвет левой полосы.</summary>
internal enum ToastKind
{
    Success,
    Info,
    Warning,
    Error
}

/// <summary>Данные одного тоста для ToastWindow (DataContext).</summary>
internal sealed class ToastItem
{
    public ToastItem(ToastKind kind, string title, string message)
    {
        Kind = kind;
        Title = title;
        Message = message;
    }

    public ToastKind Kind { get; }

    public string Title { get; }

    public string Message { get; }
}
