using System.Diagnostics;
using System.Windows.Input;
using BankHub.Shared.Protocol;

namespace BankHub.Client.Infrastructure;

/// <summary>
/// Асинхронная команда: блокируется на время выполнения; ApiException показывается тостом,
/// прочие исключения — тостом «Непредвиденная ошибка».
/// </summary>
public class AsyncRelayCommand : ICommand
{
    private readonly Func<object?, Task> _execute;
    private readonly Func<object?, bool>? _canExecute;

    /// <summary>Создаёт команду; без canExecute команда доступна, пока не выполняется.</summary>
    public AsyncRelayCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _execute = execute;
        _canExecute = canExecute;
    }

    /// <summary>Возникает, когда изменилась доступность команды.</summary>
    public event EventHandler? CanExecuteChanged;

    /// <summary>Признак выполняющейся команды.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Команда недоступна, пока выполняется предыдущий вызов.</summary>
    public bool CanExecute(object? parameter)
    {
        return !IsRunning && (_canExecute?.Invoke(parameter) ?? true);
    }

    /// <summary>Запускает команду; исключения не выходят за пределы метода.</summary>
    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        IsRunning = true;
        RaiseCanExecuteChanged();
        try
        {
            await _execute(parameter);
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AsyncRelayCommand: {ex}");
            ToastService.Instance.Error("Непредвиденная ошибка");
        }
        finally
        {
            IsRunning = false;
            RaiseCanExecuteChanged();
        }
    }

    /// <summary>Просит привязки заново проверить доступность команды.</summary>
    public void RaiseCanExecuteChanged()
    {
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
