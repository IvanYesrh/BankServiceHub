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

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;

    /// <summary>Создаёт сервис платежей поверх общих служб сервера.</summary>
    public PaymentService(ServerServices services)
    {
        _s = services;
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
                    ?? Validators.Purpose(request.Purpose);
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

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            await using var db = _s.NewDb();
            await using var tx = await db.Database.BeginTransactionAsync();

            // Счёт перечитывается внутри транзакции: проверки идут по актуальному остатку
            var src = await db.Accounts.FirstAsync(a => a.Id == account.Id);

            if (src.Balance < amount)
            {
                await tx.RollbackAsync();
                throw await RejectAsync(session, ip, account, payee, amount, payerAccount, purpose,
                    "Недостаточно средств", ErrorCodes.InsufficientFunds, "Недостаточно средств на счёте");
            }

            var spent = await TransferService.SpentTodayAsync(db, src.Id);
            if (spent + amount > src.DailyLimit)
            {
                await tx.RollbackAsync();
                var remaining = Math.Max(0m, src.DailyLimit - spent);
                throw await RejectAsync(session, ip, account, payee, amount, payerAccount, purpose,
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
                PayerAccount = payerAccount,
                Amount = amount,
                Currency = src.Currency,
                Purpose = purpose,
                Status = TransactionStatus.Success,
                FromBalanceAfter = src.Balance,
                InitiatedByUserId = session.UserId,
                CreatedAt = now
            };
            db.Transactions.Add(entity);

            if (request.SaveTemplate)
            {
                await UpsertTemplateAsync(db, clientId, payee.Id, payerAccount, amount, now);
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

            await PublishAsync(session, ip, account, payee, entity, amount, payerAccount, request.SaveTemplate);
            return ToDto(entity, payee, account, session.FullName);
        }

        throw new ApiException(ErrorCodes.Conflict, ConflictMessage);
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
    private async Task PublishAsync(
        Session session, string ip, PayeeInfo account, Payee payee, BankTransaction t, decimal amount,
        string payerAccount, bool saveTemplate)
    {
        try
        {
            var details = $"{Money(amount)} {t.Currency}: {account.Number} → {payee.Name}, лицевой счёт {payerAccount}";
            if (saveTemplate)
            {
                details += "; шаблон сохранён";
            }

            await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.Payment, "Transaction",
                t.Id.ToString(CultureInfo.InvariantCulture), details, AuditResult.Success, ip);

            await _s.Notifications.NotifyAsync(session.UserId, NotificationType.Payment, "Платёж выполнен",
                $"{payee.Name}: {Money(amount)} {t.Currency}, лицевой счёт {payerAccount}");

            await _s.Sessions.SendToUserAsync(session.UserId, EventNames.BalanceChanged,
                new BalanceChangedEvent { AccountId = account.Id, Balance = t.FromBalanceAfter ?? 0m });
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

    private static string Money(decimal value)
    {
        return value.ToString("N2", Ru);
    }

    /// <summary>Минимальные сведения о счёте списания, нужные платежу.</summary>
    private sealed record PayeeInfo(int Id, int ClientId, string Number, string Currency);
}
