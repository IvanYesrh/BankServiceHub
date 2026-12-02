using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Каталог сервисов» администратора (п. 10.6 ТЗ). Логика — в <see cref="ServicesAdminViewModel"/>.</summary>
public partial class ServicesAdminView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public ServicesAdminView()
    {
        InitializeComponent();
    }
}
