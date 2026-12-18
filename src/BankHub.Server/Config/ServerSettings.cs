using System.Text.Json;

namespace BankHub.Server.Config;

/// <summary>Настройки сервера, считываемые из appsettings.json.</summary>
public sealed class ServerSettings
{
    private static readonly JsonSerializerOptions LoadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>Сетевые параметры.</summary>
    public ServerSection Server { get; set; } = new();

    /// <summary>Параметры базы данных.</summary>
    public DatabaseSection Database { get; set; } = new();

    /// <summary>Параметры безопасности.</summary>
    public SecuritySection Security { get; set; } = new();

    /// <summary>Лимиты по умолчанию.</summary>
    public LimitsSection Limits { get; set; } = new();

    /// <summary>Ежемесячные начисления за сервисы (расширение S16b).</summary>
    public BillingSection Billing { get; set; } = new();

    /// <summary>Комиссия за перевод другому клиенту (расширение S16c).</summary>
    public CommissionSection Commission { get; set; } = new();

    /// <summary>Одноразовые коды подтверждения операций (расширение S16f).</summary>
    public OtpSection Otp { get; set; } = new();

    /// <summary>Автоплатежи по расписанию (расширение S16i).</summary>
    public AutoPaymentSection AutoPayments { get; set; } = new();

    /// <summary>Загружает настройки из JSON-файла.</summary>
    /// <param name="path">Путь к appsettings.json.</param>
    public static ServerSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Не найден файл настроек: {path}", path);
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<ServerSettings>(json, LoadOptions)
               ?? throw new InvalidDataException("Файл настроек пуст.");
    }
}

/// <summary>Секция «Server»: сеть и соединения.</summary>
public sealed class ServerSection
{
    public string Host { get; set; } = "0.0.0.0";
    public int Port { get; set; } = 5050;
    public int MaxConnections { get; set; } = 200;
    public int IdleSessionMinutes { get; set; } = 15;
    public int ReadTimeoutSeconds { get; set; } = 90;
}

/// <summary>Секция «Database»: подключение к SQL Server.</summary>
public sealed class DatabaseSection
{
    public string ConnectionString { get; set; } =
        "Server=(localdb)\\MSSQLLocalDB;Database=BankServiceHub;Trusted_Connection=True;TrustServerCertificate=True";
}

/// <summary>Секция «Security»: блокировка после неудачных входов.</summary>
public sealed class SecuritySection
{
    public int MaxFailedAttempts { get; set; } = 3;
    public int LockMinutes { get; set; } = 5;
}

/// <summary>Секция «Billing»: период начислений и интервал планировщика (расширение S16b).</summary>
public sealed class BillingSection
{
    /// <summary>Как часто планировщик проверяет начисления, секунды.</summary>
    public int CheckIntervalSeconds { get; set; } = 60;

    /// <summary>Период между начислениями, дни.</summary>
    public int PeriodDays { get; set; } = 30;

    /// <summary>Через сколько часов повторять попытку при нехватке средств.</summary>
    public int RetryHours { get; set; } = 24;
}

/// <summary>
/// Секция «Commission»: комиссия за перевод другому клиенту (расширение S16c). Перевод между
/// своими счетами и пополнение счёта оператором комиссией не облагаются.
/// </summary>
public sealed class CommissionSection
{
    /// <summary>Ставка в процентах от суммы перевода; 0 — комиссия не взимается.</summary>
    public decimal Percent { get; set; } = 1.0m;

    /// <summary>Минимальная комиссия в валюте перевода.</summary>
    public decimal MinAmount { get; set; } = 0.50m;

    /// <summary>Максимальная комиссия в валюте перевода.</summary>
    public decimal MaxAmount { get; set; } = 50.0m;
}

/// <summary>
/// Секция «Otp»: подтверждение денежных операций клиента одноразовым кодом (расширение S16f).
/// С расширения S18 код нужен для любой суммы: порог 0 означает «подтверждать всегда».
/// Положительный порог оставлен как настройка банка: код требуется, когда сумма не меньше порога.
/// </summary>
public sealed class OtpSection
{
    /// <summary>Порог суммы операции в BYN; 0 — код нужен для любой суммы.</summary>
    public decimal Threshold { get; set; }

    /// <summary>Порог суммы операции в иностранной валюте (USD, EUR); 0 — код нужен для любой суммы (расширение S18).</summary>
    public decimal ForeignThreshold { get; set; }

    /// <summary>Порог подтверждения для валюты счёта; 0 — подтверждается любая сумма.</summary>
    public decimal For(string currency)
    {
        return string.Equals(currency, "BYN", StringComparison.OrdinalIgnoreCase) ? Threshold : ForeignThreshold;
    }

    /// <summary>Нужен ли код подтверждения для суммы в указанной валюте.</summary>
    public bool Requires(decimal amount, string currency)
    {
        var threshold = For(currency);
        return threshold <= 0m || amount >= threshold;
    }
}

/// <summary>Секция «Limits»: суточные лимиты и число счетов.</summary>
public sealed class LimitsSection
{
    public decimal DefaultDailyLimitByn { get; set; } = 5000m;
    public decimal DefaultDailyLimitForeign { get; set; } = 2000m;
    public int MaxAccountsPerClient { get; set; } = 5;
}

/// <summary>Секция «AutoPayments»: интервал планировщика автоплатежей и повтор после неудачи (расширение S16i).</summary>
public sealed class AutoPaymentSection
{
    /// <summary>Как часто планировщик проверяет сроки автоплатежей, секунды.</summary>
    public int CheckIntervalSeconds { get; set; } = 300;

    /// <summary>Через сколько часов повторить автоплатёж после неудачи (нехватка средств, лимит).</summary>
    public int RetryHours { get; set; } = 24;
}
