using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог подключения сервиса (п. 10.4 и 10.7 ТЗ): название и плата выбранного сервиса,
/// необязательный комментарий до 300 символов и подача заявки через applications.create.
/// </summary>
public sealed class ConnectServiceDialogViewModel : DialogViewModel
{
    private readonly ServiceDto _service;
    private string _comment = string.Empty;
    private string? _commentError;

    /// <summary>Создаёт диалог для выбранного сервиса.</summary>
    public ConnectServiceDialogViewModel(ServiceDto service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
        FeeText = service.MonthlyFee <= 0m
            ? "Бесплатно"
            : $"{MoneyConverter.Format(service.MonthlyFee, "BYN")} / мес";
    }

    /// <inheritdoc />
    public override string Title => "Подключение сервиса";

    /// <inheritdoc />
    public override string ConfirmText => "Подать заявку";

    /// <summary>Название выбранного сервиса.</summary>
    public string ServiceName => _service.Name;

    /// <summary>Плата за сервис: «Бесплатно» или «2,50 BYN / мес».</summary>
    public string FeeText { get; }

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
    /// Проверяет комментарий и подаёт заявку (п. 8.4 ТЗ). Ошибка сервера уходит в плашку окна
    /// через <see cref="DialogViewModel.ServerError"/> в DialogHostViewModel.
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
            Type = ApplicationType.ConnectService,
            ServiceId = _service.Id,
            Comment = string.IsNullOrWhiteSpace(_comment) ? null : _comment.Trim()
        });
        return true;
    }
}
