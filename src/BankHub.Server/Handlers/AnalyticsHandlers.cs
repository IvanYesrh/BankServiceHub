using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>
/// Аналитика (расширение S17): analytics.personal — доходы, расходы и их динамика по счёту клиента;
/// analytics.bank — показатели работы банка с клиентами и сервисами. Сервер считает агрегаты
/// по таблице операций, клиент только рисует графики.
/// </summary>
public sealed class AnalyticsHandlers : IHandlerGroup
{
    private const int MinYear = 2000;
    private const int MaxYear = 2200;
    private const int TopCount = 5;
    private const string BaseCurrency = "BYN";

    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public AnalyticsHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.AnalyticsPersonal, [Role.Customer], PersonalAsync);
        d.Register(ActionNames.AnalyticsBank, [Role.Operator, Role.Administrator], BankAsync);
    }

    // Аналитика по одному счёту: все суммы в валюте счёта, поэтому валюты не смешиваются
    private async Task<object?> PersonalAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var clientId = session.ClientId
                       ?? throw new ApiException(ErrorCodes.Forbidden, "Операция доступна только клиентам банка");
        var request = ctx.Payload<AnalyticsRequest>();
        var (fromDate, toDate) = ValidatePeriod(request);
        var start = TransactionMapper.DayStartUtc(fromDate);
        var end = TransactionMapper.DayStartUtc(toDate.AddDays(1));

        await using var db = _s.NewDb();
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.ClientId == clientId)
            .OrderBy(a => a.Id)
            .Select(a => new { a.Id, a.Number, a.Currency, a.Balance })
            .ToListAsync();

        var account = accounts.FirstOrDefault(a => a.Id == request.AccountId)
                      ?? throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");
        var accountId = account.Id;

        // Успешные операции периода, в которых счёт участвует как отправитель или как получатель
        var rows = await db.Transactions.AsNoTracking()
            .Where(t => t.Status == TransactionStatus.Success
                        && t.CreatedAt >= start && t.CreatedAt < end
                        && (t.FromAccountId == accountId || t.ToAccountId == accountId))
            .Select(t => new
            {
                t.Type,
                t.Amount,
                t.CreatedAt,
                t.ToAccountId,
                IsIncome = t.ToAccountId == accountId,
                IsExpense = t.FromAccountId == accountId,
                PayeeName = t.Payee != null ? t.Payee.Name : null
            })
            .ToListAsync();

        var incomeRows = rows.Where(r => r.IsIncome).ToList();
        var expenseRows = rows.Where(r => r.IsExpense).ToList();
        var income = incomeRows.Sum(r => r.Amount);
        var expense = expenseRows.Sum(r => r.Amount);

        var expensesByType = expenseRows
            .GroupBy(r => r.Type)
            .Select(g => new AnalyticsPoint { Label = TypeName(g.Key), Amount = g.Sum(r => r.Amount), Count = g.Count() })
            .OrderByDescending(p => p.Amount)
            .ToList();
        var incomesByType = incomeRows
            .GroupBy(r => r.Type)
            .Select(g => new AnalyticsPoint { Label = TypeName(g.Key), Amount = g.Sum(r => r.Amount), Count = g.Count() })
            .OrderByDescending(p => p.Amount)
            .ToList();

        // Дни периода считаются по местному времени сервера — так же, как границы периода
        var incomeByDay = incomeRows
            .GroupBy(r => r.CreatedAt.ToLocalTime().Date)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Amount));
        var expenseByDay = expenseRows
            .GroupBy(r => r.CreatedAt.ToLocalTime().Date)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Amount));
        var countByDay = rows
            .GroupBy(r => r.CreatedAt.ToLocalTime().Date)
            .ToDictionary(g => g.Key, g => g.Count());

        var byDay = new List<AnalyticsDay>();
        for (var day = fromDate; day <= toDate; day = day.AddDays(1))
        {
            incomeByDay.TryGetValue(day, out var dayIncome);
            expenseByDay.TryGetValue(day, out var dayExpense);
            countByDay.TryGetValue(day, out var dayCount);
            byDay.Add(new AnalyticsDay
            {
                Date = TransactionMapper.DayStartUtc(day),
                Income = dayIncome,
                Expense = dayExpense,
                Count = dayCount
            });
        }

        var topPayees = expenseRows
            .Where(r => r.PayeeName is not null)
            .GroupBy(r => r.PayeeName!)
            .Select(g => new AnalyticsPoint { Label = g.Key, Amount = g.Sum(r => r.Amount), Count = g.Count() })
            .OrderByDescending(p => p.Amount)
            .ThenBy(p => p.Label, StringComparer.Ordinal)
            .Take(TopCount)
            .ToList();

        // Получатели переводов — только другие клиенты; их имена маскируются до «Фамилия И.О.»
        var transferRows = expenseRows
            .Where(r => r.Type == TransactionType.Transfer && r.ToAccountId is not null)
            .ToList();
        var recipientIds = transferRows.Select(r => r.ToAccountId!.Value).Distinct().ToList();
        var recipients = await db.Accounts.AsNoTracking()
            .Where(a => recipientIds.Contains(a.Id))
            .Select(a => new { a.Id, a.ClientId, Owner = a.Client.User.FullName })
            .ToListAsync();
        var topRecipients = transferRows
            .Join(recipients, r => r.ToAccountId!.Value, a => a.Id, (r, a) => new { r.Amount, a.ClientId, a.Owner })
            .Where(x => x.ClientId != clientId)
            .GroupBy(x => TransferService.MaskName(x.Owner))
            .Select(g => new AnalyticsPoint { Label = g.Key, Amount = g.Sum(x => x.Amount), Count = g.Count() })
            .OrderByDescending(p => p.Amount)
            .ThenBy(p => p.Label, StringComparer.Ordinal)
            .Take(TopCount)
            .ToList();

        var balances = accounts
            .Select(a => new AnalyticsPoint
            {
                Label = $"{a.Currency} ••{a.Number[^4..]}",
                Amount = a.Balance,
                Count = 0
            })
            .ToList();

        return new PersonalAnalyticsDto
        {
            AccountId = account.Id,
            AccountNumber = account.Number,
            Currency = account.Currency,
            From = start,
            To = TransactionMapper.DayStartUtc(toDate),
            Income = income,
            Expense = expense,
            Net = income - expense,
            OperationsCount = rows.Count,
            ExpensesByType = expensesByType,
            IncomesByType = incomesByType,
            ByDay = byDay,
            TopPayees = topPayees,
            TopRecipients = topRecipients,
            Balances = balances
        };
    }

    // Аналитика банка: клиенты, заявки, операции и доходы от сервисов за период
    private async Task<object?> BankAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var request = ctx.Payload<AnalyticsRequest>();
        var (fromDate, toDate) = ValidatePeriod(request);
        var start = TransactionMapper.DayStartUtc(fromDate);
        var end = TransactionMapper.DayStartUtc(toDate.AddDays(1));

        await using var db = _s.NewDb();

        var clientRows = await db.Clients.AsNoTracking()
            .GroupBy(c => c.Verification)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var applicationRows = await db.Applications.AsNoTracking()
            .Where(a => a.CreatedAt >= start && a.CreatedAt < end)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var operations = db.Transactions.AsNoTracking().Where(t => t.CreatedAt >= start && t.CreatedAt < end);
        var rejected = await operations.CountAsync(t => t.Status == TransactionStatus.Rejected);
        var typeRows = await operations
            .Where(t => t.Status == TransactionStatus.Success)
            .GroupBy(t => new { t.Type, t.Currency })
            .Select(g => new { g.Key.Type, g.Key.Currency, Count = g.Count(), Sum = g.Sum(t => t.Amount) })
            .ToListAsync();
        var createdAt = await operations
            .Where(t => t.Status == TransactionStatus.Success)
            .Select(t => t.CreatedAt)
            .ToListAsync();

        // Доходы от сервисов считаются в BYN: начисления в иностранной валюте в сумму не входят
        var revenueRows = await db.ServiceCharges.AsNoTracking()
            .Where(c => c.Status == ServiceChargeStatus.Paid && c.Currency == BaseCurrency
                        && c.CreatedAt >= start && c.CreatedAt < end)
            .Select(c => new { c.ClientService.Service.Name, c.Amount })
            .ToListAsync();
        var revenueByService = revenueRows
            .GroupBy(r => r.Name)
            .Select(g => new ServiceRevenueDto
            {
                ServiceName = g.Key,
                ChargesCount = g.Count(),
                Total = g.Sum(r => r.Amount)
            })
            .OrderByDescending(r => r.Total)
            .ThenBy(r => r.ServiceName, StringComparer.Ordinal)
            .ToList();

        var connectionRows = await db.ClientServices.AsNoTracking()
            .GroupBy(cs => new { cs.Service.Name, cs.Status })
            .Select(g => new { g.Key.Name, g.Key.Status, Count = g.Count() })
            .ToListAsync();

        // Оборот клиентских операций в BYN: переводы, пополнения и платежи (без доходов самого банка)
        var turnover = typeRows
            .Where(r => r.Currency == BaseCurrency
                        && r.Type is TransactionType.Transfer or TransactionType.Deposit or TransactionType.Payment)
            .Sum(r => r.Sum);
        var commissions = typeRows
            .Where(r => r.Currency == BaseCurrency && r.Type == TransactionType.Commission)
            .Sum(r => r.Sum);

        var operationsByType = Enum.GetValues<TransactionType>()
            .Select(type => new AnalyticsPoint
            {
                Label = TypeName(type),
                Count = typeRows.Where(r => r.Type == type).Sum(r => r.Count),
                Amount = typeRows.Where(r => r.Type == type && r.Currency == BaseCurrency).Sum(r => r.Sum)
            })
            .Where(p => p.Count > 0)
            .ToList();

        var counts = createdAt
            .GroupBy(d => d.ToLocalTime().Date)
            .ToDictionary(g => g.Key, g => g.Count());
        var operationsByDay = new List<DayValue>();
        for (var day = fromDate; day <= toDate; day = day.AddDays(1))
        {
            counts.TryGetValue(day, out var count);
            operationsByDay.Add(new DayValue { Date = TransactionMapper.DayStartUtc(day), Count = count });
        }

        var clientsByStatus = Enum.GetValues<ClientStatus>()
            .Select(status => new NamedCount
            {
                Name = ClientStatusName(status),
                Count = clientRows.FirstOrDefault(r => r.Status == status)?.Count ?? 0
            })
            .ToList();
        var applicationsByStatus = Enum.GetValues<ApplicationStatus>()
            .Select(status => new NamedCount
            {
                Name = ApplicationStatusName(status),
                Count = applicationRows.FirstOrDefault(r => r.Status == status)?.Count ?? 0
            })
            .ToList();

        var activeConnections = connectionRows.Where(r => r.Status == ClientServiceStatus.Active).ToList();
        var suspendedConnections = connectionRows.Where(r => r.Status == ClientServiceStatus.Suspended).ToList();

        return new BankAnalyticsDto
        {
            From = start,
            To = TransactionMapper.DayStartUtc(toDate),
            ClientsTotal = clientRows.Sum(r => r.Count),
            ClientsVerified = clientRows.FirstOrDefault(r => r.Status == ClientStatus.Verified)?.Count ?? 0,
            ClientsPending = clientRows.FirstOrDefault(r => r.Status == ClientStatus.Pending)?.Count ?? 0,
            OperationsCount = createdAt.Count,
            RejectedCount = rejected,
            TurnoverByn = turnover,
            RevenueByn = revenueByService.Sum(r => r.Total) + commissions,
            ActiveConnections = activeConnections.Sum(r => r.Count),
            SuspendedConnections = suspendedConnections.Sum(r => r.Count),
            ClientsByStatus = clientsByStatus,
            ApplicationsByStatus = applicationsByStatus,
            OperationsByType = operationsByType,
            OperationsByDay = operationsByDay,
            RevenueByService = revenueByService,
            ConnectionsByService = activeConnections
                .Select(r => new NamedCount { Name = r.Name, Count = r.Count })
                .OrderByDescending(r => r.Count)
                .ThenBy(r => r.Name, StringComparer.Ordinal)
                .ToList()
        };
    }

    // Период по календарным датам, как в отчётах: включительно, не более ReportMaxDays дней
    private static (DateTime From, DateTime To) ValidatePeriod(AnalyticsRequest request)
    {
        if (request.From == default || request.To == default)
        {
            throw new ApiException(ErrorCodes.Validation, "Укажите период аналитики");
        }

        var from = request.From.Date;
        var to = request.To.Date;
        if (from.Year < MinYear || to.Year > MaxYear)
        {
            throw new ApiException(ErrorCodes.Validation, "Некорректный период аналитики");
        }

        if (to < from)
        {
            throw new ApiException(ErrorCodes.Validation, "Дата окончания периода раньше даты начала");
        }

        if ((to - from).TotalDays + 1 > Constants.ReportMaxDays)
        {
            throw new ApiException(ErrorCodes.Validation, $"Период аналитики не более {Constants.ReportMaxDays} дней");
        }

        return (from, to);
    }

    private static string TypeName(TransactionType type)
    {
        return type switch
        {
            TransactionType.Transfer => "Переводы",
            TransactionType.Deposit => "Пополнения",
            TransactionType.ServiceFee => "Плата за сервисы",
            TransactionType.Commission => "Комиссии",
            TransactionType.Payment => "Платежи",
            _ => type.ToString()
        };
    }

    private static string ClientStatusName(ClientStatus status)
    {
        return status switch
        {
            ClientStatus.Pending => "Ожидают проверки",
            ClientStatus.Verified => "Проверены",
            ClientStatus.Rejected => "Отказано",
            _ => status.ToString()
        };
    }

    private static string ApplicationStatusName(ApplicationStatus status)
    {
        return status switch
        {
            ApplicationStatus.New => "Новые",
            ApplicationStatus.InReview => "На рассмотрении",
            ApplicationStatus.Approved => "Одобрены",
            ApplicationStatus.Rejected => "Отклонены",
            _ => status.ToString()
        };
    }
}
