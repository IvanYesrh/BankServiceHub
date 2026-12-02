using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог сброса пароля сотрудника или клиента (п. 10.6 и 10.7 ТЗ): новый пароль и вызов
/// users.resetPassword. После сброса сессии пользователя завершаются — вход нужен заново.
/// </summary>
public sealed class ResetPasswordDialogViewModel : DialogViewModel
{
    private readonly UserDto _user;
    private string _newPassword = string.Empty;
    private string? _passwordError;

    /// <summary>Создаёт диалог для выбранного пользователя.</summary>
    public ResetPasswordDialogViewModel(UserDto user)
    {
        ArgumentNullException.ThrowIfNull(user);
        _user = user;
        SubjectText = $"{user.FullName} ({user.Login})";
    }

    /// <inheritdoc />
    public override string Title => "Сброс пароля";

    /// <inheritdoc />
    public override string ConfirmText => "Сбросить";

    /// <summary>Кому сбрасывается пароль: ФИО и логин.</summary>
    public string SubjectText { get; }

    /// <summary>Новый пароль (значение передаёт код формы из PasswordBox).</summary>
    public string NewPassword
    {
        get => _newPassword;
        set => SetProperty(ref _newPassword, value ?? string.Empty);
    }

    /// <summary>Ошибка под полем пароля.</summary>
    public string? PasswordError
    {
        get => _passwordError;
        private set
        {
            if (SetProperty(ref _passwordError, value))
            {
                OnPropertyChanged(nameof(HasPasswordError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем пароля.</summary>
    public bool HasPasswordError => !string.IsNullOrEmpty(_passwordError);

    /// <summary>
    /// Проверяет пароль тем же Validators, что сервер, и вызывает users.resetPassword.
    /// Ошибку сервера в плашку окна переводит DialogHostViewModel.
    /// </summary>
    public override async Task<bool> ConfirmAsync()
    {
        if (Validators.Password(_newPassword) is { } error)
        {
            PasswordError = error;
            return false;
        }

        PasswordError = null;
        await AppState.Api.UsersResetPasswordAsync(new ResetPasswordRequest
        {
            Id = _user.Id,
            NewPassword = _newPassword
        });
        return true;
    }
}
