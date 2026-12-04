using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Аналитика банка» (расширение S17). Логика — в <see cref="BankAnalyticsViewModel"/>.</summary>
public partial class BankAnalyticsView : UserControl
{
    /// <summary>Создаёт страницу; аналитика строится при открытии.</summary>
    public BankAnalyticsView()
    {
        InitializeComponent();
    }
}
