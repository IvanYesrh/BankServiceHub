using System.Windows;
using System.Windows.Input;

namespace BankHub.Client.Infrastructure;

/// <summary>
/// Окно ввода одноразового кода подтверждения (расширение S18). В отличие от DialogWindow оно не модальное:
/// главное окно и его меню остаются доступными, поэтому клиент может открыть «СМС-центр» и посмотреть код.
/// Создаётся и размещается DialogService; DataContext — DialogHostViewModel.
/// </summary>
public partial class OtpWindow : Window
{
    /// <summary>Создаёт окно подтверждения.</summary>
    public OtpWindow()
    {
        InitializeComponent();
    }

    // Esc — отмена: в немодальном окне кнопка с IsCancel сама не срабатывает, поэтому клавишу обрабатываем здесь
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || DataContext is not DialogHostViewModel host)
        {
            return;
        }

        if (host.CancelCommand.CanExecute(null))
        {
            host.CancelCommand.Execute(null);
            e.Handled = true;
        }
    }
}
