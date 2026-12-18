using System.Globalization;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Карточка виртуальной карты на странице «Карты» (расширение S16j): маска номера, держатель, срок
/// действия, привязанный счёт и состояние. Заблокированную карту можно разблокировать, истёкшую —
/// нельзя: она остаётся в списке только для истории.
/// </summary>
public sealed class CardRowViewModel
{
    /// <summary>Создаёт карточку по карте из cards.my.</summary>
    public CardRowViewModel(CardDto item)
    {
        ArgumentNullException.ThrowIfNull(item);
        Item = item;
    }

    /// <summary>Карта с сервера.</summary>
    public CardDto Item { get; }

    /// <summary>Идентификатор карты (для cards.setBlocked).</summary>
    public int Id => Item.Id;

    /// <summary>Маскированный номер: «**** **** **** 1234».</summary>
    public string MaskedNumber => Item.MaskedNumber;

    /// <summary>Держатель карты.</summary>
    public string HolderName => Item.HolderName;

    /// <summary>Срок действия: «12/29».</summary>
    public string ExpiryText => Item.ExpiresAt.ToString("MM/yy", CultureInfo.InvariantCulture);

    /// <summary>Счёт карты: «BY11 BSHB 1000 0000 0000 0001 · BYN».</summary>
    public string AccountText => $"{AccountNumberFormatter.Format(Item.AccountNumber)} · {Item.Currency}";

    /// <summary>Статус словами: «Действует», «Заблокирована», «Истекла».</summary>
    public string StatusText => Item.Status switch
    {
        CardStatus.Active => "Действует",
        CardStatus.Blocked => "Заблокирована",
        CardStatus.Expired => "Истекла",
        _ => Item.Status.ToString()
    };

    /// <summary>Причина блокировки, если её указали.</summary>
    public string? ReasonText => string.IsNullOrWhiteSpace(Item.BlockReason) ? null : $"Причина: {Item.BlockReason}";

    /// <summary>Карта действует.</summary>
    public bool IsActive => Item.Status == CardStatus.Active;

    /// <summary>Карта заблокирована клиентом.</summary>
    public bool IsBlocked => Item.Status == CardStatus.Blocked;

    /// <summary>Карта истекла: менять статус нельзя.</summary>
    public bool IsExpired => Item.Status == CardStatus.Expired;

    /// <summary>Реквизиты можно показать: у карты не истёк срок (расширение S17).</summary>
    public bool CanReveal => !IsExpired;

    /// <summary>Оплата с карты доступна: карта действует и привязана к счёту в BYN (расширение S17).</summary>
    public bool CanPay => IsActive && Item.Currency == "BYN";

    /// <summary>Новый CVV можно запросить в SMS: срок действия карты ещё не истёк (расширение S18).</summary>
    public bool CanRequestCvv => !IsExpired;

    /// <summary>Подпись состояния для бейджа: «Действует» / «Заблокирована» / «Истекла».</summary>
    public string StateText => IsExpired ? "Истекла" : IsBlocked ? "Заблокирована" : "Действует";
}
