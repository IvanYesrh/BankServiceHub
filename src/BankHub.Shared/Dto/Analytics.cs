namespace BankHub.Shared.Dto;

/// <summary>Запрос аналитики за период: даты календарные, день «По» включается.</summary>
public class AnalyticsRequest
{
    public DateTime From { get; set; }

    public DateTime To { get; set; }

    /// <summary>Счёт клиента (только для analytics.personal).</summary>
    public int AccountId { get; set; }
}

/// <summary>Точка аналитики: подпись, сумма и число операций.</summary>
public class AnalyticsPoint
{
    public string Label { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public int Count { get; set; }
}

/// <summary>Движение средств за один день: приход, расход и число операций.</summary>
public class AnalyticsDay
{
    /// <summary>Начало суток в UTC (по времени сервера).</summary>
    public DateTime Date { get; set; }

    public decimal Income { get; set; }

    public decimal Expense { get; set; }

    public int Count { get; set; }
}

/// <summary>Аналитика клиента по счёту за период (analytics.personal).</summary>
public class PersonalAnalyticsDto
{
    public int AccountId { get; set; }

    public string AccountNumber { get; set; } = string.Empty;

    /// <summary>Валюта счёта: все суммы аналитики выражены в ней.</summary>
    public string Currency { get; set; } = string.Empty;

    public DateTime From { get; set; }

    public DateTime To { get; set; }

    /// <summary>Приход: успешные переводы на счёт и пополнения.</summary>
    public decimal Income { get; set; }

    /// <summary>Расход: переводы, платежи, комиссии и плата за сервисы.</summary>
    public decimal Expense { get; set; }

    /// <summary>Сальдо периода: приход минус расход.</summary>
    public decimal Net { get; set; }

    public int OperationsCount { get; set; }

    /// <summary>Расходы по видам операций, по убыванию суммы.</summary>
    public List<AnalyticsPoint> ExpensesByType { get; set; } = new();

    /// <summary>Доходы по видам операций, по убыванию суммы.</summary>
    public List<AnalyticsPoint> IncomesByType { get; set; } = new();

    /// <summary>Приход и расход по каждому дню периода, нули включительно.</summary>
    public List<AnalyticsDay> ByDay { get; set; } = new();

    /// <summary>Поставщики услуг, которым клиент платил больше всего.</summary>
    public List<AnalyticsPoint> TopPayees { get; set; } = new();

    /// <summary>Клиенты, которым клиент переводил больше всего.</summary>
    public List<AnalyticsPoint> TopRecipients { get; set; } = new();

    /// <summary>Остатки по всем счетам клиента (подпись — валюта и последние цифры номера).</summary>
    public List<AnalyticsPoint> Balances { get; set; } = new();
}

/// <summary>Аналитика банка за период (analytics.bank): показатели работы с клиентами и сервисами.</summary>
public class BankAnalyticsDto
{
    public DateTime From { get; set; }

    public DateTime To { get; set; }

    public int ClientsTotal { get; set; }

    public int ClientsVerified { get; set; }

    public int ClientsPending { get; set; }

    /// <summary>Успешные операции за период (все валюты).</summary>
    public int OperationsCount { get; set; }

    public int RejectedCount { get; set; }

    /// <summary>Оборот успешных операций в BYN за период.</summary>
    public decimal TurnoverByn { get; set; }

    /// <summary>Доход банка в BYN: плата за сервисы и комиссии за переводы.</summary>
    public decimal RevenueByn { get; set; }

    public int ActiveConnections { get; set; }

    public int SuspendedConnections { get; set; }

    public List<NamedCount> ClientsByStatus { get; set; } = new();

    public List<NamedCount> ApplicationsByStatus { get; set; } = new();

    /// <summary>Успешные операции по видам: число и сумма в BYN.</summary>
    public List<AnalyticsPoint> OperationsByType { get; set; } = new();

    /// <summary>Число успешных операций по дням периода, нули включительно.</summary>
    public List<DayValue> OperationsByDay { get; set; } = new();

    /// <summary>Доходы от сервисов за период, по убыванию суммы.</summary>
    public List<ServiceRevenueDto> RevenueByService { get; set; } = new();

    /// <summary>Активные подключения по сервисам, по убыванию числа.</summary>
    public List<NamedCount> ConnectionsByService { get; set; } = new();
}
