using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Обзор» администратора (п. 10.6 ТЗ). Логика — в <see cref="AdminDashboardViewModel"/>.</summary>
public partial class AdminDashboardView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public AdminDashboardView()
    {
        InitializeComponent();
    }
}
