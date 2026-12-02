using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Содержимое диалога открытия счёта. Логика — в <see cref="OpenAccountDialogViewModel"/>.</summary>
public partial class OpenAccountDialogView : UserControl
{
    /// <summary>Создаёт представление диалога.</summary>
    public OpenAccountDialogView()
    {
        InitializeComponent();
    }
}
