namespace BankHub.Shared.Dto;

/// <summary>
/// Виртуальная карта клиента (расширение S16j): маскированный номер, держатель, срок действия,
/// привязанный счёт и статус. Полный номер карты и CVV по протоколу не передаются.
/// </summary>
public class CardDto
{
    public int Id { get; set; }

    /// <summary>Счёт, к которому привязана карта.</summary>
    public int AccountId { get; set; }

    /// <summary>Номер счёта для показа: «BY11 BSHB …0001».</summary>
    public string AccountNumber { get; set; } = string.Empty;

    /// <summary>Валюта карты — валюта счёта.</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>Маскированный номер: «**** **** **** 1234».</summary>
    public string MaskedNumber { get; set; } = string.Empty;

    /// <summary>Держатель карты (ФИО клиента).</summary>
    public string HolderName { get; set; } = string.Empty;

    /// <summary>Срок действия: последний день месяца окончания.</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Статус: действует, заблокирована или истекла (вычисляется по сроку).</summary>
    public CardStatus Status { get; set; }

    /// <summary>Причина блокировки, если карту заблокировал клиент.</summary>
    public string? BlockReason { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>Выпуск виртуальной карты (cards.issue, расширение S16j): карта привязывается к счёту клиента.</summary>
public class IssueCardRequest
{
    public int AccountId { get; set; }
}

/// <summary>Блокировка или разблокировка карты (cards.setBlocked, расширение S16j).</summary>
public class CardBlockRequest
{
    public int Id { get; set; }

    /// <summary>true — заблокировать, false — разблокировать.</summary>
    public bool IsBlocked { get; set; }

    /// <summary>Причина блокировки (необязательно, до Constants.CardBlockReasonMaxLength символов).</summary>
    public string? Reason { get; set; }
}
