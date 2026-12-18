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

            // Перевод другому клиенту возможен, только если получатель обслуживается банком (расширение S17)
            if (toInfo.ClientId != fromInfo.ClientId)
            {
                var recipient = await lookup.Clients
                    .Where(c => c.Id == toInfo.ClientId)
                    .Select(c => new { c.Verification, AccountStatus = c.User.Status })
                    .FirstOrDefaultAsync();
                if (recipient is null || recipient.AccountStatus != UserStatus.Active)
                {
                    throw new ApiException(ErrorCodes.AccountBlocked, "Счёт получателя заблокирован банком");
                }

                if (recipient.Verification != ClientStatus.Verified)
                {
                    throw new ApiException(ErrorCodes.ClientNotVerified,
                        "Получатель ещё не прошёл проверку данных сотрудником банка. Перевод будет доступен после проверки.");
                }
            }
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

        // Повтор запроса с тем же ключом (S17): операция уже выполнена, второй раз деньги не списываются
        var requestKey = RequestKey.Normalize(request.RequestId);
        if (requestKey is not null)
        {
            var replay = await FindReplayAsync(session, requestKey, fromInfo, toInfo);
            if (replay is not null)
            {
                return replay;
            }
        }

        // Проверки остатка и лимита до выдачи кода (S17): отказ фиксируется отклонённой операцией,
        // а код подтверждения на заведомо невыполнимый перевод не выдаётся
        await using (var pre = _s.NewDb())
        {
            var current = await pre.Accounts.AsNoTracking().FirstAsync(a => a.Id == fromInfo.Id);
            if (current.Balance < totalDebit)
            {
                throw await RejectAsync(session, ip, fromInfo, toInfo, amount, purpose, "Недостаточно средств",
                    ErrorCodes.InsufficientFunds, InsufficientMessage(commission, totalDebit, fromInfo.Currency));
            }

            var spentBefore = await SpentTodayAsync(pre, current.Id);
            if (spentBefore + amount > current.DailyLimit)
            {
                throw await RejectAsync(session, ip, fromInfo, toInfo, amount, purpose, "Превышен суточный лимит",
                    ErrorCodes.LimitExceeded, LimitMessage(current.DailyLimit - spentBefore, fromInfo.Currency));
            }
        }

        // Подтверждение кодом (S16f): с расширения S18 код нужен для любой суммы, код привязан к счёту получателя (S17)
        if (_s.Settings.Otp.Requires(amount, fromInfo.Currency))
        {
            var otpDetails = $"{Money(amount)} {fromInfo.Currency}: {fromInfo.Number} → {toInfo.Number}";
            if (string.IsNullOrWhiteSpace(request.Code))
            {
                await _otp.IssueAsync(session, OtpService.TransferPurpose, amount, toInfo.Number, otpDetails, ip);
                throw new ApiException(ErrorCodes.OtpRequired,
                    OtpService.RequiredMessage("Перевод", _s.Settings.Otp.For(fromInfo.Currency), fromInfo.Currency));
            }

            await _otp.VerifyAsync(session, OtpService.TransferPurpose, amount, toInfo.Number, request.Code.Trim(),
                otpDetails, ip);
        }

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var duplicate = false;
            await using (var db = _s.NewDb())
            {
                await using var tx = await db.Database.BeginTransactionAsync();

                // Счета перечитываются внутри транзакции: проверки идут по актуальным остаткам
                var src = await db.Accounts.FirstAsync(a => a.Id == fromInfo.Id);
                var dst = await db.Accounts.FirstAsync(a => a.Id == toInfo.Id);

                if (src.Balance < totalDebit)
                {
                    await tx.RollbackAsync();
                    throw await RejectAsync(session, ip, fromInfo, toInfo, amount, purpose, "Недостаточно средств",
                        ErrorCodes.InsufficientFunds, InsufficientMessage(commission, totalDebit, fromInfo.Currency));
                }

                var spent = await SpentTodayAsync(db, src.Id);
                if (spent + amount > src.DailyLimit)
                {
                    await tx.RollbackAsync();
                    throw await RejectAsync(session, ip, fromInfo, toInfo, amount, purpose, "Превышен суточный лимит",
                        ErrorCodes.LimitExceeded, LimitMessage(src.DailyLimit - spent, fromInfo.Currency));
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
                    CreatedAt = now,
                    RequestKey = requestKey
                };
                db.Transactions.Add(entity);

                // Комиссия — отдельная операция того же момента: в выписке видно и перевод, и плату за него.
                // С расширения S18 комиссия зачисляется на счёт банка в валюте счёта списания
                if (commission > 0m)
                {
                    var bank = await BankAccountService.RequireAsync(db, src.Currency);
                    src.Balance -= commission;
                    bank.Balance += commission;
                    var fee = new BankTransaction
                    {
                        Type = TransactionType.Commission,
                        FromAccountId = src.Id,
                        ToAccountId = null,
                        ToBankAccountId = bank.Id,
                        Amount = commission,
                        Currency = src.Currency,
                        Purpose = $"Комиссия за перевод {Money(amount)} {src.Currency}",
                        Status = TransactionStatus.Success,
                        FromBalanceAfter = src.Balance,
                        ToBalanceAfter = bank.Balance,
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
                catch (DbUpdateException) when (requestKey is not null)
                {
                    // Параллельный повтор того же запроса: второй из них упрётся в уникальный индекс ключа
                    duplicate = true;
                }

                if (!duplicate)
                {
                    await PublishTransferAsync(session, ip, fromInfo, toInfo, entity, commission, src.Balance);
                    return ToTransferDto(entity, fromInfo, toInfo, session.FullName, commission, src.Balance);
                }
            }

            var existing = await FindReplayAsync(session, requestKey!, fromInfo, toInfo);
            if (existing is not null)
            {
                return existing;
            }

            throw new ApiException(ErrorCodes.Conflict, ConflictMessage);
        }

        throw new ApiException(ErrorCodes.Conflict, ConflictMessage);
    }

    // Повтор запроса с тем же ключом: возвращает уже созданную операцию, не списывая деньги второй раз
    private async Task<TransactionDto?> FindReplayAsync(
        Session session, string requestKey, AccountInfo fromInfo, AccountInfo toInfo)
    {
        await using var db = _s.NewDb();
        var entity = await db.Transactions.AsNoTracking()
            .FirstOrDefaultAsync(t => t.InitiatedByUserId == session.UserId
                                      && t.RequestKey == requestKey
                                      && t.Type == TransactionType.Transfer);
        if (entity is null)
        {
            return null;
        }

        // Комиссия детерминирована суммой и текущими правилами, отдельной операцией она уже записана
        var rules = _s.Settings.Commission;
        var commission = toInfo.ClientId != fromInfo.ClientId
            ? CommissionCalculator.Calculate(entity.Amount, rules.Percent, rules.MinAmount, rules.MaxAmount)
            : 0m;
        return ToTransferDto(entity, fromInfo, toInfo, session.FullName, commission, entity.FromBalanceAfter ?? 0m);
    }

    private static string InsufficientMessage(decimal commission, decimal totalDebit, string currency)
    {
        return commission > 0m
            ? $"Недостаточно средств на счёте: требуется {Money(totalDebit)} {currency} "
              + $"(перевод {Money(totalDebit - commission)} и комиссия {Money(commission)})"
            : "Недостаточно средств на счёте";
    }

    private static string LimitMessage(decimal remaining, string currency)
    {
        return $"Превышен суточный лимит. Остаток лимита: {Money(Math.Max(0m, remaining))} {currency}";
    }

    /// <summary>
    /// Пополняет счёт (операция оператора): переводит сумму со счёта банка на счёт клиента и сохраняет
    /// операцию Deposit (расширение S18).
    /// </summary>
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

            // Пополнение идёт со счёта банка в валюте счёта клиента (расширение S18)
            var bank = await BankAccountService.RequireAsync(db, info.Currency);
            bank.Balance -= amount;
            var account = await db.Accounts.FirstAsync(a => a.Id == info.Id);
            account.Balance += amount;
            var entity = new BankTransaction
            {
                Type = TransactionType.Deposit,
                FromAccountId = null,
                FromBankAccountId = bank.Id,
                ToAccountId = account.Id,
                Amount = amount,
                Currency = account.Currency,
                Purpose = purpose,
                Status = TransactionStatus.Success,
                FromBalanceAfter = bank.Balance,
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
            return ToDepositDto(entity, info, session.FullName, bank.Number);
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
