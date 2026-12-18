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
/// Абонентская плата за онлайн-сервисы (расширения S16a и S16b, не входят в ТЗ v1.5):
/// списание платы за первый месяц при одобрении заявки, ежемесячные начисления по расписанию,
/// приостановка обслуживания при нехватке средств и возобновление после пополнения счёта.
/// </summary>
public sealed class BillingService
{
    /// <summary>Валюта, в которой задана плата за сервис в каталоге.</summary>
    private const string BaseCurrency = "BYN";

    private const string NoAccountMessage = "У клиента нет счёта в BYN для оплаты подключения";

    /// <summary>Адрес в журнале аудита для действий планировщика (запрос клиента отсутствует).</summary>
    private const string SystemIp = "system";

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;

    /// <summary>Создаёт сервис расчётов с клиентами банка.</summary>
    public BillingService(ServerServices services)
    {
        _s = services;
    }

    /// <summary>
    /// Списывает плату за первый месяц в рамках транзакции решения по заявке (вызывается до SaveChanges).
    /// Возвращает снимок списания или null, если сервис бесплатный. Бросает ApiException, если оплатить нечем.
    /// </summary>
    public async Task<FeeCharge?> ChargeOnConnectAsync(
        BankDbContext db, Application application, Service service, ClientService connection,
        int operatorUserId, DateTime now)
    {
        if (service.MonthlyFee <= 0m)
        {
            return null;
        }

        // Плата берётся с BYN-счёта с наибольшим остатком: если не хватает и на нём, платить нечем
        var account = await db.Accounts
            .Where(a => a.ClientId == application.ClientId && a.Currency == BaseCurrency)
            .OrderByDescending(a => a.Balance)
            .ThenBy(a => a.Id)
            .FirstOrDefaultAsync();

        if (account is null)
        {
            throw new ApiException(ErrorCodes.Conflict, NoAccountMessage);
        }

        if (account.Balance < service.MonthlyFee)
        {
            throw new ApiException(ErrorCodes.InsufficientFunds,
                $"Недостаточно средств для оплаты подключения «{service.Name}»: "
                + $"{Money(service.MonthlyFee)} BYN за первый месяц, на счёте {account.Number} — "
                + $"{Money(account.Balance)} BYN. Пополните счёт и повторите решение");
        }

        // Плата зачисляется на счёт банка в BYN (расширение S18)
        var bank = await BankAccountService.RequireAsync(db, BaseCurrency);
        account.Balance -= service.MonthlyFee;
        bank.Balance += service.MonthlyFee;
        var transaction = new BankTransaction
        {
            Type = TransactionType.ServiceFee,
            FromAccountId = account.Id,
            ToAccountId = null,
            ToBankAccountId = bank.Id,
            Amount = service.MonthlyFee,
            Currency = account.Currency,
            Purpose = $"Плата за подключение сервиса «{service.Name}» (первый месяц)",
            Status = TransactionStatus.Success,
            FromBalanceAfter = account.Balance,
            ToBalanceAfter = bank.Balance,
            InitiatedByUserId = operatorUserId,
            CreatedAt = now
        };
        db.Transactions.Add(transaction);

        // Первый месяц попадает в таблицу начислений: отчёт «Доходы от услуг» видит его наравне с ежемесячными
        db.ServiceCharges.Add(new ServiceCharge
        {
            ClientService = connection,
            Amount = service.MonthlyFee,
            Currency = account.Currency,
            PeriodStart = now,
            PeriodEnd = now.AddDays(Math.Max(1, _s.Settings.Billing.PeriodDays)),
            Status = ServiceChargeStatus.Paid,
            Transaction = transaction,
            CreatedAt = now
        });

        return new FeeCharge(transaction, account.Id, account.Number, account.Balance);
    }

    /// <summary>
    /// Активно ли у клиента подключение сервиса с указанным названием (расширение S17).
    /// Приостановленный за неуплату и отключённый сервис активным не считаются.
    /// </summary>
    public Task<bool> IsServiceActiveAsync(BankDbContext db, int clientId, string serviceName, CancellationToken ct = default)
    {
        return db.ClientServices
            .AsNoTracking()
            .AnyAsync(cs => cs.ClientId == clientId
                            && cs.Status == ClientServiceStatus.Active
                            && cs.Service.Name == serviceName, ct);
    }

    /// <summary>
    /// Требует активного подключения сервиса; иначе клиент получает понятную ошибку с кодом SERVICE_NOT_ACTIVE.
    /// </summary>
    public async Task RequireServiceAsync(BankDbContext db, int clientId, string serviceName, CancellationToken ct = default)
    {
        if (!await IsServiceActiveAsync(db, clientId, serviceName, ct))
        {
            throw new ApiException(ErrorCodes.ServiceNotActive,
                $"Функция доступна при подключённом сервисе «{serviceName}». Подключите его в разделе «Сервисы».");
        }
    }

