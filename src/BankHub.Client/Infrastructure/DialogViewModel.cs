namespace BankHub.Client.Infrastructure;

/// <summary>Базовый класс диалогов: тексты кнопок, серверная ошибка и подтверждение. Кнопки рисует DialogWindow.</summary>
public abstract class DialogViewModel : ViewModelBase
{
    private string? _serverError;

    /// <summary>Заголовок окна диалога.</summary>
    public abstract string Title { get; }

    /// <summary>Текст основной кнопки.</summary>
    public virtual string ConfirmText => "Сохранить";

    /// <summary>Текст кнопки отмены.</summary>
    public virtual string CancelText => "Отмена";

    /// <summary>Опасное действие: основная кнопка рисуется как DangerButton.</summary>
    public virtual bool IsDanger => false;

    /// <summary>Ошибка сервера для красной плашки в окне диалога (null или пусто — плашки нет).</summary>
    public string? ServerError
    {
        get => _serverError;
        set => SetProperty(ref _serverError, value);
    }

    /// <summary>Выполняет действие диалога; true — закрыть окно, false — оставить (ошибка валидации или сервера).</summary>
    public abstract Task<bool> ConfirmAsync();
}
