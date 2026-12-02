using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Auth;
using BankHub.Client.Views.Auth;
using BankHub.Shared.Dto;

namespace BankHub.Client;

/// <summary>
/// Точка входа WPF-клиента: культура ru-RU, окно входа и обработка принудительного завершения сессии сервером.
/// </summary>
public partial class App : Application
{
    private LoginWindow? _loginWindow;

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

        AppState.Api.SessionTerminated += OnSessionTerminated;
        ShowLogin(null);
    }

    // Push session.terminated: сессия на сервере уже завершена, соединение закрывается, окно входа показывает причину
    private void OnSessionTerminated(SessionTerminatedEvent e)
    {
        AppState.Reset();
        ShowLogin(e.Reason);
    }

    // Окно входа единственное: повторный вызов показывает его и заменяет плашку с причиной
    private void ShowLogin(string? notice)
    {
        if (_loginWindow is null)
        {
            var viewModel = new LoginViewModel();
            var window = new LoginWindow { DataContext = viewModel };
            window.Closed += (_, _) => _loginWindow = null;
            _loginWindow = window;

            viewModel.ShowNotice(notice);
            window.Show();
            return;
        }

        if (_loginWindow.DataContext is LoginViewModel current)
        {
            current.ShowNotice(notice);
        }

        _loginWindow.Show();
        _loginWindow.Activate();
    }
}
