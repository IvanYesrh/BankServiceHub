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
/// applications.queue, applications.takeInReview, applications.decide (оператор), а также
/// applications.release (оператор возвращает заявку в очередь) и applications.cancel (клиент отзывает
/// свою заявку) — расширение S17.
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
        d.Register(ActionNames.ApplicationsRelease, [Role.Operator], ReleaseAsync);
        d.Register(ActionNames.ApplicationsCancel, [Role.Customer], CancelAsync);
    }

    /// <summary>
    /// Преобразует заявку (с загруженными Client.User, Service, Operator) в DTO.
    /// maskOperator = true для клиента: ФИО оператора выдаётся как «Фамилия И.О.».
    /// isPriority = true для клиента с активным сервисом «Премиум-поддержка 24/7».
    /// </summary>
    internal static ApplicationDto ToDto(Application application, bool maskOperator = false, bool isPriority = false)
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
            Fee = application.Type == ApplicationType.ConnectService ? application.Service?.MonthlyFee ?? 0m : 0m,
            IsPriority = isPriority
        };
    }

    /// <summary>
    /// Приоритетная ли заявка: у клиента активен сервис «Премиум-поддержка 24/7» (расширение S17).
    /// Такие заявки оператор видит первыми в очереди.
    /// </summary>
    private static Task<bool> IsPriorityAsync(BankDbContext db, int clientId)
    {
        return db.ClientServices
            .AsNoTracking()
            .AnyAsync(cs => cs.ClientId == clientId
                            && cs.Status == ClientServiceStatus.Active
                            && cs.Service.Name == ServiceNames.PremiumSupport);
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
        var dto = ToDto(created, isPriority: await IsPriorityAsync(db, clientId));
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
        return await PageAsync(db, applications, query, maskOperator: true);
    }

    private async Task<object?> QueueAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var query = ctx.Payload<ApplicationsQuery>();
        query.Normalize();

        await using var db = _s.NewDb();
        var applications = ApplyFilters(WithDetails(db), query);
        return await PageAsync(db, applications, query, maskOperator: false);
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

        return ToDto(application, maskOperator: isCustomer, isPriority: await IsPriorityAsync(db, application.ClientId));
    }

    /// <summary>
    /// Возврат заявки из работы в очередь (applications.release, расширение S17): оператор, который
    /// взял заявку, может вернуть её, если не может решить (нет данных, клиент на связи не подтвердил).
    /// Заявка снова становится новой и доступной любому оператору.
    /// </summary>
    private async Task<object?> ReleaseAsync(RequestContext ctx)
    {
        var operatorId = ctx.RequireSession().UserId;
        var request = ctx.Payload<IdRequest>();
        var now = DateTime.UtcNow;

        await using var db = _s.NewDb();

        // Условный UPDATE атомарен: заявку вернёт только тот оператор, который её держит
        var updated = await db.Applications
            .Where(a => a.Id == request.Id
                        && a.Status == ApplicationStatus.InReview
                        && a.OperatorId == operatorId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.Status, ApplicationStatus.New)
                .SetProperty(a => a.OperatorId, (int?)null)
                .SetProperty(a => a.UpdatedAt, now));
        if (updated == 0)
        {
            var current = await db.Applications.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.Id);
            if (current is null)
            {
                throw new ApiException(ErrorCodes.NotFound, "Заявка не найдена");
            }

            throw new ApiException(ErrorCodes.Conflict, current.Status == ApplicationStatus.InReview
                ? "Заявку взял в работу другой оператор"
                : "Заявка не находится в работе");
        }

        var application = await WithDetails(db).FirstAsync(a => a.Id == request.Id);
        var dto = ToDto(application, isPriority: await IsPriorityAsync(db, application.ClientId));
        await _s.Audit.WriteAsync(ctx, AuditActions.ApplicationRelease, "Application", dto.Id.ToString(),
            $"Заявка №{dto.Id}: {Describe(dto)}; возвращена в очередь");
        await _s.Sessions.SendToUserAsync(application.Client.UserId, EventNames.ApplicationChanged,
            new ApplicationChangedEvent { ApplicationId = dto.Id, Status = dto.Status });
        return dto;
    }

    /// <summary>
    /// Отзыв заявки клиентом (applications.cancel, расширение S17): доступен, пока заявку не взяли
    /// в работу. Заявка получает статус «Отозвана» и больше не участвует в очереди.
    /// </summary>
    private async Task<object?> CancelAsync(RequestContext ctx)
    {
        var clientId = RequireClientId(ctx.RequireSession());
        var request = ctx.Payload<CancelApplicationRequest>();
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        ThrowFirst(Validators.Comment(reason));
        var now = DateTime.UtcNow;

        await using var db = _s.NewDb();
        var application = await WithDetails(db).FirstOrDefaultAsync(a => a.Id == request.Id && a.ClientId == clientId)
                          ?? throw new ApiException(ErrorCodes.NotFound, "Заявка не найдена");
        if (application.Status != ApplicationStatus.New)
        {
            throw new ApiException(ErrorCodes.Conflict, application.Status == ApplicationStatus.InReview
                ? "Заявка уже взята в работу: обратитесь к оператору"
                : "Заявка уже обработана");
        }

        // Причина отзыва остаётся в комментарии клиента: оператор видит, почему заявка снята
        var note = reason is null ? "Отозвана клиентом" : $"Отозвана клиентом: {reason}";
        var comment = string.IsNullOrWhiteSpace(application.ClientComment)
            ? note
            : $"{application.ClientComment}; {note}";

        var updated = await db.Applications
            .Where(a => a.Id == application.Id && a.ClientId == clientId && a.Status == ApplicationStatus.New)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.Status, ApplicationStatus.Cancelled)
                .SetProperty(a => a.ClientComment, comment)
                .SetProperty(a => a.DecidedAt, (DateTime?)now)
                .SetProperty(a => a.UpdatedAt, now));
        if (updated == 0)
        {
            throw new ApiException(ErrorCodes.Conflict, "Заявка уже взята в работу или обработана");
        }

        var cancelled = await WithDetails(db).FirstAsync(a => a.Id == application.Id);
        var dto = ToDto(cancelled, maskOperator: true, isPriority: await IsPriorityAsync(db, clientId));
        await _s.Audit.WriteAsync(ctx, AuditActions.ApplicationCancel, "Application", dto.Id.ToString(),
            $"Заявка №{dto.Id}: {Describe(dto)}; отозвана клиентом"
            + (reason is null ? string.Empty : $"; причина: {reason}"));

        // Очередь операторов обновляется сразу: заявка исчезла из новых
        await _s.Sessions.SendToRoleAsync(Role.Operator, EventNames.ApplicationChanged,
            new ApplicationChangedEvent { ApplicationId = dto.Id, Status = dto.Status });
        return dto;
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
        BankDbContext db, IQueryable<Application> applications, ApplicationsQuery query, bool maskOperator)
    {
        var total = await applications.CountAsync();
        var skip = (int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue);

        // Заявки клиентов с «Премиум-поддержкой 24/7» идут первыми (расширение S17), внутри — по дате
        var rows = await applications
            .OrderByDescending(a => db.ClientServices.Any(cs => cs.ClientId == a.ClientId
                                                               && cs.Status == ClientServiceStatus.Active
                                                               && cs.Service.Name == ServiceNames.PremiumSupport))
            .ThenByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .Select(a => new
            {
                Application = a,
                IsPriority = db.ClientServices.Any(cs => cs.ClientId == a.ClientId
                                                        && cs.Status == ClientServiceStatus.Active
                                                        && cs.Service.Name == ServiceNames.PremiumSupport)
            })
            .ToListAsync();

        return new PagedResult<ApplicationDto>
        {
            Items = rows.Select(r => ToDto(r.Application, maskOperator, r.IsPriority)).ToList(),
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
