using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Часть 2 страницы «Счета и операции»: фильтры истории (период, тип, статус) и её загрузка
/// с постраничной навигацией. Вынесена отдельным файлом по п. 11.1 ТЗ.
/// </summary>
public sealed partial class AccountsViewModel
{
    private DateTime? _fromDate;
    private DateTime? _toDate;
    private int _typeIndex;
    private int _statusIndex;

    /// <summary>Начало периода истории; null — без ограничения.</summary>
    public DateTime? FromDate
    {
        get => _fromDate;
        set => SetProperty(ref _fromDate, value);
    }

    /// <summary>Конец периода истории (включая день); null — без ограничения.</summary>
    public DateTime? ToDate
    {
        get => _toDate;
        set => SetProperty(ref _toDate, value);
    }

    /// <summary>Индекс фильтра типа: 0 — все, 1 — перевод, 2 — пополнение.</summary>
    public int TypeIndex
    {
        get => _typeIndex;
        set => SetProperty(ref _typeIndex, value);
    }

    /// <summary>Индекс фильтра статуса: 0 — все, 1 — успешно, 2 — отклонена.</summary>
    public int StatusIndex
    {
        get => _statusIndex;
        set => SetProperty(ref _statusIndex, value);
    }

    // Тип и статус фильтра в виде перечислений: null означает «Все»
    private TransactionType? SelectedType => _typeIndex switch
    {
        1 => TransactionType.Transfer,
        2 => TransactionType.Deposit,
        3 => TransactionType.ServiceFee,
        4 => TransactionType.Commission,
        5 => TransactionType.Payment,
        _ => null
    };

    private TransactionStatus? SelectedStatus => _statusIndex switch
    {
        1 => TransactionStatus.Success,
        2 => TransactionStatus.Rejected,
        _ => null
    };

    private async Task ApplyFiltersAsync()
    {
        if (_fromDate is { } from && _toDate is { } to && from.Date > to.Date)
        {
            ToastService.Instance.Warning("Проверьте период", "Дата «С» позже даты «По».");
            return;
        }

        Pager.Reset();
        await ReloadHistorySafeAsync();
    }

    private async Task ResetFiltersAsync()
    {
        FromDate = null;
        ToDate = null;
        TypeIndex = 0;
        StatusIndex = 0;
        Pager.Reset();
        await ReloadHistorySafeAsync();
    }

    // Загрузка для пагинатора: тост показываем сами, исключение пробрасываем, чтобы пагинатор вернул страницу
    private async Task ReloadHistoryForPagerAsync()
    {
        try
        {
            await LoadHistoryAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            throw;
        }
    }

    private async Task ReloadHistorySafeAsync()
    {
        try
        {
            await LoadHistoryAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    private async Task LoadHistoryAsync()
    {
        if (_selectedAccount is not { } account)
        {
            Operations.Clear();
            Pager.TotalCount = 0;
            OnPropertyChanged(nameof(HasOperations));
            return;
        }

        // запрос всегда по счёту: тогда сервер заполняет Direction и BalanceAfter (остаток после операции)
        var result = await AppState.Api.AccountsTransactionsAsync(new TransactionsQuery
        {
            AccountId = account.Id,
            Page = Pager.Page,
            PageSize = Pager.PageSize,
            From = _fromDate is { } from ? CalendarDate.Normalize(from) : null,
            To = _toDate is { } to ? CalendarDate.Normalize(to) : null,
            Type = SelectedType,
            Status = SelectedStatus
        });

        Operations.Clear();
        foreach (var item in result.Items)
        {
            Operations.Add(TransactionRowViewModel.From(item));
        }

        Pager.TotalCount = result.TotalCount;
        OnPropertyChanged(nameof(HasOperations));
    }
}
