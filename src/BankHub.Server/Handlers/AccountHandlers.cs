using System.Globalization;
using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>
/// Счета и операции: accounts.my, accounts.transactions, accounts.statement (клиент),
/// accounts.deposit, accounts.setLimit (оператор). Эталон группы обработчиков сервера.
/// </summary>
public sealed class AccountHandlers : IHandlerGroup
{
    private const int MaxAttempts = 3;
    private const string ConflictMessage = "Операция не выполнена из-за одновременного изменения счёта, повторите";

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServerServices _s;
    private readonly TransferService _transfers;
    private readonly BillingService _billing;

    /// <summary>Создаёт группу обработчиков.</summary>
    public AccountHandlers(ServerServices s)
    {
        _s = s;
        _transfers = new TransferService(s);
        _billing = new BillingService(s);
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.AccountsMy, [Role.Customer], MyAsync);
        d.Register(ActionNames.AccountsTransactions, [Role.Customer], TransactionsAsync);
        d.Register(ActionNames.AccountsStatement, [Role.Customer], StatementAsync);
        d.Register(ActionNames.AccountsDeposit, [Role.Operator], DepositAsync);
        d.Register(ActionNames.AccountsSetLimit, [Role.Operator], SetLimitAsync);
    }

    /// <summary>Преобразует счёт в DTO; spentToday считает вызывающий (TransferService.SpentTodayAsync). Используется и в clients.get.</summary>
    internal static AccountDto ToAccountDto(Account account, decimal spentToday)
    {
        return new AccountDto
        {
            Id = account.Id,
            ClientId = account.ClientId,
            Number = account.Number,
            Currency = account.Currency,
            Balance = account.Balance,
            DailyLimit = account.DailyLimit,
            SpentToday = spentToday,
            OpenedAt = account.OpenedAt
        };
    }

    private async Task<object?> MyAsync(RequestContext ctx)
    {
        var clientId = RequireClientId(ctx.RequireSession());
        await using var db = _s.NewDb();
        var accounts = await db.Accounts
            .AsNoTracking()
            .Where(a => a.ClientId == clientId)
            .OrderBy(a => a.OpenedAt)
            .ThenBy(a => a.Id)
            .ToListAsync();

        // Счетов у клиента не более MaxAccountsPerClient, отдельный запрос на каждый допустим
        var result = new List<AccountDto>(accounts.Count);
        foreach (var account in accounts)
        {
            var spent = await TransferService.SpentTodayAsync(db, account.Id);
            result.Add(ToAccountDto(account, spent));
        }

        return result;
    }

    private async Task<object?> TransactionsAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var clientId = RequireClientId(session);
        var query = ctx.Payload<TransactionsQuery>();
        query.Normalize();

        await using var db = _s.NewDb();
        var operations = TransactionMapper.WithDetails(db);
        if (query.AccountId is { } accountId)
        {
            await EnsureOwnAccountAsync(db, accountId, clientId);
            operations = ForAccount(operations, accountId);
        }
        else
        {
            // Входящие операции видны только успешные: отклонённый чужой перевод получателя не касается
            var ownIds = await db.Accounts.Where(a => a.ClientId == clientId).Select(a => a.Id).ToListAsync();
            operations = operations.Where(t =>
                (t.FromAccountId.HasValue && ownIds.Contains(t.FromAccountId.Value))
                || (t.Status == TransactionStatus.Success && t.ToAccountId.HasValue && ownIds.Contains(t.ToAccountId.Value)));
        }

        operations = TransactionMapper.ApplyFilters(operations, query.From, query.To, query.Type, query.Status);
        var total = await operations.CountAsync();
        var skip = (int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue);
        var rows = await operations
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .ToListAsync();

        return new PagedResult<TransactionDto>
        {
            Items = rows.Select(t => TransactionMapper.ToDto(t, clientId, session.UserId, query.AccountId)).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    // Расширение S16e: выписка как документ — операции периода, остатки на начало и конец и обороты за период
    private async Task<object?> StatementAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var clientId = RequireClientId(session);
        var request = ctx.Payload<StatementQuery>();
        ValidatePeriod(request);

        await using var db = _s.NewDb();
        await EnsureOwnAccountAsync(db, request.AccountId, clientId);

        // Сохранение выписки в файл — функция сервиса «Электронные выписки» (расширение S17)
        if (request.ForExport)
        {
            await _billing.RequireServiceAsync(db, clientId, ServiceNames.EStatements);
        }

        var account = await db.Accounts.AsNoTracking()
            .FirstAsync(a => a.Id == request.AccountId);

        var start = TransactionMapper.DayStartUtc(request.From);
        var end = request.To.Date == DateTime.MaxValue.Date
            ? DateTime.MaxValue
            : TransactionMapper.DayStartUtc(request.To.AddDays(1));

        // Обороты и остатки считают только успешные операции: отклонённые баланс не меняют
        var executed = db.Transactions.AsNoTracking()
            .Where(t => t.Status == TransactionStatus.Success
                        && (t.FromAccountId == request.AccountId || t.ToAccountId == request.AccountId));

        var inPeriod = await executed
            .Where(t => t.CreatedAt >= start && t.CreatedAt < end)
            .Select(t => new { t.Amount, IsIncoming = t.ToAccountId == request.AccountId })
            .ToListAsync();
        var afterPeriod = await executed
            .Where(t => t.CreatedAt >= end)
            .Select(t => new { t.Amount, IsIncoming = t.ToAccountId == request.AccountId })
            .ToListAsync();

        var income = inPeriod.Where(m => m.IsIncoming).Sum(m => m.Amount);
        var outcome = inPeriod.Where(m => !m.IsIncoming).Sum(m => m.Amount);

        // Текущий остаток включает операции после периода, поэтому остаток на конец восстанавливается от него
        var afterNet = afterPeriod.Sum(m => m.IsIncoming ? m.Amount : -m.Amount);
        var closing = account.Balance - afterNet;
        var opening = closing - (income - outcome);

        var operations = ForAccount(TransactionMapper.WithDetails(db), request.AccountId);
        operations = TransactionMapper.ApplyFilters(operations, request.From, request.To, null, null);

        // Берётся на одну строку больше лимита, чтобы отличить «ровно лимит» от «слишком много»
        var rows = await operations
            .OrderBy(t => t.CreatedAt)
            .ThenBy(t => t.Id)
            .Take(Constants.StatementMaxRows + 1)
            .ToListAsync();
        if (rows.Count > Constants.StatementMaxRows)
        {
            throw new ApiException(ErrorCodes.Validation, "Слишком много операций за период, сократите период");
        }

        // В список попадают и отклонённые операции: они видны в документе, но не входят в обороты
        var items = rows.Select(t => TransactionMapper.ToDto(t, clientId, session.UserId, request.AccountId)).ToList();
        return new StatementDto
        {
            AccountId = account.Id,
            AccountNumber = account.Number,
            Currency = account.Currency,
            From = request.From.Date,
            To = request.To.Date,
            OpeningBalance = opening,
            ClosingBalance = closing,
            IncomeSum = income,
            OutcomeSum = outcome,
            Count = items.Count,
            Items = items
        };
    }

    private async Task<object?> DepositAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<DepositRequest>();
        return await _transfers.DepositAsync(session, request, ctx.Ip);
    }

    private async Task<object?> SetLimitAsync(RequestContext ctx)
    {
        var request = ctx.Payload<SetLimitRequest>();
        var limit = request.DailyLimit;
        if (limit < 1m || limit > Constants.MaxDailyLimit || decimal.Round(limit, 2) != limit)
        {
            throw new ApiException(ErrorCodes.Validation,
                $"Суточный лимит: от 1 до {Constants.MaxDailyLimit.ToString("N0", Ru)}");
        }

        // Счёт может измениться параллельно (RowVersion): изменение лимита с этим не конфликтует, поэтому повтор
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            await using var db = _s.NewDb();
            var account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == request.AccountId)
                          ?? throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");

            var oldLimit = account.DailyLimit;
            account.DailyLimit = limit;
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                continue;
            }

            var spent = await TransferService.SpentTodayAsync(db, account.Id);
            await _s.Audit.WriteAsync(ctx, AuditActions.LimitChange, "Account", account.Id.ToString(),
                $"Счёт {account.Number}: лимит {Money(oldLimit)} → {Money(limit)} {account.Currency}");
            return ToAccountDto(account, spent);
        }

        throw new ApiException(ErrorCodes.Conflict, ConflictMessage);
    }

    // Операции по счёту: все исходящие и только успешные входящие
    private static IQueryable<BankTransaction> ForAccount(IQueryable<BankTransaction> operations, int accountId)
    {
        return operations.Where(t => t.FromAccountId == accountId
                                     || (t.ToAccountId == accountId && t.Status == TransactionStatus.Success));
    }

    private static int RequireClientId(Session session)
    {
        return session.ClientId
               ?? throw new ApiException(ErrorCodes.Forbidden, "Операция доступна только клиентам банка");
    }

    private static async Task EnsureOwnAccountAsync(BankDbContext db, int accountId, int clientId)
    {
        var ownerId = await db.Accounts
            .Where(a => a.Id == accountId)
            .Select(a => (int?)a.ClientId)
            .FirstOrDefaultAsync();
        if (ownerId is null)
        {
            throw new ApiException(ErrorCodes.NotFound, "Счёт не найден");
        }

        if (ownerId != clientId)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Счёт не принадлежит вам");
        }
    }

    private static void ValidatePeriod(StatementQuery request)
    {
        if (request.From == default || request.To == default)
        {
            throw new ApiException(ErrorCodes.Validation, "Укажите период выписки");
        }

        if (request.To.Date < request.From.Date)
        {
            throw new ApiException(ErrorCodes.Validation, "Дата окончания периода раньше даты начала");
        }

        if ((request.To.Date - request.From.Date).TotalDays + 1 > Constants.StatementMaxDays)
        {
            throw new ApiException(ErrorCodes.Validation, $"Период выписки не более {Constants.StatementMaxDays} дней");
        }
    }

    private static string Money(decimal value)
    {
        return value.ToString("N2", Ru);
    }
}
