namespace BankHub.Shared.Dto;

/// <summary>Запрос отчёта за период.</summary>
public class PeriodRequest
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
}

/// <summary>Пара «название — количество».</summary>
public class NamedCount
{
    public string Name { get; set; } = string.Empty;
    public int Count { get; set; }
}

/// <summary>Количество за день.</summary>
public class DayValue
{
    public DateTime Date { get; set; }
    public int Count { get; set; }
}

/// <summary>Отчёт по заявкам.</summary>
public class ApplicationsReportDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int Total { get; set; }
    public List<NamedCount> ByStatus { get; set; } = new();
    public List<NamedCount> ByType { get; set; } = new();
    public List<DayValue> ByDay { get; set; } = new();
}

/// <summary>Суммы операций по одной валюте.</summary>
public class CurrencySum
{
    public string Currency { get; set; } = string.Empty;
    public int TransfersCount { get; set; }
    public decimal TransfersSum { get; set; }
    public int DepositsCount { get; set; }
    public decimal DepositsSum { get; set; }

    /// <summary>Число успешных списаний платы за сервисы (S16b).</summary>
    public int FeesCount { get; set; }

    /// <summary>Сумма платы за сервисы (S16b).</summary>
    public decimal FeesSum { get; set; }

    /// <summary>Число успешных списаний комиссии за переводы (S16c).</summary>
    public int CommissionsCount { get; set; }

    /// <summary>Сумма комиссий за переводы (S16c).</summary>
    public decimal CommissionsSum { get; set; }

    /// <summary>Число успешных платежей в пользу поставщиков услуг (S16h).</summary>
    public int PaymentsCount { get; set; }

    /// <summary>Сумма платежей в пользу поставщиков услуг (S16h).</summary>
    public decimal PaymentsSum { get; set; }
}

/// <summary>Доход от одного сервиса за период (S16b).</summary>
public class ServiceRevenueDto
{
    public string ServiceName { get; set; } = string.Empty;
    public int ChargesCount { get; set; }
    public decimal Total { get; set; }
}

/// <summary>Отчёт по операциям.</summary>
public class OperationsReportDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int RejectedCount { get; set; }
    public List<CurrencySum> ByCurrency { get; set; } = new();
    public List<DayValue> ByDay { get; set; } = new();

    /// <summary>Доходы от сервисов за период, по убыванию суммы (S16b).</summary>
    public List<ServiceRevenueDto> Services { get; set; } = new();
}

/// <summary>Сводная статистика для администратора.</summary>
public class AdminStatsDto
{
    public List<NamedCount> UsersByRole { get; set; } = new();
    public int BlockedUsers { get; set; }
    public int ClientsCount { get; set; }
    public int ServicesTotal { get; set; }
    public int ServicesActive { get; set; }
    public List<NamedCount> ApplicationsByStatus { get; set; } = new();
    public List<DayValue> OperationsLast7Days { get; set; } = new();
    public int OnlineSessions { get; set; }
}
