using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Содержимое диалога подключения сервиса. Логика — в <see cref="ConnectServiceDialogViewModel"/>.</summary>
public partial class ConnectServiceDialogView : UserControl
{
    /// <summary>Создаёт представление диалога.</summary>
    public ConnectServiceDialogView()
    {
        InitializeComponent();
    }
}
