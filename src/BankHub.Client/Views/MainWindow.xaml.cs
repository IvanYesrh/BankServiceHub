using System.Windows;

namespace BankHub.Client.Views;

/// <summary>
/// Главное окно приложения: боковая панель, шапка и область текущей страницы.
/// Состояние и команды — в <see cref="BankHub.Client.ViewModels.ShellViewModel"/>.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>Создаёт окно.</summary>
    public MainWindow()
    {
        InitializeComponent();
    }
}
