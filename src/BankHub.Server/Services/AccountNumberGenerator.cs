using System.Security.Cryptography;
using System.Text;
using BankHub.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Services;

/// <summary>Генератор номеров счетов: BY + 2 цифры + BSHB + 16 цифр (всего 24 символа).</summary>
public static class AccountNumberGenerator
{
    private const int MaxAttempts = 10;

    /// <summary>Создаёт номер, которого ещё нет в таблице Accounts (до 10 попыток).</summary>
    public static async Task<string> GenerateAsync(BankDbContext db)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var number = Create();
            if (!await db.Accounts.AnyAsync(a => a.Number == number))
            {
                return number;
            }
        }

        throw new InvalidOperationException("Не удалось сгенерировать уникальный номер счёта.");
    }

    private static string Create()
    {
        var sb = new StringBuilder(24);
        sb.Append("BY");
        AppendDigits(sb, 2);
        sb.Append("BSHB");
        AppendDigits(sb, 16);
        return sb.ToString();
    }

    private static void AppendDigits(StringBuilder sb, int count)
    {
        for (var i = 0; i < count; i++)
        {
            sb.Append((char)('0' + RandomNumberGenerator.GetInt32(10)));
        }
    }
}
