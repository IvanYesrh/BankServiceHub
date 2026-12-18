using System.Globalization;
using System.Security.Cryptography;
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
/// Виртуальные карты клиента (расширение S16j). Карта выпускается к счёту в его валюте и живёт
/// заданный срок (Constants.CardValidityYears); клиент может её заблокировать и разблокировать.
/// В списке карт в протокол уходит только маска «**** **** **** 1234»; полный номер владелец
/// получает отдельным действием cards.reveal, а CVV — один раз при выпуске. С расширения S18
/// клиент может запросить новый CVV в SMS (cards.cvvRequest): сервер выпускает новый код,
/// перезаписывает хеш и отправляет код в «СМС-центр».
/// </summary>
public sealed class CardService
{
    private const int NumberLength = 16;
    private const int MaxGenerateAttempts = 10;
    private const int CvvLength = 3;

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;
    private readonly BillingService _billing;
    private readonly PaymentService _payments;
    private readonly OtpService _otp;

    /// <summary>Создаёт сервис карт поверх общих служб сервера.</summary>
    public CardService(ServerServices services)
    {
        _s = services;
        _billing = new BillingService(services);
        _payments = new PaymentService(services);
        _otp = new OtpService(services);
    }

    /// <summary>Карты клиента сессии: сначала новые; истёкшие показываются со статусом Expired.</summary>
    public async Task<List<CardDto>> ListAsync(Session session)
    {
        var clientId = RequireClientId(session);
        var now = DateTime.UtcNow;

        await using var db = _s.NewDb();
        var cards = await db.Cards
            .AsNoTracking()
            .Include(c => c.Account)
            .Where(c => c.ClientId == clientId)
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .ToListAsync();

        return cards.Select(c => ToDto(c, c.Account, now)).ToList();
    }

