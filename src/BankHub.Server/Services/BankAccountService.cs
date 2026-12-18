using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Services;

/// <summary>
/// Счета банка (расширение S18): собственные средства, из которых пополняются счета клиентов и на которые
/// поступают комиссии за переводы и плата за подключённые сервисы. Счёт банка не принадлежит клиенту,
/// суточный лимит на него не распространяется, а остаток может быть отрицательным (овердрафт).
/// </summary>
public sealed class BankAccountService
{
    /// <summary>Имя владельца счёта банка в операциях и отчётах.</summary>
    public const string OwnerName = "Банк";

    private readonly ServerServices _s;

    /// <summary>Создаёт сервис счетов банка поверх общих служб сервера.</summary>
    public BankAccountService(ServerServices services)
    {
        _s = services;
    }

    /// <summary>
    /// Счёт банка в валюте операции. Отсутствие счёта — ошибка демо-данных: без него пополнение,
    /// комиссия и плата за сервис не могут быть проведены.
    /// </summary>
    public static async Task<BankAccount> RequireAsync(BankDbContext db, string currency, CancellationToken ct = default)
    {
        var account = await db.BankAccounts.FirstOrDefaultAsync(b => b.Currency == currency, ct);
        return account ?? throw new ApiException(ErrorCodes.Conflict,
            $"Не найден счёт банка в валюте {currency}. Пересоздайте базу данных ключом --recreate-db.");
    }

    /// <summary>Счета банка для сотрудников: по одному на валюту, в порядке BYN, USD, EUR.</summary>
    public async Task<List<BankAccountDto>> ListAsync()
    {
        await using var db = _s.NewDb();
        var accounts = await db.BankAccounts.AsNoTracking().ToListAsync();
        return accounts
            .OrderBy(b => CurrencyOrder(b.Currency))
            .ThenBy(b => b.Id)
            .Select(b => new BankAccountDto
            {
                Id = b.Id,
                Number = b.Number,
                Currency = b.Currency,
                Balance = b.Balance,
                OpenedAt = b.OpenedAt
            })
            .ToList();
    }

    // Валюты без счёта банка (если справочник расширен) показываются после известных
    private static int CurrencyOrder(string currency)
    {
        var index = Array.IndexOf(Constants.Currencies, currency);
        return index < 0 ? int.MaxValue : index;
    }
}
