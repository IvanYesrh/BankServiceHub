using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка списка «Мои заявки» (п. 10.4 ТЗ): номер, тип, объект заявки, дата подачи, статус
/// и комментарий оператора. Используется страницей «Мои заявки».
/// </summary>
public sealed class ApplicationRowViewModel
{
    /// <summary>Создаёт строку по заявке из applications.my или applications.get.</summary>
    public ApplicationRowViewModel(ApplicationDto application)
    {
        ArgumentNullException.ThrowIfNull(application);
        Application = application;
        ObjectText = application.Type == ApplicationType.OpenAccount
            ? $"Счёт в {application.Currency}"
            : application.ServiceName ?? "—";
    }

    /// <summary>Заявка целиком: из неё берутся статус для бейджа и остальные поля.</summary>
    public ApplicationDto Application { get; }

    /// <summary>Номер заявки.</summary>
    public int Id => Application.Id;

    /// <summary>Тип заявки по-русски: «Подключение сервиса» или «Открытие счёта».</summary>
    public string TypeText => EnumRuConverter.Translate(Application.Type);

    /// <summary>Объект заявки: название сервиса или «Счёт в {валюта}» (п. 10.4 ТЗ).</summary>
    public string ObjectText { get; }

    /// <summary>Дата и время подачи в локальном времени.</summary>
    public string SubmittedText => LocalDateConverter.Format(Application.CreatedAt);

    /// <summary>Статус по-русски для бейджа.</summary>
    public string StatusText => EnumRuConverter.Translate(Application.Status);

    /// <summary>Комментарий оператора; пустая строка, если решения ещё нет.</summary>
    public string OperatorCommentText => Application.OperatorComment ?? string.Empty;

    /// <summary>Заявку можно отозвать: она ещё не взята в работу (расширение S17).</summary>
    public bool CanCancel => Application.Status == ApplicationStatus.New;

    /// <summary>У клиента активен сервис «Премиум-поддержка 24/7»: заявка рассматривается в приоритетном порядке.</summary>
    public bool IsPriority => Application.IsPriority;
}
