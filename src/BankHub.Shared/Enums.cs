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
    Rejected = 4
}

/// <summary>Статус подключения сервиса у клиента.</summary>
public enum ClientServiceStatus
{
    Active = 1,
    Disconnected = 2
}

/// <summary>
/// Тип банковской операции. ServiceFee — расширение S16a: абонентская плата за онлайн-сервис,
/// списывается со счёта клиента при подключении сервиса.
/// </summary>
public enum TransactionType
{
    Transfer = 1,
    Deposit = 2,
    ServiceFee = 3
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

/// <summary>Тип уведомления пользователю.</summary>
public enum NotificationType
{
    ApplicationStatus = 1,
    TransferIn = 2,
    Deposit = 3,
    System = 4,
    ServiceFee = 5
}
