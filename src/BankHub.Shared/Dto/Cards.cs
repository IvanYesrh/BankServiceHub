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

/// <summary>
/// Реквизиты карты для её владельца (cards.reveal, расширение S17): полный номер и срок действия.
/// CVV не хранится в открытом виде и повторно не показывается — только один раз при выпуске.
/// </summary>
public class CardRevealDto
{
    public int Id { get; set; }

    /// <summary>Полный 16-значный номер карты.</summary>
    public string Number { get; set; } = string.Empty;

    public string HolderName { get; set; } = string.Empty;

    /// <summary>Срок действия в формате MM.yyyy.</summary>
    public string Expiry { get; set; } = string.Empty;

    public string Currency { get; set; } = string.Empty;

    public string AccountNumber { get; set; } = string.Empty;

    public CardStatus Status { get; set; }
}

/// <summary>
/// Результат выпуска карты (cards.issue): сама карта и её CVV. CVV передаётся только в этом ответе —
/// на сервере хранится лишь его хеш, поэтому второй раз показать код нельзя.
/// </summary>
public class IssueCardResult
{
    public CardDto Card { get; set; } = new();

    /// <summary>Трёхзначный код проверки карты (показывается один раз).</summary>
    public string Cvv { get; set; } = string.Empty;
}

/// <summary>
/// Оплата с виртуальной карты в пользу поставщика услуг (cards.pay, расширение S17): деньги списываются
/// со счёта, к которому привязана карта. CVV обязателен, как при оплате в интернете.
/// </summary>
public class CardPayRequest
{
    public int CardId { get; set; }

    /// <summary>CVV карты, известный только её владельцу.</summary>
    public string Cvv { get; set; } = string.Empty;

    public int PayeeId { get; set; }

    /// <summary>Лицевой счёт плательщика у поставщика услуг.</summary>
    public string PayerAccount { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string? Purpose { get; set; }

    /// <summary>Одноразовый код подтверждения, если сумма достигает порога.</summary>
    public string? Code { get; set; }

    /// <summary>Ключ идемпотентности: повтор запроса с тем же ключом не создаёт вторую операцию.</summary>
    public string? RequestId { get; set; }
}

/// <summary>
/// Запрос нового CVV карты в SMS (cards.cvvRequest, расширение S18). Без кода сервер выдаёт одноразовый
/// код подтверждения и отвечает OTP_REQUIRED; с кодом — выпускает новый CVV и отправляет его в SMS.
/// </summary>
public class CardCvvRequest
{
    public int CardId { get; set; }

    /// <summary>Одноразовый код подтверждения запроса.</summary>
    public string? Code { get; set; }
}

/// <summary>Результат отправки нового CVV: сам код в ответ не приходит, он доставляется только в SMS.</summary>
public class CardCvvResultDto
{
    public int CardId { get; set; }

    public string MaskedNumber { get; set; } = string.Empty;

    /// <summary>Номер телефона клиента, на который отправлено сообщение.</summary>
    public string Phone { get; set; } = string.Empty;

    public DateTime SentAt { get; set; }

    /// <summary>Сколько запросов CVV осталось у клиента до конца суток.</summary>
    public int RemainingToday { get; set; }
}
