using System.Text;
using BankHub.Server.Config;
using BankHub.Server.Data;
using BankHub.Server.Logging;
using BankHub.Server.Net;
using BankHub.Server.Services;
using Microsoft.EntityFrameworkCore;

Console.OutputEncoding = Encoding.UTF8;
var recreateDb = args.Contains("--recreate-db", StringComparer.OrdinalIgnoreCase);

Log.Info("=== BankServiceHub: сетевая система управления онлайн-сервисами банка ===");
Log.Info("Сервер, .NET 10, TCP, собственный протокол (кадры JSON)");

ServerSettings settings;
try
{
    settings = ServerSettings.Load(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
}
catch (Exception ex)
{
    Log.Error("Не удалось загрузить appsettings.json", ex);
    return 1;
}

var dbOptions = new DbContextOptionsBuilder<BankDbContext>()
    .UseSqlServer(settings.Database.ConnectionString)
    .Options;

try
{
    await using var db = new BankDbContext(dbOptions);
    if (recreateDb)
    {
        Log.Warn("Ключ --recreate-db: база данных будет удалена и создана заново");
        await db.Database.EnsureDeletedAsync();
    }

    await db.Database.EnsureCreatedAsync();

    // База могла остаться от прежней версии: миграций нет, поэтому сверяем поля, добавленные в S17 и S18
    var outdated = await SchemaGuard.FindMissingAsync(db);
    if (outdated.Count > 0)
    {
        Log.Error($"Схема базы данных устарела: нет полей {string.Join(", ", outdated)}. "
                  + "Запустите сервер с ключом --recreate-db: база будет пересоздана и заполнена демо-данными.");
        return 1;
    }

    await DbSeeder.SeedAsync(db);
    Log.Info("База данных готова");
}
catch (Exception ex)
{
    Log.Error("Не удалось подготовить базу данных. Проверьте SQL Server/LocalDB и строку подключения", ex);
    return 1;
}

ServerServices services;
TcpServer server;
BillingScheduler billingScheduler;
AutoPaymentScheduler autoPaymentScheduler;
try
{
    var stats = new ServerStats();
    var audit = new AuditService(dbOptions);
    var sessions = new SessionManager(audit);
    var notifications = new NotificationService(dbOptions, sessions);
    services = new ServerServices
    {
        Settings = settings,
        Sessions = sessions,
        Audit = audit,
        Notifications = notifications,
        Stats = stats,
        DbOptions = dbOptions
    };

    var dispatcher = new Dispatcher(services);
    dispatcher.RegisterAll(typeof(Dispatcher).Assembly);
    server = new TcpServer(services, dispatcher);
    billingScheduler = new BillingScheduler(services);
    autoPaymentScheduler = new AutoPaymentScheduler(services);
}
catch (Exception ex)
{
    Log.Error("Не удалось инициализировать сервер", ex);
    return 1;
}

var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    Log.Info("Получен Ctrl+C: остановка сервера");
    cts.Cancel();
};

Log.Info("Команды консоли: help, sessions, kick <login>, stats, charge [force], autopay [force], stop");
var serverConsole = new ServerConsole(services, () => cts.Cancel());
var consoleTask = serverConsole.RunAsync(cts.Token);
var billingTask = billingScheduler.RunAsync(cts.Token);
var autoPayTask = autoPaymentScheduler.RunAsync(cts.Token);

var exitCode = 0;
try
{
    await server.RunAsync(cts.Token);
}
catch (Exception ex)
{
    Log.Error("Сервер остановлен из-за ошибки", ex);
    exitCode = 1;
    cts.Cancel();
}

await server.StopAsync();
cts.Cancel();
await Task.WhenAny(Task.WhenAll(billingTask, autoPayTask), Task.Delay(TimeSpan.FromSeconds(2)));
await Task.WhenAny(consoleTask, Task.Delay(TimeSpan.FromSeconds(1)));
Log.Info("Сервер остановлен");
return exitCode;
