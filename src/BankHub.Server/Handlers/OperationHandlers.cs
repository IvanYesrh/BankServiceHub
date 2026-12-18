using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>Журнал операций для оператора: operations.list (все операции, имена полные, отклонённые видны).</summary>
public sealed class OperationHandlers : IHandlerGroup
{
    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public OperationHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.OperationsList, [Role.Operator], ListAsync);
    }

    private async Task<object?> ListAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var query = ctx.Payload<TransactionsQuery>();
        query.Normalize();

        await using var db = _s.NewDb();
        var operations = TransactionMapper.WithDetails(db);

        if (query.AccountId is { } accountId)
        {
            operations = operations.Where(t => t.FromAccountId == accountId || t.ToAccountId == accountId);
        }

        // Номер можно вводить частично: ищется подстрока в номере счёта отправителя или получателя,
        // в том числе счёта банка (расширение S18)
        var number = query.AccountNumber?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(number))
        {
            operations = operations.Where(t =>
                (t.FromAccount != null && t.FromAccount.Number.Contains(number))
                || (t.ToAccount != null && t.ToAccount.Number.Contains(number))
                || (t.FromBankAccount != null && t.FromBankAccount.Number.Contains(number))
                || (t.ToBankAccount != null && t.ToBankAccount.Number.Contains(number)));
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
            // viewerClientId = null: оператор видит имена полностью
            Items = rows.Select(t => TransactionMapper.ToDto(t, null, session.UserId, query.AccountId)).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }
}
