using System.Windows.Input;

namespace BankHub.Client.Infrastructure;

/// <summary>Синхронная команда: делегат выполнения и необязательное условие доступности.</summary>
public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    /// <summary>Создаёт команду; без canExecute команда всегда доступна.</summary>
    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _execute = execute;
        _canExecute = canExecute;
    }

    /// <summary>Возникает, когда изменилась доступность команды.</summary>
    public event EventHandler? CanExecuteChanged;

    /// <summary>Проверяет, можно ли выполнить команду.</summary>
    public bool CanExecute(object? parameter)
    {
        return _canExecute?.Invoke(parameter) ?? true;
    }

    /// <summary>Выполняет команду.</summary>
    public void Execute(object? parameter)
    {
        _execute(parameter);
    }

    /// <summary>Просит привязки заново проверить доступность команды.</summary>
    public void RaiseCanExecuteChanged()
    {
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
