using System.Windows.Input;
using BankHub.Client.Infrastructure;

namespace BankHub.Client.ViewModels;

/// <summary>
/// Пункт бокового меню: подпись, глиф, счётчик и команда перехода на страницу.
/// Набор пунктов по ролям задаёт <see cref="MenuCatalog"/>.
/// </summary>
public sealed class MenuItemViewModel : ViewModelBase
{
    private int _badge;
    private bool _isSelected;

    /// <summary>Создаёт пункт меню.</summary>
    public MenuItemViewModel(string title, string icon, ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Title = title ?? string.Empty;
        Icon = icon ?? string.Empty;
        Command = command;
    }

    /// <summary>Подпись пункта.</summary>
    public string Title { get; }

    /// <summary>Глиф из Icons.xaml.</summary>
    public string Icon { get; }

    /// <summary>Переход на страницу пункта.</summary>
    public ICommand Command { get; }

    /// <summary>Счётчик справа от подписи (0 — счётчик скрыт).</summary>
    public int Badge
    {
        get => _badge;
        set
        {
            if (SetProperty(ref _badge, value))
            {
                OnPropertyChanged(nameof(HasBadge));
            }
        }
    }

    /// <summary>Есть ли что показывать в счётчике.</summary>
    public bool HasBadge => _badge > 0;

    /// <summary>Признак выбранного пункта (подсветка пункта меню).</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
