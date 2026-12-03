using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка списка автоплатежей (расширение S16i): поставщик, лицевой счёт, сумма, период, дата ближайшего
/// списания и кнопки «Включить/Выключить» и «Удалить».
/// </summary>
public sealed class AutoPaymentRowViewModel
{
    private readonly Func<AutoPaymentRowViewModel, Task> _toggle;

    /// <summary>Создаёт строку по автоплатежу из payments.schedules; toggle переключает активность.</summary>
    public AutoPaymentRowViewModel(AutoPaymentDto item, Func<AutoPaymentRowViewModel, Task> toggle)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(toggle);

        Item = item;
        _toggle = toggle;
        ToggleCommand = new AsyncRelayCommand(_ => _toggle(this));
    }

    /// <summary>Автоплатёж с сервера.</summary>
    public AutoPaymentDto Item { get; }

    /// <summary>Идентификатор автоплатежа (для payments.scheduleSave и payments.scheduleDelete).</summary>
    public int Id => Item.Id;

    /// <summary>Название поставщика услуг.</summary>
    public string PayeeName => Item.PayeeName;

    /// <summary>Лицевой счёт плательщика у поставщика.</summary>
    public string PayerAccount => Item.PayerAccount;

    /// <summary>Сумма одного списания: «25,60 BYN».</summary>
    public string AmountText => MoneyConverter.Format(Item.Amount, Item.Currency);

    /// <summary>Период между платежами: «каждые 30 дней».</summary>
    public string PeriodText => $"каждые {Item.PeriodDays} дней";

    /// <summary>Счёт списания: «…0001 · BYN».</summary>
    public string AccountText => $"…{Tail(Item.AccountNumber)} · {Item.Currency}";

    /// <summary>Дата ближайшего списания.</summary>
    public string NextRunText => $"Следующее списание: {LocalDateConverter.Format(Item.NextRunAt, dateOnly: true)}";

    /// <summary>Результат последнего исполнения или отметка, что платежей ещё не было.</summary>
    public string LastRunText => Item.LastRunAt is { } lastRun
        ? $"Последнее: {LocalDateConverter.Format(lastRun, dateOnly: true)} · {Item.LastResult ?? "—"}"
        : "Ещё не выполнялся";

    /// <summary>Автоплатёж включён.</summary>
    public bool IsActive => Item.IsActive;

    /// <summary>Статус в бейдже: «Включён» или «Выключен».</summary>
    public string StatusText => Item.IsActive ? "Включён" : "Выключен";

    /// <summary>Подпись кнопки переключения.</summary>
    public string ToggleText => Item.IsActive ? "Выключить" : "Включить";

    /// <summary>Кнопка «Включить/Выключить»: запрос payments.scheduleSave уходит в фоне.</summary>
    public AsyncRelayCommand ToggleCommand { get; }

    private static string Tail(string? number)
    {
        return number is { Length: > 4 } ? number[^4..] : number ?? "—";
    }
}
