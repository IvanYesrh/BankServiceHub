using System.Globalization;
using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Logging;
using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Services;

/// <summary>
/// Платежи в пользу поставщиков услуг (расширение S16h). Платёж — это списание со счёта клиента
/// в пользу внешнего поставщика: счёт получателя внутри банка не создаётся, поэтому у операции
/// заполнены поставщик и лицевой счёт плательщика, а не счёт получателя.
/// </summary>
public sealed class PaymentService
{
    private const int MaxAttempts = 3;
    private const string DirectionOut = "Out";
    private const string PaymentCurrency = "BYN";
    private const string ConflictMessage = "Операция не выполнена из-за одновременного изменения счёта, повторите";

    /// <summary>Адрес в журнале аудита для автоплатежей планировщика (запроса клиента нет).</summary>
    private const string SystemIp = "system";

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;
    private readonly BillingService _billing;
    private readonly OtpService _otp;

    /// <summary>Создаёт сервис платежей поверх общих служб сервера.</summary>
    public PaymentService(ServerServices services)
    {
        _s = services;
        _billing = new BillingService(services);
        _otp = new OtpService(services);
    }

    /// <summary>Справочник активных поставщиков услуг с поиском по названию и коду и фильтром по категории.</summary>
    public async Task<List<PayeeDto>> ListPayeesAsync(PayeesQuery query)
    {
        await using var db = _s.NewDb();
        var payees = db.Payees.AsNoTracking().Where(p => p.IsActive);

        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            payees = payees.Where(p => p.Name.Contains(search) || p.Code.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim();
            payees = payees.Where(p => p.Category == category);
        }

        return await payees
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Name)
            .Select(p => new PayeeDto
            {
                Id = p.Id,
                Code = p.Code,
                Name = p.Name,
                Category = p.Category,
                Description = p.Description,
                IsActive = p.IsActive
            })
            .ToListAsync();
    }

    /// <summary>Шаблоны платежей клиента сессии: поставщик, лицевой счёт и сумма последнего платежа.</summary>
    public async Task<List<PaymentTemplateDto>> ListTemplatesAsync(Session session)
    {
        var clientId = RequireClientId(session);

        await using var db = _s.NewDb();
        return await db.PaymentTemplates
            .AsNoTracking()
            .Where(t => t.ClientId == clientId)
            .OrderByDescending(t => t.UpdatedAt)
            .ThenBy(t => t.Id)
            .Select(t => new PaymentTemplateDto
            {
                Id = t.Id,
                PayeeId = t.PayeeId,
                PayeeName = t.Payee.Name,
                PayeeCategory = t.Payee.Category,
                PayerAccount = t.PayerAccount,
                Amount = t.Amount,
                CreatedAt = t.CreatedAt
            })
            .ToListAsync();
    }

    /// <summary>Удаляет шаблон платежа клиента; чужой шаблон не отличается от несуществующего.</summary>
    public async Task DeleteTemplateAsync(Session session, int templateId, string ip)
    {
        var clientId = RequireClientId(session);

        await using var db = _s.NewDb();
        var template = await db.PaymentTemplates.FirstOrDefaultAsync(t => t.Id == templateId && t.ClientId == clientId)
                       ?? throw new ApiException(ErrorCodes.NotFound, "Шаблон платежа не найден");

        db.PaymentTemplates.Remove(template);
        await db.SaveChangesAsync();

        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.PaymentTemplateDelete, "PaymentTemplate",
            templateId.ToString(CultureInfo.InvariantCulture),
            $"{template.PayerAccount}: шаблон удалён", AuditResult.Success, ip);
    }

    /// <summary>
    /// Выполняет платёж: проверяет сумму, лицевой счёт, статус клиента, поставщика, остаток и суточный
    /// лимит, списывает деньги и сохраняет операцию. При SaveTemplate запоминает шаблон для повторов.
    /// </summary>
    public async Task<TransactionDto> ExecuteAsync(Session session, PaymentRequest request, string ip)
    {
        var payerAccount = request.PayerAccount?.Trim() ?? string.Empty;
        var error = Validators.Amount(request.Amount)
                    ?? Validators.PayerAccount(payerAccount)
                    ?? Validators.Purpose(request.Purpose)
                    ?? ValidateRepeat(request.RepeatDays);
        if (error is not null)
        {
            throw new ApiException(ErrorCodes.Validation, error);
        }

        var clientId = RequireClientId(session);

        Payee payee;
        PayeeInfo account;
        await using (var lookup = _s.NewDb())
        {
            // S16g: до проверки клиента банком денежные операции запрещены
            var verification = await lookup.Clients
                .Where(c => c.Id == clientId)
                .Select(c => (ClientStatus?)c.Verification)
                .FirstOrDefaultAsync();
            if (verification != ClientStatus.Verified)
            {
                throw new ApiException(ErrorCodes.ClientNotVerified,
                    "Операции по счетам доступны после проверки данных сотрудником банка. Проверка выполняется в отделении или по обращению.");
            }

            // Расписание автоплатежей — функция платного сервиса «Автоплатежи» (расширение S17)
            if (request.RepeatDays > 0)
            {
                await _billing.RequireServiceAsync(lookup, clientId, ServiceNames.AutoPayments);
            }

            payee = await lookup.Payees.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PayeeId && p.IsActive)
                    ?? throw new ApiException(ErrorCodes.NotFound, "Поставщик услуг не найден");
            account = await LoadAccountAsync(lookup, request.AccountId)
                      ?? throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");
            if (account.ClientId != clientId)
            {
                throw new ApiException(ErrorCodes.Forbidden, "Счёт не принадлежит вам");
            }
        }

        if (account.Currency != PaymentCurrency)
        {
            throw new ApiException(ErrorCodes.CurrencyMismatch,
                $"Платежи в пользу поставщиков выполняются только со счёта в {PaymentCurrency}");
        }

        var amount = request.Amount;
        var purpose = string.IsNullOrWhiteSpace(request.Purpose)
            ? $"Платёж: {payee.Name}, лицевой счёт {payerAccount}"
            : request.Purpose.Trim();

        var order = new PaymentOrder(clientId, account, payee, payerAccount, amount, purpose, request.SaveTemplate,
            request.RepeatDays, request.Code, RequestKey.Normalize(request.RequestId), AuditActions.Payment, null);
        return await ExecuteCoreAsync(session, ip, order);
    }

    /// <summary>
    /// Оплата с виртуальной карты (cards.pay, расширение S17): деньги списываются со счёта, к которому
    /// привязана карта. Проверяются сервис «Виртуальная карта», срок действия и блокировка карты, CVV,
    /// поставщик, остаток и суточный лимит; от порога суммы требуется одноразовый код.
    /// </summary>
    public async Task<TransactionDto> PayWithCardAsync(Session session, CardPayRequest request, string ip)
    {
        var payerAccount = request.PayerAccount?.Trim() ?? string.Empty;
        var cvv = request.Cvv?.Trim() ?? string.Empty;
        var error = Validators.Amount(request.Amount)
                    ?? Validators.PayerAccount(payerAccount)
                    ?? Validators.Purpose(request.Purpose)
                    ?? (cvv.Length == 3 && cvv.All(char.IsAsciiDigit) ? null : "CVV карты — три цифры");
        if (error is not null)
        {
            throw new ApiException(ErrorCodes.Validation, error);
        }

        var clientId = RequireClientId(session);
        var now = DateTime.UtcNow;

        Payee payee;
        PayeeInfo account;
        Card card;
        await using (var lookup = _s.NewDb())
        {
            // S16g: до проверки клиента банком денежные операции запрещены
            var verification = await lookup.Clients
                .Where(c => c.Id == clientId)
                .Select(c => (ClientStatus?)c.Verification)
                .FirstOrDefaultAsync();
            if (verification != ClientStatus.Verified)
            {
                throw new ApiException(ErrorCodes.ClientNotVerified,
                    "Операции по счетам доступны после проверки данных сотрудником банка. Проверка выполняется в отделении или по обращению.");
            }

            // Оплата картой — функция платного сервиса «Виртуальная карта» (расширение S17)
            await _billing.RequireServiceAsync(lookup, clientId, ServiceNames.VirtualCard);

            card = await lookup.Cards.AsNoTracking()
                       .FirstOrDefaultAsync(c => c.Id == request.CardId && c.ClientId == clientId)
                   ?? throw new ApiException(ErrorCodes.NotFound, "Карта не найдена");
            if (card.ExpiresAt <= now)
            {
                throw new ApiException(ErrorCodes.Conflict, "Срок действия карты истёк");
            }

            if (card.Status == CardStatus.Blocked)
            {
                throw new ApiException(ErrorCodes.Conflict, "Карта заблокирована: оплата невозможна");
            }

            // CVV хранится только как хеш: сверка идёт по PBKDF2, сам код сервер не знает
            if (!PasswordHasher.Verify(cvv, card.CvvHash))
            {
                await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.CardPay, "Card",
                    card.Id.ToString(CultureInfo.InvariantCulture), "Отказ: неверный CVV", AuditResult.Failure, ip);
                throw new ApiException(ErrorCodes.Validation, "Неверный CVV карты");
            }

            payee = await lookup.Payees.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PayeeId && p.IsActive)
                    ?? throw new ApiException(ErrorCodes.NotFound, "Поставщик услуг не найден");
            account = await LoadAccountAsync(lookup, card.AccountId)
                      ?? throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");
            if (account.ClientId != clientId)
            {
                throw new ApiException(ErrorCodes.Forbidden, "Счёт не принадлежит вам");
            }
        }

        if (account.Currency != PaymentCurrency)
        {
            throw new ApiException(ErrorCodes.CurrencyMismatch,
                $"Оплата с карты в пользу поставщиков выполняется только с карты в {PaymentCurrency}");
        }

        var mask = $"**** **** **** {card.Number[^4..]}";
        var amount = request.Amount;
        var purpose = string.IsNullOrWhiteSpace(request.Purpose)
            ? $"Оплата с карты {mask}: {payee.Name}, лицевой счёт {payerAccount}"
            : request.Purpose.Trim();

        var order = new PaymentOrder(clientId, account, payee, payerAccount, amount, purpose, false, 0, request.Code,
            RequestKey.Normalize(request.RequestId), AuditActions.CardPay, $"с карты {mask}");
        return await ExecuteCoreAsync(session, ip, order);
    }

    // Общая часть платежа со счёта и с карты: повтор по ключу, проверки, код подтверждения и списание
    private async Task<TransactionDto> ExecuteCoreAsync(Session session, string ip, PaymentOrder order)
    {
        var account = order.Account;
        var payee = order.Payee;
        var amount = order.Amount;
        var requestKey = order.RequestKey;

        // Повтор запроса с тем же ключом (S17): платёж уже выполнен, второй раз деньги не списываются
        if (requestKey is not null)
        {
            var replay = await FindReplayAsync(session, requestKey, payee, account);
            if (replay is not null)
            {
                return replay;
            }
        }

        // Проверки остатка и лимита до выдачи кода (S17): отказ фиксируется отклонённой операцией,
        // а код подтверждения на заведомо невыполнимый платёж не выдаётся
        await using (var pre = _s.NewDb())
        {
            var current = await pre.Accounts.AsNoTracking().FirstAsync(a => a.Id == account.Id);
            if (current.Balance < amount)
            {
                throw await RejectAsync(session, ip, account, payee, amount, order.PayerAccount, order.Purpose,
                    "Недостаточно средств", ErrorCodes.InsufficientFunds, "Недостаточно средств на счёте");
            }

            var spentBefore = await TransferService.SpentTodayAsync(pre, current.Id);
            if (spentBefore + amount > current.DailyLimit)
            {
                var remaining = Math.Max(0m, current.DailyLimit - spentBefore);
                throw await RejectAsync(session, ip, account, payee, amount, order.PayerAccount, order.Purpose,
                    "Превышен суточный лимит", ErrorCodes.LimitExceeded,
                    $"Превышен суточный лимит. Остаток лимита: {Money(remaining)} {current.Currency}");
            }
        }

        // Подтверждение кодом (S17): порог зависит от валюты счёта, код привязан к поставщику и лицевому счёту
        var threshold = _s.Settings.Otp.For(account.Currency);
        if (threshold > 0m && amount >= threshold)
        {
            var target = order.Source is null
                ? $"{payee.Id}:{order.PayerAccount}"
                : $"{order.Source}:{payee.Id}:{order.PayerAccount}";
            var otpDetails = $"{Money(amount)} {account.Currency}: {account.Number} → {payee.Name}, "
                             + $"лицевой счёт {order.PayerAccount}";
            if (string.IsNullOrWhiteSpace(order.Code))
            {
                await _otp.IssueAsync(session, OtpService.PaymentPurpose, amount, target, otpDetails, ip);
                throw new ApiException(ErrorCodes.OtpRequired,
                    $"Платёж на сумму от {Money(threshold)} {account.Currency} подтверждается одноразовым кодом "
                    + $"из «СМС-центра» (действует {Constants.OtpTtlMinutes} мин).");
            }

            await _otp.VerifyAsync(session, OtpService.PaymentPurpose, amount, target, order.Code.Trim(), otpDetails, ip);
        }

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var duplicate = false;
            await using (var db = _s.NewDb())
            {
                await using var tx = await db.Database.BeginTransactionAsync();

                // Счёт перечитывается внутри транзакции: проверки идут по актуальному остатку
                var src = await db.Accounts.FirstAsync(a => a.Id == account.Id);

                if (src.Balance < amount)
                {
                    await tx.RollbackAsync();
                    throw await RejectAsync(session, ip, account, payee, amount, order.PayerAccount, order.Purpose,
                        "Недостаточно средств", ErrorCodes.InsufficientFunds, "Недостаточно средств на счёте");
                }

                var spent = await TransferService.SpentTodayAsync(db, src.Id);
                if (spent + amount > src.DailyLimit)
                {
                    await tx.RollbackAsync();
                    var remaining = Math.Max(0m, src.DailyLimit - spent);
                    throw await RejectAsync(session, ip, account, payee, amount, order.PayerAccount, order.Purpose,
                        "Превышен суточный лимит", ErrorCodes.LimitExceeded,
                        $"Превышен суточный лимит. Остаток лимита: {Money(remaining)} {src.Currency}");
                }

                src.Balance -= amount;
                var now = DateTime.UtcNow;
                var entity = new BankTransaction
                {
                    Type = TransactionType.Payment,
                    FromAccountId = src.Id,
                    ToAccountId = null,
                    PayeeId = payee.Id,
                    PayerAccount = order.PayerAccount,
                    Amount = amount,
                    Currency = src.Currency,
                    Purpose = order.Purpose,
                    Status = TransactionStatus.Success,
                    FromBalanceAfter = src.Balance,
                    InitiatedByUserId = session.UserId,
                    CreatedAt = now,
                    RequestKey = requestKey
                };
                db.Transactions.Add(entity);

                if (order.SaveTemplate)
                {
                    await UpsertTemplateAsync(db, order.ClientId, payee.Id, order.PayerAccount, amount, now);
                }

                // Период автоплатежа (S16i): расписание создаётся той же транзакцией, что и платёж
                if (order.RepeatDays > 0)
                {
                    await UpsertScheduleAsync(db, order.ClientId, src.Id, payee.Id, order.PayerAccount, amount,
                        order.RepeatDays, now);
                }

                try
                {
                    await db.SaveChangesAsync();
                    await tx.CommitAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    // Счёт изменён параллельно: транзакция откатится при освобождении, попытка повторяется
                    continue;
                }
                catch (DbUpdateException) when (requestKey is not null)
                {
                    // Параллельный повтор того же запроса: второй из них упрётся в уникальный индекс ключа
                    duplicate = true;
                }

                if (!duplicate)
                {
                    await PublishAsync(session, ip, order, entity);
                    return ToDto(entity, payee, account, session.FullName);
                }
            }

            var existing = await FindReplayAsync(session, requestKey!, payee, account);
            if (existing is not null)
            {
                return existing;
            }

            throw new ApiException(ErrorCodes.Conflict, ConflictMessage);
        }

        throw new ApiException(ErrorCodes.Conflict, ConflictMessage);
    }

    // Повтор запроса с тем же ключом: возвращает уже созданный платёж, не списывая деньги второй раз
    private async Task<TransactionDto?> FindReplayAsync(
        Session session, string requestKey, Payee payee, PayeeInfo account)
    {
        await using var db = _s.NewDb();
        var entity = await db.Transactions.AsNoTracking()
            .FirstOrDefaultAsync(t => t.InitiatedByUserId == session.UserId
                                      && t.RequestKey == requestKey
                                      && t.Type == TransactionType.Payment);
        return entity is null ? null : ToDto(entity, payee, account, session.FullName);
    }

    // Шаблон один на пару «поставщик + лицевой счёт»: повторный платёж обновляет сумму и дату
    private static async Task UpsertTemplateAsync(
        BankDbContext db, int clientId, int payeeId, string payerAccount, decimal amount, DateTime now)
    {
        var template = await db.PaymentTemplates
            .FirstOrDefaultAsync(t => t.ClientId == clientId && t.PayeeId == payeeId && t.PayerAccount == payerAccount);

        if (template is null)
        {
            db.PaymentTemplates.Add(new PaymentTemplate
            {
                ClientId = clientId,
                PayeeId = payeeId,
                PayerAccount = payerAccount,
                Amount = amount,
                CreatedAt = now,
                UpdatedAt = now
            });
            return;
        }

        template.Amount = amount;
        template.UpdatedAt = now;
    }

    // Отклонённый платёж сохраняется отдельным контекстом, вне откатываемой транзакции
    private async Task<ApiException> RejectAsync(
        Session session, string ip, PayeeInfo account, Payee payee, decimal amount, string payerAccount,
        string purpose, string reason, string code, string message)
    {
        var entity = new BankTransaction
        {
            Type = TransactionType.Payment,
            FromAccountId = account.Id,
            ToAccountId = null,
            PayeeId = payee.Id,
            PayerAccount = payerAccount,
            Amount = amount,
            Currency = account.Currency,
            Purpose = purpose,
            Status = TransactionStatus.Rejected,
            RejectReason = reason,
            InitiatedByUserId = session.UserId,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            await using var db = _s.NewDb();
            db.Transactions.Add(entity);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Клиент должен получить бизнес-ошибку, а не INTERNAL_ERROR
            Log.Warn($"Не удалось сохранить отклонённый платёж: {ex.Message}");
        }

        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.Payment, "Transaction",
            entity.Id > 0 ? entity.Id.ToString(CultureInfo.InvariantCulture) : null,
            $"Отклонён: {reason}; {Money(amount)} {account.Currency}, {payee.Name}, лицевой счёт {payerAccount}",
            AuditResult.Failure, ip);
        return new ApiException(code, message);
    }

    // Действия после коммита: сбой любого из них не должен превращать успешный платёж в ошибку
    private async Task PublishAsync(Session session, string ip, PaymentOrder order, BankTransaction t)
    {
        var account = order.Account;
        var payee = order.Payee;
        var amount = order.Amount;
        var payerAccount = order.PayerAccount;

        try
        {
            var details = $"{Money(amount)} {t.Currency}: {account.Number} → {payee.Name}, лицевой счёт {payerAccount}";
            if (order.Source is not null)
            {
                details += $"; {order.Source}";
            }

            if (order.SaveTemplate)
            {
                details += "; шаблон сохранён";
            }

            if (order.RepeatDays > 0)
            {
                details += $"; автоплатёж каждые {order.RepeatDays} дн.";
            }

            await _s.Audit.WriteAsync(session.UserId, session.Login, order.AuditAction, "Transaction",
                t.Id.ToString(CultureInfo.InvariantCulture), details, AuditResult.Success, ip);

            await _s.Notifications.NotifyAsync(session.UserId, NotificationType.Payment,
                order.Source is null ? "Платёж выполнен" : "Оплата с карты выполнена",
                $"{payee.Name}: {Money(amount)} {t.Currency}, лицевой счёт {payerAccount}");

            await _s.Notifications.SendBalanceChangedAsync(session.UserId, account.Id, t.FromBalanceAfter ?? 0m);
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось завершить обработку платежа №{t.Id}: {ex.Message}");
        }
    }

    private static TransactionDto ToDto(BankTransaction t, Payee payee, PayeeInfo account, string initiator)
    {
        return new TransactionDto
        {
            Id = t.Id,
            Type = t.Type,
            Status = t.Status,
            Amount = t.Amount,
            Currency = t.Currency,
            Purpose = t.Purpose,
            CreatedAt = t.CreatedAt,
            FromAccountNumber = account.Number,
            Direction = DirectionOut,
            BalanceAfter = t.FromBalanceAfter,
            InitiatedBy = initiator,
            PayeeName = payee.Name,
            PayeeCategory = payee.Category,
            PayerAccount = t.PayerAccount
        };
    }

    private static Task<PayeeInfo?> LoadAccountAsync(BankDbContext db, int accountId)
    {
        return db.Accounts
            .AsNoTracking()
            .Where(a => a.Id == accountId)
            .Select(a => new PayeeInfo(a.Id, a.ClientId, a.Number, a.Currency))
            .FirstOrDefaultAsync();
    }

    // Платежи доступны только клиентам: у сотрудников нет профиля клиента
    private static int RequireClientId(Session session)
    {
        return session.ClientId
               ?? throw new ApiException(ErrorCodes.Forbidden, "Операция доступна только клиентам банка");
    }

    /// <summary>Автоплатежи клиента сессии: поставщик, лицевой счёт, сумма, период и дата ближайшего списания.</summary>
    public async Task<List<AutoPaymentDto>> ListSchedulesAsync(Session session)
    {
        var clientId = RequireClientId(session);

        await using var db = _s.NewDb();
        var schedules = await db.AutoPayments
            .AsNoTracking()
            .Include(a => a.Account)
            .Include(a => a.Payee)
            .Where(a => a.ClientId == clientId)
            .OrderBy(a => a.NextRunAt)
            .ThenBy(a => a.Id)
            .ToListAsync();
        return schedules.Select(ToScheduleDto).ToList();
    }

    /// <summary>
    /// Создаёт автоплатёж по шаблону или включает, выключает и меняет период существующего
    /// (payments.scheduleSave, расширение S16i). Повторная настройка той же пары «поставщик + лицевой счёт»
    /// не создаёт дубль, а обновляет расписание.
    /// </summary>
    public async Task<AutoPaymentDto> SaveScheduleAsync(Session session, AutoPaymentRequest request, string ip)
    {
        var clientId = RequireClientId(session);
        if (!Constants.AutoPaymentPeriods.Contains(request.PeriodDays))
        {
            throw new ApiException(ErrorCodes.Validation,
                $"Период автоплатежа: {string.Join(", ", Constants.AutoPaymentPeriods)} дней");
        }

        // Создание и включение автоплатежа требуют активного сервиса; выключить существующий можно всегда
        if (request.Id == 0 || request.IsActive)
        {
            await using var check = _s.NewDb();
            await _billing.RequireServiceAsync(check, clientId, ServiceNames.AutoPayments);
        }

        await using var db = _s.NewDb();
        var now = DateTime.UtcNow;
        AutoPayment? schedule = null;

        if (request.Id > 0)
        {
            schedule = await db.AutoPayments.FirstOrDefaultAsync(a => a.Id == request.Id && a.ClientId == clientId)
                       ?? throw new ApiException(ErrorCodes.NotFound, "Автоплатёж не найден");
            schedule.PeriodDays = request.PeriodDays;
            schedule.IsActive = request.IsActive;

            // Выключенный автоплатёж, у которого срок уже прошёл, после включения ждёт полный период
            if (request.IsActive && schedule.NextRunAt < now)
            {
                schedule.NextRunAt = now.AddDays(request.PeriodDays);
            }
        }
        else
        {
            var template = request.TemplateId > 0
                ? await db.PaymentTemplates.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.Id == request.TemplateId && t.ClientId == clientId)
                  ?? throw new ApiException(ErrorCodes.NotFound, "Шаблон платежа не найден")
                : null;

            var payerAccount = string.IsNullOrWhiteSpace(request.PayerAccount)
                ? template?.PayerAccount ?? string.Empty
                : request.PayerAccount.Trim();
            var payerError = Validators.PayerAccount(payerAccount);
            if (payerError is not null)
            {
                throw new ApiException(ErrorCodes.Validation, payerError);
            }

            var payeeId = request.PayeeId > 0 ? request.PayeeId : template?.PayeeId ?? 0;
            var payee = await db.Payees.AsNoTracking().FirstOrDefaultAsync(p => p.Id == payeeId && p.IsActive)
                        ?? throw new ApiException(ErrorCodes.NotFound, "Поставщик услуг не найден");

            var amount = request.Amount > 0m ? request.Amount : template?.Amount ?? 0m;
            var amountError = Validators.Amount(amount);
            if (amountError is not null)
            {
                throw new ApiException(ErrorCodes.Validation, amountError);
            }

            var account = await LoadAccountAsync(db, request.AccountId)
                          ?? throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");
            if (account.ClientId != clientId)
            {
                throw new ApiException(ErrorCodes.Forbidden, "Счёт не принадлежит вам");
            }

            if (account.Currency != PaymentCurrency)
            {
                throw new ApiException(ErrorCodes.CurrencyMismatch,
                    $"Автоплатежи выполняются только со счёта в {PaymentCurrency}");
            }

            schedule = await db.AutoPayments
                .FirstOrDefaultAsync(a => a.ClientId == clientId && a.PayeeId == payee.Id
                                          && a.PayerAccount == payerAccount);
            if (schedule is null)
            {
                schedule = new AutoPayment
                {
                    ClientId = clientId,
                    AccountId = account.Id,
                    PayeeId = payee.Id,
                    PayerAccount = payerAccount,
                    CreatedAt = now
                };
                db.AutoPayments.Add(schedule);
            }

            schedule.AccountId = account.Id;
            schedule.Amount = amount;
            schedule.PeriodDays = request.PeriodDays;
            schedule.IsActive = request.IsActive;
            schedule.NextRunAt = now.AddDays(request.PeriodDays);
        }

        await db.SaveChangesAsync();
        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.AutoPaymentEdit, "AutoPayment",
            schedule.Id.ToString(CultureInfo.InvariantCulture),
            $"{Money(schedule.Amount)} {PaymentCurrency}, каждые {schedule.PeriodDays} дн.; "
            + (schedule.IsActive ? "включён" : "выключен"),
            AuditResult.Success, ip);

        await using var reload = _s.NewDb();
        var saved = await reload.AutoPayments.AsNoTracking()
            .Include(a => a.Account)
            .Include(a => a.Payee)
            .FirstAsync(a => a.Id == schedule.Id);
        return ToScheduleDto(saved);
    }

    /// <summary>Удаляет автоплатёж клиента; чужой не отличается от несуществующего.</summary>
    public async Task DeleteScheduleAsync(Session session, int scheduleId, string ip)
    {
        var clientId = RequireClientId(session);

        await using var db = _s.NewDb();
        var schedule = await db.AutoPayments.FirstOrDefaultAsync(a => a.Id == scheduleId && a.ClientId == clientId)
                       ?? throw new ApiException(ErrorCodes.NotFound, "Автоплатёж не найден");
        var details = $"{Money(schedule.Amount)} {PaymentCurrency}, каждые {schedule.PeriodDays} дн.: удалён";

        db.AutoPayments.Remove(schedule);
        await db.SaveChangesAsync();

        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.AutoPaymentEdit, "AutoPayment",
            scheduleId.ToString(CultureInfo.InvariantCulture), details, AuditResult.Success, ip);
    }

    /// <summary>
    /// Прогон автоплатежей по расписанию: планировщик вызывает без force и берёт только те, у которых
    /// наступил срок, команда консоли <c>autopay force</c> — все включённые. Возвращает сводку прогона.
    /// </summary>
    public async Task<AutoPaymentRunResult> RunDueAsync(bool force, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        List<int> ids;
        await using (var db = _s.NewDb())
        {
            var query = db.AutoPayments.Where(a => a.IsActive);
            if (!force)
            {
                query = query.Where(a => a.NextRunAt <= now);
            }

            ids = await query.Select(a => a.Id).ToListAsync(ct);
        }

        var processed = 0;
        var executed = 0;
        var failed = 0;
        var total = 0m;
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            var outcome = await ChargeScheduleAsync(id, ct);
            if (!outcome.Processed)
            {
                continue;
            }

            processed++;
            if (outcome.Executed)
            {
                executed++;
                total += outcome.Amount;
            }
            else
            {
                failed++;
            }
        }

        if (processed > 0)
        {
            Log.Info($"Автоплатежи: обработано {processed}, выполнено {executed} на {Money(total)} {PaymentCurrency}, "
                     + $"отклонено {failed}");
        }

        return new AutoPaymentRunResult(processed, executed, failed, total);
    }

    // Один автоплатёж: проверки повторяют обычный платёж, но без сессии — инициатор берётся из профиля клиента
    private async Task<AutoPaymentOutcome> ChargeScheduleAsync(int scheduleId, CancellationToken ct)
    {
        await using var db = _s.NewDb();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var schedule = await db.AutoPayments
            .Include(a => a.Payee)
            .Include(a => a.Account)
            .Include(a => a.Client).ThenInclude(c => c.User)
            .FirstOrDefaultAsync(a => a.Id == scheduleId, ct);
        if (schedule is null || !schedule.IsActive)
        {
            await tx.RollbackAsync(ct);
            return new AutoPaymentOutcome(false, false, 0m);
        }

        var now = DateTime.UtcNow;
        var period = Math.Max(1, schedule.PeriodDays);
        var retry = now.AddHours(Math.Max(1, _s.Settings.AutoPayments.RetryHours));

        // Причины отказа те же, что у обычного платежа: проверка клиента, счёт, валюта, остаток и лимит
        var verification = await db.Clients
            .Where(c => c.Id == schedule.ClientId)
            .Select(c => (ClientStatus?)c.Verification)
            .FirstOrDefaultAsync(ct);

        // Автоплатёж исполняется, только пока сервис «Автоплатежи» активен (расширение S17)
        var serviceActive = await _billing.IsServiceActiveAsync(db, schedule.ClientId, ServiceNames.AutoPayments, ct);

        string? failure = !serviceActive
            ? $"Сервис «{ServiceNames.AutoPayments}» не подключён или приостановлен"
            : verification != ClientStatus.Verified
                ? "Клиент не прошёл проверку банком"
                : !schedule.Payee.IsActive
                    ? "Поставщик услуг больше не обслуживается"
                    : schedule.Account.ClientId != schedule.ClientId
                        ? "Счёт списания не принадлежит клиенту"
                        : schedule.Account.Currency != PaymentCurrency
                            ? $"Платежи выполняются только со счёта в {PaymentCurrency}"
                            : schedule.Account.Balance < schedule.Amount
                                ? "Недостаточно средств"
                                : null;

        if (failure is null)
        {
            var spent = await TransferService.SpentTodayAsync(db, schedule.Account.Id);
            if (spent + schedule.Amount > schedule.Account.DailyLimit)
            {
                failure = "Превышен суточный лимит";
            }
        }

        if (failure is not null)
        {
            schedule.LastRunAt = now;
            schedule.LastResult = Truncate(failure, 100);

            // Без активного сервиса повторять попытку через сутки бессмысленно: ждём следующий период
            schedule.NextRunAt = serviceActive ? retry : now.AddDays(period);

            try
            {
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync(ct);
                return new AutoPaymentOutcome(false, false, 0m);
            }

            await PublishScheduleAsync(schedule, null, failure, null);
            return new AutoPaymentOutcome(true, false, 0m);
        }

        var account = schedule.Account;
        account.Balance -= schedule.Amount;
        var entity = new BankTransaction
        {
            Type = TransactionType.Payment,
            FromAccountId = account.Id,
            ToAccountId = null,
            PayeeId = schedule.PayeeId,
            PayerAccount = schedule.PayerAccount,
            Amount = schedule.Amount,
            Currency = account.Currency,
            Purpose = $"Автоплатёж: {schedule.Payee.Name}, лицевой счёт {schedule.PayerAccount}",
            Status = TransactionStatus.Success,
            FromBalanceAfter = account.Balance,
            InitiatedByUserId = schedule.Client.UserId,
            CreatedAt = now
        };
        db.Transactions.Add(entity);

        schedule.LastRunAt = now;
        schedule.LastResult = "Успешно";
        schedule.NextRunAt = now.AddDays(period);

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            return new AutoPaymentOutcome(false, false, 0m);
        }

        await PublishScheduleAsync(schedule, entity, null, account.Balance);
        return new AutoPaymentOutcome(true, true, schedule.Amount);
    }

    // Действия после коммита автоплатежа: аудит, уведомление и push баланса; сбой не отменяет списание
    private async Task PublishScheduleAsync(AutoPayment schedule, BankTransaction? transaction, string? failure, decimal? balance)
    {
        var userId = schedule.Client.UserId;
        var account = schedule.Account;
        var amount = Money(schedule.Amount);
        var details = $"{amount} {account.Currency}: {account.Number} → {schedule.Payee.Name}, "
                      + $"лицевой счёт {schedule.PayerAccount}; каждые {schedule.PeriodDays} дн.";

        try
        {
            await _s.Audit.WriteAsync(userId, schedule.Client.User.Login, AuditActions.AutoPayment, "Transaction",
                transaction?.Id.ToString(CultureInfo.InvariantCulture),
                failure is null ? details : $"{details}; отказ: {failure}",
                failure is null ? AuditResult.Success : AuditResult.Failure, SystemIp);

            if (failure is null)
            {
                await _s.Notifications.NotifyAsync(userId, NotificationType.Payment, "Автоплатёж выполнен",
                    $"{schedule.Payee.Name}: {amount} {account.Currency}, лицевой счёт {schedule.PayerAccount}");
            }
            else
            {
                await _s.Notifications.NotifyAsync(userId, NotificationType.System, "Автоплатёж не выполнен",
                    $"{schedule.Payee.Name}: {amount} {account.Currency}, лицевой счёт {schedule.PayerAccount} — {failure}");
            }

            if (balance is { } value)
            {
                await _s.Notifications.SendBalanceChangedAsync(userId, account.Id, value);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось завершить обработку автоплатежа №{schedule.Id}: {ex.Message}");
        }
    }

    // Проекция расписания в DTO — одна на все запросы, поэтому вынесена в выражение
    private static AutoPaymentDto ToScheduleDto(AutoPayment a)
    {
        return new AutoPaymentDto
        {
            Id = a.Id,
            AccountId = a.AccountId,
            AccountNumber = a.Account.Number,
            PayeeId = a.PayeeId,
            PayeeName = a.Payee.Name,
            PayeeCategory = a.Payee.Category,
            PayerAccount = a.PayerAccount,
            Amount = a.Amount,
            Currency = a.Account.Currency,
            PeriodDays = a.PeriodDays,
            NextRunAt = a.NextRunAt,
            LastRunAt = a.LastRunAt,
            LastResult = a.LastResult,
            IsActive = a.IsActive,
            CreatedAt = a.CreatedAt
        };
    }

    // Период автоплатежа проверяется в общем списке ошибок платежа
    private static string? ValidateRepeat(int repeatDays)
    {
        return repeatDays == 0 || Constants.AutoPaymentPeriods.Contains(repeatDays)
            ? null
            : $"Период автоплатежа: {string.Join(", ", Constants.AutoPaymentPeriods)} дней или «не повторять»";
    }

    // Расписание по паре «поставщик + лицевой счёт»: повторный платёж обновляет сумму, счёт и срок
    private static async Task UpsertScheduleAsync(
        BankDbContext db, int clientId, int accountId, int payeeId, string payerAccount, decimal amount,
        int periodDays, DateTime now)
    {
        var schedule = await db.AutoPayments
            .FirstOrDefaultAsync(a => a.ClientId == clientId && a.PayeeId == payeeId && a.PayerAccount == payerAccount);

        if (schedule is null)
        {
            db.AutoPayments.Add(new AutoPayment
            {
                ClientId = clientId,
                AccountId = accountId,
                PayeeId = payeeId,
                PayerAccount = payerAccount,
                Amount = amount,
                PeriodDays = periodDays,
                NextRunAt = now.AddDays(periodDays),
                IsActive = true,
                CreatedAt = now
            });
            return;
        }

        schedule.AccountId = accountId;
        schedule.Amount = amount;
        schedule.PeriodDays = periodDays;
        schedule.IsActive = true;
        schedule.NextRunAt = now.AddDays(periodDays);
    }

    private static string? Truncate(string? value, int max)
    {
        return value is null || value.Length <= max ? value : value[..max];
    }

    private static string Money(decimal value)
    {
        return value.ToString("N2", Ru);
    }

    /// <summary>Минимальные сведения о счёте списания, нужные платежу.</summary>
    private sealed record PayeeInfo(int Id, int ClientId, string Number, string Currency);

    /// <summary>
    /// Параметры платежа, общие для оплаты со счёта и с карты: счёт, поставщик, лицевой счёт, сумма,
    /// назначение, шаблон и расписание, код подтверждения, ключ идемпотентности, код аудита и источник
    /// оплаты (маска карты или null).
    /// </summary>
    private sealed record PaymentOrder(
        int ClientId, PayeeInfo Account, Payee Payee, string PayerAccount, decimal Amount, string Purpose,
        bool SaveTemplate, int RepeatDays, string? Code, string? RequestKey, string AuditAction, string? Source);

    /// <summary>Итог прогона автоплатежей: обработано расписаний, выполнено, отклонено, сумма списаний.</summary>
    public sealed record AutoPaymentRunResult(int Processed, int Executed, int Failed, decimal Total);

    /// <summary>Итог исполнения одного автоплатежа: обрабатывался ли он и списаны ли деньги.</summary>
    private sealed record AutoPaymentOutcome(bool Processed, bool Executed, decimal Amount);
}
