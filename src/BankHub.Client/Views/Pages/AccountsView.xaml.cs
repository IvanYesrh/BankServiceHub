using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Счета и операции» (п. 10.4 ТЗ). Логика — в <see cref="AccountsViewModel"/>.</summary>
public partial class AccountsView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public AccountsView()
    {
        InitializeComponent();
    }
}
