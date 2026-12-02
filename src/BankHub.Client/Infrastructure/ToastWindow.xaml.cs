using System.Windows;

namespace BankHub.Client.Infrastructure;

/// <summary>Окно одного тоста (создаётся и позиционируется ToastService).</summary>
public partial class ToastWindow : Window
{
    /// <summary>Создаёт окно тоста.</summary>
    public ToastWindow()
    {
        InitializeComponent();
    }
}
