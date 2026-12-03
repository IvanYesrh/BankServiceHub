using System.Globalization;
using System.Net;
using System.Text;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.Infrastructure;

/// <summary>
/// Документы выписки по счёту (расширение S16e): CSV для таблиц и HTML для чтения и печати.
/// Один построитель используется и кнопкой «Экспорт CSV» страницы «Счета и операции»,
/// и диалогом «Выписка», поэтому форматы не расходятся.
/// </summary>
public static class StatementDocuments
{
    private const string CsvSeparator = ";";

    /// <summary>Заголовок документа: одинаковый в HTML и в подписях интерфейса.</summary>
    public const string DocumentTitle = "Выписка по счёту";

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    /// <summary>
    /// CSV по п. 10.4 ТЗ: «Дата;Тип;Контрагент;Назначение;Сумма;Валюта;Остаток;Статус».
    /// Разделитель «;», суммы без разделителей разрядов — файл открывается в Excel без настройки.
    /// </summary>
    public static string BuildCsv(IReadOnlyList<TransactionDto> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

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

    /// <summary>
    /// HTML-документ выписки: шапка (банк, счёт, период, дата формирования), блок остатков и оборотов,
    /// таблица операций. Стили встроены, внешних файлов нет — документ открывается в браузере и печатается как есть.
    /// </summary>
    public static string BuildHtml(StatementDto statement)
    {
        ArgumentNullException.ThrowIfNull(statement);

        var currency = statement.Currency;
        var builder = new StringBuilder();

        builder.Append("<!DOCTYPE html>\r\n<html lang=\"ru\">\r\n<head>\r\n<meta charset=\"utf-8\">\r\n");
        builder.Append($"<title>{Html(DocumentTitle)} {Html(statement.AccountNumber)}</title>\r\n");
        builder.Append("<style>\r\n");
        builder.Append("  body { font-family: 'Segoe UI', Arial, sans-serif; color: #1d2939; margin: 32px; }\r\n");
        builder.Append("  h1 { font-size: 22px; margin: 0 0 4px; }\r\n");
        builder.Append("  .bank { font-size: 13px; color: #667085; margin: 0 0 24px; }\r\n");
        builder.Append("  .meta { font-size: 13px; line-height: 1.7; margin: 0 0 24px; }\r\n");
        builder.Append("  .meta b { display: inline-block; min-width: 150px; font-weight: 600; }\r\n");
        builder.Append("  table { border-collapse: collapse; width: 100%; }\r\n");
        builder.Append("  th, td { border-bottom: 1px solid #e4e7ec; padding: 8px 10px; font-size: 13px; text-align: left; vertical-align: top; }\r\n");
        builder.Append("  th { background: #f4f6fa; font-weight: 600; }\r\n");
        builder.Append("  .num { text-align: right; white-space: nowrap; }\r\n");
        builder.Append("  .totals td { border: 1px solid #e4e7ec; }\r\n");
        builder.Append("  .totals .label { color: #667085; font-size: 12px; }\r\n");
        builder.Append("  .totals .value { font-size: 16px; font-weight: 600; }\r\n");
        builder.Append("  .in { color: #067647; }\r\n");
        builder.Append("  .out { color: #1d2939; }\r\n");
        builder.Append("  .rejected { color: #98a2b3; text-decoration: line-through; }\r\n");
        builder.Append("  .note { font-size: 12px; color: #667085; margin: 16px 0 0; }\r\n");
        builder.Append("</style>\r\n</head>\r\n<body>\r\n");

        builder.Append($"<h1>{Html(DocumentTitle)}</h1>\r\n");
        builder.Append("<p class=\"bank\">BankServiceHub — учебная автоматизированная информационная система банка</p>\r\n");

        builder.Append("<p class=\"meta\">\r\n");
        builder.Append($"  <b>Счёт</b>{Html(AccountText(statement.AccountNumber, currency))}<br>\r\n");
        builder.Append($"  <b>Период</b>{Html(PeriodText(statement.From, statement.To))}<br>\r\n");
        builder.Append($"  <b>Сформирована</b>{Html(LocalDateConverter.Format(DateTime.Now))}<br>\r\n");
        builder.Append($"  <b>Операций</b>{statement.Count}\r\n");
        builder.Append("</p>\r\n");

        builder.Append("<table class=\"totals\">\r\n<tr>\r\n");
        builder.Append($"  <td><div class=\"label\">Остаток на начало</div><div class=\"value\">{Html(MoneyConverter.Format(statement.OpeningBalance, currency))}</div></td>\r\n");
        builder.Append($"  <td><div class=\"label\">Приход</div><div class=\"value in\">{Html(MoneyConverter.Format(statement.IncomeSum, currency))}</div></td>\r\n");
        builder.Append($"  <td><div class=\"label\">Расход</div><div class=\"value\">{Html(MoneyConverter.Format(statement.OutcomeSum, currency))}</div></td>\r\n");
        builder.Append($"  <td><div class=\"label\">Остаток на конец</div><div class=\"value\">{Html(MoneyConverter.Format(statement.ClosingBalance, currency))}</div></td>\r\n");
        builder.Append("</tr>\r\n</table>\r\n");

        builder.Append("<table>\r\n<thead>\r\n<tr>\r\n");
        builder.Append("  <th>№</th><th>Дата</th><th>Тип</th><th>Контрагент</th><th>Назначение</th><th class=\"num\">Сумма</th><th class=\"num\">Остаток</th><th>Статус</th>\r\n");
        builder.Append("</tr>\r\n</thead>\r\n<tbody>\r\n");

        if (statement.Items.Count == 0)
        {
            builder.Append("<tr><td colspan=\"8\">Операций за выбранный период нет.</td></tr>\r\n");
        }

        foreach (var row in statement.Items)
        {
            var rejected = row.Status == TransactionStatus.Rejected;
            var balanceText = row.BalanceAfter is { } balance
                ? Html(MoneyConverter.Format(balance, currency))
                : "—";

            builder.Append(rejected ? "<tr class=\"rejected\">" : "<tr>");
            builder.Append($"<td>{row.Id}</td>");
            builder.Append($"<td>{Html(LocalDateConverter.Format(row.CreatedAt))}</td>");
            builder.Append($"<td>{Html(EnumRuConverter.Translate(row.Type))}</td>");
            builder.Append($"<td>{Html(Counterparty(row))}</td>");
            builder.Append($"<td>{Html(row.Purpose?.Trim())}</td>");
            builder.Append($"<td class=\"num {ClassOf(row)}\">{Html(SignedAmount(row))}</td>");
            builder.Append($"<td class=\"num\">{balanceText}</td>");
            builder.Append($"<td>{Html(EnumRuConverter.Translate(row.Status))}</td>");
            builder.Append("</tr>\r\n");
        }

        builder.Append("</tbody>\r\n</table>\r\n");
        builder.Append("<p class=\"note\">Обороты и остатки рассчитаны по успешным операциям; отклонённые операции не влияют на остаток. Документ сформирован автоматически.</p>\r\n");
        builder.Append("</body>\r\n</html>\r\n");
        return builder.ToString();
    }

    /// <summary>Номер счёта группами по четыре цифры: «BY11 BSHB 1000 0000 0000 0001».</summary>
    public static string AccountText(string number, string currency)
    {
        var groups = new List<string>(7);
        for (var i = 0; i < number.Length; i += 4)
        {
            groups.Add(number.Substring(i, Math.Min(4, number.Length - i)));
        }

        return $"{string.Join(" ", groups)} · {currency}";
    }

    /// <summary>Период выписки: «01.11.2026 — 30.11.2026».</summary>
    public static string PeriodText(DateTime from, DateTime to)
    {
        return $"{from:dd.MM.yyyy} — {to:dd.MM.yyyy}";
    }

    /// <summary>Имя файла по умолчанию: «statement_<номер>_<по>.<расширение>».</summary>
    public static string FileName(StatementDto statement, string extension)
    {
        return $"statement_{statement.AccountNumber}_{statement.To:yyyyMMdd}.{extension}";
    }

    // Контрагент: у перевода — вторая сторона (по Direction), у пополнения, платы за услугу и комиссии — банк,
    // у платежа (S16h) — поставщик услуг с лицевым счётом плательщика
    private static string Counterparty(TransactionDto row)
    {
        if (row.Type is TransactionType.Payment)
        {
            var payee = string.IsNullOrWhiteSpace(row.PayeeName) ? "Поставщик услуг" : row.PayeeName.Trim();
            return string.IsNullOrWhiteSpace(row.PayerAccount)
                ? payee
                : $"{payee} (лицевой счёт {row.PayerAccount.Trim()})";
        }

        if (row.Type is TransactionType.Deposit or TransactionType.ServiceFee or TransactionType.Commission)
        {
            return "Банк";
        }

        var name = row.Direction == "Out" ? row.ToClientName : row.FromClientName;
        return string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
    }

    // Сумма со знаком направления: «+ 1 234,50» или «− 250,00»
    private static string SignedAmount(TransactionDto row)
    {
        var sign = row.Direction == "Out" ? "−" : row.Direction == "In" ? "+" : string.Empty;
        var text = MoneyConverter.Format(row.Amount);
        return sign.Length == 0 ? text : $"{sign} {text}";
    }

    private static string ClassOf(TransactionDto row)
    {
        if (row.Status == TransactionStatus.Rejected)
        {
            return "rejected";
        }

        return row.Direction == "In" ? "in" : "out";
    }

    // Числа в культуре ru-RU (запятая) без разделителей разрядов: Excel понимает их как числа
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

    // В HTML попадают только закодированные значения: назначение платежа вводит пользователь
    private static string Html(string? value)
    {
        return WebUtility.HtmlEncode(value ?? string.Empty);
    }
}
