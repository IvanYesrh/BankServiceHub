using System.Windows;
using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Профиль» (эталон страницы). Логика — в <see cref="ProfileViewModel"/>.</summary>
public partial class ProfileView : UserControl
{
    /// <summary>Создаёт страницу и подписывается на запрос очистки полей паролей.</summary>
    public ProfileView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    // PasswordBox нельзя привязать напрямую: после успешной смены пароля модель просит очистить поля
    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ProfileViewModel previous)
        {
            previous.PasswordsCleared -= OnPasswordsCleared;
        }

        if (e.NewValue is ProfileViewModel current)
        {
            current.PasswordsCleared += OnPasswordsCleared;
        }
    }

    private void OnPasswordsCleared()
    {
        OldPasswordInput.Clear();
        NewPasswordInput.Clear();
        ConfirmPasswordInput.Clear();
    }

    // PasswordBox нельзя привязать напрямую: передаём значение во ViewModel
    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ProfileViewModel viewModel || sender is not PasswordBox box)
        {
            return;
        }

        if (ReferenceEquals(box, OldPasswordInput))
        {
            viewModel.OldPassword = box.Password;
        }
        else if (ReferenceEquals(box, NewPasswordInput))
        {
            viewModel.NewPassword = box.Password;
        }
        else
        {
            viewModel.ConfirmPassword = box.Password;
        }
    }
}
