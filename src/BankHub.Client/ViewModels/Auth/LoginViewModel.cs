using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Auth;

/// <summary>
/// Модель окна входа: вход, проверка и сохранение настроек подключения, переключение на форму регистрации.
/// Данные подключения читаются и пишутся в client.settings.json рядом с исполняемым файлом.
/// </summary>
public sealed class LoginViewModel : ViewModelBase
{
    private const string SettingsFileName = "client.settings.json";
    private const string DefaultHost = "127.0.0.1";

    // Чтение настроек регистронезависимое; файл пишется с отступами, чтобы его можно было править вручную
    private static readonly JsonSerializerOptions SettingsJson = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private string _login = string.Empty;
    private string _password = string.Empty;
    private string _host = DefaultHost;
    private string _port = Constants.DefaultPort.ToString(CultureInfo.InvariantCulture);
    private string _formError = string.Empty;
    private string _notice = string.Empty;
    private bool _isSettingsOpen;
    private bool _isRegistering;
    private bool _isLoggedIn;
    private string _loggedInFullName = string.Empty;
    private RegisterViewModel? _register;

    /// <summary>
    /// Создаёт модель, читает client.settings.json и применяет адрес с портом к AppState.
    /// Ошибки чтения файла игнорируются: используются настройки по умолчанию.
    /// </summary>
    public LoginViewModel()
    {
        var settings = LoadSettings();
        _host = settings.Host;
        _port = settings.Port.ToString(CultureInfo.InvariantCulture);
        AppState.Host = settings.Host;
        AppState.Port = settings.Port;

        LoginCommand = new AsyncRelayCommand(_ => LoginAsync());
        ShowRegisterCommand = new RelayCommand(_ => ShowRegister());
        LogoutCommand = new RelayCommand(_ => Logout());
        ToggleSettingsCommand = new RelayCommand(_ => IsSettingsOpen = !IsSettingsOpen);
        TestConnectionCommand = new AsyncRelayCommand(_ => TestConnectionAsync());
        SaveSettingsCommand = new RelayCommand(_ => SaveSettings());
    }

    /// <summary>Возникает после успешного входа; главное окно открывает App (начиная с S8d).</summary>
    public event Action? LoggedIn;

    /// <summary>Кнопка «Войти».</summary>
    public ICommand LoginCommand { get; }

    /// <summary>Ссылка «Нет аккаунта? Зарегистрироваться».</summary>
    public ICommand ShowRegisterCommand { get; }

    /// <summary>Кнопка «Выйти» на панели успешного входа.</summary>
    public ICommand LogoutCommand { get; }

    /// <summary>Раскрытие и сворачивание блока «Настройки подключения».</summary>
    public ICommand ToggleSettingsCommand { get; }

    /// <summary>Кнопка «Проверить соединение»: подключается и шлёт sys.ping.</summary>
    public ICommand TestConnectionCommand { get; }

    /// <summary>Кнопка «Сохранить»: пишет client.settings.json.</summary>
    public ICommand SaveSettingsCommand { get; }

    /// <summary>Логин.</summary>
    public string Login
    {
        get => _login;
        set
        {
            if (SetProperty(ref _login, value ?? string.Empty) && _formError.Length > 0)
            {
                FormError = string.Empty;
            }
        }
    }

