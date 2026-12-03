using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Auth;

/// <summary>
/// Форма регистрации клиента. Поля проверяются при потере фокуса (через установку значения) и при отправке;
/// ошибки лежат в свойствах XxxError (пустая строка — ошибки нет), признаки HasXxxError подсвечивают границу поля.
/// </summary>
public sealed class RegisterViewModel : ViewModelBase
{
    private readonly Action<string?> _returnToLogin;
    private string _login = string.Empty;
    private string _fullName = string.Empty;
    private DateTime? _birthDate;
    private string _passport = string.Empty;
    private string _phone = string.Empty;
    private string _email = string.Empty;
    private string _address = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _loginError = string.Empty;
    private string _fullNameError = string.Empty;
    private string _birthDateError = string.Empty;
    private string _passportError = string.Empty;
    private string _phoneError = string.Empty;
    private string _emailError = string.Empty;
    private string _addressError = string.Empty;
    private string _passwordError = string.Empty;
    private string _confirmPasswordError = string.Empty;
    private string _formError = string.Empty;

    /// <summary>
    /// Создаёт модель формы. returnToLogin вызывается при возврате ко входу:
    /// с логином нового пользователя после успешной регистрации или с null по кнопке «Назад ко входу».
    /// </summary>
    public RegisterViewModel(Action<string?> returnToLogin)
    {
        ArgumentNullException.ThrowIfNull(returnToLogin);
        _returnToLogin = returnToLogin;
        RegisterCommand = new AsyncRelayCommand(_ => RegisterAsync());
        BackCommand = new RelayCommand(_ => _returnToLogin(null));
    }

    /// <summary>Кнопка «Зарегистрироваться».</summary>
    public ICommand RegisterCommand { get; }

    /// <summary>Кнопка «Назад ко входу».</summary>
    public ICommand BackCommand { get; }

    /// <summary>Последняя допустимая дата рождения для календаря (сегодня; возраст проверяет Validators).</summary>
    public DateTime MaxBirthDate => DateTime.Today;

    /// <summary>Месяц, с которого открывается календарь, пока дата не выбрана.</summary>
    public DateTime CalendarStartDate => DateTime.Today.AddYears(-30);

    /// <summary>Логин.</summary>
    public string Login
    {
        get => _login;
        set
        {
            if (SetProperty(ref _login, value ?? string.Empty))
            {
                ValidateLogin();
            }
        }
    }

    /// <summary>ФИО полностью.</summary>
    public string FullName
    {
        get => _fullName;
        set
        {
            if (SetProperty(ref _fullName, value ?? string.Empty))
            {
                ValidateFullName();
            }
        }
    }

    /// <summary>Дата рождения.</summary>
    public DateTime? BirthDate
    {
        get => _birthDate;
        set
        {
            if (SetProperty(ref _birthDate, value))
            {
                ValidateBirthDate();
            }
        }
    }

    /// <summary>Паспорт (регистр букв поле ввода приводит к верхнему само).</summary>
    public string Passport
    {
        get => _passport;
        set
        {
            if (SetProperty(ref _passport, value ?? string.Empty))
            {
                ValidatePassport();
            }
        }
    }

    /// <summary>Телефон в формате +375XXXXXXXXX.</summary>
    public string Phone
    {
        get => _phone;
        set
        {
            if (SetProperty(ref _phone, value ?? string.Empty))
            {
                ValidatePhone();
            }
        }
    }

    /// <summary>Email.</summary>
    public string Email
    {
        get => _email;
        set
        {
            if (SetProperty(ref _email, value ?? string.Empty))
            {
                ValidateEmail();
            }
        }
    }

    /// <summary>Адрес (необязательно).</summary>
    public string Address
    {
        get => _address;
        set
        {
            if (SetProperty(ref _address, value ?? string.Empty))
            {
                ValidateAddress();
            }
        }
    }

    /// <summary>Пароль; передаётся из PasswordBox кодом формы. Пока ошибки нет, при вводе не проверяется.</summary>
    public string Password
    {
        get => _password;
        set
        {
            if (!SetProperty(ref _password, value ?? string.Empty))
            {
                return;
            }

            if (_passwordError.Length > 0)
            {
                ValidatePassword();
            }

            if (_confirmPassword.Length > 0 || _confirmPasswordError.Length > 0)
            {
                ValidateConfirmPassword();
            }
        }
    }

    /// <summary>Повтор пароля; передаётся из PasswordBox кодом формы.</summary>
    public string ConfirmPassword
    {
        get => _confirmPassword;
        set
        {
            if (SetProperty(ref _confirmPassword, value ?? string.Empty) && _confirmPasswordError.Length > 0)
            {
                ValidateConfirmPassword();
            }
        }
    }

    /// <summary>Ошибка логина.</summary>
    public string LoginError => _loginError;

    /// <summary>Ошибка ФИО.</summary>
    public string FullNameError => _fullNameError;

    /// <summary>Ошибка даты рождения.</summary>
    public string BirthDateError => _birthDateError;

    /// <summary>Ошибка паспорта.</summary>
    public string PassportError => _passportError;

    /// <summary>Ошибка телефона.</summary>
    public string PhoneError => _phoneError;

    /// <summary>Ошибка email.</summary>
    public string EmailError => _emailError;

    /// <summary>Ошибка адреса.</summary>
    public string AddressError => _addressError;

    /// <summary>Ошибка пароля.</summary>
    public string PasswordError => _passwordError;

    /// <summary>Ошибка повтора пароля.</summary>
    public string ConfirmPasswordError => _confirmPasswordError;

    /// <summary>Общая ошибка формы (сервер, сеть); пустая строка — ошибки нет.</summary>
    public string FormError
    {
        get => _formError;
        private set => SetProperty(ref _formError, value);
    }

