using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Pages;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог «Выписка по счёту» (расширение S16e): период, остатки на начало и конец, обороты за период,
/// список операций и экспорт документа в CSV и HTML. Кнопка «Сформировать» окно не закрывает,
/// поэтому подтверждением диалога всегда возвращается false.
/// </summary>
public sealed class StatementDialogViewModel : DialogViewModel
{
    private const string CsvFilter = "CSV (*.csv)|*.csv";
    private const string HtmlFilter = "HTML (*.html)|*.html";
    private const string HtmlExtension = "html";
    private const string CsvExtension = "csv";

    private readonly AccountDto _account;
    private readonly AsyncRelayCommand _exportCsvCommand;
    private readonly AsyncRelayCommand _exportHtmlCommand;
    private DateTime? _from;
    private DateTime? _to;
    private string? _periodError;
    private string? _fileError;
    private string? _message;
    private bool _hasStatement;
    private StatementDto? _statement;

    /// <summary>Создаёт диалог для выбранного счёта; период по умолчанию — из фильтров истории или 30 дней.</summary>
    public StatementDialogViewModel(AccountDto account, DateTime? from, DateTime? to)
    {
        ArgumentNullException.ThrowIfNull(account);

        _account = account;
        var lastDay = to?.Date ?? DateTime.Today;
        _from = from?.Date ?? lastDay.AddDays(-29);
        _to = lastDay;

        Rows = [];
        _exportCsvCommand = new AsyncRelayCommand(_ => ExportAsync(CsvExtension));
        _exportHtmlCommand = new AsyncRelayCommand(_ => ExportAsync(HtmlExtension));
        AccountText = StatementDocuments.AccountText(account.Number, account.Currency);
    }

    /// <inheritdoc />
    public override string Title => StatementDocuments.DocumentTitle;

    /// <inheritdoc />
    public override string ConfirmText => "Сформировать";

    /// <inheritdoc />
    public override string CancelText => "Закрыть";

    /// <summary>Счёт выписки: «BY11 BSHB 1000 0000 0000 0001 · BYN».</summary>
    public string AccountText { get; }

    /// <summary>Начало периода выписки.</summary>
    public DateTime? From
    {
        get => _from;
        set => SetProperty(ref _from, value);
    }

    /// <summary>Конец периода выписки (включая день).</summary>
    public DateTime? To
    {
        get => _to;
        set => SetProperty(ref _to, value);
    }

    /// <summary>Ошибка периода под полями дат.</summary>
    public string? PeriodError
    {
        get => _periodError;
        private set
        {
            if (SetProperty(ref _periodError, value))
            {
                OnPropertyChanged(nameof(HasPeriodError));
            }
        }
    }

    /// <summary>Есть ли ошибка периода.</summary>
    public bool HasPeriodError => !string.IsNullOrEmpty(_periodError);

    /// <summary>Ошибка сохранения файла (нет прав, занят файл).</summary>
    public string? FileError
    {
        get => _fileError;
        private set
        {
            if (SetProperty(ref _fileError, value))
            {
                OnPropertyChanged(nameof(HasFileError));
            }
        }
    }

    /// <summary>Есть ли ошибка сохранения файла.</summary>
    public bool HasFileError => !string.IsNullOrEmpty(_fileError);

    /// <summary>Подтверждение сохранения файла: «Файл сохранён: statement_…html».</summary>
    public string? Message
    {
        get => _message;
        private set
        {
            if (SetProperty(ref _message, value))
            {
                OnPropertyChanged(nameof(HasMessage));
            }
        }
    }

    /// <summary>Есть ли сообщение об успешном сохранении.</summary>
    public bool HasMessage => !string.IsNullOrEmpty(_message);

    /// <summary>Выписка сформирована: показываются итоги и доступен экспорт.</summary>
    public bool HasStatement
    {
        get => _hasStatement;
        private set
        {
            if (SetProperty(ref _hasStatement, value))
            {
                OnPropertyChanged(nameof(HasNoStatement));
            }
        }
    }

    /// <summary>Выписка ещё не сформирована (подсказка вместо таблицы итогов).</summary>
    public bool HasNoStatement => !_hasStatement;

    /// <summary>Операции выписки по возрастанию даты.</summary>
    public ObservableCollection<TransactionRowViewModel> Rows { get; }

    /// <summary>Есть ли операции в выписке.</summary>
    public bool HasRows => Rows.Count > 0;

    /// <summary>Остаток на начало периода.</summary>
    public string OpeningText { get; private set; } = "—";

    /// <summary>Оборот по приходу за период.</summary>
    public string IncomeText { get; private set; } = "—";

