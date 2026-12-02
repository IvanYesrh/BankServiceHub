using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Заявки» оператора (п. 10.5 ТЗ). Логика — в <see cref="QueueViewModel"/>.</summary>
public partial class QueueView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public QueueView()
    {
        InitializeComponent();
    }
}
