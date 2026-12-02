using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Клиенты» (п. 10.5 ТЗ). Логика — в <see cref="ClientsViewModel"/>.</summary>
public partial class ClientsView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public ClientsView()
    {
        InitializeComponent();
    }
}