    /// <summary>Есть ли ошибка логина.</summary>
    public bool HasLoginError => _loginError.Length > 0;

    /// <summary>Есть ли ошибка ФИО.</summary>
    public bool HasFullNameError => _fullNameError.Length > 0;

    /// <summary>Есть ли ошибка даты рождения.</summary>
    public bool HasBirthDateError => _birthDateError.Length > 0;

    /// <summary>Есть ли ошибка паспорта.</summary>
    public bool HasPassportError => _passportError.Length > 0;

    /// <summary>Есть ли ошибка телефона.</summary>
    public bool HasPhoneError => _phoneError.Length > 0;

    /// <summary>Есть ли ошибка email.</summary>
    public bool HasEmailError => _emailError.Length > 0;

    /// <summary>Есть ли ошибка адреса.</summary>
    public bool HasAddressError => _addressError.Length > 0;

    /// <summary>Есть ли ошибка пароля.</summary>
    public bool HasPasswordError => _passwordError.Length > 0;

    /// <summary>Есть ли ошибка повтора пароля.</summary>
    public bool HasConfirmPasswordError => _confirmPasswordError.Length > 0;

    /// <summary>Проверяет пароль и его повтор (вызывается формой при потере фокуса полем пароля).</summary>
    public void ValidatePasswords()
    {
        ValidatePassword();
        if (_confirmPassword.Length > 0 || _confirmPasswordError.Length > 0)
        {
            ValidateConfirmPassword();
        }
    }

    private async Task RegisterAsync()
    {
        FormError = string.Empty;
        if (!ValidateAll())
        {
            return;
        }

        IsBusy = true;
        try
        {
            // Регистрация анонимная, но соединение с сервером нужно; вход переиспользует его
            if (!AppState.Network.IsConnected)
            {
                await AppState.Network.ConnectAsync(AppState.Host, AppState.Port);
            }

            var request = new RegisterRequest
            {
                Login = _login.Trim(),
                Password = _password,
                FullName = _fullName.Trim(),
                BirthDate = (_birthDate ?? default).Date,
                Passport = _passport.Trim(),
                Phone = _phone.Trim(),
                Email = _email.Trim(),
                Address = string.IsNullOrWhiteSpace(_address) ? null : _address.Trim()
            };
            var user = await AppState.Api.AuthRegisterAsync(request);
            ToastService.Instance.Success(
                "Регистрация завершена. Войдите в систему",
                "Переводы откроются после проверки данных сотрудником банка.");
            _returnToLogin(user.Login);
        }
        catch (ApiException ex)
        {
            ShowServerError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Конфликты уникальности (п. 8.2) показываются под своим полем, остальное — общей ошибкой формы
    private void ShowServerError(ApiException ex)
    {
        if (ex.Code == ErrorCodes.Conflict)
        {
            if (ex.Message.Contains("паспорт", StringComparison.CurrentCultureIgnoreCase))
            {
                SetError(ref _passportError, ex.Message, nameof(PassportError));
                return;
            }

            if (ex.Message.Contains("телефон", StringComparison.CurrentCultureIgnoreCase))
            {
                SetError(ref _phoneError, ex.Message, nameof(PhoneError));
                return;
            }

            if (ex.Message.Contains("логин", StringComparison.CurrentCultureIgnoreCase))
            {
                SetError(ref _loginError, ex.Message, nameof(LoginError));
                return;
            }
        }

        FormError = ex.Message;
    }

    private bool ValidateAll()
    {
        ValidateLogin();
        ValidateFullName();
        ValidateBirthDate();
        ValidatePassport();
        ValidatePhone();
        ValidateEmail();
        ValidateAddress();
        ValidatePassword();
        ValidateConfirmPassword();

        return !(HasLoginError || HasFullNameError || HasBirthDateError || HasPassportError || HasPhoneError
                 || HasEmailError || HasAddressError || HasPasswordError || HasConfirmPasswordError);
    }

    private void ValidateLogin()
    {
        SetError(ref _loginError, Validators.Login(_login.Trim()), nameof(LoginError));
    }

    private void ValidateFullName()
    {
        SetError(ref _fullNameError, Validators.FullName(_fullName), nameof(FullNameError));
    }

    private void ValidateBirthDate()
    {
        SetError(ref _birthDateError, Validators.BirthDate(_birthDate ?? default), nameof(BirthDateError));
    }

    private void ValidatePassport()
    {
        SetError(ref _passportError, Validators.Passport(_passport.Trim()), nameof(PassportError));
    }

    private void ValidatePhone()
    {
        SetError(ref _phoneError, Validators.Phone(_phone.Trim()), nameof(PhoneError));
    }

    private void ValidateEmail()
    {
        SetError(ref _emailError, Validators.Email(_email.Trim()), nameof(EmailError));
    }

    private void ValidateAddress()
    {
        SetError(ref _addressError, Validators.Address(_address.Trim()), nameof(AddressError));
    }

    private void ValidatePassword()
    {
        SetError(ref _passwordError, Validators.Password(_password), nameof(PasswordError));
    }

    private void ValidateConfirmPassword()
    {
        var error = string.Equals(_password, _confirmPassword, StringComparison.Ordinal)
            ? null
            : "Пароли не совпадают";
        SetError(ref _confirmPasswordError, error, nameof(ConfirmPasswordError));
    }

    // Меняет текст ошибки и сообщает об изменении и самого текста, и признака HasXxxError
    private void SetError(ref string field, string? error, string name)
    {
        if (SetProperty(ref field, error ?? string.Empty, name))
        {
            OnPropertyChanged("Has" + name);
        }
    }
}
