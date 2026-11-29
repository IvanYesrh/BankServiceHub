using BankHub.Server.Net;
using BankHub.Shared;

namespace BankHub.Server.Services;

public sealed partial class AuditService
{
    /// <summary>Пишет запись аудита от имени пользователя запроса (для анонимных запросов логин и id пустые).</summary>
    public Task WriteAsync(
        RequestContext ctx,
        string action,
        string? entity = null,
        string? entityId = null,
        string? details = null,
        AuditResult result = AuditResult.Success)
    {
        return WriteAsync(ctx.Session?.UserId, ctx.Session?.Login, action, entity, entityId, details, result, ctx.Ip);
    }
}
