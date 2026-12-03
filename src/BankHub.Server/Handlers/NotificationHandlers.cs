using BankHub.Server.Data.Entities;
using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>Уведомления клиента: notifications.list, notifications.unreadCount, notifications.markRead, notifications.markAllRead.</summary>
public sealed class NotificationHandlers : IHandlerGroup
{
    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public NotificationHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы (все — только для роли Customer).</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.NotificationsList, [Role.Customer], ListAsync);
        d.Register(ActionNames.NotificationsUnreadCount, [Role.Customer], UnreadCountAsync);
        d.Register(ActionNames.NotificationsMarkRead, [Role.Customer], MarkReadAsync);
        d.Register(ActionNames.NotificationsMarkAllRead, [Role.Customer], MarkAllReadAsync);
    }

    private async Task<object?> ListAsync(RequestContext ctx)
    {
        var userId = ctx.RequireSession().UserId;
        var query = ctx.Payload<NotificationsQuery>();
        query.Normalize();

        await using var db = _s.NewDb();

        // Без фильтра отдаются уведомления в приложении: SMS-записи живут в журнале «СМС-центра» (S16d)
        var channel = query.Channel ?? NotificationChannel.InApp;
        var notifications = db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && n.Channel == channel);
        if (query.OnlyUnread)
        {
            notifications = notifications.Where(n => !n.IsRead);
        }

        var total = await notifications.CountAsync();
        var skip = (int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue);
        var rows = await notifications
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .ToListAsync();

        // Телефон нужен только журналу SMS: он один на клиента и берётся из профиля
        var phone = channel == NotificationChannel.Sms
            ? await db.Clients.Where(c => c.UserId == userId).Select(c => c.Phone).FirstOrDefaultAsync()
            : null;

        return new PagedResult<NotificationDto>
        {
            Items = rows.Select(n => ToDto(n, phone)).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    private async Task<object?> UnreadCountAsync(RequestContext ctx)
    {
        var userId = ctx.RequireSession().UserId;
        await using var db = _s.NewDb();
        // SMS-записи журнала непрочитанными не бывают, поэтому счётчик считается только по каналу в приложении
        return await db.Notifications.CountAsync(n =>
            n.UserId == userId && n.Channel == NotificationChannel.InApp && !n.IsRead);
    }

    private async Task<object?> MarkReadAsync(RequestContext ctx)
    {
        var userId = ctx.RequireSession().UserId;
        var request = ctx.Payload<IdRequest>();

        await using var db = _s.NewDb();
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == request.Id)
                           ?? throw new ApiException(ErrorCodes.NotFound, "Уведомление не найдено");
        if (notification.UserId != userId)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Уведомление вам не принадлежит");
        }

        // Повторная отметка уже прочитанного — не ошибка
        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await db.SaveChangesAsync();
        }

        return null;
    }

    private async Task<object?> MarkAllReadAsync(RequestContext ctx)
    {
        var userId = ctx.RequireSession().UserId;
        await using var db = _s.NewDb();
        await db.Notifications
            .Where(n => n.UserId == userId && n.Channel == NotificationChannel.InApp && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
        return null;
    }

    private static NotificationDto ToDto(Notification notification, string? phone)
    {
        return new NotificationDto
        {
            Id = notification.Id,
            Type = notification.Type,
            Title = notification.Title,
            Message = notification.Message,
            IsRead = notification.IsRead,
            Channel = notification.Channel,
            Phone = notification.Channel == NotificationChannel.Sms ? phone : null,
            CreatedAt = notification.CreatedAt
        };
    }
}
