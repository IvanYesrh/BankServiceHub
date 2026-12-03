using System.Globalization;
using System.Security.Cryptography;
using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Services;

/// <summary>
/// Одноразовые коды подтверждения операций (расширение S16f). Сервер выдаёт код, когда сумма перевода
/// достигает порога из настроек, отправляет его записью канала SMS в «СМС-центр» и проверяет при повторном
/// запросе с кодом: срок действия, соответствие суммы и ограниченное число попыток.
/// </summary>
public sealed class OtpService
{
    /// <summary>Назначение кода — подтверждение перевода.</summary>
    public const string TransferPurpose = "TRANSFER";

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;

    /// <summary>Создаёт сервис кодов поверх общих служб сервера.</summary>
    public OtpService(ServerServices services)
    {
        _s = services;
    }

    /// <summary>
    /// Выдаёт новый код подтверждения: закрывает прежние неиспользованные коды пользователя, сохраняет
    /// запись, отправляет текст в «СМС-центр» и пишет аудит выдачи.
    /// </summary>
    public async Task IssueAsync(Session session, decimal amount, string details, string ip)
    {
        var now = DateTime.UtcNow;

        await using (var db = _s.NewDb())
        {
            // Действующий код на ту же сумму не перевыпускается: клиент может закрыть диалог, посмотреть
            // код в «СМС-центре» и повторить перевод — в журнале не появляется лишних сообщений
            var active = await db.OtpCodes
                .Where(c => c.UserId == session.UserId && c.Purpose == TransferPurpose && !c.IsUsed
                            && c.Amount == amount && c.ExpiresAt > now)
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync();

            if (active is not null)
            {
                await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.OtpIssue, "OtpCode",
                    active.Id.ToString(CultureInfo.InvariantCulture),
                    $"{details}; действующий код уже выдан, повторно не отправлялся", AuditResult.Success, ip);
                return;
            }

            // Действующим считается только последний код: прежние закрываются, чтобы старый код не сработал
            var previous = await db.OtpCodes
                .Where(c => c.UserId == session.UserId && c.Purpose == TransferPurpose && !c.IsUsed)
                .ToListAsync();
            foreach (var item in previous)
            {
                item.IsUsed = true;
            }

            var code = NextCode();
            var expiresAt = now.AddMinutes(Constants.OtpTtlMinutes);
            db.OtpCodes.Add(new OtpCode
            {
                UserId = session.UserId,
                Code = code,
                Purpose = TransferPurpose,
                Amount = amount,
                Attempts = 0,
                IsUsed = false,
                CreatedAt = now,
                ExpiresAt = expiresAt
            });
            await db.SaveChangesAsync();

            // Код подтверждения — не информационная рассылка: он уходит в журнал независимо от услуги
            await _s.Notifications.SendSecuritySmsAsync(session.UserId,
                $"Код подтверждения операции: {code}. Действует {Constants.OtpTtlMinutes} мин. Никому не сообщайте.",
                now);

            await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.OtpIssue, "OtpCode", null,
                $"{details}; код действует до {expiresAt.ToLocalTime().ToString("HH:mm", Ru)}",
                AuditResult.Success, ip);
        }
    }

    /// <summary>
    /// Проверяет код подтверждения перевода. Неверный, просроченный или отсутствующий код прерывает
    /// операцию через <see cref="ApiException"/>; успешная проверка помечает код использованным.
    /// </summary>
    public async Task VerifyAsync(Session session, decimal amount, string code, string details, string ip)
    {
        await using var db = _s.NewDb();
        var entity = await db.OtpCodes
            .Where(c => c.UserId == session.UserId && c.Purpose == TransferPurpose && !c.IsUsed)
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync();

        if (entity is null)
        {
            throw await DenyAsync(session, ip, details, "код не запрошен",
                "Код подтверждения не запрошен или уже использован. Повторите перевод, чтобы получить новый код.");
        }

        var now = DateTime.UtcNow;
        if (entity.ExpiresAt <= now)
        {
            entity.IsUsed = true;
            await db.SaveChangesAsync();
            throw await DenyAsync(session, ip, details, "истёк срок действия",
                $"Срок действия кода истёк ({Constants.OtpTtlMinutes} мин). Повторите перевод, чтобы получить новый код.");
        }

        // Код привязан к сумме: чужой или изменённый перевод тем же кодом не пройдёт
        if (!string.Equals(entity.Code, code, StringComparison.Ordinal) || entity.Amount != amount)
        {
            entity.Attempts++;
            var left = Math.Max(0, Constants.OtpMaxAttempts - entity.Attempts);
            if (left == 0)
            {
                entity.IsUsed = true;
            }

            await db.SaveChangesAsync();
            var message = left == 0
                ? $"Код заблокирован после {Constants.OtpMaxAttempts} неверных попыток. Повторите перевод, чтобы получить новый код."
                : $"Неверный код подтверждения. Осталось попыток: {left}.";
            throw await DenyAsync(session, ip, details, left == 0 ? "код заблокирован" : "неверный код", message);
        }

        entity.IsUsed = true;
        await db.SaveChangesAsync();

        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.OtpSuccess, "OtpCode",
            entity.Id.ToString(CultureInfo.InvariantCulture), $"{details}; попыток: {entity.Attempts}",
            AuditResult.Success, ip);
    }

    // Неудачная проверка пишется в аудит отдельным контекстом и возвращает ошибку для клиента
    private async Task<ApiException> DenyAsync(Session session, string ip, string details, string reason, string message)
    {
        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.OtpFailed, "OtpCode", null,
            $"{details}; {reason}", AuditResult.Failure, ip);
        return new ApiException(ErrorCodes.Validation, message);
    }

    // Коды берутся из криптографического генератора: последовательность непредсказуема
    private static string NextCode()
    {
        var value = RandomNumberGenerator.GetInt32(0, 1_000_000);
        return value.ToString("D" + Constants.OtpCodeLength.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }
}
