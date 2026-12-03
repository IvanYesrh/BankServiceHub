using System.Windows.Controls;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Содержимое диалога подтверждения одноразовым кодом. Логика — в OtpDialogViewModel.</summary>
public partial class OtpDialogView : UserControl
{
    /// <summary>Создаёт представление диалога.</summary>
    public OtpDialogView()
    {
        InitializeComponent();
    }
}
