using System.Globalization;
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
/// Полный номер остаётся на сервере: в протокол уходит маска «**** **** **** 1234», поэтому
/// реквизиты нельзя перехватить из ответа, а номер всё равно уникален и проверяется по Луну.
/// </summary>
public sealed class CardService
{
    private const int NumberLength = 16;
    private const int MaxGenerateAttempts = 10;

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;

    /// <summary>Создаёт сервис карт поверх общих служб сервера.</summary>
    public CardService(ServerServices services)
    {
        _s = services;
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
    /// ещё нет действующей карты.
    /// </summary>
    public async Task<CardDto> IssueAsync(Session session, IssueCardRequest request, string ip)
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

        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId)
                      ?? throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");
        if (account.ClientId != clientId)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Счёт не принадлежит вам");
        }

        var mine = await db.Cards.CountAsync(c => c.ClientId == clientId);
        if (mine >= Constants.MaxCardsPerClient)
        {
            throw new ApiException(ErrorCodes.Conflict,
                $"Достигнут лимит виртуальных карт: {Constants.MaxCardsPerClient}. Заблокируйте или дождитесь окончания срока действия одной из них.");
        }

        var activeOnAccount = await db.Cards
            .AnyAsync(c => c.AccountId == account.Id && c.ExpiresAt > now);
        if (activeOnAccount)
        {
            throw new ApiException(ErrorCodes.Conflict,
                $"На счёт {Short(account.Number)} уже выпущена карта: одна карта на счёт");
        }

        var card = new Card
        {
            ClientId = clientId,
            AccountId = account.Id,
            Number = await GenerateNumberAsync(db),
            HolderName = session.FullName,
            ExpiresAt = LastDayOfMonth(now, Constants.CardValidityYears),
            Status = CardStatus.Active,
            CreatedAt = now
        };

        db.Cards.Add(card);
        await db.SaveChangesAsync();

        var dto = ToDto(card, account, now);
        await WriteAuditAsync(session, AuditActions.CardIssue, dto, ip);
        await _s.Notifications.NotifyAsync(session.UserId, NotificationType.Card, "Виртуальная карта выпущена",
            $"{dto.MaskedNumber}: счёт {Short(account.Number)} ({account.Currency}), действует до {Expiry(dto.ExpiresAt)}");
        Log.Info($"Выпущена виртуальная карта {dto.MaskedNumber} для клиента №{clientId}");
        return dto;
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
