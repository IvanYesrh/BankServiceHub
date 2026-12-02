using System.Windows;
using System.Windows.Controls;
using BankHub.Client.ViewModels.Auth;

namespace BankHub.Client.Views.Auth;

/// <summary>Форма регистрации клиента (содержимое окна входа). Логика — в <see cref="RegisterViewModel"/>.</summary>
public partial class RegisterView : UserControl
{
    /// <summary>Создаёт форму.</summary>
    public RegisterView()
    {
        InitializeComponent();
    }

    // PasswordBox нельзя привязать напрямую: передаём значение во ViewModel
    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is not RegisterViewModel viewModel || sender is not PasswordBox box)
        {
            return;
        }

        if (ReferenceEquals(box, PasswordInput))
        {
            viewModel.Password = box.Password;
        }
        else
        {
            viewModel.ConfirmPassword = box.Password;
        }
    }

    // Проверка паролей при потере фокуса (как у остальных полей формы)
    private void OnPasswordLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is RegisterViewModel viewModel)
        {
            viewModel.ValidatePasswords();
        }
    }
}
