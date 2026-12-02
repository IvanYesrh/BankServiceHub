using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Сервисы» (п. 10.4 ТЗ). Логика — в <see cref="ServicesViewModel"/>.</summary>
public partial class ServicesView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public ServicesView()
    {
        InitializeComponent();
    }
}
