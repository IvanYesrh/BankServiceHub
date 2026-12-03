using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Профиль» — эталон страницы (п. 10.4 ТЗ): личные данные, контакты клиента и смена пароля.
/// Блок контактов есть только у клиента: profile.get и profile.update доступны лишь роли Customer,
/// сотрудникам данные берутся из сеанса (AppState.CurrentUser).
/// Смена пароля вынесена во вторую часть partial (<c>ProfileViewModel.Password.cs</c>).
/// </summary>
public sealed partial class ProfileViewModel : PageViewModel
{
    private string _fullName = string.Empty;
    private string _login = string.Empty;
    private string _roleText = string.Empty;
    private string _passport = string.Empty;
    private string _birthDateText = string.Empty;
    private string _lastLoginText = string.Empty;
    private string _phone = string.Empty;
    private string _email = string.Empty;
    private string _address = string.Empty;
    private string _phoneError = string.Empty;
    private string _emailError = string.Empty;
    private string _addressError = string.Empty;
    private string _profileError = string.Empty;
    private ClientStatus _verification = ClientStatus.Verified;

    /// <summary>Создаёт страницу и заполняет данные из сеанса.</summary>
    public ProfileViewModel()
    {
        SaveCommand = new AsyncRelayCommand(_ => SaveAsync());
        ChangePasswordCommand = new AsyncRelayCommand(_ => ChangePasswordAsync());
        LoadUser();
    }

    /// <summary>Заголовок страницы в шапке окна.</summary>
    public override string Title => "Профиль";

    /// <summary>Кнопка «Сохранить» в блоке контактов.</summary>
    public ICommand SaveCommand { get; }

    /// <summary>Клиент ли текущий пользователь (у сотрудников блока контактов нет).</summary>
    public bool IsCustomer => AppState.CurrentUser?.Role == Role.Customer;

    /// <summary>ФИО (только чтение).</summary>
    public string FullName
    {
        get => _fullName;
        private set => SetProperty(ref _fullName, value);
    }

    /// <summary>Логин (только чтение).</summary>
    public string Login
    {
        get => _login;
        private set => SetProperty(ref _login, value);
    }

    /// <summary>Роль по-русски (только чтение).</summary>
    public string RoleText
    {
        get => _roleText;
        private set => SetProperty(ref _roleText, value);
    }

    /// <summary>Паспорт клиента (только чтение).</summary>
    public string Passport
    {
        get => _passport;
        private set => SetProperty(ref _passport, value);
    }

    /// <summary>Дата рождения клиента (только чтение).</summary>
    public string BirthDateText
    {
        get => _birthDateText;
        private set => SetProperty(ref _birthDateText, value);
    }

    /// <summary>Статус проверки клиента банком (S16g) — для бейджа «Проверен»/«На проверке».</summary>
    public ClientStatus Verification
    {
        get => _verification;
        private set => SetProperty(ref _verification, value);
    }

    /// <summary>Проверка данных ещё не завершена: денежные операции недоступны.</summary>
    public bool IsPending => _verification == ClientStatus.Pending;

    /// <summary>Пояснение к незавершённой проверке (пусто, когда клиент проверен).</summary>
    public string PendingHintText => IsPending
        ? "Проверка данных не завершена: переводы и операции по счетам станут доступны после проверки сотрудником банка."
        : string.Empty;

    /// <summary>Дата последнего входа (время создания текущего сеанса).</summary>
    public string LastLoginText
    {
        get => _lastLoginText;
        private set => SetProperty(ref _lastLoginText, value);
    }

    /// <summary>Сервер, к которому подключён клиент: host:port.</summary>
    public string ServerText => $"{AppState.Host}:{AppState.Port}";

    /// <summary>Телефон (редактируется клиентом).</summary>
    public string Phone
    {
        get => _phone;
        set
        {
            if (SetProperty(ref _phone, value ?? string.Empty) && _phoneError.Length > 0)
            {
                SetError(ref _phoneError, Validators.Phone(_phone.Trim()), nameof(PhoneError));
            }
        }
    }

