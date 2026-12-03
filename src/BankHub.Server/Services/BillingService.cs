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
/// Абонентская плата за онлайн-сервисы (расширение S16a, не входит в ТЗ v1.5):
/// списание платы за первый месяц в момент одобрения заявки на подключение сервиса
/// и уведомление клиента о списании.
/// </summary>
public sealed class BillingService
{
    /// <summary>Валюта, в которой задана плата за сервис в каталоге.</summary>
    private const string BaseCurrency = "BYN";

    private const string NoAccountMessage = "У клиента нет счёта в BYN для оплаты подключения";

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
        BankDbContext db, Application application, Service service, int operatorUserId, DateTime now)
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

        account.Balance -= service.MonthlyFee;
        var transaction = new BankTransaction
        {
            Type = TransactionType.ServiceFee,
            FromAccountId = account.Id,
            ToAccountId = null,
            Amount = service.MonthlyFee,
            Currency = account.Currency,
            Purpose = $"Плата за подключение сервиса «{service.Name}» (первый месяц)",
            Status = TransactionStatus.Success,
            FromBalanceAfter = account.Balance,
            InitiatedByUserId = operatorUserId,
            CreatedAt = now
        };
        db.Transactions.Add(transaction);

        return new FeeCharge(transaction, account.Id, account.Number, account.Balance);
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

            await _s.Sessions.SendToUserAsync(clientUserId, EventNames.BalanceChanged,
                new BalanceChangedEvent { AccountId = charge.AccountId, Balance = charge.BalanceAfter });
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось завершить списание платы за подключение: {ex.Message}");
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
}
