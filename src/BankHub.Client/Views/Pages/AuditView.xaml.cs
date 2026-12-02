using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Журнал аудита» администратора (п. 10.6 ТЗ). Логика — в <see cref="AuditViewModel"/>.</summary>
public partial class AuditView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public AuditView()
    {
        InitializeComponent();
    }
}
