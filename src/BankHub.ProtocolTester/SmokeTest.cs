using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>Smoke-тест: четыре соединения (ivanov, operator, admin, временный клиент), все действия протокола и проверки доступа.</summary>
internal static class SmokeTest
{
    /// <summary>Выполняет сценарий и печатает таблицы; возвращает true, если всё прошло.</summary>
    public static async Task<bool> RunAsync(string host, int port)
    {
        Console.WriteLine($"=== SMOKE === сервер {host}:{port}");
        using var ivanov = new SmokeClient("ivanov");
        using var operatorClient = new SmokeClient("operator");
        using var admin = new SmokeClient("admin");
        using var temp = new SmokeClient("temp");
        try
        {
            foreach (var client in new[] { ivanov, operatorClient, admin, temp })
            {
                await client.ConnectAsync(host, port);
            }
        }
        catch (ApiException ex)
        {
            Console.WriteLine($"Не удалось подключиться: {ex.Message}");
            return false;
        }

        Console.WriteLine("Соединений открыто: 4 (ivanov, operator, admin, временный клиент)");
        var report = new SmokeReport();
        var steps = new SmokeSteps(report, ivanov, operatorClient, admin, temp);
        await steps.RunAsync();
        return report.PrintSummary();
    }
}
