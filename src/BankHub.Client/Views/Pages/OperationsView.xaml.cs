using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Операции» оператора (п. 10.5 ТЗ). Логика — в <see cref="OperationsViewModel"/>.</summary>
public partial class OperationsView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public OperationsView()
    {
        InitializeComponent();
    }
}
