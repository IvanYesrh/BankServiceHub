using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>
/// Заявки клиентов (п. 8.4): applications.create, applications.my, applications.get (клиент),
/// applications.queue, applications.takeInReview, applications.decide (оператор).
/// Класс partial: решения оператора вынесены в ApplicationHandlers.Decisions.cs.
/// </summary>
public sealed partial class ApplicationHandlers : IHandlerGroup
{
    private const string AlreadyPendingMessage = "Заявка уже подана";
    private const string AccountsLimitMessage = "Достигнут лимит счетов";

    private readonly ServerServices _s;
    private readonly BillingService _billing;

    /// <summary>Создаёт группу обработчиков.</summary>
    public ApplicationHandlers(ServerServices s)
    {
        _s = s;
        _billing = new BillingService(s);
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.ApplicationsCreate, [Role.Customer], CreateAsync);
        d.Register(ActionNames.ApplicationsMy, [Role.Customer], MyAsync);
        d.Register(ActionNames.ApplicationsQueue, [Role.Operator], QueueAsync);
        d.Register(ActionNames.ApplicationsGet, [Role.Customer, Role.Operator], GetAsync);
        d.Register(ActionNames.ApplicationsTakeInReview, [Role.Operator], TakeInReviewAsync);
        d.Register(ActionNames.ApplicationsDecide, [Role.Operator], DecideAsync);
    }

    /// <summary>
    /// Преобразует заявку (с загруженными Client.User, Service, Operator) в DTO.
    /// maskOperator = true для клиента: ФИО оператора выдаётся как «Фамилия И.О.».
    /// </summary>
    internal static ApplicationDto ToDto(Application application, bool maskOperator = false)
    {
        var operatorName = application.Operator?.FullName;
        if (maskOperator && operatorName is not null)
        {
            operatorName = TransferService.MaskName(operatorName);
        }

        return new ApplicationDto
        {
            Id = application.Id,
            ClientId = application.ClientId,
            ClientName = application.Client.User.FullName,
            Type = application.Type,
            ServiceId = application.ServiceId,
            ServiceName = application.Service?.Name,
            Currency = application.Currency,
            ClientComment = application.ClientComment,
            Status = application.Status,
            OperatorId = application.OperatorId,
            OperatorName = operatorName,
            OperatorComment = application.OperatorComment,
            CreatedAt = application.CreatedAt,
            UpdatedAt = application.UpdatedAt,
            DecidedAt = application.DecidedAt,
            Fee = application.Type == ApplicationType.ConnectService ? application.Service?.MonthlyFee ?? 0m : 0m
        };
    }

    /// <summary>Заявки без отслеживания сразу с клиентом, услугой и оператором (нужно для маппинга в DTO).</summary>
    internal static IQueryable<Application> WithDetails(BankDbContext db)
    {
        return db.Applications
            .AsNoTracking()
            .Include(a => a.Client).ThenInclude(c => c.User)
            .Include(a => a.Service)
            .Include(a => a.Operator);
    }

    private async Task<object?> CreateAsync(RequestContext ctx)
    {
        var clientId = RequireClientId(ctx.RequireSession());
        var request = ctx.Payload<CreateApplicationRequest>();
        var comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
        ThrowFirst(Validators.Comment(comment));

        var now = DateTime.UtcNow;
        var application = new Application
        {
            ClientId = clientId,
            Type = request.Type,
            ClientComment = comment,
            Status = ApplicationStatus.New,
            CreatedAt = now,
            UpdatedAt = now
        };

        await using var db = _s.NewDb();
        switch (request.Type)
        {
            case ApplicationType.ConnectService:
                application.ServiceId = await CheckConnectAsync(db, clientId, request.ServiceId);
                break;
            case ApplicationType.OpenAccount:
                application.Currency = await CheckOpenAccountAsync(db, clientId, request.Currency);
                break;
            default:
                throw new ApiException(ErrorCodes.Validation, "Некорректный тип заявки");
        }

        db.Applications.Add(application);
        await db.SaveChangesAsync();

        var created = await WithDetails(db).FirstAsync(a => a.Id == application.Id);
        var dto = ToDto(created);
        await _s.Audit.WriteAsync(ctx, AuditActions.ApplicationCreate, "Application", dto.Id.ToString(),
            $"Заявка №{dto.Id}: {Describe(dto)}");
        await _s.Sessions.SendToRoleAsync(Role.Operator, EventNames.ApplicationCreated, dto);
        return dto;
    }

    private async Task<object?> MyAsync(RequestContext ctx)
    {
        var clientId = RequireClientId(ctx.RequireSession());
        var query = ctx.Payload<ApplicationsQuery>();
        query.Normalize();

        await using var db = _s.NewDb();
        var applications = ApplyFilters(WithDetails(db).Where(a => a.ClientId == clientId), query);
        return await PageAsync(applications, query, maskOperator: true);
    }

    private async Task<object?> QueueAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var query = ctx.Payload<ApplicationsQuery>();
        query.Normalize();

        await using var db = _s.NewDb();
        var applications = ApplyFilters(WithDetails(db), query);
        return await PageAsync(applications, query, maskOperator: false);
    }

    private async Task<object?> GetAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<IdRequest>();
        var isCustomer = session.Role == Role.Customer;

        await using var db = _s.NewDb();
        var application = await WithDetails(db).FirstOrDefaultAsync(a => a.Id == request.Id)
                          ?? throw new ApiException(ErrorCodes.NotFound, "Заявка не найдена");
        if (isCustomer && application.ClientId != session.ClientId)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Заявка вам не принадлежит");
        }

        return ToDto(application, maskOperator: isCustomer);
    }

    // Подключение сервиса: сервис существует и активен, не подключён, заявки на него нет
    private static async Task<int> CheckConnectAsync(BankDbContext db, int clientId, int? serviceId)
    {
        if (serviceId is not { } id)
        {
            throw new ApiException(ErrorCodes.Validation, "Выберите сервис");
        }

        var service = await db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id)
                      ?? throw new ApiException(ErrorCodes.NotFound, "Сервис не найден");
        if (!service.IsActive)
        {
            throw new ApiException(ErrorCodes.Conflict, "Сервис недоступен для подключения");
        }

        var connected = await db.ClientServices
            .Where(cs => cs.ClientId == clientId && cs.ServiceId == id)
            .Select(cs => cs.Status)
            .ToListAsync();
        if (connected.Contains(ClientServiceStatus.Suspended))
        {
            throw new ApiException(ErrorCodes.Conflict,
                "Сервис приостановлен из-за неоплаты: пополните счёт, обслуживание возобновится автоматически");
        }

        if (connected.Contains(ClientServiceStatus.Active))
        {
            throw new ApiException(ErrorCodes.Conflict, "Услуга уже подключена");
        }

        var pending = await db.Applications.AnyAsync(a =>
            a.ClientId == clientId
            && a.Type == ApplicationType.ConnectService
            && a.ServiceId == id
            && (a.Status == ApplicationStatus.New || a.Status == ApplicationStatus.InReview));
        if (pending)
        {
            throw new ApiException(ErrorCodes.Conflict, AlreadyPendingMessage);
        }

        return id;
    }

    // Открытие счёта: валюта допустима, лимит счетов не достигнут, заявки на эту валюту нет
    private async Task<string> CheckOpenAccountAsync(BankDbContext db, int clientId, string? requestedCurrency)
    {
        var currency = requestedCurrency?.Trim().ToUpperInvariant();
        ThrowFirst(Validators.Currency(currency));
        var code = currency ?? string.Empty;

        var accountsCount = await db.Accounts.CountAsync(a => a.ClientId == clientId);
        if (accountsCount >= _s.Settings.Limits.MaxAccountsPerClient)
        {
            throw new ApiException(ErrorCodes.Conflict, AccountsLimitMessage);
        }

        var pending = await db.Applications.AnyAsync(a =>
            a.ClientId == clientId
            && a.Type == ApplicationType.OpenAccount
            && a.Currency == code
            && (a.Status == ApplicationStatus.New || a.Status == ApplicationStatus.InReview));
        if (pending)
        {
            throw new ApiException(ErrorCodes.Conflict, AlreadyPendingMessage);
        }

        return code;
    }

    private static IQueryable<Application> ApplyFilters(IQueryable<Application> applications, ApplicationsQuery query)
    {
        if (query.Status is { } status)
        {
            applications = applications.Where(a => a.Status == status);
        }

        if (query.Type is { } type)
        {
            applications = applications.Where(a => a.Type == type);
        }

        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            applications = applications.Where(a =>
                a.Client.User.FullName.Contains(search) || (a.Service != null && a.Service.Name.Contains(search)));
        }

        // Как и в операциях: учитывается календарная дата, сутки по локальному времени сервера, To включительно
        if (query.From is { } fromDate)
        {
            var start = TransactionMapper.DayStartUtc(fromDate);
            applications = applications.Where(a => a.CreatedAt >= start);
        }

        if (query.To is { } toDate)
        {
            var end = toDate.Date == DateTime.MaxValue.Date
                ? DateTime.MaxValue
                : TransactionMapper.DayStartUtc(toDate.AddDays(1));
            applications = applications.Where(a => a.CreatedAt < end);
        }

        return applications;
    }

    private static async Task<PagedResult<ApplicationDto>> PageAsync(
        IQueryable<Application> applications, ApplicationsQuery query, bool maskOperator)
    {
        var total = await applications.CountAsync();
        var skip = (int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue);
        var rows = await applications
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .ToListAsync();

        return new PagedResult<ApplicationDto>
        {
            Items = rows.Select(a => ToDto(a, maskOperator)).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    // Краткое описание заявки для аудита и уведомлений
    private static string Describe(ApplicationDto dto)
    {
        return dto.Type == ApplicationType.ConnectService
            ? $"Подключение сервиса «{dto.ServiceName}»"
            : $"Открытие счёта в {dto.Currency}";
    }

    private static int RequireClientId(Session session)
    {
        return session.ClientId
               ?? throw new ApiException(ErrorCodes.Forbidden, "Операция доступна только клиентам банка");
    }

    // Первая ошибка валидации превращается в VALIDATION
    private static void ThrowFirst(params string?[] errors)
    {
        var error = errors.FirstOrDefault(e => e is not null);
        if (error is not null)
        {
            throw new ApiException(ErrorCodes.Validation, error);
        }
    }
}