    /// <summary>
    /// Действия после коммита решения: аудит, уведомление клиенту и push balance.changed.
    /// Сбой любого из них не должен превращать принятое решение в ошибку.
    /// </summary>
    public async Task PublishChargeAsync(Session session, string ip, int clientUserId, FeeCharge charge)
    {
        var transaction = charge.Transaction;
        try
        {
            await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.ServiceFee, "Transaction",
                transaction.Id > 0 ? transaction.Id.ToString() : null,
                $"Плата за подключение: {Money(transaction.Amount)} {transaction.Currency}, "
                + $"счёт {charge.AccountNumber}, остаток {Money(charge.BalanceAfter)} {transaction.Currency}",
                AuditResult.Success, ip);

            await _s.Notifications.NotifyAsync(clientUserId, NotificationType.ServiceFee, "Плата за услугу",
                $"Списано {Money(transaction.Amount)} {transaction.Currency} за первый месяц. "
                + $"Остаток на счёте {charge.AccountNumber}: {Money(charge.BalanceAfter)} {transaction.Currency}");

            await _s.Notifications.SendBalanceChangedAsync(clientUserId, charge.AccountId, charge.BalanceAfter);
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось завершить списание платы за подключение: {ex.Message}");
        }
    }

    /// <summary>
    /// Обрабатывает начисления, срок которых наступил (при force — все подключённые платные сервисы).
    /// Каждое подключение обрабатывается своей транзакцией: сбой одного не влияет на остальные.
    /// </summary>
    public async Task<ChargeRunResult> ChargeDueAsync(bool force, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        List<int> ids;
        await using (var db = _s.NewDb())
        {
            var query = db.ClientServices
                .Where(cs => (cs.Status == ClientServiceStatus.Active || cs.Status == ClientServiceStatus.Suspended)
                             && cs.Service.MonthlyFee > 0m);
            if (!force)
            {
                query = query.Where(cs => cs.NextChargeAt != null && cs.NextChargeAt <= now);
            }

            ids = await query.Select(cs => cs.Id).ToListAsync(ct);
        }

        var processed = 0;
        var charged = 0;
        var suspended = 0;
        var total = 0m;
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            var outcome = await ChargeConnectionAsync(id, DateTime.UtcNow, ct);
            if (!outcome.Processed)
            {
                continue;
            }

            processed++;
            if (outcome.Charged)
            {
                charged++;
                total += outcome.Amount;
            }

            if (outcome.Suspended)
            {
                suspended++;
            }
        }

        if (processed > 0)
        {
            Log.Info($"Начисления за сервисы: обработано {processed}, списано {charged} на {Money(total)} {BaseCurrency}, "
                     + $"приостановлено {suspended}");
        }

        return new ChargeRunResult(processed, charged, suspended, total);
    }

    /// <summary>
    /// Пробует списать долг по приостановленным сервисам клиента сразу после пополнения счёта.
    /// Возвращает число возобновлённых сервисов.
    /// </summary>
    public async Task<int> TryResumeAfterDepositAsync(int clientId, CancellationToken ct = default)
    {
        List<int> ids;
        await using (var db = _s.NewDb())
        {
            ids = await db.ClientServices
                .Where(cs => cs.ClientId == clientId
                             && cs.Status == ClientServiceStatus.Suspended
                             && cs.Service.MonthlyFee > 0m)
                .Select(cs => cs.Id)
                .ToListAsync(ct);
        }

        var resumed = 0;
        foreach (var id in ids)
        {
            var outcome = await ChargeConnectionAsync(id, DateTime.UtcNow, ct);
            if (outcome.Charged)
            {
                resumed++;
            }
        }

        return resumed;
    }

    // Одно начисление в собственной транзакции: списание либо приостановка обслуживания
    private async Task<ChargeOutcome> ChargeConnectionAsync(int connectionId, DateTime now, CancellationToken ct)
    {
        await using var db = _s.NewDb();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var connection = await db.ClientServices
            .Include(cs => cs.Service)
            .Include(cs => cs.Client)
            .FirstOrDefaultAsync(cs => cs.Id == connectionId, ct);
        if (connection is null
            || connection.Service.MonthlyFee <= 0m
            || connection.Status is not (ClientServiceStatus.Active or ClientServiceStatus.Suspended))
        {
            await tx.RollbackAsync(ct);
            return new ChargeOutcome(false, false, false, 0m);
        }

        var service = connection.Service;
        var fee = service.MonthlyFee;
        var wasActive = connection.Status == ClientServiceStatus.Active;
        var periodStart = connection.LastChargedAt ?? connection.ConnectedAt;

        var account = await db.Accounts
            .Where(a => a.ClientId == connection.ClientId && a.Currency == BaseCurrency)
            .OrderByDescending(a => a.Balance)
            .ThenBy(a => a.Id)
            .FirstOrDefaultAsync(ct);

        if (account is null || account.Balance < fee)
        {
            connection.Status = ClientServiceStatus.Suspended;
            connection.NextChargeAt = now.AddHours(Math.Max(1, _s.Settings.Billing.RetryHours));
            db.ServiceCharges.Add(new ServiceCharge
            {
                ClientServiceId = connection.Id,
                Amount = fee,
                Currency = BaseCurrency,
                PeriodStart = periodStart,
                PeriodEnd = now,
                Status = ServiceChargeStatus.Failed,
                FailureReason = account is null ? NoAccountMessage : "Недостаточно средств",
                CreatedAt = now
            });

            try
            {
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync(ct);
                return new ChargeOutcome(false, false, false, 0m);
            }

            // Уведомляем только при переходе из работы в приостановку, чтобы не повторять его на каждой попытке
            if (wasActive)
            {
                await PublishSuspensionAsync(connection.Client.UserId, service.Name, fee);
            }

            return new ChargeOutcome(true, false, true, 0m);
        }

        // Плата зачисляется на счёт банка в BYN (расширение S18)
        var bank = await BankAccountService.RequireAsync(db, BaseCurrency, ct);
        account.Balance -= fee;
        bank.Balance += fee;
        var transaction = new BankTransaction
        {
            Type = TransactionType.ServiceFee,
            FromAccountId = account.Id,
            ToBankAccountId = bank.Id,
            Amount = fee,
            Currency = account.Currency,
            Purpose = $"Плата за сервис «{service.Name}» (ежемесячно)",
            Status = TransactionStatus.Success,
            FromBalanceAfter = account.Balance,
            ToBalanceAfter = bank.Balance,
            InitiatedByUserId = connection.Client.UserId,
            CreatedAt = now
        };
        db.Transactions.Add(transaction);
        db.ServiceCharges.Add(new ServiceCharge
        {
            ClientServiceId = connection.Id,
            Amount = fee,
            Currency = account.Currency,
            PeriodStart = periodStart,
            PeriodEnd = now,
            Status = ServiceChargeStatus.Paid,
            Transaction = transaction,
            CreatedAt = now
        });

        connection.LastChargedAt = now;
        connection.NextChargeAt = now.AddDays(Math.Max(1, _s.Settings.Billing.PeriodDays));
        connection.Status = ClientServiceStatus.Active;

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            return new ChargeOutcome(false, false, false, 0m);
        }

        await PublishMonthlyAsync(connection.Client.UserId, service.Name, fee, account.Id, account.Number,
            account.Balance, transaction.Id);
        return new ChargeOutcome(true, true, false, fee);
    }

    // Действия после коммита: аудит, уведомление и push баланса. Сбой не отменяет само начисление
    private async Task PublishMonthlyAsync(
        int clientUserId, string serviceName, decimal fee, int accountId, string accountNumber, decimal balance, int transactionId)
    {
        try
        {
            await _s.Audit.WriteAsync(null, null, AuditActions.ServiceCharge, "Transaction", transactionId.ToString(),
                $"Ежемесячная плата за сервис «{serviceName}»: {Money(fee)} {BaseCurrency}, счёт {accountNumber}, "
                + $"остаток {Money(balance)} {BaseCurrency}", AuditResult.Success, SystemIp);

            await _s.Notifications.NotifyAsync(clientUserId, NotificationType.ServiceFee, "Плата за услугу",
                $"Списано {Money(fee)} {BaseCurrency} за сервис «{serviceName}». "
                + $"Остаток на счёте {accountNumber}: {Money(balance)} {BaseCurrency}");
            await _s.Notifications.SendBalanceChangedAsync(clientUserId, accountId, balance);
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось завершить ежемесячное начисление за сервис «{serviceName}»: {ex.Message}");
        }
    }

    private async Task PublishSuspensionAsync(int clientUserId, string serviceName, decimal fee)
    {
        try
        {
            await _s.Audit.WriteAsync(null, null, AuditActions.ServiceCharge, "ClientService", null,
                $"Сервис «{serviceName}» приостановлен: не удалось списать {Money(fee)} {BaseCurrency}",
                AuditResult.Failure, SystemIp);

            await _s.Notifications.NotifyAsync(clientUserId, NotificationType.ServiceFee, "Сервис приостановлен",
                $"Не удалось списать {Money(fee)} {BaseCurrency} за сервис «{serviceName}». "
                + "Пополните счёт — обслуживание возобновится автоматически.");
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось уведомить о приостановке сервиса «{serviceName}»: {ex.Message}");
        }
    }

    // Суммы в формате ru-RU: «2,50»
    private static string Money(decimal value)
    {
        return value.ToString("N2", Ru);
    }

    /// <summary>
    /// Снимок списания: операция (Id заполняется после SaveChanges), счёт списания и остаток после операции.
    /// </summary>
    public sealed record FeeCharge(BankTransaction Transaction, int AccountId, string AccountNumber, decimal BalanceAfter);

    /// <summary>Итог прогона начислений: обработано подключений, списано, приостановлено, сумма списаний.</summary>
    public sealed record ChargeRunResult(int Processed, int Charged, int Suspended, decimal Total);

    /// <summary>Результат обработки одного подключения.</summary>
    private sealed record ChargeOutcome(bool Processed, bool Charged, bool Suspended, decimal Amount);
}
