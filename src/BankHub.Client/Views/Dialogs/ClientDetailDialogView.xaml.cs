using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Карточка клиента оператора (п. 10.5 ТЗ). Логика — в <see cref="ClientDetailDialogViewModel"/>.</summary>
public partial class ClientDetailDialogView : UserControl
{
    /// <summary>Создаёт представление; данные загружает страница перед открытием диалога.</summary>
    public ClientDetailDialogView()
    {
        InitializeComponent();
    }
}
