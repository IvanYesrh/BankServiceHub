using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>Общие запросы и преобразование операций в DTO (accounts.transactions, accounts.statement; позднее operations.list).</summary>
internal static class TransactionMapper
{
    private const string DirectionIn = "In";
    private const string DirectionOut = "Out";

    /// <summary>Операции без отслеживания сразу со счетами, их владельцами и инициатором (нужно для маппинга в DTO).</summary>
    internal static IQueryable<BankTransaction> WithDetails(BankDbContext db)
    {
        return db.Transactions
            .AsNoTracking()
            .Include(t => t.FromAccount).ThenInclude(a => a!.Client).ThenInclude(c => c.User)
            .Include(t => t.ToAccount).ThenInclude(a => a!.Client).ThenInclude(c => c.User)
            .Include(t => t.FromBankAccount)
            .Include(t => t.ToBankAccount)
            .Include(t => t.InitiatedByUser)
            .Include(t => t.Payee);
    }

    /// <summary>
    /// Фильтры периода (включительно по дням), типа и статуса. Учитывается только календарная дата From и To:
    /// сутки считаются по локальному времени сервера, как и суточный лимит.
    /// </summary>
    internal static IQueryable<BankTransaction> ApplyFilters(
        IQueryable<BankTransaction> query,
        DateTime? from,
        DateTime? to,
        TransactionType? type,
        TransactionStatus? status)
    {
        if (from is { } fromDate)
        {
            var start = DayStartUtc(fromDate);
            query = query.Where(t => t.CreatedAt >= start);
        }

        if (to is { } toDate)
        {
            // Верхняя граница исключающая: начало следующих суток
            var end = toDate.Date == DateTime.MaxValue.Date ? DateTime.MaxValue : DayStartUtc(toDate.AddDays(1));
            query = query.Where(t => t.CreatedAt < end);
        }

        if (type is { } transactionType)
        {
            query = query.Where(t => t.Type == transactionType);
        }

        if (status is { } transactionStatus)
        {
            query = query.Where(t => t.Status == transactionStatus);
        }

        return query;
    }

    /// <summary>Начало календарных суток (локальное время сервера) в UTC.</summary>
    internal static DateTime DayStartUtc(DateTime date)
    {
        return DateTime.SpecifyKind(date.Date, DateTimeKind.Local).ToUniversalTime();
    }

    /// <summary>
    /// Преобразует операцию в DTO. viewerClientId задан для клиента (чужие имена маскируются до «Фамилия И.О.»),
    /// null — для оператора (имена полные). accountId задан, если запрос по счёту клиента, bankAccountId — если
    /// по счёту банка (расширение S18): тогда заполняются Direction и BalanceAfter.
    /// </summary>
    internal static TransactionDto ToDto(
        BankTransaction t, int? viewerClientId, int viewerUserId, int? accountId, int? bankAccountId = null)
    {
        var dto = new TransactionDto
        {
            Id = t.Id,
            Type = t.Type,
            Status = t.Status,
            Amount = t.Amount,
            Currency = t.Currency,
            Purpose = t.Purpose,
            RejectReason = t.RejectReason,
            CreatedAt = t.CreatedAt,
            FromAccountNumber = t.FromAccount?.Number ?? t.FromBankAccount?.Number,
            ToAccountNumber = t.ToAccount?.Number ?? t.ToBankAccount?.Number,
            FromClientName = t.FromBankAccount is not null
                ? BankAccountService.OwnerName
                : OwnerName(t.FromAccount, viewerClientId),
            ToClientName = t.ToBankAccount is not null
                ? BankAccountService.OwnerName
                : OwnerName(t.ToAccount, viewerClientId),
            InitiatedBy = InitiatorName(t.InitiatedByUser, viewerClientId, viewerUserId),
            PayeeName = t.Payee?.Name,
            PayeeCategory = t.Payee?.Category,
            PayerAccount = t.PayerAccount
        };

        if (accountId is { } id)
        {
            if (t.FromAccountId == id)
            {
                dto.Direction = DirectionOut;
                dto.BalanceAfter = t.FromBalanceAfter;
            }
            else if (t.ToAccountId == id)
            {
                dto.Direction = DirectionIn;
                dto.BalanceAfter = t.ToBalanceAfter;
            }
        }
        else if (bankAccountId is { } bankId)
        {
            if (t.FromBankAccountId == bankId)
            {
                dto.Direction = DirectionOut;
                dto.BalanceAfter = t.FromBalanceAfter;
            }
            else if (t.ToBankAccountId == bankId)
            {
                dto.Direction = DirectionIn;
                dto.BalanceAfter = t.ToBalanceAfter;
            }
        }

        return dto;
    }

    private static string? OwnerName(Account? account, int? viewerClientId)
    {
        if (account is null)
        {
            return null;
        }

        var fullName = account.Client.User.FullName;
        return viewerClientId is null || account.ClientId == viewerClientId
            ? fullName
            : TransferService.MaskName(fullName);
    }

    private static string InitiatorName(User initiator, int? viewerClientId, int viewerUserId)
    {
        return viewerClientId is null || initiator.Id == viewerUserId
            ? initiator.FullName
            : TransferService.MaskName(initiator.FullName);
    }
}
