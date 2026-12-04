using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>Отчёты: reports.applications, reports.operations (оператор) и reports.adminStats (администратор).</summary>
public sealed class ReportHandlers : IHandlerGroup
{
    private const int LastDaysCount = 7;
    private const string BaseCurrency = "BYN";
    private const int MinYear = 2000;
    private const int MaxYear = 2200;

    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public ReportHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.ReportsApplications, [Role.Operator], ApplicationsAsync);
        d.Register(ActionNames.ReportsOperations, [Role.Operator], OperationsAsync);
        d.Register(ActionNames.ReportsAdminStats, [Role.Administrator], AdminStatsAsync);
    }

    private async Task<object?> ApplicationsAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var request = ctx.Payload<PeriodRequest>();
        var (fromDate, toDate) = ValidatePeriod(request);
        var start = TransactionMapper.DayStartUtc(fromDate);
        var end = TransactionMapper.DayStartUtc(toDate.AddDays(1));

        await using var db = _s.NewDb();
        var applications = db.Applications
            .AsNoTracking()
            .Where(a => a.CreatedAt >= start && a.CreatedAt < end);

        var statusRows = await applications
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();
        var typeRows = await applications
            .GroupBy(a => a.Type)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToListAsync();
        var createdAt = await applications.Select(a => a.CreatedAt).ToListAsync();

        return new ApplicationsReportDto
        {
            From = start,
            To = TransactionMapper.DayStartUtc(toDate),
            Total = createdAt.Count,
            ByStatus = Enum.GetValues<ApplicationStatus>()
                .Select(status => new NamedCount
                {
                    Name = StatusName(status),
                    Count = statusRows.FirstOrDefault(r => r.Status == status)?.Count ?? 0
                })
                .ToList(),
            ByType = Enum.GetValues<ApplicationType>()
                .Select(type => new NamedCount
                {
                    Name = TypeName(type),
                    Count = typeRows.FirstOrDefault(r => r.Type == type)?.Count ?? 0
                })
                .ToList(),
            ByDay = BuildByDay(createdAt, fromDate, toDate)
        };
    }

    private async Task<object?> OperationsAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var request = ctx.Payload<PeriodRequest>();
        var (fromDate, toDate) = ValidatePeriod(request);
        var start = TransactionMapper.DayStartUtc(fromDate);
        var end = TransactionMapper.DayStartUtc(toDate.AddDays(1));

        await using var db = _s.NewDb();
        var operations = db.Transactions
            .AsNoTracking()
            .Where(t => t.CreatedAt >= start && t.CreatedAt < end);

        var rejected = await operations.CountAsync(t => t.Status == TransactionStatus.Rejected);
        var sums = await operations
            .Where(t => t.Status == TransactionStatus.Success)
            .GroupBy(t => new { t.Currency, t.Type })
            .Select(g => new { g.Key.Currency, g.Key.Type, Count = g.Count(), Sum = g.Sum(t => t.Amount) })
            .ToListAsync();
        var createdAt = await operations.Select(t => t.CreatedAt).ToListAsync();

        // Доходы от сервисов за период: по одному Paid-начислению на сервис (S16b).
        // Отчёт считается в BYN: начисления в иностранной валюте сюда не входят, чтобы суммы не смешивались
        var revenueRows = await db.ServiceCharges
            .AsNoTracking()
            .Where(c => c.Status == ServiceChargeStatus.Paid && c.Currency == BaseCurrency
                        && c.CreatedAt >= start && c.CreatedAt < end)
            .Select(c => new { c.ClientService.Service.Name, c.Amount })
            .ToListAsync();

        var services = revenueRows
            .GroupBy(r => r.Name)
            .Select(g => new ServiceRevenueDto
            {
                ServiceName = g.Key,
                ChargesCount = g.Count(),
                Total = g.Sum(r => r.Amount)
            })
            .OrderByDescending(r => r.Total)
            .ThenBy(r => r.ServiceName)
            .ToList();

        // Все валюты выводятся всегда (с нулями), чтобы таблица на клиенте была стабильной
        var byCurrency = Constants.Currencies
            .Select(currency =>
            {
                var transfers = sums.FirstOrDefault(r => r.Currency == currency && r.Type == TransactionType.Transfer);
                var deposits = sums.FirstOrDefault(r => r.Currency == currency && r.Type == TransactionType.Deposit);
                var fees = sums.FirstOrDefault(r => r.Currency == currency && r.Type == TransactionType.ServiceFee);
                var commissions = sums.FirstOrDefault(r => r.Currency == currency && r.Type == TransactionType.Commission);
                var payments = sums.FirstOrDefault(r => r.Currency == currency && r.Type == TransactionType.Payment);
                return new CurrencySum
                {
                    Currency = currency,
                    TransfersCount = transfers?.Count ?? 0,
                    TransfersSum = transfers?.Sum ?? 0m,
                    DepositsCount = deposits?.Count ?? 0,
                    DepositsSum = deposits?.Sum ?? 0m,
                    FeesCount = fees?.Count ?? 0,
                    FeesSum = fees?.Sum ?? 0m,
                    CommissionsCount = commissions?.Count ?? 0,
                    CommissionsSum = commissions?.Sum ?? 0m,
                    PaymentsCount = payments?.Count ?? 0,
                    PaymentsSum = payments?.Sum ?? 0m
                };
            })
            .ToList();

        return new OperationsReportDto
        {
            From = start,
            To = TransactionMapper.DayStartUtc(toDate),
            RejectedCount = rejected,
            ByCurrency = byCurrency,
            ByDay = BuildByDay(createdAt, fromDate, toDate),
            Services = services
        };
    }

    private async Task<object?> AdminStatsAsync(RequestContext ctx)
    {
        ctx.RequireSession();

        var today = DateTime.Today;
        var weekStart = today.AddDays(-(LastDaysCount - 1));
        var start = TransactionMapper.DayStartUtc(weekStart);
        var end = TransactionMapper.DayStartUtc(today.AddDays(1));

        await using var db = _s.NewDb();
        var roleRows = await db.Users
            .AsNoTracking()
            .GroupBy(u => u.Role)
            .Select(g => new { Role = g.Key, Count = g.Count() })
            .ToListAsync();
        var statusRows = await db.Applications
            .AsNoTracking()
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();
        var blocked = await db.Users.CountAsync(u => u.Status == UserStatus.Blocked);
        var clients = await db.Clients.CountAsync();
        var servicesTotal = await db.Services.CountAsync();
        var servicesActive = await db.Services.CountAsync(x => x.IsActive);
        var operationDates = await db.Transactions
            .AsNoTracking()
            .Where(t => t.CreatedAt >= start && t.CreatedAt < end)
            .Select(t => t.CreatedAt)
            .ToListAsync();

        return new AdminStatsDto
        {
            UsersByRole = Enum.GetValues<Role>()
                .Select(role => new NamedCount
                {
                    Name = RoleName(role),
                    Count = roleRows.FirstOrDefault(r => r.Role == role)?.Count ?? 0
                })
                .ToList(),
            BlockedUsers = blocked,
            ClientsCount = clients,
            ServicesTotal = servicesTotal,
            ServicesActive = servicesActive,
            ApplicationsByStatus = Enum.GetValues<ApplicationStatus>()
                .Select(status => new NamedCount
                {
                    Name = StatusName(status),
                    Count = statusRows.FirstOrDefault(r => r.Status == status)?.Count ?? 0
                })
                .ToList(),
            OperationsLast7Days = BuildByDay(operationDates, weekStart, today),
            OnlineSessions = _s.Sessions.Count
        };
    }

    // Период по календарным датам (как в выписке): включительно, не более ReportMaxDays дней
    private static (DateTime From, DateTime To) ValidatePeriod(PeriodRequest request)
    {
        if (request.From == default || request.To == default)
        {
            throw new ApiException(ErrorCodes.Validation, "Укажите период отчёта");
        }

        var from = request.From.Date;
        var to = request.To.Date;
        if (from.Year < MinYear || to.Year > MaxYear)
        {
            throw new ApiException(ErrorCodes.Validation, "Некорректный период отчёта");
        }

        if (to < from)
        {
            throw new ApiException(ErrorCodes.Validation, "Дата окончания периода раньше даты начала");
        }

        if ((to - from).TotalDays + 1 > Constants.ReportMaxDays)
        {
            throw new ApiException(ErrorCodes.Validation, $"Период отчёта не более {Constants.ReportMaxDays} дней");
        }

        return (from, to);
    }

    // Все календарные дни периода (локальное время сервера), нули включительно; Date — начало суток в UTC
    private static List<DayValue> BuildByDay(IEnumerable<DateTime> createdAtUtc, DateTime fromDate, DateTime toDate)
    {
        var counts = createdAtUtc
            .GroupBy(d => d.ToLocalTime().Date)
            .ToDictionary(g => g.Key, g => g.Count());

        var result = new List<DayValue>();
        for (var day = fromDate; day <= toDate; day = day.AddDays(1))
        {
            counts.TryGetValue(day, out var count);
            result.Add(new DayValue { Date = TransactionMapper.DayStartUtc(day), Count = count });
        }

        return result;
    }

    private static string StatusName(ApplicationStatus status)
    {
        return status switch
        {
            ApplicationStatus.New => "Новая",
            ApplicationStatus.InReview => "На рассмотрении",
            ApplicationStatus.Approved => "Одобрена",
            ApplicationStatus.Rejected => "Отклонена",
            _ => status.ToString()
        };
    }

    private static string TypeName(ApplicationType type)
    {
        return type switch
        {
            ApplicationType.ConnectService => "Подключение сервиса",
            ApplicationType.OpenAccount => "Открытие счёта",
            _ => type.ToString()
        };
    }

    private static string RoleName(Role role)
    {
        return role switch
        {
            Role.Customer => "Клиент",
            Role.Operator => "Оператор",
            Role.Administrator => "Администратор",
            _ => role.ToString()
        };
    }
}
