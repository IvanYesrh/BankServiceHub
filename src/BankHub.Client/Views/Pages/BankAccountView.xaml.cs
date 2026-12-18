using System.Windows.Controls;
using BankHub.Client.ViewModels.Pages;

namespace BankHub.Client.Views.Pages;

/// <summary>Страница «Счёт банка» (расширение S18). Логика — в <see cref="BankAccountViewModel"/>.</summary>
public partial class BankAccountView : UserControl
{
    /// <summary>Создаёт страницу; счета и операции загружает модель при открытии.</summary>
    public BankAccountView()
    {
        InitializeComponent();
    }
}
