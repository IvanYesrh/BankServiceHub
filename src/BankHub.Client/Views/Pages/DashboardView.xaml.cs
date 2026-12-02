using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Главная страница клиента (п. 10.4 ТЗ). Логика — в <see cref="DashboardViewModel"/>.</summary>
public partial class DashboardView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public DashboardView()
    {
        InitializeComponent();
    }
}
