namespace BankHub.Shared;

/// <summary>Роль пользователя системы.</summary>
public enum Role
{
    Customer = 1,
    Operator = 2,
    Administrator = 3
}

/// <summary>Статус учётной записи пользователя.</summary>
public enum UserStatus
{
    Active = 1,
    Blocked = 2
}

/// <summary>Тип заявки клиента.</summary>
public enum ApplicationType
{
    ConnectService = 1,
    OpenAccount = 2
}

/// <summary>Статус заявки клиента.</summary>
public enum ApplicationStatus
{
    New = 1,
    InReview = 2,
    Approved = 3,
    Rejected = 4,

    /// <summary>Отозвана клиентом до решения банка (расширение S17).</summary>
    Cancelled = 5
}

/// <summary>
/// Статус подключения сервиса у клиента. Suspended — расширение S16b: плата не списана из-за
/// нехватки средств, обслуживание приостановлено до пополнения счёта.
/// </summary>
public enum ClientServiceStatus
{
    Active = 1,
    Disconnected = 2,
    Suspended = 3
}

/// <summary>Результат ежемесячного начисления за сервис (расширение S16b).</summary>
public enum ServiceChargeStatus
{
    Paid = 1,
    Failed = 2
}

/// <summary>
/// Тип банковской операции. ServiceFee — расширение S16a: абонентская плата за онлайн-сервис,
/// списывается со счёта клиента при подключении сервиса и ежемесячно. Commission — расширение S16c:
/// комиссия банка за перевод другому клиенту, отдельная операция списания со счёта отправителя.
/// </summary>
public enum TransactionType
{
    Transfer = 1,
    Deposit = 2,
    ServiceFee = 3,
    Commission = 4,

    /// <summary>Платёж в пользу поставщика услуг (расширение S16h).</summary>
    Payment = 5
}

/// <summary>Статус банковской операции.</summary>
public enum TransactionStatus
{
    Success = 1,
    Rejected = 2
}

/// <summary>Результат действия в журнале аудита.</summary>
public enum AuditResult
{
    Success = 1,
    Failure = 2
}

/// <summary>
/// Канал доставки уведомления (расширение S16d). InApp — карточка в приложении (по умолчанию),
/// Sms — отправленное SMS-сообщение, запись журнала «СМС-центр» (не влияет на счётчик непрочитанных).
/// </summary>
public enum NotificationChannel
{
    InApp = 1,
    Sms = 2
}

/// <summary>Тип уведомления пользователю.</summary>
public enum NotificationType
{
    ApplicationStatus = 1,
    TransferIn = 2,
    Deposit = 3,
    System = 4,
    ServiceFee = 5,

    /// <summary>Код подтверждения операции (расширение S16f); приходит только каналом Sms.</summary>
    Otp = 6,

    /// <summary>Платёж в пользу поставщика услуг выполнен (расширение S16h).</summary>
    Payment = 7,

    /// <summary>Выпуск, блокировка или разблокировка виртуальной карты (расширение S16j).</summary>
    Card = 8,

    /// <summary>Код безопасности карты (CVV), отправленный в SMS (расширение S18); приходит только каналом Sms.</summary>
    CardSecurityCode = 9
}

/// <summary>
/// Статус проверки клиента банком (расширение S16g, KYC). Новый клиент регистрируется со статусом
/// Pending и до проверки оператором не может выполнять денежные операции; Rejected — зарезервирован
/// для отказа в обслуживании по итогам проверки.
/// </summary>
public enum ClientStatus
{
    /// <summary>Заявка на обслуживание ещё не проверена оператором.</summary>
    Pending = 1,

    /// <summary>Клиент проверен, операции по счетам разрешены.</summary>
    Verified = 2,

    /// <summary>В обслуживании отказано (в текущей версии не выставляется).</summary>
    Rejected = 3
}

/// <summary>
/// Статус виртуальной карты (расширение S16j). В базе хранятся только Active и Blocked:
/// Expired — вычисляемое состояние для карты, у которой истёк срок действия.
/// </summary>
public enum CardStatus
{
    /// <summary>Карта действует, операции по ней разрешены.</summary>
    Active = 1,

    /// <summary>Карта заблокирована клиентом: операции приостановлены до разблокировки.</summary>
    Blocked = 2,

    /// <summary>Срок действия карты истёк (в базе не хранится, вычисляется по ExpiresAt).</summary>
    Expired = 3
}
