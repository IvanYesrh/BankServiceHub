using System.Globalization;
using System.Windows;
using System.Windows.Markup;

namespace BankHub.Client;

/// <summary>Точка входа WPF-клиента: задаёт культуру ru-RU до создания окон.</summary>
public partial class App : Application
{
    /// <summary>Настраивает культуру и язык разметки; окон пока нет, поэтому приложение сразу завершается (заменяется в S8c).</summary>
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
        Shutdown();
    }
}
