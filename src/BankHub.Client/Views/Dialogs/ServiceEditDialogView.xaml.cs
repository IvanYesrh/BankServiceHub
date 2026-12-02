using System.Windows.Controls;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.Views.Dialogs;

/// <summary>Диалог сервиса каталога (п. 10.6 ТЗ). Логика — в <see cref="ServiceEditDialogViewModel"/>.</summary>
public partial class ServiceEditDialogView : UserControl
{
    /// <summary>Создаёт диалог; поля заполняет модель.</summary>
    public ServiceEditDialogView()
    {
        InitializeComponent();
    }
}
