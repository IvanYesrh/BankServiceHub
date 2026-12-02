using System.Windows;
using System.Windows.Controls;
using BankHub.Client.ViewModels.Auth;

namespace BankHub.Client.Views.Auth;

/// <summary>Окно входа; содержимое правой колонки переключает <see cref="LoginViewModel"/>.</summary>
public partial class LoginWindow : Window
{
    /// <summary>Создаёт окно.</summary>
    public LoginWindow()
    {
        InitializeComponent();
    }

    // PasswordBox нельзя привязать напрямую: передаём значение во ViewModel
    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is LoginViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.Password = box.Password;
        }
    }
}
