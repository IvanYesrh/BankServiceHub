using System.Windows.Controls;

namespace BankHub.Client.Views.Controls;

/// <summary>Панель пагинации: «‹ Назад», «Стр. X из Y», «Вперёд ›» и «Всего: N»; DataContext — PagerViewModel.</summary>
public partial class PagerControl : UserControl
{
    /// <summary>Создаёт панель пагинации.</summary>
    public PagerControl()
    {
        InitializeComponent();
    }
}
