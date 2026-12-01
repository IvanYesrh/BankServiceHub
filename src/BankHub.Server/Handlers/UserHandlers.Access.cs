using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

public sealed partial class UserHandlers
{
    private const string BlockedSessionReason = "Ваша учётная запись заблокирована";
    private const string PasswordResetReason = "Пароль сброшен администратором. Войдите заново";
    private const int MaxReasonLength = 300;

    private async Task<object?> SetBlockedAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<SetBlockedRequest>();
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (request.Blocked)
        {
            ThrowFirst(
                Validators.Reason(reason),
                reason is { Length: > MaxReasonLength } ? "Причина не длиннее 300 символов" : null);
        }

        await using var db = _s.NewDb();
        var user = await db.Users.Include(u => u.Client).FirstOrDefaultAsync(u => u.Id == request.Id)
                   ?? throw new ApiException(ErrorCodes.NotFound, "Пользователь не найден");

        if (request.Blocked)
        {
            if (user.Id == session.UserId)
            {
                throw new ApiException(ErrorCodes.Forbidden, "Нельзя заблокировать себя");
            }

            if (user.Status == UserStatus.Blocked)
            {
                throw new ApiException(ErrorCodes.Conflict, "Пользователь уже заблокирован");
            }

            user.Status = UserStatus.Blocked;
        }
        else
        {
            if (user.Status != UserStatus.Blocked)
            {
                throw new ApiException(ErrorCodes.Conflict, "Пользователь не заблокирован");
            }

            user.Status = UserStatus.Active;
            user.FailedAttempts = 0;
            user.LockedUntil = null;
        }

        await db.SaveChangesAsync();

        if (request.Blocked)
        {
            // Сессия завершается без отдельной записи SESSION_*: аудит один — с причиной
            await _s.Sessions.TerminateUserAsync(user.Id, BlockedSessionReason, null);
        }

        // Для клиентов пишутся действия CLIENT_*, для сотрудников — USER_* (п. 8.6)
        var client = user.Client;
        var isClient = client is not null;
        var action = (request.Blocked, isClient) switch
        {
            (true, true) => AuditActions.ClientBlock,
            (true, false) => AuditActions.UserBlock,
            (false, true) => AuditActions.ClientUnblock,
            _ => AuditActions.UserUnblock
        };
        var who = $"{(isClient ? "Клиент" : "Сотрудник")} {user.FullName} ({user.Login})";
        var details = request.Blocked ? $"{who}: {reason}" : who;
        var entityId = client is not null ? client.Id : user.Id;
        await _s.Audit.WriteAsync(ctx, action, isClient ? "Client" : "User", entityId.ToString(), details);
        return null;
    }

    private async Task<object?> ResetPasswordAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<ResetPasswordRequest>();
        ThrowFirst(Validators.Password(request.NewPassword));

        await using var db = _s.NewDb();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.Id)
                   ?? throw new ApiException(ErrorCodes.NotFound, "Пользователь не найден");

        if (user.Id == session.UserId)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Свой пароль меняется в профиле");
        }

        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        user.FailedAttempts = 0;
        user.LockedUntil = null;
        await db.SaveChangesAsync();

        await _s.Sessions.TerminateUserAsync(user.Id, PasswordResetReason, null);
        await _s.Audit.WriteAsync(ctx, AuditActions.PasswordReset, "User", user.Id.ToString(),
            $"Пароль пользователя {user.Login} сброшен");
        return null;
    }
}
