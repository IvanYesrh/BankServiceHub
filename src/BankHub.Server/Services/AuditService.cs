using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Logging;
using BankHub.Shared;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Services;

/// <summary>Запись событий в журнал аудита (своим контекстом БД на каждую запись). Ошибки записи не пробрасываются.</summary>
/// <remarks>Класс partial: перегрузка с RequestContext добавляется в подэтапе S3b (файл AuditService.Context.cs).</remarks>
public sealed partial class AuditService
{
    private readonly DbContextOptions<BankDbContext> _dbOptions;

    /// <summary>Создаёт сервис аудита с параметрами подключения к БД.</summary>
    public AuditService(DbContextOptions<BankDbContext> dbOptions)
    {
        _dbOptions = dbOptions;
    }

    /// <summary>Пишет запись аудита; при сбое записи пишет WARN в журнал и не бросает исключение.</summary>
    public async Task WriteAsync(
        int? userId,
        string? login,
        string action,
        string? entity,
        string? entityId,
        string? details,
        AuditResult result,
        string ip)
    {
        try
        {
            await using var db = new BankDbContext(_dbOptions);
            db.AuditLogs.Add(new AuditLog
            {
                UserId = userId,
                Login = Truncate(login, 20),
                Action = Truncate(action, 40) ?? string.Empty,
                Entity = Truncate(entity, 30),
                EntityId = Truncate(entityId, 30),
                Details = Truncate(details, 500),
                Result = result,
                IpAddress = Truncate(ip, 45) ?? string.Empty,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось записать аудит {action}: {ex.Message}");
        }
    }

    // Строки усекаются по длине столбцов, чтобы запись не отклонялась БД
    private static string? Truncate(string? value, int maxLength)
    {
        return value is null || value.Length <= maxLength ? value : value[..maxLength];
    }
}
