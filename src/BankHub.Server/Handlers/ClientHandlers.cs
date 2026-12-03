using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>
/// Клиенты банка для оператора: clients.search, clients.get, clients.setBlocked (п. 8.6)
/// и проверка клиента clients.verify (расширение S16g).
/// </summary>
public sealed class ClientHandlers : IHandlerGroup
{
    private const string BlockedSessionReason = "Ваша учётная запись заблокирована";
    private const int MaxReasonLength = 300;

    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public ClientHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы (все — только для роли Operator).</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.ClientsSearch, [Role.Operator], SearchAsync);
        d.Register(ActionNames.ClientsGet, [Role.Operator], GetAsync);
        d.Register(ActionNames.ClientsSetBlocked, [Role.Operator], SetBlockedAsync);
        d.Register(ActionNames.ClientsVerify, [Role.Operator], VerifyAsync);
    }

    private async Task<object?> SearchAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var query = ctx.Payload<ClientsQuery>();
        query.Normalize();

        await using var db = _s.NewDb();
        var clients = db.Clients.AsNoTracking();

        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            clients = clients.Where(c =>
                c.User.FullName.Contains(search)
                || c.User.Login.Contains(search)
                || c.Phone.Contains(search)
                || c.Passport.Contains(search));
        }

        if (query.Status is { } status)
        {
            clients = clients.Where(c => c.User.Status == status);
        }

        if (query.Verification is { } verification)
        {
            clients = clients.Where(c => c.Verification == verification);
        }

        var total = await clients.CountAsync();
        var skip = (int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue);
        var items = await clients
            .OrderBy(c => c.User.FullName)
            .ThenBy(c => c.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .Select(c => new ClientListItemDto
            {
                ClientId = c.Id,
                FullName = c.User.FullName,
                Login = c.User.Login,
                Phone = c.Phone,
                Passport = c.Passport,
                Status = c.User.Status,
                Verification = c.Verification,
                AccountsCount = c.Accounts.Count,
                ServicesCount = c.ClientServices.Count(cs => cs.Status == ClientServiceStatus.Active),
                CreatedAt = c.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<ClientListItemDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    private async Task<object?> GetAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var request = ctx.Payload<IdRequest>();

        await using var db = _s.NewDb();
        var client = await db.Clients.AsNoTracking().Include(c => c.User).FirstOrDefaultAsync(c => c.Id == request.Id)
                     ?? throw new ApiException(ErrorCodes.NotFound, "Клиент не найден");

        var accounts = await db.Accounts
            .AsNoTracking()
            .Where(a => a.ClientId == client.Id)
            .OrderBy(a => a.OpenedAt)
            .ThenBy(a => a.Id)
            .ToListAsync();
        var accountDtos = new List<AccountDto>(accounts.Count);
        foreach (var account in accounts)
        {
            var spent = await TransferService.SpentTodayAsync(db, account.Id);
            accountDtos.Add(AccountHandlers.ToAccountDto(account, spent));
        }

        var services = await db.ClientServices
            .AsNoTracking()
            .Include(cs => cs.Service)
            .Where(cs => cs.ClientId == client.Id)
            .OrderByDescending(cs => cs.ConnectedAt)
            .ThenByDescending(cs => cs.Id)
            .ToListAsync();

        return new ClientDetailDto
        {
            Client = ProfileHandlers.ToClientDto(client),
            Accounts = accountDtos,
            Services = services.Select(ServiceHandlers.ToClientServiceDto).ToList()
        };
    }

    // Проверка клиента (S16g): до неё денежные операции запрещены, после — разрешены
    private async Task<object?> VerifyAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<IdRequest>();

        await using var db = _s.NewDb();
        var client = await db.Clients.Include(c => c.User).FirstOrDefaultAsync(c => c.Id == request.Id)
                     ?? throw new ApiException(ErrorCodes.NotFound, "Клиент не найден");

        if (client.Verification != ClientStatus.Pending)
        {
            throw new ApiException(ErrorCodes.Conflict, "Клиент уже проверен");
        }

        client.Verification = ClientStatus.Verified;
        client.VerifiedAt = DateTime.UtcNow;
        client.VerifiedByUserId = session.UserId;
        await db.SaveChangesAsync();

        var who = $"Клиент {client.User.FullName} ({client.User.Login})";
        await _s.Audit.WriteAsync(ctx, AuditActions.ClientVerify, "Client", client.Id.ToString(), who);

        // Клиент узнаёт о результате проверки уведомлением (push notification.new)
        await _s.Notifications.NotifyAsync(
            client.UserId,
            NotificationType.System,
            "Проверка клиента пройдена",
            "Банк проверил ваши данные: переводы и операции по счетам доступны.");

        return ProfileHandlers.ToClientDto(client);
    }

    private async Task<object?> SetBlockedAsync(RequestContext ctx)
    {
        var request = ctx.Payload<SetBlockedRequest>();
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (request.Blocked)
        {
            ThrowFirst(
                Validators.Reason(reason),
                reason is { Length: > MaxReasonLength } ? "Причина не длиннее 300 символов" : null);
        }

        await using var db = _s.NewDb();
        var client = await db.Clients.Include(c => c.User).FirstOrDefaultAsync(c => c.Id == request.Id)
                     ?? throw new ApiException(ErrorCodes.NotFound, "Клиент не найден");
        var user = client.User;

        if (request.Blocked)
        {
            if (user.Status == UserStatus.Blocked)
            {
                throw new ApiException(ErrorCodes.Conflict, "Клиент уже заблокирован");
            }

            user.Status = UserStatus.Blocked;
        }
        else
        {
            if (user.Status != UserStatus.Blocked)
            {
                throw new ApiException(ErrorCodes.Conflict, "Клиент не заблокирован");
            }

            user.Status = UserStatus.Active;
            user.FailedAttempts = 0;
            user.LockedUntil = null;
        }

        await db.SaveChangesAsync();

        var who = $"Клиент {user.FullName} ({user.Login})";
        if (request.Blocked)
        {
            // Сессия завершается после сохранения статуса; аудит пишется один раз — CLIENT_BLOCK с причиной
            await _s.Sessions.TerminateUserAsync(user.Id, BlockedSessionReason, null);
            await _s.Audit.WriteAsync(ctx, AuditActions.ClientBlock, "Client", client.Id.ToString(), $"{who}: {reason}");
        }
        else
        {
            await _s.Audit.WriteAsync(ctx, AuditActions.ClientUnblock, "Client", client.Id.ToString(), who);
        }

        return null;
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