    /// <summary>Пароль; передаётся из PasswordBox кодом формы.</summary>
    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value ?? string.Empty) && _formError.Length > 0)
            {
                FormError = string.Empty;
            }
        }
    }

    /// <summary>Адрес сервера (IP или DNS-имя).</summary>
    public string Host
    {
        get => _host;
        set => SetProperty(ref _host, value ?? string.Empty);
    }

    /// <summary>Порт сервера (строка, чтобы поле ввода могло содержать любой текст).</summary>
    public string Port
    {
        get => _port;
        set => SetProperty(ref _port, value ?? string.Empty);
    }

    /// <summary>Ошибка входа или настроек подключения (показывается под формой); пустая строка — ошибки нет.</summary>
    public string FormError
    {
        get => _formError;
        private set => SetProperty(ref _formError, value);
    }

    /// <summary>Причина завершения сессии сервером (жёлтая плашка); пустая строка — плашки нет.</summary>
    public string Notice
    {
        get => _notice;
        private set
        {
            if (SetProperty(ref _notice, value))
            {
                OnPropertyChanged(nameof(HasNotice));
            }
        }
    }

    /// <summary>Есть ли причина завершения сессии для показа.</summary>
    public bool HasNotice => _notice.Length > 0;

    /// <summary>Раскрыт ли блок «Настройки подключения».</summary>
    public bool IsSettingsOpen
    {
        get => _isSettingsOpen;
        private set => SetProperty(ref _isSettingsOpen, value);
    }

    /// <summary>Показана ли форма регистрации вместо формы входа.</summary>
    public bool IsRegistering
    {
        get => _isRegistering;
        private set
        {
            if (_isRegistering == value)
            {
                return;
            }

            _isRegistering = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsLoginFormVisible));
        }
    }

    /// <summary>Выполнен ли вход (до появления главного окна показывается панель успешного входа).</summary>
    public bool IsLoggedIn
    {
        get => _isLoggedIn;
        private set
        {
            if (_isLoggedIn == value)
            {
                return;
            }

            _isLoggedIn = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsLoginFormVisible));
        }
    }

    /// <summary>Видна ли форма входа (ни регистрация, ни успешный вход не показаны).</summary>
    public bool IsLoginFormVisible => !_isRegistering && !_isLoggedIn;

    /// <summary>ФИО вошедшего пользователя для панели «Вход выполнен».</summary>
    public string LoggedInFullName
    {
        get => _loggedInFullName;
        private set => SetProperty(ref _loggedInFullName, value);
    }

    /// <summary>Модель формы регистрации; null, когда показана форма входа.</summary>
    public RegisterViewModel? Register
    {
        get => _register;
        private set => SetProperty(ref _register, value);
    }

    /// <summary>
    /// Возвращает окно к форме входа и показывает причину завершения сессии
    /// (вызывается из App при push session.terminated).
    /// </summary>
    public void ShowNotice(string? notice)
    {
        Register = null;
        IsRegistering = false;
        IsLoggedIn = false;
        LoggedInFullName = string.Empty;
        FormError = string.Empty;
        Notice = notice ?? string.Empty;
    }

    private async Task LoginAsync()
    {
        FormError = string.Empty;
        if (_login.Trim().Length == 0 || _password.Length == 0)
        {
            FormError = "Введите логин и пароль";
            return;
        }

        if (!TryApplyConnectionFields(out var host, out var port))
        {
            return;
        }

        IsBusy = true;
        try
        {
            // Соединение переиспользуется: его открывает либо «Проверить соединение», либо прошлая попытка входа
            if (!AppState.Network.IsConnected)
            {
                await AppState.Network.ConnectAsync(host, port);
            }

            var result = await AppState.Api.AuthLoginAsync(new LoginRequest
            {
                Login = _login.Trim(),
                Password = _password
            });

            AppState.Token = result.Token;
            AppState.CurrentUser = result.User;
            AppState.PreviousLoginAt = result.PreviousLoginAt;

            Notice = string.Empty;
            LoggedInFullName = result.User.FullName;
            IsLoggedIn = true;

            ToastService.Instance.Success($"Добро пожаловать, {ShortName(result.User.FullName)}!");
            if (result.PreviousLoginAt is { } previous)
            {
                ToastService.Instance.Info($"Последний вход: {LocalDateConverter.Format(previous)}");
            }

            LoggedIn?.Invoke();
        }
        catch (ApiException ex)
        {
            FormError = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task TestConnectionAsync()
    {
        FormError = string.Empty;
        if (!TryApplyConnectionFields(out var host, out var port))
        {
            return;
        }

        IsBusy = true;
        try
        {
            await AppState.Network.ConnectAsync(host, port);
            await AppState.Api.SysPingAsync();
            ToastService.Instance.Success("Сервер доступен", $"{host}:{port}");
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Сервер недоступен", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SaveSettings()
    {
        FormError = string.Empty;
        if (!TryApplyConnectionFields(out var host, out var port))
        {
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(new SettingsFile { Host = host, Port = port }, SettingsJson);
            File.WriteAllText(SettingsPath, json);
            ToastService.Instance.Success("Настройки сохранены", $"{host}:{port}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FormError = "Не удалось сохранить client.settings.json";
        }
    }

    private void ShowRegister()
    {
        FormError = string.Empty;
        Notice = string.Empty;
        Register = new RegisterViewModel(ReturnToLogin);
        IsRegistering = true;
    }

    // Возврат с формы регистрации: логин нового пользователя подставляется в поле входа
    private void ReturnToLogin(string? login)
    {
        if (!string.IsNullOrWhiteSpace(login))
        {
            Login = login;
        }

        Register = null;
        IsRegistering = false;
    }

    private void Logout()
    {
        // Закрытие соединения завершает сессию и на сервере (TcpServer), отдельный auth.logout не нужен
        AppState.Reset();
        LoggedInFullName = string.Empty;
        IsLoggedIn = false;
        Register = null;
        IsRegistering = false;
        FormError = string.Empty;
        Notice = string.Empty;
    }

    // Поля адреса и порта всегда важнее сохранённых настроек: перед запросом они применяются к AppState
    private bool TryApplyConnectionFields(out string host, out int port)
    {
        host = _host.Trim();
        port = 0;
        if (host.Length == 0)
        {
            FormError = "Укажите адрес сервера";
            return false;
        }

        if (!int.TryParse(_port.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535)
        {
            FormError = "Порт должен быть числом от 1 до 65535";
            return false;
        }

        AppState.Host = host;
        AppState.Port = port;
        return true;
    }

    private static string SettingsPath => Path.Combine(AppContext.BaseDirectory, SettingsFileName);

    private static (string Host, int Port) LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return (DefaultHost, Constants.DefaultPort);
            }

            var settings = JsonSerializer.Deserialize<SettingsFile>(File.ReadAllText(SettingsPath), SettingsJson);
            if (settings is null || string.IsNullOrWhiteSpace(settings.Host) || settings.Port is < 1 or > 65535)
            {
                return (DefaultHost, Constants.DefaultPort);
            }

            return (settings.Host.Trim(), settings.Port);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return (DefaultHost, Constants.DefaultPort);
        }
    }

    // Имя и отчество без фамилии — так требует приветствие из п. 10.3 ТЗ
    private static string ShortName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => fullName,
            1 => parts[0],
            2 => parts[1],
            _ => $"{parts[1]} {parts[2]}"
        };
    }

    // Состав client.settings.json (п. 3.9 ТЗ)
    private sealed class SettingsFile
    {
        public string Host { get; set; } = DefaultHost;

        public int Port { get; set; } = Constants.DefaultPort;
    }
}
