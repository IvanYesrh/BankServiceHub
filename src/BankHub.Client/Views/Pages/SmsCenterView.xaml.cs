using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «СМС-центр» клиента (расширение S16d): журнал отправленных SMS. Логика — в <see cref="SmsCenterViewModel"/>.</summary>
public partial class SmsCenterView : UserControl
{
    /// <summary>Создаёт страницу; данные загружает модель при открытии.</summary>
    public SmsCenterView()
    {
        InitializeComponent();
    }
}
