using System.Globalization;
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
/// в UTF-8 с BOM и разделителем «;», суммы — в культуре ru-RU. Вынесена отдельным файлом по п. 11.1 ТЗ.
/// </summary>
public sealed partial class AccountsViewModel
{
    private const int DefaultExportDays = 30;
    private const string CsvSeparator = ";";
    private const string CsvFileFilter = "CSV (*.csv)|*.csv";

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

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

        // accounts.statement возвращает операции по возрастанию даты и не больше Constants.StatementMaxRows
        var rows = await AppState.Api.AccountsStatementAsync(new StatementQuery
        {
            AccountId = account.Id,
            From = from,
            To = to
        });

        try
        {
            // UTF-8 с BOM: Excel открывает файл без «кракозябр» (п. 10.4 ТЗ)
            await File.WriteAllTextAsync(path, BuildCsv(rows), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ToastService.Instance.Error("Не удалось сохранить файл", ex.Message);
            return;
        }

        ToastService.Instance.Success("Выписка сохранена", Path.GetFileName(path));
    }

    // Колонки по п. 10.4 ТЗ: Дата;Тип;Контрагент;Назначение;Сумма;Валюта;Остаток;Статус
    private static string BuildCsv(IReadOnlyList<TransactionDto> rows)
    {
        var builder = new StringBuilder();
        builder.Append(string.Join(CsvSeparator, "Дата", "Тип", "Контрагент", "Назначение", "Сумма", "Валюта", "Остаток", "Статус"));
        builder.Append("\r\n");

        foreach (var row in rows)
        {
            builder.Append(string.Join(
                CsvSeparator,
                Csv(LocalDateConverter.Format(row.CreatedAt)),
                Csv(EnumRuConverter.Translate(row.Type)),
                Csv(Counterparty(row)),
                Csv(row.Purpose?.Trim() ?? string.Empty),
                Number(row.Amount),
                Csv(row.Currency),
                row.BalanceAfter is { } balance ? Number(balance) : string.Empty,
                Csv(EnumRuConverter.Translate(row.Status))));
            builder.Append("\r\n");
        }

        return builder.ToString();
    }

    // Контрагент: у перевода — вторая сторона (по Direction выписки), у пополнения, платы за услугу и комиссии — банк
    private static string Counterparty(TransactionDto row)
    {
        if (row.Type is TransactionType.Deposit or TransactionType.ServiceFee or TransactionType.Commission)
        {
            return "Банк";
        }

        var name = row.Direction == "Out" ? row.ToClientName : row.FromClientName;
        return string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
    }

    // Числа в культуре ru-RU (запятая), без разделителей разрядов: Excel понимает их как числа
    private static string Number(decimal value)
    {
        return value.ToString("0.00", Ru);
    }

    // Поля с разделителем, кавычками и переводами строк заключаются в кавычки по правилам CSV
    private static string Csv(string value)
    {
        if (value.IndexOfAny([';', '"', '\n', '\r']) < 0)
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
