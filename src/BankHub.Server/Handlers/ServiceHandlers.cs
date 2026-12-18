using System.Globalization;
using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>
/// Каталог сервисов и подключения клиента: services.list (все роли), services.my, services.disconnect (клиент),
/// services.save (администратор).
/// </summary>
public sealed class ServiceHandlers : IHandlerGroup
{
    private const int MaxRequirementsLength = 300;

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public ServiceHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.ServicesList, [Role.Customer, Role.Operator, Role.Administrator], ListAsync);
        d.Register(ActionNames.ServicesMy, [Role.Customer], MyAsync);
        d.Register(ActionNames.ServicesDisconnect, [Role.Customer], DisconnectAsync);
        d.Register(ActionNames.ServicesSave, [Role.Administrator], SaveAsync);
    }

    /// <summary>Преобразует сервис в DTO; признаки подключения и заявки заполняются только для клиента.</summary>
    internal static ServiceDto ToServiceDto(Service service, bool isConnected = false, bool hasPendingApplication = false)
    {
        return new ServiceDto
        {
            Id = service.Id,
            Name = service.Name,
            Description = service.Description,
            Category = service.Category,
            MonthlyFee = service.MonthlyFee,
            Requirements = service.Requirements,
            IsActive = service.IsActive,
            CreatedAt = service.CreatedAt,
            UpdatedAt = service.UpdatedAt,
            IsConnected = isConnected,
            HasPendingApplication = hasPendingApplication
        };
    }

    /// <summary>Преобразует подключение (с загруженным Service) в DTO; используется и в clients.get.</summary>
    internal static ClientServiceDto ToClientServiceDto(ClientService connection)
    {
        return new ClientServiceDto
        {
            Id = connection.Id,
            ServiceId = connection.ServiceId,
            ServiceName = connection.Service.Name,
            Category = connection.Service.Category,
            MonthlyFee = connection.Service.MonthlyFee,
            Status = connection.Status,
            ConnectedAt = connection.ConnectedAt,
            DisconnectedAt = connection.DisconnectedAt,
            LastChargedAt = connection.LastChargedAt,
            NextChargeAt = connection.NextChargeAt
        };
    }

    private async Task<object?> ListAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var query = ctx.Payload<ServicesQuery>();
        var isCustomer = session.Role == Role.Customer;

        await using var db = _s.NewDb();
        var services = db.Services.AsNoTracking();

        // Клиент всегда видит только активные сервисы
        if (isCustomer || query.OnlyActive)
        {
            services = services.Where(s => s.IsActive);
        }

        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            services = services.Where(s => s.Name.Contains(search) || s.Description.Contains(search));
        }

        var category = query.Category?.Trim();
        if (!string.IsNullOrEmpty(category))
        {
            services = services.Where(s => s.Category == category);
        }

        var items = await services.OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync();
        if (!isCustomer)
        {
            return items.Select(s => ToServiceDto(s)).ToList();
        }

        var clientId = RequireClientId(session);
        // Приостановленный сервис тоже считается подключённым: заявку повторно подавать нельзя
        var connected = await db.ClientServices
            .Where(cs => cs.ClientId == clientId
                         && (cs.Status == ClientServiceStatus.Active || cs.Status == ClientServiceStatus.Suspended))
            .Select(cs => cs.ServiceId)
            .ToListAsync();
        var pending = await db.Applications
            .Where(a => a.ClientId == clientId
                        && a.Type == ApplicationType.ConnectService
                        && (a.Status == ApplicationStatus.New || a.Status == ApplicationStatus.InReview))
            .Select(a => a.ServiceId)
            .ToListAsync();

        var connectedIds = connected.ToHashSet();
        var pendingIds = pending.Where(id => id.HasValue).Select(id => id.GetValueOrDefault()).ToHashSet();
        return items.Select(s => ToServiceDto(s, connectedIds.Contains(s.Id), pendingIds.Contains(s.Id))).ToList();
    }

    private async Task<object?> MyAsync(RequestContext ctx)
    {
        var clientId = RequireClientId(ctx.RequireSession());
        await using var db = _s.NewDb();
        var rows = await db.ClientServices
            .AsNoTracking()
            .Include(cs => cs.Service)
            .Where(cs => cs.ClientId == clientId)
            .OrderByDescending(cs => cs.ConnectedAt)
            .ThenByDescending(cs => cs.Id)
            .ToListAsync();
        return rows.Select(ToClientServiceDto).ToList();
    }

    private async Task<object?> DisconnectAsync(RequestContext ctx)
    {
        var clientId = RequireClientId(ctx.RequireSession());
        var request = ctx.Payload<IdRequest>();

        await using var db = _s.NewDb();
        var connection = await db.ClientServices.Include(cs => cs.Service).FirstOrDefaultAsync(cs => cs.Id == request.Id)
                         ?? throw new ApiException(ErrorCodes.NotFound, "Подключение не найдено");
        if (connection.ClientId != clientId)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Подключение вам не принадлежит");
        }

        if (connection.Status == ClientServiceStatus.Disconnected)
        {
            throw new ApiException(ErrorCodes.Conflict, "Сервис уже отключён");
        }

        // «Интернет-банкинг» — базовый сервис: без него клиент не сможет войти в систему (расширение S17)
        if (connection.Service.Name == ServiceNames.InternetBanking)
        {
            throw new ApiException(ErrorCodes.Conflict,
                "«Интернет-банкинг» — базовый сервис: без него работа с системой невозможна, отключить его нельзя");
        }

        connection.Status = ClientServiceStatus.Disconnected;
        connection.DisconnectedAt = DateTime.UtcNow;
        // Начисления по отключённому сервису больше не планируются
        connection.NextChargeAt = null;
        await db.SaveChangesAsync();

        await _s.Audit.WriteAsync(ctx, AuditActions.ServiceDisconnect, "ClientService", connection.Id.ToString(),
            $"Сервис «{connection.Service.Name}»");
        return null;
    }

    private async Task<object?> SaveAsync(RequestContext ctx)
    {
        var request = ctx.Payload<ServiceEditRequest>();
        var name = request.Name?.Trim() ?? string.Empty;
        var description = request.Description?.Trim() ?? string.Empty;
        var category = request.Category?.Trim() ?? string.Empty;
        var requirements = string.IsNullOrWhiteSpace(request.Requirements) ? null : request.Requirements.Trim();
        ThrowFirst(
            Validators.ServiceName(name),
            Validators.ServiceDescription(description),
            Constants.ServiceCategories.Contains(category) ? null : "Недопустимая категория",
            Validators.MonthlyFee(request.MonthlyFee),
            requirements is { Length: > MaxRequirementsLength } ? "Требования не длиннее 300 символов" : null);

        var isNew = request.Id == 0;
        var now = DateTime.UtcNow;

        await using var db = _s.NewDb();
        var service = isNew
            ? new Service { CreatedAt = now }
            : await db.Services.FirstOrDefaultAsync(s => s.Id == request.Id)
              ?? throw new ApiException(ErrorCodes.NotFound, "Сервис не найден");
        await EnsureNameFreeAsync(db, name, request.Id);

        service.Name = name;
        service.Description = description;
        service.Category = category;
        service.MonthlyFee = request.MonthlyFee;
        service.Requirements = requirements;
        service.IsActive = request.IsActive;
        service.UpdatedAt = now;
        if (isNew)
        {
            db.Services.Add(service);
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Название могли занять между проверкой и сохранением
            await using var check = _s.NewDb();
            await EnsureNameFreeAsync(check, name, request.Id);
            throw;
        }

        var details = $"«{service.Name}», {service.Category}, {service.MonthlyFee.ToString("N2", Ru)} BYN/мес, "
                      + (service.IsActive ? "активен" : "неактивен");
        await _s.Audit.WriteAsync(ctx, isNew ? AuditActions.ServiceCreate : AuditActions.ServiceUpdate,
            "Service", service.Id.ToString(), details);
        return ToServiceDto(service);
    }

    private static async Task EnsureNameFreeAsync(BankDbContext db, string name, int serviceId)
    {
        if (await db.Services.AnyAsync(s => s.Name == name && s.Id != serviceId))
        {
            throw new ApiException(ErrorCodes.Conflict, "Сервис с таким названием уже существует");
        }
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
