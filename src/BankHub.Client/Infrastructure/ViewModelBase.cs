using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BankHub.Client.Infrastructure;

/// <summary>Базовый класс всех ViewModel: уведомления об изменении свойств и признак занятости.</summary>
public abstract class ViewModelBase : INotifyPropertyChanged
{
    private bool _isBusy;

    /// <summary>Возникает при изменении значения свойства.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Признак выполняющегося запроса (показывает индикатор занятости).</summary>
    public bool IsBusy
    {
        get => _isBusy;
        protected set => SetProperty(ref _isBusy, value);
    }

    /// <summary>Сообщает привязкам об изменении свойства; без аргумента — о свойстве, из которого вызван.</summary>
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>Записывает значение в поле и уведомляет привязки; возвращает false, если значение не изменилось.</summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(name);
        return true;
    }
}
