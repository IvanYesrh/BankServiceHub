using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Содержимое диалога пополнения счёта. Логика — в <see cref="DepositDialogViewModel"/>.</summary>
public partial class DepositDialogView : UserControl
{
    /// <summary>Создаёт представление диалога.</summary>
    public DepositDialogView()
    {
        InitializeComponent();
    }
}
