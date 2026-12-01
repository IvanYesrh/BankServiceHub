using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>Журнал аудита (только Administrator): audit.list.</summary>
public sealed class AuditHandlers : IHandlerGroup
{
    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public AuditHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.AuditList, [Role.Administrator], ListAsync);
    }

    private async Task<object?> ListAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var query = ctx.Payload<AuditQuery>();
        query.Normalize();
        ValidatePeriod(query);

        await using var db = _s.NewDb();
        var logs = db.AuditLogs.AsNoTracking();

        // Границы суток — по локальному времени сервера, как в выписке и отчётах; конец периода включительно
        if (query.From is { } from)
        {
            var fromUtc = TransactionMapper.DayStartUtc(from.Date);
            logs = logs.Where(a => a.CreatedAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = TransactionMapper.DayStartUtc(to.Date.AddDays(1));
            logs = logs.Where(a => a.CreatedAt < toUtc);
        }

        var login = query.UserLogin?.Trim();
        if (!string.IsNullOrEmpty(login))
        {
            logs = logs.Where(a => a.Login != null && a.Login.Contains(login));
        }

        var action = query.Action?.Trim();
        if (!string.IsNullOrEmpty(action))
        {
            logs = logs.Where(a => a.Action == action);
        }

        if (query.Result is { } result)
        {
            logs = logs.Where(a => a.Result == result);
        }

        var total = await logs.CountAsync();
        var skip = (int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue);
        var items = await logs
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                UserLogin = a.Login,
                Action = a.Action,
                Entity = a.Entity,
                EntityId = a.EntityId,
                Details = a.Details,
                Result = a.Result,
                IpAddress = a.IpAddress,
                CreatedAt = a.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<AuditLogDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    private static void ValidatePeriod(AuditQuery query)
    {
        foreach (var date in new[] { query.From, query.To })
        {
            if (date is { } value && (value.Year < 2000 || value.Year > 2200))
            {
                throw new ApiException(ErrorCodes.Validation, "Некорректный период");
            }
        }

        if (query.From is { } from && query.To is { } to && to.Date < from.Date)
        {
            throw new ApiException(ErrorCodes.Validation, "Дата окончания периода раньше даты начала");
        }
    }
}
