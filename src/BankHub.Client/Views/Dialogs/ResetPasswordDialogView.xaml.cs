using System.Windows;
using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Диалог сброса пароля (п. 10.6 ТЗ). Логика — в <see cref="ResetPasswordDialogViewModel"/>.</summary>
public partial class ResetPasswordDialogView : UserControl
{
    /// <summary>Создаёт содержимое диалога.</summary>
    public ResetPasswordDialogView()
    {
        InitializeComponent();
    }

    // PasswordBox нельзя привязать напрямую: передаём значение во ViewModel
    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ResetPasswordDialogViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.NewPassword = box.Password;
        }
    }
}
