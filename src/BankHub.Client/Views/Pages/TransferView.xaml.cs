using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Перевод» (п. 10.4 ТЗ). Логика — в <see cref="TransferViewModel"/>.</summary>
public partial class TransferView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public TransferView()
    {
        InitializeComponent();
    }
}
