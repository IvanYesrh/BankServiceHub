using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>
/// Счёт банка для сотрудников (расширение S18): остатки по валютам и операции, которые проходят через
/// счёт банка, — пополнения счетов клиентов, комиссии за переводы и плата за сервисы.
/// </summary>
public sealed class BankAccountHandlers : IHandlerGroup
{
    private readonly ServerServices _s;
    private readonly BankAccountService _accounts;

    /// <summary>Создаёт обработчики счёта банка поверх общих служб сервера.</summary>
    public BankAccountHandlers(ServerServices s)
    {
        _s = s;
        _accounts = new BankAccountService(s);
    }

    /// <inheritdoc />
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.BankAccounts, [Role.Operator, Role.Administrator], AccountsAsync);
        d.Register(ActionNames.BankTransactions, [Role.Operator, Role.Administrator], TransactionsAsync);
    }

    private async Task<object?> AccountsAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        return await _accounts.ListAsync();
    }

    private async Task<object?> TransactionsAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var query = ctx.Payload<BankTransactionsQuery>();
        query.Normalize();

        await using var db = _s.NewDb();
        var exists = await db.BankAccounts.AsNoTracking().AnyAsync(b => b.Id == query.BankAccountId);
        if (!exists)
        {
            throw new ApiException(ErrorCodes.NotFound, "Счёт банка не найден");
        }

        var operations = TransactionMapper.WithDetails(db)
            .Where(t => t.FromBankAccountId == query.BankAccountId || t.ToBankAccountId == query.BankAccountId);
        operations = TransactionMapper.ApplyFilters(operations, query.From, query.To, query.Type, null);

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
            // viewerClientId = null: сотрудник видит имена полностью; направление считается по счёту банка
            Items = rows.Select(t => TransactionMapper.ToDto(t, null, session.UserId, null, query.BankAccountId)).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }
}
