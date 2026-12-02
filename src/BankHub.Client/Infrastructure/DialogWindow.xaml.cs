using System.Windows;

namespace BankHub.Client.Infrastructure;

/// <summary>Окно модального диалога (создаётся и размещается DialogService; DataContext — DialogHostViewModel).</summary>
public partial class DialogWindow : Window
{
    /// <summary>Создаёт окно диалога.</summary>
    public DialogWindow()
    {
        InitializeComponent();
    }
}
