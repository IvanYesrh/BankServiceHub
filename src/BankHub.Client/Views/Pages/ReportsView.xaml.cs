using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Отчёты» оператора (п. 10.5 ТЗ). Логика — в <see cref="ReportsViewModel"/>.</summary>
public partial class ReportsView : UserControl
{
    /// <summary>Создаёт страницу; отчёт за последние семь дней строится при открытии.</summary>
    public ReportsView()
    {
        InitializeComponent();
    }
}
