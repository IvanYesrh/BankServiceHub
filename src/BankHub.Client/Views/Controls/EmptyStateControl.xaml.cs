using System.Windows;
using System.Windows.Controls;

namespace BankHub.Client.Views.Controls;

/// <summary>Пустое состояние списка: круглая иконка и пояснение по центру.</summary>
public partial class EmptyStateControl : UserControl
{
    /// <summary>Глиф иконки (строка Icon* из Icons.xaml).</summary>
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon),
        typeof(string),
        typeof(EmptyStateControl),
        new PropertyMetadata("\uE8A5"));

    /// <summary>Пояснение под иконкой.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text),
        typeof(string),
        typeof(EmptyStateControl),
        new PropertyMetadata("Нет данных"));

    /// <summary>Создаёт контрол пустого состояния.</summary>
    public EmptyStateControl()
    {
        InitializeComponent();
    }

    /// <summary>Глиф иконки; по умолчанию — «документ».</summary>
    public string Icon
    {
        get => (string)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>Пояснение под иконкой; по умолчанию «Нет данных».</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
}
