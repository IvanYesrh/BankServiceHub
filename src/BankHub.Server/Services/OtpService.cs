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
/// Одноразовые коды подтверждения операций (расширение S16f). Сервер выдаёт код для денежной операции клиента
/// (порог 0 в настройках — для любой суммы), отправляет его записью канала SMS в «СМС-центр» и проверяет
/// при повторном запросе с кодом: срок действия, назначение, сумму, получателя и число попыток.
/// С расширения S17 код привязан к получателю операции: код, выданный на один перевод или платёж,
/// нельзя применить к операции в пользу другого получателя. С расширения S18 кодом подтверждается
/// и запрос нового CVV карты.
/// </summary>
public sealed class OtpService
{
    /// <summary>Назначение кода — подтверждение перевода.</summary>
    public const string TransferPurpose = "TRANSFER";

    /// <summary>Назначение кода — подтверждение платежа в пользу поставщика услуг (расширение S17).</summary>
    public const string PaymentPurpose = "PAYMENT";

    /// <summary>Назначение кода — подтверждение запроса нового CVV карты (расширение S18).</summary>
    public const string CardCvvPurpose = "CARD_CVV";

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;

    /// <summary>Создаёт сервис кодов поверх общих служб сервера.</summary>
    public OtpService(ServerServices services)
    {
        _s = services;
    }

    /// <summary>
    /// Текст ответа OTP_REQUIRED: что подтверждается и где взять код. Порог 0 — код нужен для любой суммы,
    /// тогда сумма в тексте не называется.
    /// </summary>
    public static string RequiredMessage(string operation, decimal threshold, string currency)
    {
        var amount = threshold > 0m ? $" на сумму от {threshold.ToString("N2", Ru)} {currency}" : string.Empty;
        return $"{operation}{amount} подтверждается одноразовым кодом из «СМС-центра» "
               + $"(действует {Constants.OtpTtlMinutes} мин).";
    }

    /// <summary>
    /// Выдаёт новый код подтверждения: закрывает прежние неиспользованные коды пользователя того же
    /// назначения, сохраняет запись, отправляет текст в «СМС-центр» и пишет аудит выдачи.
    /// </summary>
    /// <param name="purpose">Назначение кода: <see cref="TransferPurpose"/> или <see cref="PaymentPurpose"/>.</param>
    /// <param name="amount">Сумма операции.</param>
    /// <param name="target">Получатель операции: счёт, поставщик с лицевым счётом или карта.</param>
    public async Task IssueAsync(Session session, string purpose, decimal amount, string target, string details, string ip)
    {
        var now = DateTime.UtcNow;

        await using var db = _s.NewDb();

        // Действующий код на ту же операцию не перевыпускается: клиент может закрыть диалог, посмотреть
        // код в «СМС-центре» и повторить запрос — в журнале не появляется лишних сообщений
        var active = await db.OtpCodes
            .Where(c => c.UserId == session.UserId && c.Purpose == purpose && !c.IsUsed
                        && c.Amount == amount && c.Target == target && c.ExpiresAt > now)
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
            .Where(c => c.UserId == session.UserId && c.Purpose == purpose && !c.IsUsed)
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
            Purpose = purpose,
            Amount = amount,
            Target = target,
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

    /// <summary>
    /// Проверяет код подтверждения операции. Неверный, просроченный, выданный на другую сумму или
    /// другого получателя код прерывает операцию через <see cref="ApiException"/>; успешная проверка
    /// помечает код использованным.
    /// </summary>
    public async Task VerifyAsync(
        Session session, string purpose, decimal amount, string target, string code, string details, string ip)
    {
        await using var db = _s.NewDb();
        var entity = await db.OtpCodes
            .Where(c => c.UserId == session.UserId && c.Purpose == purpose && !c.IsUsed)
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync();

        if (entity is null)
        {
            throw await DenyAsync(session, ip, details, "код не запрошен",
                "Код подтверждения не запрошен или уже использован. Повторите операцию, чтобы получить новый код.");
        }

        var now = DateTime.UtcNow;
        if (entity.ExpiresAt <= now)
        {
            entity.IsUsed = true;
            await db.SaveChangesAsync();
            throw await DenyAsync(session, ip, details, "истёк срок действия",
                $"Срок действия кода истёк ({Constants.OtpTtlMinutes} мин). Повторите операцию, чтобы получить новый код.");
        }

        // Код привязан к операции: сумма и получатель должны совпадать с теми, на которые код выдан
        if (!string.Equals(entity.Code, code, StringComparison.Ordinal))
        {
            throw await FailAttemptAsync(db, entity, session, ip, details, "неверный код");
        }

        if (entity.Amount != amount || !string.Equals(entity.Target, target, StringComparison.Ordinal))
        {
            throw await FailAttemptAsync(db, entity, session, ip, details, "код выдан на другую операцию");
        }

        entity.IsUsed = true;
        await db.SaveChangesAsync();

        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.OtpSuccess, "OtpCode",
            entity.Id.ToString(CultureInfo.InvariantCulture), $"{details}; попыток: {entity.Attempts}",
            AuditResult.Success, ip);
    }

    // Неверная попытка: счётчик увеличивается, после трёх попыток код блокируется
    private async Task<ApiException> FailAttemptAsync(
        BankDbContext db, OtpCode entity, Session session, string ip, string details, string reason)
    {
        entity.Attempts++;
        var left = Math.Max(0, Constants.OtpMaxAttempts - entity.Attempts);
        if (left == 0)
        {
            entity.IsUsed = true;
        }

        await db.SaveChangesAsync();
        var message = left == 0
            ? $"Код заблокирован после {Constants.OtpMaxAttempts} неверных попыток. Повторите операцию, чтобы получить новый код."
            : $"Неверный код подтверждения. Осталось попыток: {left}.";
        return await DenyAsync(session, ip, details, left == 0 ? "код заблокирован" : reason, message);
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
