using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Logging;
using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Services;

/// <summary>
/// Создание уведомлений в БД и отправка push notification.new владельцу. С расширения S16d
/// уведомления о движениях по счёту дублируются SMS-сообщением, если у клиента подключено
/// «SMS-информирование»: запись с каналом Sms попадает в журнал «СМС-центра».
/// </summary>
public sealed class NotificationService
{
    /// <summary>Название сервиса, подключение которого включает SMS-информирование.</summary>
    public const string SmsServiceName = "SMS-информирование";

    /// <summary>Заголовок SMS-записи: в SMS заголовка нет, в журнале видно название услуги.</summary>
    private const string SmsTitle = SmsServiceName;

    /// <summary>Префикс текста SMS: так сообщение выглядит как рассылка банка.</summary>
    private const string SmsPrefix = "BankServiceHub: ";

    /// <summary>Длина одного SMS (символов) — текст усекается, чтобы запись не превышала лимит.</summary>
    private const int SmsMaxLength = 160;

    /// <summary>Заголовок записи с кодом подтверждения операции (расширение S16f).</summary>
    private const string OtpTitle = "Код подтверждения";

    private readonly DbContextOptions<BankDbContext> _dbOptions;
    private readonly SessionManager _sessions;

    /// <summary>Создаёт сервис с параметрами БД и менеджером сессий (для push).</summary>
    public NotificationService(DbContextOptions<BankDbContext> dbOptions, SessionManager sessions)
    {
        _dbOptions = dbOptions;
        _sessions = sessions;
    }

    /// <summary>Создаёт Notification в БД (своим контекстом), затем шлёт push notification.new владельцу; возвращает DTO.</summary>
    public async Task<NotificationDto> NotifyAsync(int userId, NotificationType type, string title, string message)
    {
        var entity = new Notification
        {
            UserId = userId,
            Type = type,
            Title = Truncate(title, 100),
            Message = Truncate(message, 400),
            IsRead = false,
            Channel = NotificationChannel.InApp,
            CreatedAt = DateTime.UtcNow
        };

        await using (var db = new BankDbContext(_dbOptions))
        {
            db.Notifications.Add(entity);
            await db.SaveChangesAsync();
        }

        var dto = new NotificationDto
        {
            Id = entity.Id,
            Type = entity.Type,
            Title = entity.Title,
            Message = entity.Message,
            IsRead = entity.IsRead,
            Channel = entity.Channel,
            CreatedAt = entity.CreatedAt
        };

        // Если пользователь не в сети, push молча пропускается; сбой отправки логирует SessionManager
        await _sessions.SendToUserAsync(userId, EventNames.NotificationNew, dto);

        // SMS отправляется после уведомления в приложении и не влияет на его результат
        await TrySendSmsAsync(userId, type, entity.Message, entity.CreatedAt);
        return dto;
    }

    /// <summary>
    /// Проверяет, подключено ли у клиента «SMS-информирование»; если да — пишет запись журнала «СМС-центр».
    /// Возвращает true, если SMS-сообщение зафиксировано.
    /// </summary>
    public async Task<bool> TrySendSmsAsync(int userId, NotificationType type, string message, DateTime createdAt)
    {
        if (!IsSmsType(type))
        {
            return false;
        }

        try
        {
            await using var db = new BankDbContext(_dbOptions);

            // Один запрос: телефон клиента и признак активного подключения «SMS-информирования»
            var client = await db.Clients
                .Where(c => c.UserId == userId)
                .Select(c => new
                {
                    Phone = c.Phone,
                    HasSms = c.ClientServices.Any(cs => cs.Status == ClientServiceStatus.Active
                                                        && cs.Service.Name == SmsServiceName)
                })
                .FirstOrDefaultAsync();

            if (client is null || !client.HasSms)
            {
                return false;
            }

            // Запись журнала: SMS не влияет на счётчик непрочитанных, поэтому сразу помечается прочитанной
            db.Notifications.Add(new Notification
            {
                UserId = userId,
                Type = type,
                Title = Truncate(SmsTitle, 100),
                Message = Truncate(SmsPrefix + message, SmsMaxLength),
                IsRead = true,
                Channel = NotificationChannel.Sms,
                CreatedAt = createdAt
            });
            await db.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            // Сбой SMS не должен ломать уведомление в приложении и саму операцию
            Log.Warn($"Не удалось зафиксировать SMS для пользователя {userId}: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Пишет сообщение в журнал «СМС-центр» независимо от подключения услуги «SMS-информирование»
    /// (расширение S16f): без кода подтверждения операцию выполнить нельзя, поэтому код доставляется всегда.
    /// </summary>
    public async Task<bool> SendSecuritySmsAsync(int userId, string message, DateTime createdAt)
    {
        try
        {
            await using var db = new BankDbContext(_dbOptions);
            db.Notifications.Add(new Notification
            {
                UserId = userId,
                Type = NotificationType.Otp,
                Title = Truncate(OtpTitle, 100),
                Message = Truncate(SmsPrefix + message, SmsMaxLength),
                IsRead = true,
                Channel = NotificationChannel.Sms,
                CreatedAt = createdAt
            });
            await db.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            // Отсутствие записи не отменяет выдачу кода: клиент увидит ошибку и запросит код повторно
            Log.Warn($"Не удалось записать код подтверждения для пользователя {userId}: {ex.Message}");
            return false;
        }
    }

    // SMS-информирование относится только к движениям по счёту; решения по заявкам — только в приложении
    private static bool IsSmsType(NotificationType type)
    {
        // С расширения S16h SMS уходит и о платежах в пользу поставщиков услуг
        return type is NotificationType.TransferIn or NotificationType.Deposit
            or NotificationType.ServiceFee or NotificationType.Payment;
    }

    /// <summary>Длина текста SMS для проверки в тестах.</summary>
    public static int SmsLengthLimit => SmsMaxLength;

    // Строки усекаются по длине столбцов, чтобы запись не отклонялась БД
    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
