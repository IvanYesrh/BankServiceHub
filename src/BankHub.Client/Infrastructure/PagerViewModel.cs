using System.Diagnostics;
using System.Windows.Input;
using BankHub.Shared;

namespace BankHub.Client.Infrastructure;

/// <summary>
/// Пагинация списков. Команды меняют страницу и вызывают reloadAsync; ошибки запроса
/// reloadAsync должен обрабатывать сам (показать тост), иначе страница возвращается на прежнюю.
/// </summary>
public sealed class PagerViewModel : ViewModelBase
{
    private readonly Func<Task> _reloadAsync;
    private readonly RelayCommand _nextCommand;
    private readonly RelayCommand _prevCommand;
    private int _page = 1;
    private int _totalCount;
    private bool _isReloading;

    /// <summary>Создаёт пагинатор; reloadAsync перезагружает список для текущего Page.</summary>
    public PagerViewModel(Func<Task> reloadAsync, int pageSize = 20)
    {
        ArgumentNullException.ThrowIfNull(reloadAsync);
        _reloadAsync = reloadAsync;
        PageSize = pageSize < 1 ? Constants.DefaultPageSize : Math.Min(pageSize, Constants.MaxPageSize);
        _nextCommand = new RelayCommand(_ => _ = ChangePageAsync(1), _ => !_isReloading && Page < TotalPages);
        _prevCommand = new RelayCommand(_ => _ = ChangePageAsync(-1), _ => !_isReloading && Page > 1);
    }

    /// <summary>Номер текущей страницы (с 1).</summary>
    public int Page
    {
        get => _page;
        set
        {
            if (SetProperty(ref _page, value))
            {
                UpdateCommands();
            }
        }
    }

    /// <summary>Размер страницы.</summary>
    public int PageSize { get; }

    /// <summary>Общее число записей (задаёт страница по ответу сервера).</summary>
    public int TotalCount
    {
        get => _totalCount;
        set
        {
            if (SetProperty(ref _totalCount, value))
            {
                OnPropertyChanged(nameof(TotalPages));
                UpdateCommands();
            }
        }
    }

    /// <summary>Число страниц, не менее 1.</summary>
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(_totalCount / (double)PageSize));

    /// <summary>Переход на следующую страницу.</summary>
    public ICommand NextCommand => _nextCommand;

    /// <summary>Переход на предыдущую страницу.</summary>
    public ICommand PrevCommand => _prevCommand;

    /// <summary>Возвращает на первую страницу без перезагрузки (вызывается при смене фильтров).</summary>
    public void Reset()
    {
        Page = 1;
    }

    private async Task ChangePageAsync(int delta)
    {
        var previous = _page;
        _isReloading = true;
        Page = previous + delta;
        try
        {
            await _reloadAsync();
        }
        catch (Exception ex)
        {
            // Страница не получила данные: возвращаем прежний номер, чтобы пагинатор не разошёлся со списком
            Page = previous;
            Debug.WriteLine($"Pager: не удалось загрузить страницу {previous + delta}: {ex.Message}");
        }
        finally
        {
            _isReloading = false;
            UpdateCommands();
        }
    }

    private void UpdateCommands()
    {
        _nextCommand.RaiseCanExecuteChanged();
        _prevCommand.RaiseCanExecuteChanged();
    }
}
