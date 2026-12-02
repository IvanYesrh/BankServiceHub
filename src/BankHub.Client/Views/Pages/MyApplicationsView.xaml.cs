using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Мои заявки» (п. 10.4 ТЗ). Логика — в <see cref="MyApplicationsViewModel"/>.</summary>
public partial class MyApplicationsView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public MyApplicationsView()
    {
        InitializeComponent();
    }
}
