namespace BankHub.Shared;

/// <summary>Общие константы системы, используемые и сервером, и клиентом.</summary>
public static class Constants
{
    public const int DefaultPort = 5050;
    public const int MaxFrameBytes = 4_194_304;
    public const decimal MaxTransferAmount = 100_000m;
    public const decimal MaxDailyLimit = 1_000_000m;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 200;
    public const int StatementMaxRows = 1000;
    public const int StatementMaxDays = 366;
    public const int ReportMaxDays = 366;
    public const int PingIntervalSeconds = 30;
    public const int RequestTimeoutSeconds = 10;
    public const int ConnectTimeoutSeconds = 5;

    /// <summary>Длина одноразового кода подтверждения операции (расширение S16f).</summary>
    public const int OtpCodeLength = 6;

    /// <summary>Срок действия одноразового кода, минуты (расширение S16f).</summary>
    public const int OtpTtlMinutes = 5;

    /// <summary>Число неверных вводов кода, после которых код блокируется (расширение S16f).</summary>
    public const int OtpMaxAttempts = 3;

    /// <summary>Допустимые коды валют счетов.</summary>
    public static readonly string[] Currencies = ["BYN", "USD", "EUR"];

    /// <summary>Фиксированный список категорий сервисов.</summary>
    public static readonly string[] ServiceCategories = ["Основные", "Информирование", "Платежи", "Карты", "Поддержка"];

    /// <summary>Категории поставщиков услуг для платежей (расширение S16h).</summary>
    public static readonly string[] PayeeCategories = ["Коммунальные услуги", "Связь и интернет", "Городской транспорт", "Образование", "Прочее"];

    /// <summary>Максимальная длина лицевого счёта плательщика у поставщика (расширение S16h).</summary>
    public const int PayerAccountMaxLength = 30;

    /// <summary>Допустимые периоды автоплатежа в днях (расширение S16i).</summary>
    public static readonly int[] AutoPaymentPeriods = [7, 14, 30];

    /// <summary>Через сколько часов планировщик повторяет автоплатёж после неудачи (расширение S16i).</summary>
    public const int AutoPaymentRetryHours = 24;

    /// <summary>Срок действия виртуальной карты в годах (расширение S16j).</summary>
    public const int CardValidityYears = 3;

    /// <summary>Сколько виртуальных карт может выпустить один клиент (расширение S16j).</summary>
    public const int MaxCardsPerClient = 3;

    /// <summary>Максимальная длина причины блокировки карты (расширение S16j).</summary>
    public const int CardBlockReasonMaxLength = 100;

    /// <summary>Сколько раз в сутки клиент может запросить новый CVV карты в SMS (расширение S18).</summary>
    public const int CvvSmsDailyLimit = 3;
}
