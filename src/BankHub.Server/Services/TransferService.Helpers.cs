using System.Linq.Expressions;
using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Logging;
using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Services;

public sealed partial class TransferService
{
    /// <summary>
    /// Сумма успешных исходящих операций со счёта с начала текущих суток по времени сервера.
    /// С расширения S16h в суточный лимит входят и переводы, и платежи в пользу поставщиков.
    /// </summary>
    internal static async Task<decimal> SpentTodayAsync(BankDbContext db, int accountId)
    {
        var dayStart = DateTime.Today.ToUniversalTime();
        var spent = await db.Transactions
            .Where(t => t.FromAccountId == accountId
                        && (t.Type == TransactionType.Transfer || t.Type == TransactionType.Payment)
                        && t.Status == TransactionStatus.Success
                        && t.CreatedAt >= dayStart)
            .SumAsync(t => (decimal?)t.Amount);
        return spent ?? 0m;
    }

    /// <summary>Маскирует ФИО до формата «Фамилия И.О.» (для показа чужих имён клиентам).</summary>
    internal static string MaskName(string fullName)
    {
        var parts = fullName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return fullName.Trim();
        }

        var initials = string.Concat(parts.Skip(1).Select(p => char.ToUpper(p[0], Ru) + "."));
        return $"{parts[0]} {initials}";
    }

    private static Task<AccountInfo?> LoadInfoAsync(BankDbContext db, Expression<Func<Account, bool>> predicate)
    {
        return db.Accounts
            .AsNoTracking()
            .Where(predicate)
            .Select(a => new AccountInfo(a.Id, a.ClientId, a.Client.UserId, a.Number, a.Currency, a.Client.User.FullName))
            .FirstOrDefaultAsync();
    }

    // Действия после коммита: сбой любого из них не должен превращать успешную операцию в ошибку
    private async Task PublishTransferAsync(
        Session session, string ip, AccountInfo payer, AccountInfo payee, BankTransaction t, decimal commission, decimal payerBalance)
    {
        try
        {
            var details = $"{Money(t.Amount)} {t.Currency}: {payer.Number} → {payee.Number}";
            if (commission > 0m)
            {
                details += $", комиссия {Money(commission)} {t.Currency}";
            }

            await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.Transfer, "Transaction",
                t.Id.ToString(), details, AuditResult.Success, ip);

            if (payee.ClientId != payer.ClientId)
            {
                await _s.Notifications.NotifyAsync(payee.UserId, NotificationType.TransferIn, "Входящий перевод",
                    $"Поступление {Money(t.Amount)} {t.Currency} от {MaskName(payer.OwnerName)}");
            }

            // Остаток отправителя — после списания и суммы, и комиссии
            await _s.Sessions.SendToUserAsync(payer.UserId, EventNames.BalanceChanged,
                new BalanceChangedEvent { AccountId = payer.Id, Balance = payerBalance });
            await _s.Sessions.SendToUserAsync(payee.UserId, EventNames.BalanceChanged,
                new BalanceChangedEvent { AccountId = payee.Id, Balance = t.ToBalanceAfter ?? 0m });
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось завершить обработку перевода №{t.Id}: {ex.Message}");
        }
    }

    private async Task PublishDepositAsync(Session session, string ip, AccountInfo account, BankTransaction t)
    {
        try
        {
            await _s.Audit.WriteAsync(session.UserId, session.Login, AuditActions.Deposit, "Transaction",
                t.Id.ToString(), $"{Money(t.Amount)} {t.Currency} на счёт {account.Number}",
                AuditResult.Success, ip);

            await _s.Notifications.NotifyAsync(account.UserId, NotificationType.Deposit, "Пополнение счёта",
                $"Счёт {account.Number} пополнен на {Money(t.Amount)} {t.Currency}");
            await _s.Sessions.SendToUserAsync(account.UserId, EventNames.BalanceChanged,
                new BalanceChangedEvent { AccountId = account.Id, Balance = t.ToBalanceAfter ?? 0m });
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось завершить обработку пополнения №{t.Id}: {ex.Message}");
        }
    }

    private static TransactionDto ToTransferDto(
        BankTransaction t, AccountInfo payer, AccountInfo payee, string initiatedBy, decimal commission, decimal payerBalance)
    {
        return new TransactionDto
        {
            Id = t.Id,
            Type = t.Type,
            Status = t.Status,
            Amount = t.Amount,
            Currency = t.Currency,
            Purpose = t.Purpose,
            RejectReason = t.RejectReason,
            CreatedAt = t.CreatedAt,
            FromAccountNumber = payer.Number,
            ToAccountNumber = payee.Number,
            FromClientName = payer.OwnerName,
            ToClientName = payee.ClientId == payer.ClientId ? payee.OwnerName : MaskName(payee.OwnerName),
            Direction = "Out",
            BalanceAfter = payerBalance,
            InitiatedBy = initiatedBy,
            Commission = commission
        };
    }

    private static TransactionDto ToDepositDto(BankTransaction t, AccountInfo account, string initiatedBy)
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
            ToAccountNumber = account.Number,
            ToClientName = account.OwnerName,
            Direction = "In",
            BalanceAfter = t.ToBalanceAfter,
            InitiatedBy = initiatedBy
        };
    }

    private static string Money(decimal value)
    {
        return value.ToString("N2", Ru);
    }

    // Неизменяемый снимок данных счёта и его владельца (без отслеживания EF)
    private sealed record AccountInfo(int Id, int ClientId, int UserId, string Number, string Currency, string OwnerName);
}
