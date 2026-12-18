using System.Data;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Data;

/// <summary>
/// Проверка, что схема существующей базы соответствует модели (расширение S17).
/// Миграций в проекте нет: схема создаётся через EnsureCreated, поэтому после добавления полей
/// старую базу нужно пересоздать ключом --recreate-db. Проверка нужна, чтобы вместо ошибки SQL
/// посреди работы сервер сразу объяснил, что делать.
/// </summary>
public static class SchemaGuard
{
    // Поля, добавленные в S17 и S18: без них карты, коды подтверждения, повторные запросы
    // и счета банка работать не будут
    private static readonly (string Table, string Column)[] RequiredColumns =
    [
        ("Cards", "CvvHash"),
        ("OtpCodes", "Target"),
        ("Transactions", "RequestKey"),
        ("BankAccounts", "Balance"),
        ("Transactions", "FromBankAccountId"),
        ("Transactions", "ToBankAccountId")
    ];

    /// <summary>Возвращает список отсутствующих полей вида «Таблица.Поле»; пустой список — схема актуальна.</summary>
    public static async Task<List<string>> FindMissingAsync(BankDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);

        var missing = new List<string>();
        var connection = db.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened)
        {
            await connection.OpenAsync();
        }

        try
        {
            foreach (var (table, column) in RequiredColumns)
            {
                await using var command = connection.CreateCommand();
                command.CommandText =
                    "SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS "
                    + "WHERE TABLE_NAME = @table AND COLUMN_NAME = @column";

                var tableParameter = command.CreateParameter();
                tableParameter.ParameterName = "@table";
                tableParameter.Value = table;
                command.Parameters.Add(tableParameter);

                var columnParameter = command.CreateParameter();
                columnParameter.ParameterName = "@column";
                columnParameter.Value = column;
                command.Parameters.Add(columnParameter);

                var result = await command.ExecuteScalarAsync();
                if (Convert.ToInt32(result) == 0)
                {
                    missing.Add($"{table}.{column}");
                }
            }
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync();
            }
        }

        return missing;
    }
}
