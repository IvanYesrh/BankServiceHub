using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Пользователи» администратора (п. 10.6 ТЗ). Логика — в <see cref="UsersViewModel"/>.</summary>
public partial class UsersView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public UsersView()
    {
        InitializeComponent();
    }
}
