using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Содержимое диалога «Выписка по счёту» (расширение S16e). Логика — в <see cref="StatementDialogViewModel"/>.</summary>
public partial class StatementDialogView : UserControl
{
    /// <summary>Создаёт содержимое диалога; выписку строит кнопка «Сформировать».</summary>
    public StatementDialogView()
    {
        InitializeComponent();
    }
}
