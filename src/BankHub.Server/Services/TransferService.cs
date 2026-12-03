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

/// <summary>Денежные операции: перевод между счетами (п. 8.3) и пополнение счёта оператором (п. 8.5).</summary>
public sealed partial class TransferService
{
    private const int MaxAttempts = 3;
    private const string DefaultTransferPurpose = "Перевод";
    private const string DefaultDepositPurpose = "Пополнение счёта";
    private const string ConflictMessage = "Операция не выполнена из-за одновременного изменения счёта, повторите";

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;
    private readonly BillingService _billing;
    private readonly OtpService _otp;

    /// <summary>Создаёт сервис операций.</summary>
    public TransferService(ServerServices services)
    {
        _s = services;
        _billing = new BillingService(services);
        _otp = new OtpService(services);
    }

    /// <summary>
    /// Выполняет перевод со счёта клиента сессии. Отклонённые операции (разные валюты, нехватка средств, лимит)
    /// сохраняются со статусом Rejected, после чего выбрасывается соответствующий ApiException.
    /// </summary>
    public async Task<TransactionDto> TransferAsync(Session session, TransferRequest request, string ip)
    {
        var toNumber = request.ToAccountNumber?.Trim().ToUpperInvariant() ?? string.Empty;
        var error = Validators.Amount(request.Amount)
                    ?? Validators.AccountNumber(toNumber)
                    ?? Validators.Purpose(request.Purpose);
        if (error is not null)
        {
            throw new ApiException(ErrorCodes.Validation, error);
        }

        if (session.ClientId is not { } clientId)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Операция доступна только клиентам банка");
        }

        var amount = request.Amount;
        var purpose = string.IsNullOrWhiteSpace(request.Purpose) ? DefaultTransferPurpose : request.Purpose.Trim();

        AccountInfo fromInfo;
        AccountInfo toInfo;
        await using (var lookup = _s.NewDb())
        {
            // S16g: до проверки клиента банком денежные операции запрещены
            var status = await lookup.Clients
                .Where(c => c.Id == clientId)
                .Select(c => (ClientStatus?)c.Verification)
                .FirstOrDefaultAsync();
            if (status != ClientStatus.Verified)
            {
                throw new ApiException(ErrorCodes.ClientNotVerified,
                    "Операции по счетам доступны после проверки данных сотрудником банка. Проверка выполняется в отделении или по обращению.");
            }

            fromInfo = await LoadInfoAsync(lookup, a => a.Id == request.FromAccountId)
                       ?? throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");
            if (fromInfo.ClientId != clientId)
            {
                throw new ApiException(ErrorCodes.Forbidden, "Счёт не принадлежит вам");
            }

            toInfo = await LoadInfoAsync(lookup, a => a.Number == toNumber)
                     ?? throw new ApiException(ErrorCodes.NotFound, "Счёт получателя не найден");
        }

        if (toInfo.Id == fromInfo.Id)
        {
            throw new ApiException(ErrorCodes.Validation, "Нельзя переводить на тот же счёт");
        }

        if (fromInfo.Currency != toInfo.Currency)
        {
            throw await RejectAsync(session, ip, fromInfo, toInfo, amount, purpose, "Разные валюты счетов",
                ErrorCodes.CurrencyMismatch, "Перевод возможен только между счетами в одной валюте");
        }

        // Комиссия (расширение S16c) берётся только за перевод другому клиенту: между своими счетами — бесплатно
        var rules = _s.Settings.Commission;
        var commission = toInfo.ClientId != fromInfo.ClientId
            ? CommissionCalculator.Calculate(amount, rules.Percent, rules.MinAmount, rules.MaxAmount)
            : 0m;
        var totalDebit = CommissionCalculator.TotalDebit(amount, commission);

        // Подтверждение кодом (S16f): до проверок остатка, чтобы отказ не создавал отклонённую операцию
        var otpThreshold = _s.Settings.Otp.Threshold;
        if (otpThreshold > 0m && amount >= otpThreshold)
        {
            var otpDetails = $"{Money(amount)} {fromInfo.Currency}: {fromInfo.Number} → {toInfo.Number}";
            if (string.IsNullOrWhiteSpace(request.Code))
            {
                await _otp.IssueAsync(session, amount, otpDetails, ip);
                throw new ApiException(ErrorCodes.OtpRequired,
                    $"Перевод на сумму от {Money(otpThreshold)} {fromInfo.Currency} подтверждается одноразовым кодом "
                    + $"из «СМС-центра» (действует {Constants.OtpTtlMinutes} мин).");
            }

            await _otp.VerifyAsync(session, amount, request.Code.Trim(), otpDetails, ip);
        }

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            await using var db = _s.NewDb();
            await using var tx = await db.Database.BeginTransactionAsync();

            // Счета перечитываются внутри транзакции: проверки идут по актуальным остаткам
            var src = await db.Accounts.FirstAsync(a => a.Id == fromInfo.Id);
            var dst = await db.Accounts.FirstAsync(a => a.Id == toInfo.Id);

            if (src.Balance < totalDebit)
            {
                await tx.RollbackAsync();
                var message = commission > 0m
                    ? $"Недостаточно средств на счёте: требуется {Money(totalDebit)} {fromInfo.Currency} "
                      + $"(перевод {Money(amount)} и комиссия {Money(commission)})"
                    : "Недостаточно средств на счёте";
                throw await RejectAsync(session, ip, fromInfo, toInfo, amount, purpose, "Недостаточно средств",
                    ErrorCodes.InsufficientFunds, message);
            }

