using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка очереди оператора и содержимое карточки «Заявка №N» (п. 10.5 ТЗ): данные заявки,
/// состояние относительно текущего оператора и черновик комментария к решению.
/// </summary>
public sealed class QueueItemViewModel : ViewModelBase
{
    private const string Empty = "—";

    private string _decisionComment = string.Empty;
    private string? _commentError;

    /// <summary>Создаёт строку по заявке из applications.queue или applications.get.</summary>
    public QueueItemViewModel(ApplicationDto application, int currentOperatorId)
    {
        ArgumentNullException.ThrowIfNull(application);
        Application = application;
        IsNew = application.Status == ApplicationStatus.New;
        IsInReviewMine = application.Status == ApplicationStatus.InReview
                         && application.OperatorId == currentOperatorId;
        IsInReviewOther = application.Status == ApplicationStatus.InReview && !IsInReviewMine;
        IsFinal = application.Status is ApplicationStatus.Approved or ApplicationStatus.Rejected
            or ApplicationStatus.Cancelled;
        CanDecide = IsNew || IsInReviewMine;
        ObjectText = application.Type == ApplicationType.OpenAccount
            ? string.IsNullOrEmpty(application.Currency) ? Empty : $"Счёт в {application.Currency}"
            : application.Fee > 0m
                ? $"{TextOrEmpty(application.ServiceName)} · {MoneyConverter.Format(application.Fee, "BYN")}/мес"
                : TextOrEmpty(application.ServiceName);
    }

    /// <summary>Заявка целиком: из неё берутся статус для бейджа и остальные поля.</summary>
    public ApplicationDto Application { get; }

    /// <summary>Номер заявки.</summary>
    public int Id => Application.Id;

    /// <summary>Заголовок карточки: «Заявка №N».</summary>
    public string TitleText => $"Заявка №{Application.Id}";

    /// <summary>Идентификатор клиента (передаётся в clients.get для карточки клиента).</summary>
    public int ClientId => Application.ClientId;

    /// <summary>ФИО клиента.</summary>
    public string ClientName => Application.ClientName;

    /// <summary>Тип заявки по-русски: «Подключение сервиса» или «Открытие счёта».</summary>
    public string TypeText => EnumRuConverter.Translate(Application.Type);

    /// <summary>Объект заявки: название сервиса (с платой за месяц, если она есть) или «Счёт в {валюта}».</summary>
    public string ObjectText { get; }

    /// <summary>Дата и время подачи в локальном времени.</summary>
    public string SubmittedText => LocalDateConverter.Format(Application.CreatedAt);

    /// <summary>Статус заявки — для бейджа.</summary>
    public ApplicationStatus Status => Application.Status;

    /// <summary>Статус по-русски для бейджа.</summary>
    public string StatusText => EnumRuConverter.Translate(Application.Status);

    /// <summary>Комментарий клиента; пустая строка, если его нет.</summary>
    public string ClientCommentText => string.IsNullOrWhiteSpace(Application.ClientComment)
        ? Empty
        : Application.ClientComment;

    /// <summary>Оператор, взявший заявку в работу, или принявший решение: «Вы» для текущего.</summary>
    public string OperatorText => IsInReviewMine ? "Вы" : TextOrEmpty(Application.OperatorName);

    /// <summary>Комментарий оператора (решение или отказ); пустая строка, если его нет.</summary>
    public string OperatorCommentText => TextOrEmpty(Application.OperatorComment);

    /// <summary>Дата и время решения; пустая строка, пока решения нет.</summary>
    public string DecidedText => Application.DecidedAt is { } decidedAt
        ? $"Решение: {LocalDateConverter.Format(decidedAt)}"
        : string.Empty;

    /// <summary>Заявка новая — доступна кнопка «Взять в работу».</summary>
    public bool IsNew { get; }

    /// <summary>Заявка в работе у текущего оператора — можно одобрить или отклонить.</summary>
    public bool IsInReviewMine { get; }

    /// <summary>Заявка в работе у другого оператора — только чтение.</summary>
    public bool IsInReviewOther { get; }

    /// <summary>По заявке уже принято решение — только чтение.</summary>
    public bool IsFinal { get; }

    /// <summary>Решение возможно: заявка новая или в работе у текущего оператора.</summary>
    public bool CanDecide { get; }

    /// <summary>Заявка клиента с активным сервисом «Премиум-поддержка 24/7» (расширение S17).</summary>
    public bool IsPriority => Application.IsPriority;

    /// <summary>Подпись приоритета для карточки заявки.</summary>
    public string PriorityText => "Премиум-поддержка: заявка рассматривается первой";

    /// <summary>Текст «В работе у {ФИО}» для заявки другого оператора.</summary>
    public string InReviewOtherText => $"В работе у {TextOrEmpty(Application.OperatorName)}";

    /// <summary>Черновик комментария оператора к решению (≤ 300 символов).</summary>
    public string DecisionComment
    {
        get => _decisionComment;
        set => SetProperty(ref _decisionComment, value ?? string.Empty);
    }

    /// <summary>Ошибка под полем комментария (обязателен при отклонении).</summary>
    public string? CommentError
    {
        get => _commentError;
        set
        {
            if (SetProperty(ref _commentError, value))
            {
                OnPropertyChanged(nameof(HasCommentError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем комментария.</summary>
    public bool HasCommentError => !string.IsNullOrEmpty(_commentError);

    /// <summary>Очищает черновик комментария и его ошибку (вызывается при выборе другой заявки).</summary>
    public void ClearComment()
    {
        DecisionComment = string.Empty;
        CommentError = null;
    }

    private static string TextOrEmpty(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? Empty : text;
    }
}
