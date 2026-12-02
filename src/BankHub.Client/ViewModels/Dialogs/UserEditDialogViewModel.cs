using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог сотрудника (п. 10.6 и 10.7 ТЗ): создание сотрудника (логин, ФИО, роль, пароль)
/// или изменение ФИО и роли существующего. Логин после создания не меняется.
/// </summary>
public sealed class UserEditDialogViewModel : DialogViewModel
{
    private readonly UserDto? _user;
    private string _login = string.Empty;
    private string _fullName = string.Empty;
    private int _roleIndex;
    private string _password = string.Empty;
    private string? _loginError;
    private string? _fullNameError;
    private string? _passwordError;

    /// <summary>Создаёт диалог; null — новый сотрудник, иначе изменение переданного пользователя.</summary>
    public UserEditDialogViewModel(UserDto? user = null)
    {
        _user = user;
        if (user is null)
        {
            LoginCaption = "Логин";
            return;
        }

        _login = user.Login;
        _fullName = user.FullName;
        _roleIndex = user.Role == Role.Administrator ? 1 : 0;
        LoginCaption = "Логин (не меняется)";
    }

    /// <inheritdoc />
    public override string Title => _user is null ? "Новый сотрудник" : "Изменение сотрудника";

    /// <inheritdoc />
    public override string ConfirmText => _user is null ? "Создать" : "Сохранить";

    /// <summary>Создаётся новый сотрудник (иначе изменение существующего).</summary>
    public bool IsCreate => _user is null;

    /// <summary>Подпись поля логина: при изменении логин не редактируется.</summary>
    public string LoginCaption { get; }

    /// <summary>Сотрудник, которого изменяют; null при создании.</summary>
    public UserDto? User => _user;

    /// <summary>Созданный или изменённый пользователь — заполняется после успешного вызова.</summary>
    public UserDto? Result { get; private set; }

    /// <summary>Варианты роли: только сотрудники (п. 8.8 ТЗ).</summary>
    public IReadOnlyList<string> Roles { get; } = ["Оператор", "Администратор"];

    /// <summary>Логин нового сотрудника (при изменении показывается только для чтения).</summary>
    public string Login
    {
        get => _login;
        set => SetProperty(ref _login, value ?? string.Empty);
    }

    /// <summary>ФИО сотрудника.</summary>
    public string FullName
    {
        get => _fullName;
        set => SetProperty(ref _fullName, value ?? string.Empty);
    }

    /// <summary>Индекс роли в <see cref="Roles"/>: 0 — оператор, 1 — администратор.</summary>
    public int RoleIndex
    {
        get => _roleIndex;
        set => SetProperty(ref _roleIndex, value);
    }

    /// <summary>Пароль нового сотрудника (значение передаёт код формы из PasswordBox).</summary>
    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value ?? string.Empty);
    }

    /// <summary>Ошибка под полем логина.</summary>
    public string? LoginError
    {
        get => _loginError;
        private set
        {
            if (SetProperty(ref _loginError, value))
            {
                OnPropertyChanged(nameof(HasLoginError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем логина.</summary>
    public bool HasLoginError => !string.IsNullOrEmpty(_loginError);

    /// <summary>Ошибка под полем ФИО.</summary>
    public string? FullNameError
    {
        get => _fullNameError;
        private set
        {
            if (SetProperty(ref _fullNameError, value))
            {
                OnPropertyChanged(nameof(HasFullNameError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем ФИО.</summary>
    public bool HasFullNameError => !string.IsNullOrEmpty(_fullNameError);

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
    /// Проверяет поля теми же Validators, что сервер, и вызывает users.create или users.update.
    /// Ошибку сервера (CONFLICT «Логин уже занят») в плашку окна переводит DialogHostViewModel.
    /// </summary>
    public override async Task<bool> ConfirmAsync()
    {
        var role = RoleIndex == 1 ? Role.Administrator : Role.Operator;

        var loginError = IsCreate ? Validators.Login(_login.Trim()) : null;
        var fullNameError = Validators.FullName(_fullName);
        var passwordError = IsCreate ? Validators.Password(_password) : null;

        LoginError = loginError;
        FullNameError = fullNameError;
        PasswordError = passwordError;
        if (loginError is not null || fullNameError is not null || passwordError is not null)
        {
            return false;
        }

        Result = IsCreate
            ? await AppState.Api.UsersCreateAsync(new CreateUserRequest
            {
                Login = _login.Trim(),
                Password = _password,
                FullName = _fullName.Trim(),
                Role = role
            })
            : await AppState.Api.UsersUpdateAsync(new UpdateUserRequest
            {
                Id = _user!.Id,
                FullName = _fullName.Trim(),
                Role = role
            });
        return true;
    }
}
