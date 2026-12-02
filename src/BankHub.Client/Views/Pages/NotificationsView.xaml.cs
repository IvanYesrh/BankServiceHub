using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Уведомления» клиента (п. 10.4 ТЗ). Логика — в <see cref="NotificationsViewModel"/>.</summary>
public partial class NotificationsView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public NotificationsView()
    {
        InitializeComponent();
    }
}
