using System.Windows.Controls;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Диалог выпуска виртуальной карты (расширение S16j): разметка в XAML, данные — в IssueCardDialogViewModel.</summary>
public partial class IssueCardDialogView : UserControl
{
    /// <summary>Создаёт представление диалога.</summary>
    public IssueCardDialogView()
    {
        InitializeComponent();
    }
}
