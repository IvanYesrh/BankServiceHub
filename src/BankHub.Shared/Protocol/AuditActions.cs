namespace BankHub.Shared.Protocol;

/// <summary>Коды действий журнала аудита.</summary>
public static class AuditActions
{
    public const string LoginSuccess = "LOGIN_SUCCESS";
    public const string LoginFailed = "LOGIN_FAILED";
    public const string LoginLocked = "LOGIN_LOCKED";
    public const string Logout = "LOGOUT";
    public const string SessionReplaced = "SESSION_REPLACED";
    public const string SessionTimeout = "SESSION_TIMEOUT";
    public const string Disconnect = "DISCONNECT";
    public const string Register = "REGISTER";
    public const string PasswordChange = "PASSWORD_CHANGE";
    public const string PasswordReset = "PASSWORD_RESET";
    public const string ProfileUpdate = "PROFILE_UPDATE";
    public const string Transfer = "TRANSFER";
    public const string Deposit = "DEPOSIT";
    public const string LimitChange = "LIMIT_CHANGE";
    public const string ServiceCreate = "SERVICE_CREATE";
    public const string ServiceUpdate = "SERVICE_UPDATE";
    public const string ServiceDisconnect = "SERVICE_DISCONNECT";

    /// <summary>Списание абонентской платы за подключение сервиса (расширение S16a).</summary>
    public const string ServiceFee = "SERVICE_FEE";

    /// <summary>Ежемесячное начисление за сервис или приостановка обслуживания (расширение S16b).</summary>
    public const string ServiceCharge = "SERVICE_CHARGE";

    /// <summary>Выдача одноразового кода подтверждения операции (расширение S16f).</summary>
    public const string OtpIssue = "OTP_ISSUE";

    /// <summary>Успешная проверка одноразового кода (расширение S16f).</summary>
    public const string OtpSuccess = "OTP_SUCCESS";

    /// <summary>Неверный или просроченный одноразовый код (расширение S16f).</summary>
    public const string OtpFailed = "OTP_FAILED";
    public const string ApplicationCreate = "APPLICATION_CREATE";
    public const string ApplicationReview = "APPLICATION_REVIEW";
    public const string ApplicationApprove = "APPLICATION_APPROVE";
    public const string ApplicationReject = "APPLICATION_REJECT";

    /// <summary>Возврат заявки из работы в очередь (оператор, расширение S17).</summary>
    public const string ApplicationRelease = "APPLICATION_RELEASE";

    /// <summary>Отзыв заявки клиентом (расширение S17).</summary>
    public const string ApplicationCancel = "APPLICATION_CANCEL";
    public const string ClientBlock = "CLIENT_BLOCK";
    public const string ClientUnblock = "CLIENT_UNBLOCK";

    /// <summary>Проверка клиента оператором (расширение S16g).</summary>
    public const string ClientVerify = "CLIENT_VERIFY";

    /// <summary>Платёж в пользу поставщика услуг (расширение S16h).</summary>
    public const string Payment = "PAYMENT";

    /// <summary>Удаление шаблона платежа (расширение S16h).</summary>
    public const string PaymentTemplateDelete = "PAYMENT_TEMPLATE_DELETE";

    /// <summary>Автоплатёж, выполненный планировщиком (расширение S16i); отказ — результат Failure.</summary>
    public const string AutoPayment = "AUTO_PAYMENT";

    /// <summary>Создание, изменение или удаление расписания автоплатежа (расширение S16i).</summary>
    public const string AutoPaymentEdit = "AUTO_PAYMENT_EDIT";

    /// <summary>Выпуск виртуальной карты (расширение S16j).</summary>
    public const string CardIssue = "CARD_ISSUE";

    /// <summary>Блокировка виртуальной карты клиентом (расширение S16j).</summary>
    public const string CardBlock = "CARD_BLOCK";

    /// <summary>Разблокировка виртуальной карты клиентом (расширение S16j).</summary>
    public const string CardUnblock = "CARD_UNBLOCK";

    /// <summary>Показ полных реквизитов карты её владельцу (расширение S17).</summary>
    public const string CardReveal = "CARD_REVEAL";

    /// <summary>Оплата с виртуальной карты в пользу поставщика услуг (расширение S17).</summary>
    public const string CardPay = "CARD_PAY";
    /// <summary>Новый CVV карты отправлен клиенту в SMS (расширение S18).</summary>
    public const string CardCvvSms = "CARD_CVV_SMS";

    public const string UserCreate = "USER_CREATE";
    public const string UserUpdate = "USER_UPDATE";
    public const string UserBlock = "USER_BLOCK";
    public const string UserUnblock = "USER_UNBLOCK";
    public const string AccessDenied = "ACCESS_DENIED";
}
