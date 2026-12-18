using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Аналитика» клиента (расширение S17). Логика — в <see cref="AnalyticsViewModel"/>.</summary>
public partial class AnalyticsView : UserControl
{
    /// <summary>Создаёт страницу; аналитика строится при открытии.</summary>
    public AnalyticsView()
    {
        InitializeComponent();
    }
}
