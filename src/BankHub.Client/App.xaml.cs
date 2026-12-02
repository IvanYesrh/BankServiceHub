using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels;
using BankHub.Client.ViewModels.Auth;
using BankHub.Client.Views;
using BankHub.Client.Views.Auth;
using BankHub.Shared.Dto;

namespace BankHub.Client;

/// <summary>
/// Точка входа WPF-клиента: культура ru-RU и переключение окон «вход ↔ оболочка»,
/// включая принудительное завершение сессии сервером и потерю соединения.
/// </summary>
public partial class App : Application
{
    private LoginWindow? _loginWindow;
    private MainWindow? _mainWindow;
    private ShellViewModel? _shell;

    /// <summary>Настраивает культуру, подписывается на push session.terminated и открывает окно входа.</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        var culture = new CultureInfo("ru-RU");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;

        // Без этого DatePicker и форматы чисел покажут английские названия и разделители
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("ru-RU")));

        base.OnStartup(e);

        // Окна открывает и закрывает код: приложение завершается только явным Shutdown()
        ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;

        AppState.Api.SessionTerminated += OnSessionTerminated;
        ShowLogin(null);
    }

    // Push session.terminated: сервер уже завершил сессию — закрываем оболочку и показываем причину на входе
    private void OnSessionTerminated(SessionTerminatedEvent e)
    {
        CloseShell();
        AppState.Reset();
        ShowLogin(e.Reason);
    }

    // Успешный вход в окне входа: открываем оболочку (п. 10.3 ТЗ)
    private void OnLoggedIn()
    {
        ShowShell();
    }

    // «Выйти» в оболочке и «Вернуться ко входу» на панели потери соединения
    private void OnReturnToLoginRequested()
    {
        CloseShell();
        AppState.Reset();
        ShowLogin(null);
    }

    // Окно входа единственное: повторный вызов показывает его и заменяет плашку с причиной
    private void ShowLogin(string? notice)
    {
        if (_loginWindow is not null)
        {
            if (_loginWindow.DataContext is LoginViewModel current)
            {
                current.ShowNotice(notice);
            }

            _loginWindow.Show();
            _loginWindow.Activate();
            return;
        }

        var viewModel = new LoginViewModel();
        viewModel.LoggedIn += OnLoggedIn;

        var window = new LoginWindow { DataContext = viewModel };
        window.Closed += OnLoginWindowClosed;
        _loginWindow = window;

        viewModel.ShowNotice(notice);
        window.Show();
    }

    private void ShowShell()
    {
        if (_mainWindow is not null)
        {
            return;
        }

        var shell = new ShellViewModel();
        shell.ReturnToLoginRequested += OnReturnToLoginRequested;

        var window = new MainWindow { DataContext = shell };
        window.Closed += OnMainWindowClosed;

        _shell = shell;
        _mainWindow = window;

        window.Show();
        _loginWindow?.Close();

        // Счётчики и первая страница загружаются уже в показанном окне
        _ = shell.InitializeAsync();
    }

    // Закрытие оболочки кодом: обработчик снят заранее, чтобы приложение не завершилось
    private void CloseShell()
    {
        if (_shell is not null)
        {
            _shell.ReturnToLoginRequested -= OnReturnToLoginRequested;
            _shell.Close();
            _shell = null;
        }

        if (_mainWindow is null)
        {
            return;
        }

        var window = _mainWindow;
        _mainWindow = null;
        window.Closed -= OnMainWindowClosed;
        window.Close();
    }

    private void OnLoginWindowClosed(object? sender, EventArgs e)
    {
        _loginWindow = null;
        if (_mainWindow is null)
        {
            Shutdown();
        }
    }

    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (_shell is not null)
        {
            _shell.ReturnToLoginRequested -= OnReturnToLoginRequested;
            _shell.Close();
            _shell = null;
        }

        _mainWindow = null;

        // Пользователь закрыл оболочку: окна входа сейчас нет, приложение завершается
        if (_loginWindow is null)
        {
            Shutdown();
        }
    }
}