    /// <summary>Email (редактируется клиентом).</summary>
    public string Email
    {
        get => _email;
        set
        {
            if (SetProperty(ref _email, value ?? string.Empty) && _emailError.Length > 0)
            {
                SetError(ref _emailError, Validators.Email(_email.Trim()), nameof(EmailError));
            }
        }
    }

    /// <summary>Адрес (необязательно, редактируется клиентом).</summary>
    public string Address
    {
        get => _address;
        set
        {
            if (SetProperty(ref _address, value ?? string.Empty) && _addressError.Length > 0)
            {
                SetError(ref _addressError, Validators.Address(_address.Trim()), nameof(AddressError));
            }
        }
    }

    /// <summary>Ошибка телефона.</summary>
    public string PhoneError => _phoneError;

    /// <summary>Ошибка email.</summary>
    public string EmailError => _emailError;

    /// <summary>Ошибка адреса.</summary>
    public string AddressError => _addressError;

    /// <summary>Общая ошибка блока контактов (сервер, сеть).</summary>
    public string ProfileError
    {
        get => _profileError;
        private set => SetProperty(ref _profileError, value);
    }

    /// <summary>Есть ли ошибка телефона.</summary>
    public bool HasPhoneError => _phoneError.Length > 0;

    /// <summary>Есть ли ошибка email.</summary>
    public bool HasEmailError => _emailError.Length > 0;

    /// <summary>Есть ли ошибка адреса.</summary>
    public bool HasAddressError => _addressError.Length > 0;

    /// <summary>
    /// Обновляет данные страницы: сведения из сеанса, у клиента — контакты с сервера (profile.get).
    /// Вызывается при каждом открытии страницы.
    /// </summary>
    public override async Task LoadAsync()
    {
        ProfileError = string.Empty;
        LoadUser();

        if (!IsCustomer)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var client = await AppState.Api.ProfileGetAsync();
            FillContacts(client);
        }
        catch (ApiException ex)
        {
            ProfileError = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Сведения о пользователе есть в сеансе: у сотрудников других данных профиля нет
    private void LoadUser()
    {
        var user = AppState.CurrentUser;
        FullName = user?.FullName ?? string.Empty;
        Login = user?.Login ?? string.Empty;
        RoleText = EnumRuConverter.Translate(user?.Role);
        LastLoginText = user?.LastLoginAt is { } lastLogin ? LocalDateConverter.Format(lastLogin) : "—";
    }

    private void FillContacts(ClientDto client)
    {
        Passport = client.Passport;
        Verification = client.Verification;
        BirthDateText = LocalDateConverter.Format(client.BirthDate, dateOnly: true);
        Phone = client.Phone;
        Email = client.Email;
        Address = client.Address ?? string.Empty;

        OnPropertyChanged(nameof(IsPending));
        OnPropertyChanged(nameof(PendingHintText));

        SetError(ref _phoneError, null, nameof(PhoneError));
        SetError(ref _emailError, null, nameof(EmailError));
        SetError(ref _addressError, null, nameof(AddressError));
        ProfileError = string.Empty;
    }

    private async Task SaveAsync()
    {
        ProfileError = string.Empty;
        if (!ValidateContacts())
        {
            return;
        }

        IsBusy = true;
        try
        {
            var client = await AppState.Api.ProfileUpdateAsync(new UpdateProfileRequest
            {
                Phone = _phone.Trim(),
                Email = _email.Trim(),
                Address = string.IsNullOrWhiteSpace(_address) ? null : _address.Trim()
            });

            FillContacts(client);
            ToastService.Instance.Success("Данные сохранены");
        }
        catch (ApiException ex) when (ex.Code == ErrorCodes.Conflict)
        {
            // «Телефон уже используется» — показываем под полем телефона
            SetError(ref _phoneError, ex.Message, nameof(PhoneError));
        }
        catch (ApiException ex)
        {
            ProfileError = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool ValidateContacts()
    {
        SetError(ref _phoneError, Validators.Phone(_phone.Trim()), nameof(PhoneError));
        SetError(ref _emailError, Validators.Email(_email.Trim()), nameof(EmailError));
        SetError(ref _addressError, Validators.Address(_address.Trim()), nameof(AddressError));

        return !(HasPhoneError || HasEmailError || HasAddressError);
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