    /// <summary>
    /// Выпускает виртуальную карту на счёт клиента (cards.issue). Проверки: клиент проверен банком,
    /// счёт принадлежит ему, не достигнут лимит карт (Constants.MaxCardsPerClient) и на этот счёт
    /// ещё нет действующей карты. Возвращает карту и CVV: код показывается клиенту один раз,
    /// на сервере остаётся только его хеш.
    /// </summary>
    public async Task<IssueCardResult> IssueAsync(Session session, IssueCardRequest request, string ip)
    {
        var clientId = RequireClientId(session);
        var now = DateTime.UtcNow;

        await using var db = _s.NewDb();

        // S16g: до проверки клиента банком карты не выпускаются
        var verification = await db.Clients
            .Where(c => c.Id == clientId)
            .Select(c => (ClientStatus?)c.Verification)
            .FirstOrDefaultAsync();
        if (verification != ClientStatus.Verified)
        {
            throw new ApiException(ErrorCodes.ClientNotVerified,
                "Карты выпускаются после проверки данных сотрудником банка. Проверка выполняется в отделении или по обращению.");
        }

        // Выпуск карты — функция платного сервиса «Виртуальная карта» (расширение S17)
        await _billing.RequireServiceAsync(db, clientId, ServiceNames.VirtualCard);

        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId)
                      ?? throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");
        if (account.ClientId != clientId)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Счёт не принадлежит вам");
        }

        // Лимит считается по картам с неистёкшим сроком: истёкшие место не занимают, а заблокированные — занимают
        var mine = await db.Cards.CountAsync(c => c.ClientId == clientId && c.ExpiresAt > now);
        if (mine >= Constants.MaxCardsPerClient)
        {
            throw new ApiException(ErrorCodes.Conflict,
                $"Достигнут лимит действующих виртуальных карт: {Constants.MaxCardsPerClient}. "
                + "Заблокированная карта тоже занимает место: дождитесь окончания срока действия одной из карт.");
        }

        var activeOnAccount = await db.Cards
            .AnyAsync(c => c.AccountId == account.Id && c.ExpiresAt > now);
        if (activeOnAccount)
        {
            throw new ApiException(ErrorCodes.Conflict,
                $"На счёт {Short(account.Number)} уже выпущена карта: одна карта на счёт");
        }

        // CVV известен только клиенту: в БД уходит PBKDF2-хеш, повторно показать код нельзя
        var cvv = RandomNumberGenerator.GetInt32(0, 1_000).ToString("D" + CvvLength.ToString(CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture);
        var card = new Card
        {
            ClientId = clientId,
            AccountId = account.Id,
            Number = await GenerateNumberAsync(db),
            HolderName = session.FullName,
            ExpiresAt = LastDayOfMonth(now, Constants.CardValidityYears),
            Status = CardStatus.Active,
            CvvHash = PasswordHasher.Hash(cvv),
            CreatedAt = now
        };

        db.Cards.Add(card);
        await db.SaveChangesAsync();

        var dto = ToDto(card, account, now);
        await WriteAuditAsync(session, AuditActions.CardIssue, dto, ip);
        await _s.Notifications.NotifyAsync(session.UserId, NotificationType.Card, "Виртуальная карта выпущена",
            $"{dto.MaskedNumber}: счёт {Short(account.Number)} ({account.Currency}), действует до {Expiry(dto.ExpiresAt)}. "
            + "CVV показывается только сейчас — сохраните его.");
        Log.Info($"Выпущена виртуальная карта {dto.MaskedNumber} для клиента №{clientId}");
        return new IssueCardResult { Card = dto, Cvv = cvv };
    }

    /// <summary>
    /// Полные реквизиты карты для её владельца (cards.reveal, расширение S17): номер, срок, держатель,
    /// счёт и статус. Доступно при активном сервисе «Виртуальная карта»; каждая выдача пишется в аудит.
    /// </summary>
    public async Task<CardRevealDto> RevealAsync(Session session, int cardId, string ip)
    {
        var clientId = RequireClientId(session);
        var now = DateTime.UtcNow;

        await using var db = _s.NewDb();
        await _billing.RequireServiceAsync(db, clientId, ServiceNames.VirtualCard);

        var card = await db.Cards
            .AsNoTracking()
            .Include(c => c.Account)
            .FirstOrDefaultAsync(c => c.Id == cardId && c.ClientId == clientId)
            ?? throw new ApiException(ErrorCodes.NotFound, "Карта не найдена");

        var status = card.ExpiresAt <= now ? CardStatus.Expired : card.Status;
        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.CardReveal, "Card",
            card.Id.ToString(CultureInfo.InvariantCulture),
            $"Владелец запросил реквизиты карты {Mask(card.Number)}, счёт {Short(card.Account.Number)}",
            AuditResult.Success, ip);

        return new CardRevealDto
        {
            Id = card.Id,
            Number = card.Number,
            HolderName = card.HolderName,
            Expiry = Expiry(card.ExpiresAt),
            Currency = card.Account.Currency,
            AccountNumber = card.Account.Number,
            Status = status
        };
    }

    /// <summary>
    /// Запрос нового CVV карты в SMS (cards.cvvRequest, расширение S18). Запрос подтверждается одноразовым
    /// кодом: без кода сервер выдаёт код подтверждения и отвечает OTP_REQUIRED. После подтверждения
    /// выпускается новый CVV — хеш в карточке перезаписывается, прежний код перестаёт действовать, —
    /// и новый CVV отправляется в SMS. В ответе клиенту CVV не возвращается.
    /// Не чаще Constants.CvvSmsDailyLimit раз в сутки.
    /// </summary>
    public async Task<CardCvvResultDto> RequestCvvAsync(Session session, CardCvvRequest request, string ip)
    {
        var clientId = RequireClientId(session);
        var now = DateTime.UtcNow;
        var cardId = request.CardId.ToString(CultureInfo.InvariantCulture);
        string mask;
        string phone;
        int sentToday;

        await using (var lookup = _s.NewDb())
        {
            await _billing.RequireServiceAsync(lookup, clientId, ServiceNames.VirtualCard);

            var card = await lookup.Cards.AsNoTracking()
                           .FirstOrDefaultAsync(c => c.Id == request.CardId && c.ClientId == clientId)
                       ?? throw new ApiException(ErrorCodes.NotFound, "Карта не найдена");
            if (card.ExpiresAt <= now)
            {
                throw new ApiException(ErrorCodes.Conflict, "Срок действия карты истёк");
            }

            mask = Mask(card.Number);
            phone = await lookup.Clients
                         .Where(c => c.Id == clientId)
                         .Select(c => c.Phone)
                         .FirstOrDefaultAsync() ?? string.Empty;

            // Лимит считается по успешным отправкам за последние сутки: неудачные попытки кода его не расходуют
            var since = now.AddDays(-1);
            sentToday = await lookup.AuditLogs.CountAsync(a => a.UserId == session.UserId
                                                              && a.Action == AuditActions.CardCvvSms
                                                              && a.Result == AuditResult.Success
                                                              && a.CreatedAt >= since);
            if (sentToday >= Constants.CvvSmsDailyLimit)
            {
                throw new ApiException(ErrorCodes.Conflict,
                    $"Новый CVV можно запросить не чаще {Constants.CvvSmsDailyLimit} раз в сутки. Повторите позже.");
            }
        }

        // Код подтверждения привязан к карте: код, выданный для одной карты, не подойдёт для другой
        var details = $"Запрос нового CVV карты {mask}";
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            await _otp.IssueAsync(session, OtpService.CardCvvPurpose, 0m, cardId, details, ip);
            throw new ApiException(ErrorCodes.OtpRequired, OtpService.RequiredMessage("Запрос CVV", 0m, string.Empty));
        }

        await _otp.VerifyAsync(session, OtpService.CardCvvPurpose, 0m, cardId, request.Code.Trim(), details, ip);

        // Новый CVV известен только клиенту: в карточке остаётся PBKDF2-хеш нового кода
        var cvv = RandomNumberGenerator.GetInt32(0, 1_000).ToString("D" + CvvLength.ToString(CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture);
        await using (var db = _s.NewDb())
        {
            var card = await db.Cards.FirstOrDefaultAsync(c => c.Id == request.CardId && c.ClientId == clientId)
                       ?? throw new ApiException(ErrorCodes.NotFound, "Карта не найдена");
            card.CvvHash = PasswordHasher.Hash(cvv);
            await db.SaveChangesAsync();
        }

        var sentAt = DateTime.UtcNow;
        await _s.Notifications.SendSecuritySmsAsync(session.UserId, NotificationType.CardSecurityCode, "CVV карты",
            $"CVV карты {mask}: {cvv}. Никому не сообщайте. Прежний CVV больше не действует.", sentAt);
        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.CardCvvSms, "Card", cardId,
            $"Новый CVV карты {mask} отправлен в SMS на номер {phone}", AuditResult.Success, ip);
        Log.Info($"Клиент №{clientId} запросил новый CVV карты {mask}");

        return new CardCvvResultDto
        {
            CardId = request.CardId,
            MaskedNumber = mask,
            Phone = phone,
            SentAt = sentAt,
            RemainingToday = Math.Max(0, Constants.CvvSmsDailyLimit - sentToday - 1)
        };
    }

    /// <summary>
    /// Оплата с виртуальной карты в пользу поставщика услуг (cards.pay, расширение S17): проверки карты
    /// и CVV выполняет CardService, списание со счёта карты — общий механизм платежей.
    /// </summary>
    public Task<TransactionDto> PayAsync(Session session, CardPayRequest request, string ip)
    {
        return _payments.PayWithCardAsync(session, request, ip);
    }

    /// <summary>
    /// Блокирует или разблокирует карту клиента (cards.setBlocked): истёкшую карту менять нельзя,
    /// повторное изменение того же статуса — Conflict. Возвращает карту в новом состоянии.
    /// </summary>
    public async Task<CardDto> SetBlockedAsync(Session session, CardBlockRequest request, string ip)
    {
        var clientId = RequireClientId(session);
        var reason = request.Reason?.Trim();
        if (reason is { Length: > Constants.CardBlockReasonMaxLength })
        {
            throw new ApiException(ErrorCodes.Validation,
                $"Причина блокировки: до {Constants.CardBlockReasonMaxLength} символов");
        }

        var now = DateTime.UtcNow;
        await using var db = _s.NewDb();
        var card = await db.Cards
            .Include(c => c.Account)
            .FirstOrDefaultAsync(c => c.Id == request.Id && c.ClientId == clientId)
            ?? throw new ApiException(ErrorCodes.NotFound, "Карта не найдена");

        if (card.ExpiresAt <= now)
        {
            throw new ApiException(ErrorCodes.Conflict, "Срок действия карты истёк");
        }

        var isBlocked = card.Status == CardStatus.Blocked;
        if (isBlocked == request.IsBlocked)
        {
            throw new ApiException(ErrorCodes.Conflict,
                request.IsBlocked ? "Карта уже заблокирована" : "Карта не заблокирована");
        }

        card.Status = request.IsBlocked ? CardStatus.Blocked : CardStatus.Active;
        card.BlockReason = request.IsBlocked ? (string.IsNullOrWhiteSpace(reason) ? null : reason) : null;
        await db.SaveChangesAsync();

        var dto = ToDto(card, card.Account, now);
        await WriteAuditAsync(session, request.IsBlocked ? AuditActions.CardBlock : AuditActions.CardUnblock, dto, ip);
        await _s.Notifications.NotifyAsync(session.UserId, NotificationType.Card,
            request.IsBlocked ? "Карта заблокирована" : "Карта разблокирована",
            request.IsBlocked
                ? $"{dto.MaskedNumber}: операции приостановлены{(dto.BlockReason is null ? string.Empty : $", причина: {dto.BlockReason}")}"
                : $"{dto.MaskedNumber}: операции по карте снова разрешены");
        Log.Info($"Карта {dto.MaskedNumber}: {(request.IsBlocked ? "заблокирована" : "разблокирована")} клиентом №{clientId}");
        return dto;
    }

    // Аудит пишется после изменения карты: сбой журнала не отменяет выпуск или блокировку
    private async Task WriteAuditAsync(Session session, string action, CardDto card, string ip)
    {
        await _s.Audit.WriteAsync(session.UserId, session.Login, action, "Card",
            card.Id.ToString(CultureInfo.InvariantCulture),
            $"{card.MaskedNumber}, счёт {Short(card.AccountNumber)}, до {Expiry(card.ExpiresAt)}"
            + (card.BlockReason is null ? string.Empty : $"; причина: {card.BlockReason}"),
            AuditResult.Success, ip);
    }

    private static CardDto ToDto(Card card, Account account, DateTime now)
    {
        return new CardDto
        {
            Id = card.Id,
            AccountId = card.AccountId,
            AccountNumber = account.Number,
            Currency = account.Currency,
            MaskedNumber = Mask(card.Number),
            HolderName = card.HolderName,
            ExpiresAt = card.ExpiresAt,
            Status = card.ExpiresAt <= now ? CardStatus.Expired : card.Status,
            BlockReason = card.BlockReason,
            CreatedAt = card.CreatedAt
        };
    }

    // В протокол уходит только последние четыре цифры: номер карты не покидает сервер
    private static string Mask(string number)
    {
        return number.Length == NumberLength ? $"**** **** **** {number[^4..]}" : number;
    }

    // 16 цифр с префиксом 4 и контрольной цифрой по алгоритму Луна; уникальность проверяется в БД
    private static async Task<string> GenerateNumberAsync(BankDbContext db)
    {
        for (var attempt = 0; attempt < MaxGenerateAttempts; attempt++)
        {
            var digits = new int[NumberLength];
            digits[0] = 4;
            for (var i = 1; i < NumberLength - 1; i++)
            {
                digits[i] = Random.Shared.Next(10);
            }

            digits[^1] = LuhnCheckDigit(digits);
            var number = string.Concat(digits.Select(d => d.ToString(CultureInfo.InvariantCulture)));
            if (!await db.Cards.AnyAsync(c => c.Number == number))
            {
                return number;
            }
        }

        throw new ApiException(ErrorCodes.Conflict, "Не удалось сгенерировать номер карты, повторите выпуск");
    }

    // Контрольная цифра: сумма с учётом удвоения каждой второй цифры должна делиться на 10
    private static int LuhnCheckDigit(int[] digits)
    {
        var sum = 0;
        for (var i = NumberLength - 2; i >= 0; i--)
        {
            var value = digits[i];
            if ((NumberLength - 1 - i) % 2 == 1)
            {
                value *= 2;
                if (value > 9)
                {
                    value -= 9;
                }
            }

            sum += value;
        }

        return (10 - sum % 10) % 10;
    }

    private static string Short(string number)
    {
        return number.Length > 4 ? $"…{number[^4..]}" : number;
    }

    // Карта действует до последнего дня месяца: срок сдвигается на N лет вперёд
    private static DateTime LastDayOfMonth(DateTime from, int years)
    {
        var month = new DateTime(from.Year + years, from.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        return month.AddMonths(1).AddDays(-1);
    }

    private static string Expiry(DateTime expiresAt)
    {
        return expiresAt.ToString("MM.yyyy", Ru);
    }

    private static int RequireClientId(Session session)
    {
        return session.ClientId
               ?? throw new ApiException(ErrorCodes.Forbidden, "Операция доступна только клиентам банка");
    }
}
