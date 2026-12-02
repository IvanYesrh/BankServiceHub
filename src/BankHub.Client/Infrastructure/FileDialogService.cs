using Microsoft.Win32;

namespace BankHub.Client.Infrastructure;

/// <summary>Стандартные окна выбора файла (пока нужен только выбор пути сохранения для экспорта CSV).</summary>
public sealed class FileDialogService
{
    private FileDialogService()
    {
    }

    /// <summary>Единственный экземпляр сервиса.</summary>
    public static FileDialogService Instance { get; } = new();

    /// <summary>
    /// Показывает окно «Сохранить как»; возвращает выбранный путь или null, если пользователь отказался.
    /// Фильтр — в формате Windows: «CSV (*.csv)|*.csv».
    /// </summary>
    public string? PickSavePath(string defaultFileName, string filter)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Сохранение файла",
            FileName = defaultFileName,
            Filter = filter,
            AddExtension = true,
            OverwritePrompt = true
        };

        var owner = WindowHelper.FindOwner();
        var accepted = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return accepted == true ? dialog.FileName : null;
    }
}
