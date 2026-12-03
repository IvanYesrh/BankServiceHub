using System.Windows.Controls;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Квитанция о платеже (расширение S16h). Данные и команды — в ReceiptDialogViewModel.</summary>
public partial class ReceiptDialogView : UserControl
{
    /// <summary>Создаёт представление квитанции.</summary>
    public ReceiptDialogView()
    {
        InitializeComponent();
    }
}
