using System.Windows;
using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Диалог сотрудника (п. 10.6 ТЗ). Логика — в <see cref="UserEditDialogViewModel"/>.</summary>
public partial class UserEditDialogView : UserControl
{
    /// <summary>Создаёт содержимое диалога.</summary>
    public UserEditDialogView()
    {
        InitializeComponent();
    }

    // PasswordBox нельзя привязать напрямую: передаём значение во ViewModel
    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is UserEditDialogViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.Password = box.Password;
        }
    }
}