    /// <summary>Оборот по расходу за период.</summary>
    public string OutcomeText { get; private set; } = "—";

    /// <summary>Остаток на конец периода.</summary>
    public string ClosingText { get; private set; } = "—";

    /// <summary>Подпись периода и числа операций: «01.11.2026 — 30.11.2026, операций: 4».</summary>
    public string SummaryText { get; private set; } = string.Empty;

    /// <summary>Кнопка «Экспорт CSV» — файл по п. 10.4 ТЗ.</summary>
    public ICommand ExportCsvCommand => _exportCsvCommand;

    /// <summary>Кнопка «Экспорт HTML» — документ для чтения и печати.</summary>
    public ICommand ExportHtmlCommand => _exportHtmlCommand;

    /// <summary>Строит выписку по введённому периоду; окно остаётся открытым.</summary>
    public override async Task<bool> ConfirmAsync()
    {
        FileError = null;
        Message = null;

        var error = ValidatePeriod();
        if (error is not null)
        {
            PeriodError = error;
            return false;
        }

        PeriodError = null;
        IsBusy = true;
        try
        {
            var statement = await AppState.Api.AccountsStatementAsync(new StatementQuery
            {
                AccountId = _account.Id,
                From = CalendarDate.Normalize(_from!.Value),
                To = CalendarDate.Normalize(_to!.Value)
            });
            Apply(statement);
        }
        finally
        {
            IsBusy = false;
        }

        return false;
    }

    // Период проверяется на клиенте теми же правилами, что и на сервере: пустые даты, порядок и длина
    private string? ValidatePeriod()
    {
        if (_from is null || _to is null)
        {
            return "Укажите даты «С» и «По».";
        }

        if (_to.Value.Date < _from.Value.Date)
        {
            return "Дата «С» позже даты «По».";
        }

        if ((_to.Value.Date - _from.Value.Date).TotalDays + 1 > Constants.StatementMaxDays)
        {
            return $"Период выписки не более {Constants.StatementMaxDays} дней.";
        }

        return null;
    }

    private void Apply(StatementDto statement)
    {
        ArgumentNullException.ThrowIfNull(statement);

        _statement = statement;
        Rows.Clear();
        foreach (var item in statement.Items)
        {
            Rows.Add(TransactionRowViewModel.From(item));
        }

        var currency = statement.Currency;
        OpeningText = MoneyConverter.Format(statement.OpeningBalance, currency);
        IncomeText = MoneyConverter.Format(statement.IncomeSum, currency);
        OutcomeText = MoneyConverter.Format(statement.OutcomeSum, currency);
        ClosingText = MoneyConverter.Format(statement.ClosingBalance, currency);
        SummaryText = $"{StatementDocuments.PeriodText(statement.From, statement.To)}, операций: {statement.Count}";

        HasStatement = true;
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(OpeningText));
        OnPropertyChanged(nameof(IncomeText));
        OnPropertyChanged(nameof(OutcomeText));
        OnPropertyChanged(nameof(ClosingText));
        OnPropertyChanged(nameof(SummaryText));
    }

    // Экспорт запрашивает выписку у сервера с признаком ForExport: так сервер проверяет,
    // что у клиента активен сервис «Электронные выписки» (расширение S17)
    private async Task ExportAsync(string extension)
    {
        if (_statement is null)
        {
            Message = "Сначала сформируйте выписку.";
            FileError = null;
            return;
        }

        var isHtml = extension == HtmlExtension;
        var path = FileDialogService.Instance.PickSavePath(
            StatementDocuments.FileName(_statement, extension),
            isHtml ? HtmlFilter : CsvFilter);
        if (path is null)
        {
            return;
        }

        string content;
        try
        {
            var statement = await AppState.Api.AccountsStatementAsync(new StatementQuery
            {
                AccountId = _account.Id,
                From = CalendarDate.Normalize(_from!.Value),
                To = CalendarDate.Normalize(_to!.Value),
                ForExport = true
            });
            content = isHtml
                ? StatementDocuments.BuildHtml(statement)
                : StatementDocuments.BuildCsv(statement.Items);
        }
        catch (ApiException ex)
        {
            FileError = ex.Message;
            Message = null;
            return;
        }

        try
        {
            // UTF-8 с BOM: HTML открывается в браузере, CSV — в Excel без «кракозябр» (п. 10.4 ТЗ)
            await File.WriteAllTextAsync(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FileError = $"Не удалось сохранить файл: {ex.Message}";
            Message = null;
            return;
        }

        FileError = null;
        Message = $"Файл сохранён: {Path.GetFileName(path)}";
    }
}
