using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Карточка «Смена пароля» страницы «Профиль» (вторая часть partial, п. 11.1 ТЗ):
/// поля паролей, проверка через Validators и вызов auth.changePassword.
/// </summary>
public sealed partial class ProfileViewModel
{
    private string _oldPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _oldPasswordError = string.Empty;
    private string _newPasswordError = string.Empty;
    private string _confirmPasswordError = string.Empty;
    private string _passwordError = string.Empty;

    /// <summary>Просит форму очистить поля паролей после успешной смены (PasswordBox не привязывается).</summary>
    public event Action? PasswordsCleared;

    /// <summary>Кнопка «Сменить пароль».</summary>
    public ICommand ChangePasswordCommand { get; }

    /// <summary>Текущий пароль; передаётся из PasswordBox кодом формы.</summary>
    public string OldPassword
    {
        get => _oldPassword;
        set
        {
            if (SetProperty(ref _oldPassword, value ?? string.Empty) && _oldPasswordError.Length > 0)
            {
                SetError(ref _oldPasswordError,
                    _oldPassword.Length == 0 ? "Введите текущий пароль" : null,
                    nameof(OldPasswordError));
            }
        }
    }

    /// <summary>Новый пароль; передаётся из PasswordBox кодом формы.</summary>
    public string NewPassword
    {
        get => _newPassword;
        set
        {
            if (!SetProperty(ref _newPassword, value ?? string.Empty))
            {
                return;
            }

            if (_newPasswordError.Length > 0)
            {
                SetError(ref _newPasswordError, Validators.Password(_newPassword), nameof(NewPasswordError));
            }

            if (_confirmPassword.Length > 0 || _confirmPasswordError.Length > 0)
            {
                SetError(ref _confirmPasswordError, MismatchError(), nameof(ConfirmPasswordError));
            }
        }
    }

    /// <summary>Повтор нового пароля; передаётся из PasswordBox кодом формы.</summary>
    public string ConfirmPassword
    {
        get => _confirmPassword;
        set
        {
            if (SetProperty(ref _confirmPassword, value ?? string.Empty) && _confirmPasswordError.Length > 0)
            {
                SetError(ref _confirmPasswordError, MismatchError(), nameof(ConfirmPasswordError));
            }
        }
    }

    /// <summary>Ошибка текущего пароля.</summary>
    public string OldPasswordError => _oldPasswordError;

    /// <summary>Ошибка нового пароля.</summary>
    public string NewPasswordError => _newPasswordError;

    /// <summary>Ошибка повтора нового пароля.</summary>
    public string ConfirmPasswordError => _confirmPasswordError;

    /// <summary>Ошибка смены пароля (сервер, сеть).</summary>
    public string PasswordError
    {
        get => _passwordError;
        private set => SetProperty(ref _passwordError, value);
    }

    /// <summary>Есть ли ошибка текущего пароля.</summary>
    public bool HasOldPasswordError => _oldPasswordError.Length > 0;

    /// <summary>Есть ли ошибка нового пароля.</summary>
    public bool HasNewPasswordError => _newPasswordError.Length > 0;

    /// <summary>Есть ли ошибка повтора пароля.</summary>
    public bool HasConfirmPasswordError => _confirmPasswordError.Length > 0;

    private async Task ChangePasswordAsync()
    {
        PasswordError = string.Empty;
        if (!ValidatePasswords())
        {
            return;
        }

        IsBusy = true;
        try
        {
            await AppState.Api.AuthChangePasswordAsync(new ChangePasswordRequest
            {
                OldPassword = _oldPassword,
                NewPassword = _newPassword
            });

            OldPassword = string.Empty;
            NewPassword = string.Empty;
            ConfirmPassword = string.Empty;
            PasswordsCleared?.Invoke();
            ToastService.Instance.Success("Пароль изменён");
        }
        catch (ApiException ex) when (ex.Code == ErrorCodes.InvalidCredentials)
        {
            SetError(ref _oldPasswordError, ex.Message, nameof(OldPasswordError));
        }
        catch (ApiException ex)
        {
            PasswordError = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool ValidatePasswords()
    {
        SetError(ref _oldPasswordError, _oldPassword.Length == 0 ? "Введите текущий пароль" : null, nameof(OldPasswordError));
        SetError(ref _newPasswordError, Validators.Password(_newPassword), nameof(NewPasswordError));
        SetError(ref _confirmPasswordError, MismatchError(), nameof(ConfirmPasswordError));

        return !(HasOldPasswordError || HasNewPasswordError || HasConfirmPasswordError);
    }

    private string? MismatchError()
    {
        return string.Equals(_newPassword, _confirmPassword, StringComparison.Ordinal) ? null : "Пароли не совпадают";
    }
}
