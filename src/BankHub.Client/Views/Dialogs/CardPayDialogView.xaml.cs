using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Содержимое диалога оплаты с виртуальной карты (расширение S17). Логика — в <see cref="CardPayDialogViewModel"/>.</summary>
public partial class CardPayDialogView : UserControl
{
    /// <summary>Создаёт содержимое диалога.</summary>
    public CardPayDialogView()
    {
        InitializeComponent();
    }
}
