using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Содержимое диалога изменения лимита. Логика — в <see cref="LimitDialogViewModel"/>.</summary>
public partial class LimitDialogView : UserControl
{
    /// <summary>Создаёт представление диалога.</summary>
    public LimitDialogView()
    {
        InitializeComponent();
    }
}
