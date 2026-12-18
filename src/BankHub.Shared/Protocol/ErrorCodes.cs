namespace BankHub.Shared.Protocol;

/// <summary>Коды ошибок протокола. NetworkTimeout и NetworkError формируются только на клиенте и по сети не передаются.</summary>
public static class ErrorCodes
{
    public const string BadRequest = "BAD_REQUEST";
    public const string Validation = "VALIDATION";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string AccountBlocked = "ACCOUNT_BLOCKED";
    public const string InsufficientFunds = "INSUFFICIENT_FUNDS";
    public const string LimitExceeded = "LIMIT_EXCEEDED";
    public const string CurrencyMismatch = "CURRENCY_MISMATCH";

    /// <summary>Операция требует одноразового кода подтверждения (расширение S16f).</summary>
    public const string OtpRequired = "OTP_REQUIRED";

    /// <summary>Клиент ещё не проверен банком, денежные операции недоступны (расширение S16g).</summary>
    public const string ClientNotVerified = "CLIENT_NOT_VERIFIED";
    /// <summary>Функция доступна только при активном подключении платного сервиса (расширение S17).</summary>
    public const string ServiceNotActive = "SERVICE_NOT_ACTIVE";

    public const string InternalError = "INTERNAL_ERROR";
    public const string NetworkTimeout = "NETWORK_TIMEOUT";
    public const string NetworkError = "NETWORK_ERROR";
}