            var spent = await SpentTodayAsync(db, src.Id);
            if (spent + amount > src.DailyLimit)
            {
                await tx.RollbackAsync();
                var remaining = Math.Max(0m, src.DailyLimit - spent);
                throw await RejectAsync(session, ip, fromInfo, toInfo, amount, purpose, "Превышен суточный лимит",
                    ErrorCodes.LimitExceeded,
                    $"Превышен суточный лимит. Остаток лимита: {Money(remaining)} {fromInfo.Currency}");
            }

            src.Balance -= amount;
            dst.Balance += amount;
            var now = DateTime.UtcNow;
            var entity = new BankTransaction
            {
                Type = TransactionType.Transfer,
                FromAccountId = src.Id,
                ToAccountId = dst.Id,
                Amount = amount,
                Currency = src.Currency,
                Purpose = purpose,
                Status = TransactionStatus.Success,
                FromBalanceAfter = src.Balance,
                ToBalanceAfter = dst.Balance,
                InitiatedByUserId = session.UserId,
                CreatedAt = now
            };
            db.Transactions.Add(entity);

            // Комиссия — отдельная операция того же момента: в выписке видно и перевод, и плату за него
            if (commission > 0m)
            {
                src.Balance -= commission;
                var fee = new BankTransaction
                {
                    Type = TransactionType.Commission,
                    FromAccountId = src.Id,
                    ToAccountId = null,
                    Amount = commission,
                    Currency = src.Currency,
                    Purpose = $"Комиссия за перевод {Money(amount)} {src.Currency}",
                    Status = TransactionStatus.Success,
                    FromBalanceAfter = src.Balance,
                    InitiatedByUserId = session.UserId,
                    CreatedAt = now
                };
                db.Transactions.Add(fee);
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

            await PublishTransferAsync(session, ip, fromInfo, toInfo, entity, commission, src.Balance);
            return ToTransferDto(entity, fromInfo, toInfo, session.FullName, commission, src.Balance);
        }

        throw new ApiException(ErrorCodes.Conflict, ConflictMessage);
    }

    /// <summary>Пополняет счёт (операция оператора): увеличивает баланс и сохраняет операцию Deposit.</summary>
    public async Task<TransactionDto> DepositAsync(Session session, DepositRequest request, string ip)
    {
        var error = Validators.Amount(request.Amount) ?? Validators.Purpose(request.Note);
        if (error is not null)
        {
            throw new ApiException(ErrorCodes.Validation, error);
        }

        var amount = request.Amount;
        var purpose = string.IsNullOrWhiteSpace(request.Note) ? DefaultDepositPurpose : request.Note.Trim();

        AccountInfo info;
        await using (var lookup = _s.NewDb())
        {
            info = await LoadInfoAsync(lookup, a => a.Id == request.AccountId)
                   ?? throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");
        }

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            await using var db = _s.NewDb();
            await using var tx = await db.Database.BeginTransactionAsync();

            var account = await db.Accounts.FirstAsync(a => a.Id == info.Id);
            account.Balance += amount;
            var entity = new BankTransaction
            {
                Type = TransactionType.Deposit,
                FromAccountId = null,
                ToAccountId = account.Id,
                Amount = amount,
                Currency = account.Currency,
                Purpose = purpose,
                Status = TransactionStatus.Success,
                ToBalanceAfter = account.Balance,
                InitiatedByUserId = session.UserId,
                CreatedAt = DateTime.UtcNow
            };
            db.Transactions.Add(entity);

            try
            {
                await db.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                continue;
            }

            await PublishDepositAsync(session, ip, info, entity);
            await ResumeSuspendedAsync(info.ClientId, ip);
            return ToDepositDto(entity, info, session.FullName);
        }

        throw new ApiException(ErrorCodes.Conflict, ConflictMessage);
    }

    // Пополнение могло закрыть долг за сервисы: приостановленные подключения пробуют оплатить сразу
    private async Task ResumeSuspendedAsync(int clientId, string ip)
    {
        try
        {
            var resumed = await _billing.TryResumeAfterDepositAsync(clientId);
            if (resumed > 0)
            {
                await _s.Audit.WriteAsync(null, null, AuditActions.ServiceCharge, "Client", clientId.ToString(),
                    $"После пополнения возобновлено сервисов: {resumed}", AuditResult.Success, ip);
            }
        }
        catch (Exception ex)
        {
            // Возобновление не должно ломать само пополнение: следующая проверка планировщика повторит попытку
            Log.Warn($"Не удалось возобновить сервисы клиента {clientId}: {ex.Message}");
        }
    }

    // Отклонённая операция пишется отдельным контекстом, вне откатываемой транзакции
    private async Task<ApiException> RejectAsync(
        Session session, string ip, AccountInfo payer, AccountInfo payee, decimal amount,
        string purpose, string reason, string code, string message)
    {
        var entity = new BankTransaction
        {
            Type = TransactionType.Transfer,
            FromAccountId = payer.Id,
            ToAccountId = payee.Id,
            Amount = amount,
            Currency = payer.Currency,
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
            // Клиент всё равно должен получить бизнес-ошибку, а не INTERNAL_ERROR
            Log.Warn($"Не удалось сохранить отклонённую операцию: {ex.Message}");
        }

        var entityId = entity.Id > 0 ? entity.Id.ToString() : null;
        await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.Transfer, "Transaction", entityId,
            $"Отклонён: {reason}; {Money(amount)} {payer.Currency}, {payer.Number} → {payee.Number}",
            AuditResult.Failure, ip);
        return new ApiException(code, message);
    }
}
