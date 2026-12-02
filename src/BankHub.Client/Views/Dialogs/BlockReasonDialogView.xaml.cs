using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Содержимое диалога блокировки. Логика — в <see cref="BlockReasonDialogViewModel"/>.</summary>
public partial class BlockReasonDialogView : UserControl
{
    /// <summary>Создаёт представление диалога.</summary>
    public BlockReasonDialogView()
    {
        InitializeComponent();
    }
}
