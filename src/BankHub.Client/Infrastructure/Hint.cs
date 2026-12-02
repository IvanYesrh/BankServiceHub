using System.Windows;
using System.Windows.Controls;

namespace BankHub.Client.Infrastructure;

/// <summary>
/// Присоединённые свойства полей ввода: подсказка (Text), признак ошибки (HasError)
/// и служебный признак пустого пароля (IsPasswordEmpty, ведётся автоматически для PasswordBox).
/// </summary>
public static class Hint
{
    /// <summary>Текст подсказки, который показывается серым, пока поле пусто.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text",
        typeof(string),
        typeof(Hint),
        new PropertyMetadata(string.Empty, OnTextChanged));

    /// <summary>Признак ошибки: граница поля становится красной.</summary>
    public static readonly DependencyProperty HasErrorProperty = DependencyProperty.RegisterAttached(
        "HasError",
        typeof(bool),
        typeof(Hint),
        new PropertyMetadata(false));

    /// <summary>Пуст ли пароль в PasswordBox (у PasswordBox нет привязываемого Text, поэтому признак ведётся отдельно).</summary>
    public static readonly DependencyProperty IsPasswordEmptyProperty = DependencyProperty.RegisterAttached(
        "IsPasswordEmpty",
        typeof(bool),
        typeof(Hint),
        new PropertyMetadata(true));

    /// <summary>Возвращает текст подсказки элемента.</summary>
    public static string GetText(DependencyObject element)
    {
        return (string)element.GetValue(TextProperty);
    }

    /// <summary>Задаёт текст подсказки элемента.</summary>
    public static void SetText(DependencyObject element, string value)
    {
        element.SetValue(TextProperty, value);
    }

    /// <summary>Возвращает признак ошибки элемента.</summary>
    public static bool GetHasError(DependencyObject element)
    {
        return (bool)element.GetValue(HasErrorProperty);
    }

    /// <summary>Задаёт признак ошибки элемента.</summary>
    public static void SetHasError(DependencyObject element, bool value)
    {
        element.SetValue(HasErrorProperty, value);
    }

    /// <summary>Возвращает признак пустого пароля PasswordBox.</summary>
    public static bool GetIsPasswordEmpty(DependencyObject element)
    {
        return (bool)element.GetValue(IsPasswordEmptyProperty);
    }

    /// <summary>Задаёт признак пустого пароля PasswordBox.</summary>
    public static void SetIsPasswordEmpty(DependencyObject element, bool value)
    {
        element.SetValue(IsPasswordEmptyProperty, value);
    }

    // Для PasswordBox начинаем следить за вводом, как только ему задана подсказка
    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box)
        {
            return;
        }

        box.PasswordChanged -= OnPasswordChanged;
        box.PasswordChanged += OnPasswordChanged;
        SetIsPasswordEmpty(box, box.Password.Length == 0);
    }

    private static void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox box)
        {
            SetIsPasswordEmpty(box, box.Password.Length == 0);
        }
    }
}
