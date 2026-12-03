using System.IO;
using System.Text;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Часть 3 страницы «Счета и операции»: экспорт выписки в CSV (п. 10.4 ТЗ).
/// Период берётся из фильтров истории (без дат — последние 30 дней), файл пишется
/// в UTF-8 с BOM и разделителем «;». С расширения S16e документ строит StatementDocuments —
/// тот же построитель, что и в диалоге «Выписка». Вынесена отдельным файлом по п. 11.1 ТЗ.
/// </summary>
public sealed partial class AccountsViewModel
{
    private const int DefaultExportDays = 30;
    private const string CsvFileFilter = "CSV (*.csv)|*.csv";

    private AsyncRelayCommand? _exportCommand;

    /// <summary>Кнопка «Экспорт CSV»: выписка по выбранному счёту за период фильтра.</summary>
    public ICommand ExportCommand => _exportCommand ??= new AsyncRelayCommand(_ => ExportAsync());

    private async Task ExportAsync()
    {
        if (_selectedAccount is not { } account)
        {
            ToastService.Instance.Warning("Выберите счёт", "Экспорт доступен для выбранного счёта.");
            return;
        }

        var to = _toDate?.Date ?? DateTime.Today;
        var from = _fromDate?.Date ?? to.AddDays(-(DefaultExportDays - 1));
        if (from > to)
        {
            ToastService.Instance.Warning("Проверьте период", "Дата «С» позже даты «По».");
            return;
        }

        var path = FileDialogService.Instance.PickSavePath(
            $"statement_{account.Number}_{DateTime.Now:yyyyMMdd}.csv",
            CsvFileFilter);
        if (path is null)
        {
            return;
        }

        // accounts.statement с S16e возвращает документ: операции по возрастанию даты плюс остатки и обороты.
        // ForExport: сервер проверяет, что активен сервис «Электронные выписки» (расширение S17)
        var statement = await AppState.Api.AccountsStatementAsync(new StatementQuery
        {
            AccountId = account.Id,
            From = CalendarDate.Normalize(from),
            To = CalendarDate.Normalize(to),
            ForExport = true
        });

        try
        {
            // UTF-8 с BOM: Excel открывает файл без «кракозябр» (п. 10.4 ТЗ)
            await File.WriteAllTextAsync(path, StatementDocuments.BuildCsv(statement.Items),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ToastService.Instance.Error("Не удалось сохранить файл", ex.Message);
            return;
        }

        ToastService.Instance.Success("Выписка сохранена", Path.GetFileName(path));
    }
}
