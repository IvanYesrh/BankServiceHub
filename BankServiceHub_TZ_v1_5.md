# Техническое задание: сетевая программная система управления онлайн-сервисами банка («BankServiceHub»)

Версия 1.5 · 27.11.2026 · Платформа: .NET 10 (LTS), C# 14, Visual Studio 2026 · Курсовой проект по дисциплине «Программирование сетевых приложений»

**Статус: утверждено заказчиком. Генерация кода начинается только по явной команде заказчика (подэтап S0, раздел 16). Платформа — .NET 10 (решение заказчика).**

## 0. Правила для исполнителя (нейросети)

1. Это ТЗ — единственный источник истины. Всё, что в нём не описано, делается по принципу минимального усложнения, а принятое решение записывается в STATE.md (раздел «Решения и отклонения»).

2. Работа ведётся порциями: **ровно один подэтап из раздела 16 за одно сообщение**. Перед началом исполнитель читает ТЗ, STATE.md, «Индекс публичного API», раздел «Накопленный опыт» и эталонные файлы (раздел «Эталоны» в STATE.md). Первая строка ответа: номер подэтапа и список файлов, которые будут выданы.

3. Файлы выдаются целиком: путь + полное содержимое. Запрещены `...`, «остальное аналогично», TODO, заглушки, псевдокод. Если ответ не помещается, исполнитель останавливается на границе файла (файл никогда не обрывается), пишет «Продолжение: файлы …» и обновляет STATE.md по фактически выданному.

4. Имена классов, методов, действий протокола, полей DTO, кодов ошибок, ключей ресурсов, цветов — строго как в ТЗ, с учётом регистра.

5. Код обязан компилироваться: приводятся все `using` (кроме подключаемых через ImplicitUsings), file-scoped `namespace`, содержимое `.csproj`. Пространства имён: `BankHub.Shared.*`, `BankHub.Server.*`, `BankHub.Client.*`, `BankHub.ProtocolTester` (подпространство = папка).

6. Платформа: `net10.0` / `net10.0-windows`, C# 14. Запрещены: preview-API, возможности C# 15 и .NET 11, любые NuGet-пакеты сверх перечисленных в разделе 2.

7. Ранее выданные файлы не переписываются. Если правка неизбежна, причина записывается в STATE.md, а файл выдаётся целиком.

8. Весь интерфейс и сообщения пользователю — на русском. Комментарии в коде — краткие, на русском. Для публичных классов и их публичных методов — XML-doc `<summary>` (используется в документации, раздел 14).

9. Сигнатуры внутренних API берутся из **раздела 9** (контракт). Стиль кода — **раздел 11**. Эталонные файлы (раздел «Эталоны» в STATE.md) копируются по структуре.

10. После каждого подэтапа исполнитель выдаёт обновлённый STATE.md целиком (включая индекс публичного API) и чек-лист: «сделано / осталось / что проверить человеку».

11. Исполнитель не придумывает новых функций, экранов, действий, пакетов и настроек. Если кажется, что нужно, — записывает в STATE.md («Предложения») и не реализует.

12. При противоречии мест ТЗ приоритет: раздел 9 (контракт) > разделы 7–8 (протокол и правила) > остальные. Противоречие записывается в STATE.md.

13. Накопленный опыт. Каждая ошибка компиляции или запуска, исправленная по сообщению человека, и каждый найденный обходной путь (особенности API .NET 10 / EF Core 10 / WPF, неочевидные ограничения) записываются в STATE.md → «Накопленный опыт» в момент исправления: симптом (текст ошибки, кратко), причина, исправление, файлы. Перед написанием кода исполнитель сверяется с этим разделом и не повторяет уже зафиксированные ошибки. Записи не удаляются; дубликаты не создаются.

### 0.1 Приоритеты (на случай нехватки лимитов бесплатных тарифов)

| Приоритет | Состав | Смысл |
| --- | --- | --- |
| **P0** | Каркас, Shared, весь сервер (все 40 действий), ProtocolTester; клиент: вход, регистрация, оболочка, по каждой роли основные экраны (клиент: Главная, Счета и операции, Перевод, Сервисы, Мои заявки, Профиль; оператор: Заявки, Клиенты; администратор: Пользователи, Журнал аудита) | Цельный работающий продукт с тремя ролями и сценарием демонстрации |
| **P1** | Клиент: Уведомления, Операции, Каталог сервисов (админ), Обзор (админ), экспорт CSV выписки | Полнота функций ролей |
| **P2** | Клиент: Отчёты; документы раздела 14 (диаграммы, описания) — в любом случае после P0 | Дополнения |

Подэтапы раздела 16 упорядочены так, что после каждого P0-подэтапа решение собирается и запускается. Если лимиты кончаются, проект останавливается на границе приоритета и остаётся цельным.

### 0.2 Что делает человек (не нейросеть)

| Когда | Действие |
| --- | --- |
| Перед S0 | Установить Visual Studio 2026 с нагрузками «Разработка классических приложений .NET» и «Хранение и обработка данных» (LocalDB). Проверить `dotnet --list-sdks`: нужен 10.0.x (на машине заказчика установлены 9.0.308, 9.0.321, 10.0.404, 11.0.100; `global.json` выбирает 10.0.404, SDK 11 для проекта не используется). После S0 в папке решения `dotnet --version` должен вывести 10.0.x |
| После каждого подэтапа | Положить выданные файлы по путям, собрать решение (Ctrl+Shift+B), при ошибках вставить полный текст ошибок в чат той же нейросети (нейросеть исправляет файлы и вносит запись в STATE.md → «Накопленный опыт», правило 13), затем обновить STATE.md в репозитории из последнего ответа нейросети |
| После S3c, S3d, S6c | Запустить сервер и ProtocolTester, проверить вывод. Перед S3c команда `sqllocaldb info` должна вернуть `MSSQLLocalDB`. Если схема БД изменилась после первого запуска сервера — запустить его с ключом `--recreate-db` (п. 8.8) |
| При проверке сети | Разрешить порт 5050 в брандмауэре; для демонстрации установить Wireshark (с Npcap) и при желании подготовить второй компьютер — сценарий в п. 15.1 |
| На этапе тестирования | Прогнать тест-кейсы (раздел 13), сделать скриншоты окон и сообщений об ошибках |
| При передаче другой нейросети | Выполнить шаблон передачи (раздел 16.2), приложить разделы ТЗ по таблице 16.1.1 и проверить пересказ |
| Для документации (раздел 14) | Отрисовать PlantUML (plantuml.com или расширение VS Code), ER в нотации Чена — вручную в draw.io |

## 1. Общие сведения

**Тема:** «Сетевая программная система управления онлайн-сервисами банка».

**Цель:** разработка клиент-серверной системы на сокетах TCP, автоматизирующей подключение клиентов к онлайн-сервисам банка, обработку заявок, ведение счетов и симулированных переводов, аудит и отчётность с разграничением ролей.

**Объект исследования:** онлайн-сервисы дистанционного банковского обслуживания (ДБО) и процессы их предоставления.

**Предмет исследования:** способы организации сетевого взаимодействия клиентов и сотрудников банка с сервером при управлении онлайн-сервисами (протокол обмена, асинхронная многоклиентская обработка, ролевой доступ).

**Актуальность (для введения):** ДБО стало основным каналом обслуживания; коммерческие решения дороги и избыточны, а учебная система должна показать полный цикл сетевого взаимодействия: соединение, аутентификация, запросы и ответы, серверные уведомления, конкурентная обработка и аудит.

**Задачи:** 1. Описание и анализ предметной области, обзор аналогов (интернет-банки Беларуси). 2. Моделирование и проектирование системы (диаграммы, протокол, БД в три этапа, интерфейсы). 3. Разработка и отладка серверного и клиентского приложений, тестирование. 4. Экономическое обоснование.

**Входит в объём:** TCP-сервер с собственным протоколом; WPF-клиент; 3 роли; 9 таблиц БД; заявки; симулированные переводы и пополнение; уведомления (в том числе серверные push); аудит; отчёты; консоль сервера; консольная утилита ProtocolTester.

**Не входит в объём (не реализовывать):** реальные платёжные шлюзы; 2FA; refresh-токены; восстановление пароля по почте; email/SMS; автоплатежи (в каталоге это лишь справочная запись); шаблоны платежей; конвертация валют; экспорт в PDF/Excel (только CSV выписки); графики и диаграммы в интерфейсе (только плитки и таблицы); резервное копирование; TLS; веб-клиент; миграции EF (используется EnsureCreated); автоматические unit-тесты; внедрение зависимостей (DI-контейнеры).

## 2. Технологии и состав решения

| Компонент | Выбор |
| --- | --- |
| Платформа | .NET 10 SDK (LTS), C# 14, Nullable и ImplicitUsings включены |
| IDE | Visual Studio 2026 |
| Сервер | консольное приложение `net10.0`, System.Net.Sockets (TcpListener/TcpClient), async/await |
| Клиент | WPF, `net10.0-windows`, MVVM без сторонних библиотек (собственные ViewModelBase, RelayCommand, AsyncRelayCommand) |
| Общая библиотека | `net10.0` (DTO, протокол, валидаторы, константы) |
| ProtocolTester | консольное приложение `net10.0`, ссылается только на Shared |
| БД | Microsoft SQL Server (LocalDB или Express) |
| ORM | Entity Framework Core 10, Code First, `Database.EnsureCreated()` + сидер |
| Сериализация | System.Text.Json (camelCase, перечисления строками, даты ISO 8601 UTC, null не пишется) |
| Хеширование паролей | PBKDF2-HMAC-SHA256 (`Rfc2898DeriveBytes.Pbkdf2`, 100 000 итераций, соль 16 байт, хеш 32 байта) |
| Инструменты | Visual Studio 2026, draw.io / PlantUML для диаграмм |

**Разрешённые NuGet-пакеты:** только в серверном проекте `Microsoft.EntityFrameworkCore.SqlServer` версии `10.0.*`. Больше никаких. Если Visual Studio предлагает обновить пакет до 11.x — отказаться. Конфигурация читается через System.Text.Json.

**Структура решения** `BankServiceHub.slnx` (формат по умолчанию для .NET 10 SDK; допускается классический `.sln`):

```
BankServiceHub/
  BankServiceHub.slnx
  global.json  Directory.Build.props  .editorconfig  .gitignore
  STATE.md  README.md
  docs/                      (раздел 14)
  src/
    BankHub.Shared/   (net10.0)
      Enums.cs  Constants.cs
      Protocol/{Frame.cs, FrameCodec.cs, Serializer.cs, ActionNames.cs, EventNames.cs, ErrorCodes.cs, AuditActions.cs, ApiException.cs}
      Dto/{Common.cs, Auth.cs, Accounts.cs, Services.cs, Applications.cs, Clients.cs, Notifications.cs, Reports.cs, Users.cs, Audit.cs}
      Validation/Validators.cs
    BankHub.Server/   (net10.0)
      Program.cs  appsettings.json
      Config/ServerSettings.cs
      Data/{BankDbContext.cs, DbSeeder.cs, Entities/*.cs}
      Net/{TcpServer.cs, ClientConnection.cs, SessionManager.cs, Session.cs, Dispatcher.cs, RequestContext.cs, IHandlerGroup.cs, ServerServices.cs, ServerStats.cs}
      Services/{PasswordHasher.cs, AuditService.cs, NotificationService.cs, AccountNumberGenerator.cs, TransferService.cs}
      Handlers/{SystemHandlers.cs, AuthHandlers.cs, ProfileHandlers.cs, AccountHandlers.cs, TransferHandlers.cs, ServiceHandlers.cs, ApplicationHandlers.cs, ClientHandlers.cs, OperationHandlers.cs, NotificationHandlers.cs, ReportHandlers.cs, UserHandlers.cs, AuditHandlers.cs}
      Logging/{Log.cs, ServerConsole.cs}
    BankHub.Client/   (net10.0-windows)
      App.xaml(.cs)  client.settings.json
      Infrastructure/{ViewModelBase.cs, RelayCommand.cs, AsyncRelayCommand.cs, PageViewModel.cs, DialogViewModel.cs, PagerViewModel.cs, Converters.cs, DialogService.cs, DialogWindow.xaml(.cs), ToastService.cs, FileDialogService.cs, AppState.cs, Hint.cs}
      Network/{NetworkClient.cs, ApiClient.cs}
      Resources/{Colors.xaml, Icons.xaml, Typography.xaml, Buttons.xaml, Inputs.xaml, DataGrid.xaml, Templates.xaml}
      Views/{Auth, Controls, Pages, Dialogs}/*     ViewModels/{Auth, Pages, Dialogs}/*
      MainWindow.xaml(.cs)  ShellViewModel.cs  MenuItemViewModel.cs  MenuCatalog.cs
    BankHub.ProtocolTester/   (net10.0)
      Program.cs
```

`BankHub.Server`, `BankHub.Client` и `BankHub.ProtocolTester` ссылаются на `BankHub.Shared`. Клиент не ссылается на сервер и EF. `ApiException` находится в `BankHub.Shared.Protocol` (общий для сервера и клиента).

**global.json:**

```json
{ "sdk": { "version": "10.0.100", "rollForward": "latestFeature" } }
```

**Directory.Build.props** (общие свойства; `TargetFramework` задаётся в каждом `.csproj`):

```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>14</LangVersion>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
    <Deterministic>true</Deterministic>
  </PropertyGroup>
</Project>
```

**Клиентский `.csproj`:** `OutputType=WinExe`, `TargetFramework=net10.0-windows`, `UseWPF=true`; `client.settings.json` копируется в выходную папку (`CopyToOutputDirectory=PreserveNewest`). **Серверный `.csproj`:** `OutputType=Exe`, `appsettings.json` копируется так же.

**.editorconfig** (минимальный, выдаётся на S0):

```
root = true
[*.cs]
indent_style = space
indent_size = 4
end_of_line = crlf
charset = utf-8-bom
csharp_style_namespace_declarations = file_scoped:warning
csharp_prefer_braces = true:warning
dotnet_naming_rule.private_fields_underscore.symbols = private_fields
dotnet_naming_rule.private_fields_underscore.style = underscore_camel
dotnet_naming_rule.private_fields_underscore.severity = warning
dotnet_naming_symbols.private_fields.applicable_kinds = field
dotnet_naming_symbols.private_fields.applicable_accessibilities = private
dotnet_naming_style.underscore_camel.required_prefix = _
dotnet_naming_style.underscore_camel.capitalization = camel_case
[*.{xaml,csproj,props,json,md}]
indent_style = space
indent_size = 2
```
## 3. Сетевая архитектура

```
[WPF-клиент] ⇄ TCP :5050 (кадры JSON) ⇄ [Сервер: TcpServer → ClientConnection → Dispatcher → Handlers → Services → EF Core] ⇄ [SQL Server]
```

**3.1 Транспорт.** TCP: гарантированная доставка и порядок, необходимые для финансовых операций. UDP не используется (потери и дубли недопустимы). Порт по умолчанию 5050, настраивается.

**3.2 Модель ввода-вывода.** Асинхронная неблокирующая (`AcceptTcpClientAsync`, `NetworkStream.ReadAsync/WriteAsync`, IOCP внутри .NET); одно соединение обслуживается одной Task из пула потоков. Обоснование: не занимает поток на каждого клиента, масштабируется лучше модели «поток на соединение».

**3.2.1 Параметры сокета.** Для каждого принятого и каждого клиентского сокета: `NoDelay = true` (кадры маленькие, задержка важнее объединения пакетов), `SocketOptionName.KeepAlive = true`. Кадр (4 байта длины + тело) записывается одним вызовом `WriteAsync` из общего буфера. Если `Server.Host` равен `"::"`, сервер слушает `IPAddress.IPv6Any` с `DualMode = true` (IPv4 и IPv6 одновременно); по умолчанию `"0.0.0.0"`. Клиент подключается через `TcpClient.ConnectAsync(host, port)`, то есть принимает и IP-адрес, и DNS-имя.

**3.3 Фрейминг.** Каждое сообщение: 4 байта длины тела (big-endian, uint), затем тело — JSON UTF-8. Максимум `Constants.MaxFrameBytes` = 4 194 304 байт; больше — соединение закрывается. Чтение — циклом `ReadExactAsync` до получения ровно N байт. Реализуется в `FrameCodec` (`WriteFrameAsync(Stream, Frame, ct)`, `ReadFrameAsync(Stream, ct)` → null при корректном закрытии); точные сигнатуры — п. 9.0.

**3.3.1 Единый класс `Frame`** (имена свойств C# — PascalCase; в JSON — как в колонке «Поле», задаются `[JsonPropertyName]`; свойство `Event` в C# соответствует JSON-полю `event`):

| Поле | Тип | Назначение |
| --- | --- | --- |
| type | string | "req", "res", "push" |
| id | string? | идентификатор запроса (GUID); в ответе тот же |
| action | string? | имя действия (только req) |
| event | string? | имя события (только push) |
| token | string? | токен сессии (только req, кроме auth.login, auth.register, sys.ping) |
| ok | bool? | успех (только res) |
| errorCode | string? | код ошибки (только res при ok=false) |
| message | string? | сообщение об ошибке на русском |
| payload | JsonElement? | данные: параметры запроса / результат / данные события |

**3.4 Жизненный цикл соединения (сервер).**

1. `TcpServer` слушает Host:Port. При превышении MaxConnections новое соединение закрывается сразу, пишется WARN.
2. На каждое подключение создаётся `ClientConnection` (хранит TcpClient, поток, адрес клиента, `Session?`, время последнего приёма, `SemaphoreSlim` для записи).
3. Цикл: прочитать кадр → если type != "req", игнорировать → `Dispatcher.HandleAsync` → записать ответ. Запросы одного соединения обрабатываются последовательно, запросы разных соединений — параллельно.
4. Таймаут чтения ReadTimeoutSeconds (90 с): нет данных — соединение закрывается (клиент шлёт sys.ping каждые 30 с).
5. Исключение в обработчике: `ApiException` → ответ ok=false с её кодом; любое другое → лог ERROR со стеком и ответ INTERNAL_ERROR («Внутренняя ошибка сервера»). Сервер не падает.
6. При закрытии соединения сессия удаляется, в аудит пишется DISCONNECT (для авторизованных сессий).
7. Запись в сокет (ответы и push из других задач) защищена `SemaphoreSlim` соединения.
8. Счётчики `ServerStats` (потокобезопасные, `Interlocked`): всего соединений, текущих соединений, запросов, ошибок, байт принято/отправлено, время старта.

**3.5 Сессии.** После auth.login создаётся `Session` (поля — раздел 9.1) в `SessionManager` (`ConcurrentDictionary`). Правила:

- токен (`Guid.NewGuid().ToString("N")`) привязан к соединению; запрос с токеном другого соединения или неизвестным → UNAUTHORIZED;
- один пользователь — одна сессия: новый вход закрывает прежнюю, ей уходит push session.terminated с причиной «Выполнен вход с другого устройства»;
- простой более IdleSessionMinutes (15): фоновая задача раз в 30 с удаляет сессию и шлёт push session.terminated («Сессия завершена из-за неактивности»), аудит SESSION_TIMEOUT; sys.ping активность не обновляет;
- блокировка пользователя немедленно завершает его сессию (push, «Ваша учётная запись заблокирована»).

**3.6 Конкурентность и целостность.**

- Контекст `BankDbContext` создаётся на каждый запрос (`ServerServices.NewDb()` в `using`); общего контекста нет.
- Account имеет RowVersion. Перевод и пополнение выполняются в явной транзакции БД; при `DbUpdateConcurrencyException` операция повторяется до 3 раз с новым контекстом, затем ответ CONFLICT («Операция не выполнена из-за одновременного изменения счёта, повторите»).
- Решения по заявкам: статус проверяется внутри транзакции БД.
- Границы «суток» (суточный лимит) — по локальному времени сервера: с `DateTime.Today.ToUniversalTime()`; все даты в БД и протоколе — UTC.

**3.7 Безопасность (в рамках курсового).** Пароль передаётся по TCP открытым текстом (TLS вне объёма; возможное направление развития) и сразу хешируется на сервере; в БД хранится `v1.<iterations>.<saltBase64>.<hashBase64>`; сравнение — `CryptographicOperations.FixedTimeEquals`. Число итераций PBKDF2 (100 000) ниже современной рекомендации OWASP — осознанный компромисс для учебного проекта. Доступ ограничен проверкой роли в Dispatcher и проверкой владения данными в обработчике (клиент видит только свои счета, заявки, уведомления). SQL-инъекции исключены использованием EF Core. Пароли и токены в логи не пишутся.

**3.8 Конфигурация сервера (`appsettings.json`, читается System.Text.Json, копируется в выходную папку):**

```json
{
  "Server": { "Host": "0.0.0.0", "Port": 5050, "MaxConnections": 200, "IdleSessionMinutes": 15, "ReadTimeoutSeconds": 90 },
  "Database": { "ConnectionString": "Server=(localdb)\\MSSQLLocalDB;Database=BankServiceHub;Trusted_Connection=True;TrustServerCertificate=True" },
  "Security": { "MaxFailedAttempts": 3, "LockMinutes": 5 },
  "Limits": { "DefaultDailyLimitByn": 5000, "DefaultDailyLimitForeign": 2000, "MaxAccountsPerClient": 5 }
}
```

Предельная сумма операции (`MaxTransferAmount` = 100 000) не настраивается: это константа `Constants.MaxTransferAmount` в Shared (её используют и сервер, и клиентская валидация).

**3.9 Конфигурация клиента (`client.settings.json`):** `{ "Host": "127.0.0.1", "Port": 5050 }`. На экране входа адрес (IP или DNS-имя) и порт можно изменить и сохранить.

## 4. Роли пользователей и их функции

| Роль | Функции в системе |
| --- | --- |
| **Customer (Клиент)** | Регистрация; вход/выход; смена пароля; редактирование контактов; просмотр счетов и баланса; история операций с фильтрами и экспортом CSV; перевод между своими счетами и другому клиенту банка; каталог сервисов, «Мои сервисы», отключение сервиса; заявки на подключение сервиса и открытие счёта; уведомления (в том числе push в реальном времени) |
| **Operator (Оператор)** | Очередь заявок (фильтр, взять в работу, одобрить/отклонить с комментарием); поиск клиентов и карточка клиента; блокировка/разблокировка клиента; пополнение счёта (демо); изменение суточного лимита; журнал всех операций; отчёты по заявкам и операциям |
| **Administrator (Администратор)** | Управление пользователями (создание сотрудников, роль, блокировка, сброс пароля); CRUD каталога сервисов; просмотр и фильтрация журнала аудита; сводная статистика (в том числе число онлайн-сессий) |

Каждый пользователь имеет: уникальный логин, хеш пароля, роль, статус (Active/Blocked), дату регистрации, дату последнего входа. Клиент дополнительно связан с профилем Client (1:1).

### 4.1 Варианты использования (Use Case)

Идентификаторы фиксированы и используются в диаграммах, трассировочной матрице и тест-кейсах. «Общее» — для всех ролей.

| ID | Роль | Вариант использования | Действия / события протокола | Экран |
| --- | --- | --- | --- | --- |
| ВИ-1 | Аноним | Регистрация | auth.register | RegisterView |
| ВИ-2 | Общее | Вход в систему | auth.login | LoginWindow |
| ВИ-3 | Общее | Выход из системы | auth.logout | MainWindow |
| ВИ-4 | Общее | Смена пароля | auth.changePassword | Профиль |
| ВИ-5 | Клиент | Просмотр и редактирование контактов | profile.get, profile.update | Профиль |
| ВИ-6 | Клиент | Просмотр счетов и баланса | accounts.my | Главная, Счета и операции |
| ВИ-7 | Клиент | История операций с фильтрами | accounts.transactions | Счета и операции |
| ВИ-8 | Клиент | Экспорт выписки в CSV | accounts.statement | Счета и операции |
| ВИ-9 | Клиент | Перевод между своими счетами | transfers.execute | Перевод |
| ВИ-10 | Клиент | Перевод другому клиенту | transfers.execute | Перевод |
| ВИ-11 | Клиент | Просмотр каталога сервисов | services.list | Сервисы |
| ВИ-12 | Клиент | Просмотр подключённых сервисов | services.my | Сервисы |
| ВИ-13 | Клиент | Отключение сервиса | services.disconnect | Сервисы |
| ВИ-14 | Клиент | Заявка на подключение сервиса | applications.create | Сервисы |
| ВИ-15 | Клиент | Заявка на открытие счёта | applications.create | Мои заявки |
| ВИ-16 | Клиент | Просмотр своих заявок | applications.my, applications.get | Мои заявки |
| ВИ-17 | Клиент | Просмотр и прочтение уведомлений | notifications.list, notifications.unreadCount, notifications.markRead, notifications.markAllRead | Уведомления |
| ВИ-18 | Клиент | Получение серверных push-событий | balance.changed, notification.new, application.changed | все страницы клиента |
| ВИ-19 | Оператор | Просмотр очереди заявок | applications.queue, applications.get | Заявки |
| ВИ-20 | Оператор | Взять заявку в работу | applications.takeInReview | Заявки |
| ВИ-21 | Оператор | Одобрить или отклонить заявку | applications.decide | Заявки |
| ВИ-22 | Оператор | Поиск клиентов | clients.search | Клиенты |
| ВИ-23 | Оператор | Просмотр карточки клиента | clients.get | Клиенты |
| ВИ-24 | Оператор | Блокировка и разблокировка клиента | clients.setBlocked | Клиенты |
| ВИ-25 | Оператор | Пополнение счёта клиента | accounts.deposit | Клиенты |
| ВИ-26 | Оператор | Изменение суточного лимита | accounts.setLimit | Клиенты |
| ВИ-27 | Оператор | Журнал операций | operations.list | Операции |
| ВИ-28 | Оператор | Отчёт по заявкам | reports.applications | Отчёты |
| ВИ-29 | Оператор | Отчёт по операциям | reports.operations | Отчёты |
| ВИ-30 | Оператор | Получение push о новых заявках | application.created | Заявки |
| ВИ-31 | Админ | Просмотр списка пользователей | users.list | Пользователи |
| ВИ-32 | Админ | Создание сотрудника | users.create | Пользователи |
| ВИ-33 | Админ | Изменение сотрудника | users.update | Пользователи |
| ВИ-34 | Админ | Блокировка и разблокировка пользователя | users.setBlocked | Пользователи |
| ВИ-35 | Админ | Сброс пароля | users.resetPassword | Пользователи |
| ВИ-36 | Админ | Управление каталогом сервисов | services.list, services.save | Каталог сервисов |
| ВИ-37 | Админ | Просмотр журнала аудита | audit.list | Журнал аудита |
| ВИ-38 | Админ | Сводная статистика | reports.adminStats | Обзор |
| ВИ-39 | Общее | Принудительное завершение сессии сервером | session.terminated | все окна |

## 5. База данных

СУБД SQL Server, БД BankServiceHub. Все PK — `int IDENTITY` (кроме AuditLogs.Id — `bigint`), то есть простые искусственные ключи. Даты — UTC (`datetime2`), кроме BirthDate (`date`). Деньги — `decimal(18,2)`. Перечисления хранятся как `int` (значения в разделе 6.1). Все внешние ключи `OnDelete(DeleteBehavior.Restrict)`, кроме AuditLogs.UserId (SetNull). Физическое удаление в приложении не используется (только блокировка/деактивация). При чтении из БД даты получают Kind=Utc (ValueConverter в BankDbContext). Миграций нет: `EnsureCreated` не изменяет уже существующую БД, поэтому после любого изменения схемы (сущности, индексы, ограничения) сервер запускается с ключом `--recreate-db` (п. 8.8).

**Классы сущностей** (пространство имён `BankHub.Server.Data.Entities`) и наборы `DbSet`: `User` → Users, `Client` → Clients, `Service` → Services, `ClientService` → ClientServices, `Account` → Accounts, `Application` → Applications, `BankTransaction` → Transactions, `Notification` → Notifications, `AuditLog` → AuditLogs. Свойства сущностей называются так же, как столбцы ниже.

**Нормализация.** Схема в 3НФ с обоснованной денормализацией: `Transactions.Currency` (дублирует валюту счёта для истории), `Transactions.FromBalanceAfter/ToBalanceAfter` (снимок остатка), `AuditLogs.Login` (снимок логина на момент события). Итоговая характеристика схемы: «3НФ с обоснованной денормализацией».

**Связи:** Users 1:1 Clients; Clients 1:N Accounts; Clients 1:N Applications; Clients M:N Services через ClientServices; Services 1:N Applications; Users 1:N Notifications; Users 1:N Applications (оператор); Accounts 1:N Transactions (дважды: From/To); Users 1:N Transactions (инициатор); Users 1:N AuditLogs.

**Альтернативные ключи (уникальные):** Users.Login, Clients.UserId, Clients.Passport, Clients.Phone, Accounts.Number, Services.Name.

**Users:** Id PK; Login nvarchar(20) NOT NULL UNIQUE; PasswordHash nvarchar(200) NOT NULL; Role int NOT NULL; Status int NOT NULL (default 1); FullName nvarchar(100) NOT NULL; FailedAttempts int NOT NULL default 0; LockedUntil datetime2 NULL; CreatedAt datetime2 NOT NULL; LastLoginAt datetime2 NULL.

**Clients:** Id PK; UserId int NOT NULL FK→Users UNIQUE; Passport nvarchar(9) NOT NULL UNIQUE; BirthDate date NOT NULL; Phone nvarchar(13) NOT NULL UNIQUE; Email nvarchar(100) NOT NULL; Address nvarchar(200) NULL; CreatedAt datetime2 NOT NULL.

**Services:** Id PK; Name nvarchar(80) NOT NULL UNIQUE; Description nvarchar(500) NOT NULL; Category nvarchar(30) NOT NULL; MonthlyFee decimal(10,2) NOT NULL ≥ 0; Requirements nvarchar(300) NULL; IsActive bit NOT NULL; CreatedAt, UpdatedAt datetime2 NOT NULL.

**ClientServices:** Id PK; ClientId FK→Clients; ServiceId FK→Services; Status int NOT NULL; ConnectedAt datetime2 NOT NULL; DisconnectedAt datetime2 NULL. Уникальный отфильтрованный индекс (ClientId, ServiceId) WHERE [Status] = 1.

**Accounts:** Id PK; ClientId FK→Clients; Number nvarchar(24) NOT NULL UNIQUE; Currency nvarchar(3) NOT NULL (BYN/USD/EUR); Balance decimal(18,2) NOT NULL, CHECK ≥ 0; DailyLimit decimal(18,2) NOT NULL, CHECK > 0; OpenedAt datetime2 NOT NULL; RowVersion rowversion (IsRowVersion()).

**Applications:** Id PK; ClientId FK→Clients; Type int NOT NULL; ServiceId int NULL FK→Services; Currency nvarchar(3) NULL; ClientComment nvarchar(300) NULL; Status int NOT NULL; OperatorId int NULL FK→Users; OperatorComment nvarchar(300) NULL; CreatedAt, UpdatedAt datetime2 NOT NULL; DecidedAt datetime2 NULL. Индекс (Status, CreatedAt).

**Transactions:** Id PK; Type int NOT NULL; FromAccountId int NULL FK→Accounts; ToAccountId int NULL FK→Accounts; Amount decimal(18,2) NOT NULL CHECK > 0; Currency nvarchar(3) NOT NULL; Purpose nvarchar(140) NULL; Status int NOT NULL; RejectReason nvarchar(100) NULL; FromBalanceAfter decimal(18,2) NULL; ToBalanceAfter decimal(18,2) NULL; InitiatedByUserId int NOT NULL FK→Users; CreatedAt datetime2 NOT NULL. Индексы (FromAccountId, CreatedAt), (ToAccountId, CreatedAt). Перевод: заданы оба счёта; пополнение: только ToAccountId.

**Notifications:** Id PK; UserId FK→Users; Type int NOT NULL; Title nvarchar(100) NOT NULL; Message nvarchar(400) NOT NULL; IsRead bit NOT NULL default 0; CreatedAt datetime2 NOT NULL. Индекс (UserId, IsRead).

**AuditLogs:** Id bigint PK; UserId int NULL FK→Users (SetNull); Login nvarchar(20) NULL (снимок); Action nvarchar(40) NOT NULL; Entity nvarchar(30) NULL; EntityId nvarchar(30) NULL; Details nvarchar(500) NULL; Result int NOT NULL; IpAddress nvarchar(45) NOT NULL; CreatedAt datetime2 NOT NULL. Индекс по CreatedAt.

Итого 9 таблиц, около 80 столбцов.

**Номер счёта:** 24 символа: `BY` + 2 случайные цифры + `BSHB` + 16 случайных цифр; уникальность проверяется при генерации (`AccountNumberGenerator`, до 10 попыток).

### 5.1 Требования к проектированию БД (этап 1: инфологическая модель)

1. Хранятся пользователи системы трёх ролей; логин уникален.
2. Для клиента хранится профиль: паспорт, дата рождения, телефон, email, адрес; паспорт и телефон уникальны.
3. У клиента может быть несколько счетов (не более 5) в валютах BYN, USD, EUR.
4. Счёт имеет уникальный 24-символьный номер, баланс (не отрицательный) и суточный лимит (положительный).
5. Каждая операция (перевод, пополнение) фиксируется с суммой, валютой, статусом, назначением и остатками после операции.
6. Отклонённые операции также сохраняются с причиной отказа.
7. Каталог сервисов хранит название, категорию, описание, плату, требования и признак активности.
8. Клиент может подключать и отключать сервисы; история подключений сохраняется; одновременно активным может быть только одно подключение клиента к сервису.
9. Заявки на подключение сервиса или открытие счёта проходят статусы Новая → На рассмотрении → Одобрена/Отклонена и фиксируют оператора и его комментарий.
10. Пользователю адресуются уведомления с признаком прочтения.
11. Все значимые действия записываются в журнал аудита с логином, IP-адресом, результатом и временем.
12. Параллельное изменение счёта обнаруживается (версия строки), физическое удаление данных не используется.

### 5.2 Начальные данные (DbSeeder, выполняется, если таблица Users пуста)

| Логин | Пароль | Роль | ФИО |
| --- | --- | --- | --- |
| admin | Admin123! | Administrator | Администратор Системы |
| operator | Operator123! | Operator | Петрова Анна Сергеевна |
| operator2 | Operator123! | Operator | Кузнецов Алексей Викторович |
| ivanov | Client123! | Customer | Иванов Иван Иванович |
| sidorova | Client123! | Customer | Сидорова Мария Петровна |

Профили: Иванов — паспорт MP1234567, рождение 14.05.1995, +375291234567, ivanov@example.by, «г. Минск, ул. Ленина, 10-25». Сидорова — KH7654321, 02.11.1999, +375339876543, sidorova@example.by, адрес пуст.

Счета: Иванов — BY11BSHB1000000000000001 BYN 2500.00 (лимит 5000), BY12BSHB1000000000000002 USD 300.00 (лимит 2000); Сидорова — BY13BSHB1000000000000003 BYN 1200.50 (лимит 5000).

Услуги каталога (Название | Категория | Плата BYN/мес | Активна): 1. Интернет-банкинг | Основные | 0 | да; 2. Мобильный банкинг | Основные | 0 | да; 3. SMS-информирование | Информирование | 2.50 | да; 4. Электронные выписки | Информирование | 0 | да; 5. Автоплатежи | Платежи | 1.00 | да (только справочная запись); 6. Виртуальная карта | Карты | 3.00 | да; 7. Push-уведомления | Информирование | 0 | да; 8. Премиум-поддержка 24/7 | Поддержка | 10.00 | нет.

Для каждой услуги — описание 1–2 предложения и требования (например, «Наличие действующего счёта»). Категории — фиксированный список `Constants.ServiceCategories`: Основные, Информирование, Платежи, Карты, Поддержка.

Подключено у Иванова: услуги 1 и 2. Заявки: у Сидоровой — New на услугу 3; у Иванова — Approved на услугу 1 (оператор `operator`, комментарий «Одобрено»). Операции (даты — за двое суток до момента запуска сидера, чтобы не попасть в «потрачено сегодня»): пополнение счёта Иванова BYN 500.00 (оператор, ToBalanceAfter 2600.00); перевод Иванов → Сидорова 100.00 BYN «Возврат долга» (FromBalanceAfter 2500.00, ToBalanceAfter 1200.50). По 2 уведомления каждому клиенту (одно прочитано).
## 6. Общая библиотека BankHub.Shared

### 6.1 Перечисления (Enums.cs)

`Role`: Customer=1, Operator=2, Administrator=3. `UserStatus`: Active=1, Blocked=2. `ApplicationType`: ConnectService=1, OpenAccount=2. `ApplicationStatus`: New=1, InReview=2, Approved=3, Rejected=4. `ClientServiceStatus`: Active=1, Disconnected=2. `TransactionType`: Transfer=1, Deposit=2. `TransactionStatus`: Success=1, Rejected=2. `AuditResult`: Success=1, Failure=2. `NotificationType`: ApplicationStatus=1, TransferIn=2, Deposit=3, System=4. По JSON передаются именами.

### 6.2 Константы (Constants.cs, `public static class Constants`)

| Имя | Значение |
| --- | --- |
| `DefaultPort` | 5050 |
| `MaxFrameBytes` | 4_194_304 |
| `MaxTransferAmount` | 100_000m |
| `MaxDailyLimit` | 1_000_000m |
| `DefaultPageSize` | 20 |
| `MaxPageSize` | 200 |
| `StatementMaxRows` | 1000 |
| `StatementMaxDays` | 366 |
| `ReportMaxDays` | 366 |
| `PingIntervalSeconds` | 30 |
| `RequestTimeoutSeconds` | 10 |
| `ConnectTimeoutSeconds` | 5 |
| `Currencies` | `string[] { "BYN", "USD", "EUR" }` |
| `ServiceCategories` | `string[] { "Основные", "Информирование", "Платежи", "Карты", "Поддержка" }` |

### 6.3 DTO (public class, свойства `{ get; set; }`, конструктор без параметров; `?` — nullable; строковые свойства без `?` инициализируются `string.Empty`, списки — пустым `new()`)

**Общие:** `PageRequest { int Page = 1; int PageSize = 20; Normalize() }` — базовый класс всех запросов со списками (`Normalize()` приводит Page ≥ 1, размер страницы к 1…MaxPageSize, иначе DefaultPageSize); `PagedResult<T> { List<T> Items; int Page; int PageSize; int TotalCount }`; `IdRequest { int Id }`; `PingResult { DateTime Time }`.

**Auth/Profile:** `LoginRequest { Login, Password }`; `LoginResult { Token, UserDto User, DateTime? PreviousLoginAt }`; `RegisterRequest { Login, Password, FullName, DateTime BirthDate, Passport, Phone, Email, string? Address }`; `ChangePasswordRequest { OldPassword, NewPassword }`; `UserDto { int Id, Login, Role Role, FullName, UserStatus Status, DateTime CreatedAt, DateTime? LastLoginAt, int? ClientId }`; `ClientDto { int Id, int UserId, FullName, Login, Passport, DateTime BirthDate, Phone, Email, string? Address, DateTime CreatedAt, UserStatus Status }`; `UpdateProfileRequest { Phone, Email, string? Address }`.

**Счета и операции:** `AccountDto { int Id, int ClientId, Number, Currency, decimal Balance, decimal DailyLimit, decimal SpentToday, DateTime OpenedAt }`; `TransactionDto { int Id, TransactionType Type, TransactionStatus Status, decimal Amount, Currency, string? Purpose, string? RejectReason, DateTime CreatedAt, string? FromAccountNumber, string? ToAccountNumber, string? FromClientName, string? ToClientName, string? Direction ("In"|"Out"), decimal? BalanceAfter, string InitiatedBy }`; `TransactionsQuery : PageRequest { int? AccountId, DateTime? From, DateTime? To, TransactionType? Type, TransactionStatus? Status, string? AccountNumber }`; `StatementQuery { int AccountId, DateTime From, DateTime To }` (ответ — `List<TransactionDto>`, не более `StatementMaxRows` строк); `TransferRequest { int FromAccountId, string ToAccountNumber, decimal Amount, string? Purpose }`; `DepositRequest { int AccountId, decimal Amount, string? Note }`; `SetLimitRequest { int AccountId, decimal DailyLimit }`. Имена контрагентов в чужих счетах для клиента маскируются в формат «Фамилия И.О.»; оператор видит полностью. `Direction` и `BalanceAfter` заполняются, только если запрос задан по `AccountId`.

**Услуги:** `ServiceDto { int Id, Name, Description, Category, decimal MonthlyFee, string? Requirements, bool IsActive, DateTime CreatedAt, DateTime UpdatedAt, bool IsConnected, bool HasPendingApplication }` (последние два поля заполняются только для клиента); `ServiceEditRequest { int Id (0 — создание), Name, Description, Category, decimal MonthlyFee, string? Requirements, bool IsActive }`; `ServicesQuery { string? Search, string? Category, bool OnlyActive }`; `ClientServiceDto { int Id, int ServiceId, ServiceName, Category, decimal MonthlyFee, ClientServiceStatus Status, DateTime ConnectedAt, DateTime? DisconnectedAt }`.

**Заявки:** `ApplicationDto { int Id, int ClientId, ClientName, ApplicationType Type, int? ServiceId, string? ServiceName, string? Currency, string? ClientComment, ApplicationStatus Status, int? OperatorId, string? OperatorName, string? OperatorComment, DateTime CreatedAt, DateTime UpdatedAt, DateTime? DecidedAt }`; `CreateApplicationRequest { ApplicationType Type, int? ServiceId, string? Currency, string? Comment }`; `DecideApplicationRequest { int Id, bool Approve, string? Comment }`; `ApplicationsQuery : PageRequest { ApplicationStatus? Status, ApplicationType? Type, string? Search, DateTime? From, DateTime? To }`.

**Клиенты (оператор):** `ClientsQuery : PageRequest { string? Search, UserStatus? Status }`; `ClientListItemDto { int ClientId, FullName, Login, Phone, Passport, UserStatus Status, int AccountsCount, int ServicesCount, DateTime CreatedAt }`; `ClientDetailDto { ClientDto Client, List<AccountDto> Accounts, List<ClientServiceDto> Services }`; `SetBlockedRequest { int Id, bool Blocked, string? Reason }` (Id — ClientId для клиентов, UserId для пользователей).

**Уведомления:** `NotificationDto { int Id, NotificationType Type, Title, Message, bool IsRead, DateTime CreatedAt }`; `NotificationsQuery : PageRequest { bool OnlyUnread }`.

**Отчёты:** `PeriodRequest { DateTime From, DateTime To }`; `NamedCount { Name, int Count }`; `DayValue { DateTime Date, int Count }`; `ApplicationsReportDto { DateTime From, DateTime To, int Total, List<NamedCount> ByStatus, List<NamedCount> ByType, List<DayValue> ByDay }`; `CurrencySum { Currency, int TransfersCount, decimal TransfersSum, int DepositsCount, decimal DepositsSum }`; `OperationsReportDto { DateTime From, DateTime To, int RejectedCount, List<CurrencySum> ByCurrency, List<DayValue> ByDay }`; `AdminStatsDto { List<NamedCount> UsersByRole, int BlockedUsers, int ClientsCount, int ServicesTotal, int ServicesActive, List<NamedCount> ApplicationsByStatus, List<DayValue> OperationsLast7Days, int OnlineSessions }`. В отчётах `Name` — русское название статуса/типа/роли.

**Пользователи/аудит:** `UsersQuery : PageRequest { string? Search, Role? Role, UserStatus? Status }`; `CreateUserRequest { Login, Password, FullName, Role }` (Role только Operator или Administrator); `UpdateUserRequest { int Id, FullName, Role }`; `ResetPasswordRequest { int Id, NewPassword }`; `AuditLogDto { long Id, string? UserLogin, Action, string? Entity, string? EntityId, string? Details, AuditResult Result, IpAddress, DateTime CreatedAt }`; `AuditQuery : PageRequest { DateTime? From, DateTime? To, string? UserLogin, string? Action, AuditResult? Result }`.

**События push:** `SessionTerminatedEvent { Reason }`; `BalanceChangedEvent { int AccountId, decimal Balance }`; `ApplicationChangedEvent { int ApplicationId, ApplicationStatus Status }`; уведомление — `NotificationDto`; новая заявка — `ApplicationDto`.

### 6.4 Валидация (Validators.cs)

`public static class Validators`; методы возвращают `string?` — текст ошибки или `null`. Используются и клиентом, и сервером. Метод → правило → сообщение:

| Метод | Правило | Сообщение |
| --- | --- | --- |
| `Login(string?)` | `^[a-zA-Z0-9_]{4,20}$` | «Логин: 4–20 символов, латиница, цифры, _» |
| `Password(string?)` | ≥ 8 символов, есть буква и цифра, ≤ 64 | «Пароль: минимум 8 символов, буква и цифра» |
| `FullName(string?)` | 5–100 символов, минимум два слова, без цифр | «Введите ФИО полностью» |
| `BirthDate(DateTime)` | возраст ≥ 18 лет, не в будущем | «Регистрация доступна с 18 лет» |
| `Passport(string?)` | `^[A-Z]{2}\d{7}$` | «Паспорт: 2 заглавные латинские буквы и 7 цифр» |
| `Phone(string?)` | `^\+375(25\|29\|33\|44)\d{7}$` | «Телефон в формате +375XXXXXXXXX» |
| `Email(string?)` | `^[^@\s]+@[^@\s]+\.[^@\s]+$`, ≤ 100 | «Некорректный email» |
| `Address(string?)` | ≤ 200 | «Адрес не длиннее 200 символов» |
| `Amount(decimal)` | > 0, максимум 2 знака после запятой, ≤ `Constants.MaxTransferAmount` | «Некорректная сумма» |
| `Purpose(string?)` | ≤ 140 | «Назначение не длиннее 140 символов» |
| `Comment(string?)` | ≤ 300 | «Комментарий не длиннее 300 символов» |
| `Reason(string?)` | ≥ 5 символов после Trim | «Укажите причину (не менее 5 символов)» |
| `ServiceName(string?)` | 3–80 | «Название: 3–80 символов» |
| `ServiceDescription(string?)` | 10–500 | «Описание: 10–500 символов» |
| `MonthlyFee(decimal)` | 0…1000, 2 знака | «Плата: от 0 до 1000» |
| `AccountNumber(string?)` | `^BY\d{2}BSHB\d{16}$` | «Некорректный номер счёта» |
| `Currency(string?)` | входит в `Constants.Currencies` | «Недопустимая валюта» |

В Markdown-таблице символ `\|` в регулярном выражении телефона означает обычную вертикальную черту `|`.

### 6.5 Коды ошибок (ErrorCodes.cs)

BAD_REQUEST (неизвестное действие, битый JSON), VALIDATION (ошибка полей; сообщение содержит текст), UNAUTHORIZED (нет/неверный токен), FORBIDDEN (роль не подходит или чужие данные), NOT_FOUND, CONFLICT, INVALID_CREDENTIALS, ACCOUNT_LOCKED, ACCOUNT_BLOCKED, INSUFFICIENT_FUNDS, LIMIT_EXCEEDED, CURRENCY_MISMATCH, INTERNAL_ERROR, а также клиентские NETWORK_TIMEOUT, NETWORK_ERROR (по сети не передаются).

### 6.6 Именование констант протокола

Имя C#-константы получается из строки так: точки убираются, каждая часть пишется с заглавной буквы.

- `ActionNames`: `sys.ping` → `SysPing`, `accounts.setLimit` → `AccountsSetLimit`, `applications.takeInReview` → `ApplicationsTakeInReview` (значение — исходная строка).
- `EventNames`: `SessionTerminated`, `NotificationNew`, `BalanceChanged`, `ApplicationChanged`, `ApplicationCreated`.
- `ErrorCodes`: `BadRequest = "BAD_REQUEST"`, `Validation`, `Unauthorized`, `Forbidden`, `NotFound`, `Conflict`, `InvalidCredentials`, `AccountLocked`, `AccountBlocked`, `InsufficientFunds`, `LimitExceeded`, `CurrencyMismatch`, `InternalError`, `NetworkTimeout`, `NetworkError`.
- `AuditActions`: `LOGIN_SUCCESS` → `LoginSuccess` и т. д. (подчёркивания убираются, части с заглавной).

## 7. Протокол: каталог действий

Имена действий — константы в `ActionNames.cs`, точно как в таблице. Роли: **A** — аноним (без токена), **C** — Customer, **O** — Operator, **Ad** — Administrator. В успешном ответе ok=true, payload — результат (null, если «—»). Dispatcher проверяет в таком порядке: действие известно (иначе BAD_REQUEST), токен валиден и принадлежит этому соединению (иначе UNAUTHORIZED), роль допустима (иначе FORBIDDEN + аудит ACCESS_DENIED), payload десериализуется (иначе BAD_REQUEST, «Некорректные данные запроса»). Каждый успешно авторизованный запрос, кроме sys.ping, обновляет `Session.LastActivityAt`.

| Действие | Роли | Запрос → Ответ | Правила |
| --- | --- | --- | --- |
| sys.ping | A, C, O, Ad | — → PingResult | не обновляет LastActivityAt |
| auth.login | A | LoginRequest → LoginResult | п. 8.1 |
| auth.register | A | RegisterRequest → UserDto | п. 8.2, сессию не создаёт |
| auth.logout | C, O, Ad | — → — | удаляет сессию, аудит LOGOUT |
| auth.changePassword | C, O, Ad | ChangePasswordRequest → — | старый пароль верен (INVALID_CREDENTIALS), новый валиден и не равен старому (VALIDATION); аудит PASSWORD_CHANGE |
| profile.get | C | — → ClientDto |  |
| profile.update | C | UpdateProfileRequest → ClientDto | телефон занят другим → CONFLICT; аудит PROFILE_UPDATE |
| accounts.my | C | — → List<AccountDto> | SpentToday — сумма успешных исходящих переводов со счёта за текущие сутки |
| accounts.transactions | C | TransactionsQuery → PagedResult<TransactionDto> | AccountId необязателен: если задан — счёт должен быть своим, заполняются Direction и BalanceAfter; если не задан — операции по всем своим счетам (From или To), Direction/BalanceAfter = null (используется на главной); сортировка CreatedAt по убыванию; фильтры From/To (включительно по дням), Type, Status |
| accounts.statement | C | StatementQuery → List<TransactionDto> | счёт свой; период ≤ 366 дней; не более 1000 строк (больше → VALIDATION «Слишком много операций за период, сократите период»); по возрастанию даты |
| transfers.execute | C | TransferRequest → TransactionDto | п. 8.3 |
| accounts.deposit | O | DepositRequest → TransactionDto | п. 8.5 |
| accounts.setLimit | O | SetLimitRequest → AccountDto | 1 ≤ лимит ≤ 1 000 000; аудит LIMIT_CHANGE |
| services.list | C, O, Ad | ServicesQuery → List<ServiceDto> | поиск по названию/описанию; клиенту всегда только активные, с IsConnected и HasPendingApplication; сортировка по категории, затем названию |
| services.my | C | — → List<ClientServiceDto> | и активные, и отключённые, ConnectedAt по убыванию |
| services.disconnect | C | IdRequest (id ClientService) → — | только свой и Active; Status=Disconnected, DisconnectedAt; аудит SERVICE_DISCONNECT |
| services.save | Ad | ServiceEditRequest → ServiceDto | Id=0 — создание; имя уникально (CONFLICT); деактивация не отключает уже подключённым; аудит SERVICE_CREATE/SERVICE_UPDATE |
| applications.create | C | CreateApplicationRequest → ApplicationDto | п. 8.4 |
| applications.my | C | ApplicationsQuery → PagedResult<ApplicationDto> | только свои, CreatedAt по убыванию |
| applications.queue | O | ApplicationsQuery → PagedResult<ApplicationDto> | поиск по ФИО клиента/названию услуги; CreatedAt по убыванию |
| applications.get | C, O | IdRequest → ApplicationDto | клиент — только свою |
| applications.takeInReview | O | IdRequest → ApplicationDto | п. 8.4 |
| applications.decide | O | DecideApplicationRequest → ApplicationDto | п. 8.4 |
| clients.search | O | ClientsQuery → PagedResult<ClientListItemDto> | поиск по ФИО, логину, телефону, паспорту (подстрока без учёта регистра) |
| clients.get | O | IdRequest (ClientId) → ClientDetailDto |  |
| clients.setBlocked | O | SetBlockedRequest (Id = ClientId) → — | при блокировке Reason ≥ 5 символов; п. 8.6 |
| operations.list | O | TransactionsQuery → PagedResult<TransactionDto> | AccountId необязателен; фильтр по AccountNumber (From или To); имена полные |
| notifications.list | C | NotificationsQuery → PagedResult<NotificationDto> | CreatedAt по убыванию |
| notifications.unreadCount | C | — → int |  |
| notifications.markRead | C | IdRequest → — | только своё |
| notifications.markAllRead | C | — → — |  |
| reports.applications | O | PeriodRequest → ApplicationsReportDto | период ≤ 366 дней; ByDay содержит все дни периода (нули включительно) |
| reports.operations | O | PeriodRequest → OperationsReportDto | суммы только успешных операций по валютам; RejectedCount — отклонённые |
| reports.adminStats | Ad | — → AdminStatsDto | OperationsLast7Days — 7 точек, включая сегодня |
| users.list | Ad | UsersQuery → PagedResult<UserDto> | поиск по логину/ФИО |
| users.create | Ad | CreateUserRequest → UserDto | роль Operator или Administrator; логин уникален (CONFLICT); аудит USER_CREATE |
| users.update | Ad | UpdateUserRequest → UserDto | менять можно только сотрудников; роль не может стать Customer; нельзя менять свою роль; аудит USER_UPDATE |
| users.setBlocked | Ad | SetBlockedRequest (Id = UserId) → — | нельзя заблокировать себя; п. 8.6 |
| users.resetPassword | Ad | ResetPasswordRequest → — | сбрасывает FailedAttempts, LockedUntil; активные сессии пользователя завершаются; аудит PASSWORD_RESET |
| audit.list | Ad | AuditQuery → PagedResult<AuditLogDto> | CreatedAt по убыванию; Action — точное совпадение, UserLogin — подстрока |

Всего 40 действий.

### 7.1 События push (сервер → клиент, type="push")

| Событие (EventNames) | Кому | Данные |
| --- | --- | --- |
| session.terminated | пользователю сессии | SessionTerminatedEvent (после него сервер удаляет сессию, клиент закрывает соединение и возвращается на экран входа с сообщением) |
| notification.new | владельцу уведомления | NotificationDto |
| balance.changed | владельцам затронутых счетов | BalanceChangedEvent |
| application.changed | клиенту-автору заявки | ApplicationChangedEvent |
| application.created | всем онлайн-операторам | ApplicationDto |

## 8. Бизнес-правила и алгоритмы

### 8.1 Вход (auth.login)

1. Проверить формат логина и непустой пароль (VALIDATION).
2. Найти пользователя по логину. Нет → INVALID_CREDENTIALS («Неверный логин или пароль»), аудит LOGIN_FAILED.
3. Status=Blocked → ACCOUNT_BLOCKED («Учётная запись заблокирована. Обратитесь в банк»).
4. LockedUntil > now → ACCOUNT_LOCKED («Вход временно заблокирован. Повторите через N мин.», N — округление вверх до минуты).
5. Пароль неверен → FailedAttempts++; если достигло MaxFailedAttempts — LockedUntil = now + LockMinutes, FailedAttempts = 0, аудит LOGIN_LOCKED, ответ ACCOUNT_LOCKED; иначе INVALID_CREDENTIALS с текстом «Неверный логин или пароль. Осталось попыток: K». Аудит LOGIN_FAILED.
6. Успех: FailedAttempts=0, LockedUntil=null, запомнить предыдущий LastLoginAt, записать новый; закрыть прежнюю сессию пользователя (push session.terminated, аудит SESSION_REPLACED); создать сессию; аудит LOGIN_SUCCESS; вернуть LoginResult.

### 8.2 Регистрация (auth.register)

Валидация всех полей (п. 6.4). Логин, паспорт, телефон уникальны (CONFLICT с указанием поля: «Логин уже занят», «Клиент с таким паспортом уже зарегистрирован», «Телефон уже используется»). В одной транзакции: создать User (Customer, Active), Client, счёт BYN с нулевым балансом и лимитом DefaultDailyLimitByn, подключённую услугу «Интернет-банкинг» (ClientService Active), приветственное уведомление (Type System, «Добро пожаловать в BankServiceHub!»). Аудит REGISTER.

### 8.3 Перевод (transfers.execute)

1. Валидация Amount, формата номера, Purpose (пустое назначение → «Перевод»).
2. Счёт-источник существует и принадлежит клиенту сессии (NOT_FOUND / FORBIDDEN).
3. Счёт получателя по номеру; нет → NOT_FOUND («Счёт получателя не найден»); тот же счёт → VALIDATION («Нельзя переводить на тот же счёт»).
4. Валюты различаются → записать Transaction со статусом Rejected, RejectReason="Разные валюты счетов", аудит (Failure), ответ CURRENCY_MISMATCH.
5. Начать транзакцию БД, перечитать оба счёта. Баланс < суммы → Rejected («Недостаточно средств»), ответ INSUFFICIENT_FUNDS.
6. Потрачено сегодня (успешные переводы с этого счёта с начала текущих суток по времени сервера) + сумма > DailyLimit → Rejected («Превышен суточный лимит»), ответ LIMIT_EXCEEDED (в сообщении — остаток лимита).
7. Списать/зачислить, сохранить Transaction (Success) с FromBalanceAfter/ToBalanceAfter, SaveChanges, Commit. Конфликт RowVersion → повтор (до 3 раз), затем CONFLICT.
8. После коммита: уведомление владельцу получателя (Type TransferIn, «Поступление {сумма} {валюта} от {Фамилия И.О.}», не создаётся при переводе между своими счетами); push notification.new, balance.changed обоим; аудит TRANSFER. Отклонённые записи (шаги 4–6) пишутся отдельным SaveChanges вне откатываемой транзакции.
9. Ответ: TransactionDto с Direction="Out".

### 8.4 Заявки

**Создание.** ConnectService: услуга существует и активна; нет активного подключения (CONFLICT «Услуга уже подключена»); нет заявки New/InReview на эту услугу (CONFLICT «Заявка уже подана»). OpenAccount: валюта BYN/USD/EUR; счетов < MaxAccountsPerClient (CONFLICT «Достигнут лимит счетов»); нет New/InReview на открытие счёта в той же валюте. Статус New. Push application.created операторам; аудит APPLICATION_CREATE.

**Взять в работу.** Только из New → InReview, OperatorId = текущий; иначе CONFLICT («Заявка уже взята в работу или обработана»). Клиенту — push application.changed. Аудит APPLICATION_REVIEW.

**Решение.** Допустимо из New и InReview; если InReview другим оператором — CONFLICT («Заявка взята в работу оператором {ФИО}»). Отклонение требует Comment ≥ 5 символов (VALIDATION). Одобрение в транзакции БД: ConnectService → создать ClientService (Active, повторная проверка уникальности); OpenAccount → повторная проверка лимита счетов, создать Account (баланс 0, лимит DefaultDailyLimitByn для BYN, иначе DefaultDailyLimitForeign, новый номер). Затем Status=Approved/Rejected, OperatorId, OperatorComment, DecidedAt, UpdatedAt. Клиенту: уведомление (Type ApplicationStatus; заголовок «Заявка одобрена»/«Заявка отклонена»; текст: тип заявки, название услуги или валюта, комментарий оператора), push notification.new и application.changed. Аудит APPLICATION_APPROVE/APPLICATION_REJECT.

### 8.5 Пополнение (accounts.deposit)

Оператор: сумма 0.01…MaxTransferAmount; счёт существует. В транзакции увеличить баланс, создать Transaction (Type Deposit, From=null, To=счёт, Success, ToBalanceAfter, Purpose=Note или «Пополнение счёта»). Клиенту — уведомление Type Deposit, push notification.new, balance.changed. Аудит DEPOSIT.

### 8.6 Блокировка

clients.setBlocked и users.setBlocked меняют User.Status. При блокировке: активная сессия завершается (push session.terminated, «Ваша учётная запись заблокирована»), аудит CLIENT_BLOCK/USER_BLOCK (причина в Details). При разблокировке FailedAttempts=0, LockedUntil=null, аудит CLIENT_UNBLOCK/USER_UNBLOCK. Блокировать пользователя с ролью Operator может только Administrator; оператор блокирует только клиентов (иначе FORBIDDEN).

### 8.7 Аудит

`AuditService` (раздел 9.1). Действия (строки в верхнем регистре): LOGIN_SUCCESS, LOGIN_FAILED, LOGIN_LOCKED, LOGOUT, SESSION_REPLACED, SESSION_TIMEOUT, DISCONNECT, REGISTER, PASSWORD_CHANGE, PASSWORD_RESET, PROFILE_UPDATE, TRANSFER, DEPOSIT, LIMIT_CHANGE, SERVICE_CREATE, SERVICE_UPDATE, SERVICE_DISCONNECT, APPLICATION_CREATE, APPLICATION_REVIEW, APPLICATION_APPROVE, APPLICATION_REJECT, CLIENT_BLOCK, CLIENT_UNBLOCK, USER_CREATE, USER_UPDATE, USER_BLOCK, USER_UNBLOCK, ACCESS_DENIED. Details — краткий текст (суммы, номера счетов, причины, без паролей). Ошибка аудита не должна ломать основную операцию (try/catch + лог WARN).

### 8.8 Консоль и логирование сервера

`Log` (INFO/WARN/ERROR): вывод в консоль цветом и в файл `logs/server-yyyyMMdd.log`, формат `[2026-11-24 14:05:33] [INFO] текст`. Логируются: старт/остановка, подключение/отключение (адрес), вход/выход, ошибки. Консольные команды (`ServerConsole`, цикл `Console.ReadLine` в отдельной задаче): `help`, `sessions` (таблица: логин, роль, адрес, вход, последняя активность), `kick <login>`, `stats` (аптайм, соединений всего/текущих, сессий, запросов, ошибок, байт принято/отправлено), `stop` (корректная остановка: push session.terminated «Сервер остановлен» всем, закрытие соединений, выход). Ключ запуска `--recreate-db`: перед EnsureCreated вызывается `Database.EnsureDeleted()`, то есть БД удаляется и создаётся заново вместе с демо-данными; без ключа БД не изменяется. При старте: загрузка настроек, (при ключе — пересоздание БД), EnsureCreated, сидер, баннер и строка «Сервер запущен на {Host}:{Port}»; фоновая задача очистки простаивающих сессий (раз в 30 с).
## 9. Контракт внутренних API

Это обязательные сигнатуры перечисленных ниже типов. Исполнитель может добавлять приватные члены и вспомогательные методы, но не менять и не переименовывать перечисленное; лишние публичные члены контрактных типов считаются отклонением и записываются в STATE.md. Для типов, не вошедших в раздел 9 (перечисления и DTO Shared, сущности, `BankDbContext`, `DbSeeder`, обработчики, конвертеры, `Hint`, Views и ViewModels страниц и диалогов), публичный API определяет исполнитель и фиксирует его в «Индексе публичного API» STATE.md; последующие подэтапы используют его без изменений.

### 9.0 Протокольные типы Shared (`BankHub.Shared.Protocol`)

```csharp
// Protocol/Serializer.cs — единственная точка работы с JSON
public static class Serializer
{
    public static JsonSerializerOptions Options { get; }   // camelCase, перечисления строками, null не пишется, даты ISO 8601 UTC
    public static string Serialize(object? value);
    public static T? Deserialize<T>(string json);
    public static JsonElement ToElement(object? value);
    public static T? FromElement<T>(JsonElement? element);
}

// Protocol/Frame.cs — свойства по таблице п. 3.3.1: Type, Id, Action, Event, Token, Ok, ErrorCode, Message, Payload
public sealed class Frame
{
    public static Frame CreateRequest(string action, object? payload, string? token);   // Id = новый GUID
    public static Frame CreateOk(string id, object? payload);                           // type="res", ok=true
    public static Frame CreateError(string id, string errorCode, string message);       // type="res", ok=false
    public static Frame CreatePush(string eventName, object? payload);                  // type="push"
}

// Protocol/FrameCodec.cs
public static class FrameCodec
{
    public static Task<int> WriteFrameAsync(Stream stream, Frame frame, CancellationToken ct = default);   // возвращает число записанных байт (с префиксом длины)
    public static Task<Frame?> ReadFrameAsync(Stream stream, Action<int>? onBytesRead = null, CancellationToken ct = default);   // null — корректное закрытие
}

// Protocol/ApiException.cs
public sealed class ApiException : Exception
{
    public string Code { get; }
    public ApiException(string code, string message);
}
```

### 9.1 Сервер (`BankHub.Server`)

```csharp
// Net/Session.cs
public sealed class Session
{
    public required string Token { get; init; }
    public required int UserId { get; init; }
    public required string Login { get; init; }
    public required Role Role { get; init; }
    public required string FullName { get; init; }
    public int? ClientId { get; init; }
    public required ClientConnection Connection { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
}

// Net/SessionManager.cs
public sealed class SessionManager
{
    public SessionManager(AuditService audit);
    public Session Create(int userId, string login, Role role, string fullName, int? clientId, ClientConnection connection);
    public Session? GetByToken(string token);
    public Session? GetByUserId(int userId);
    public IReadOnlyCollection<Session> All();
    public int Count { get; }
    public void Remove(Session session);
    // Шлёт push session.terminated, удаляет сессию, пишет аудит (если auditAction != null); соединение не закрывает, кроме closeConnection = true.
    public Task TerminateAsync(Session session, string reason, string? auditAction, bool closeConnection = false);
    public Task TerminateUserAsync(int userId, string reason, string? auditAction);
    public Task SendToUserAsync(int userId, string eventName, object payload);
    public Task SendToRoleAsync(Role role, string eventName, object payload);
    public Task TerminateAllAsync(string reason);   // для команды stop
}

// Net/ClientConnection.cs
public sealed class ClientConnection
{
    // handler — обработчик кадра-запроса (Dispatcher.HandleAsync), передаётся делегатом, чтобы не создавать циклической зависимости
    public ClientConnection(TcpClient client, Func<Frame, ClientConnection, Task<Frame>> handler, ServerStats stats, ServerSection settings);
    public Func<ClientConnection, Task>? OnClosed { get; set; }   // вызывается в конце RunAsync (TcpServer удаляет сессию и пишет аудит DISCONNECT)
    public string Id { get; }                 // короткий идентификатор для логов
    public string RemoteAddress { get; }      // "ip:port"
    public Session? Session { get; set; }
    public DateTime LastReceivedAt { get; }
    public Task SendAsync(Frame frame, CancellationToken ct = default);   // под SemaphoreSlim
    public Task RunAsync(CancellationToken ct);                           // цикл чтения кадров
    public void Close();
}

// Net/RequestContext.cs
public sealed class RequestContext
{
    public required Frame Request { get; init; }
    public required ClientConnection Connection { get; init; }
    public required ServerServices Services { get; init; }
    public Session? Session { get; init; }              // null для анонимных действий
    public string Ip => Connection.RemoteAddress;
    public T Payload<T>() where T : class, new();       // при ошибке — ApiException(BadRequest, "Некорректные данные запроса")
    public Session RequireSession();                    // для обработчиков авторизованных действий
}

// Net/IHandlerGroup.cs
public interface IHandlerGroup { void Register(Dispatcher d); }
// Каждая группа — public sealed class XxxHandlers : IHandlerGroup с конструктором XxxHandlers(ServerServices s).

// Net/Dispatcher.cs
public sealed class Dispatcher
{
    public Dispatcher(ServerServices services);
    public void Register(string action, Role[]? roles, Func<RequestContext, Task<object?>> handler); // roles = null — анонимный доступ
    public void RegisterAll(Assembly assembly);   // находит IHandlerGroup рефлексией, создаёт Activator.CreateInstance(type, services)
    public Task<Frame> HandleAsync(Frame request, ClientConnection connection);   // всегда возвращает кадр-ответ (res)
}

// Net/ServerServices.cs — единый объект зависимостей (замена DI-контейнера)
public sealed class ServerServices
{
    public required ServerSettings Settings { get; init; }
    public required SessionManager Sessions { get; init; }
    public required AuditService Audit { get; init; }
    public required NotificationService Notifications { get; init; }
    public required ServerStats Stats { get; init; }
    public required DbContextOptions<BankDbContext> DbOptions { get; init; }
    public BankDbContext NewDb();   // new BankDbContext(DbOptions)
}

// Net/ServerStats.cs  (все счётчики — Interlocked)
public sealed class ServerStats
{
    public DateTime StartedAt { get; }
    public long TotalConnections { get; } public long CurrentConnections { get; }
    public long TotalRequests { get; } public long TotalErrors { get; }
    public long BytesReceived { get; } public long BytesSent { get; }
    public void ConnectionOpened(); public void ConnectionClosed();
    public void RequestHandled(bool error); public void AddBytesReceived(long n); public void AddBytesSent(long n);
}

// Services/AuditService.cs
public sealed class AuditService
{
    public AuditService(DbContextOptions<BankDbContext> dbOptions);
    public Task WriteAsync(int? userId, string? login, string action, string? entity, string? entityId,
                           string? details, AuditResult result, string ip);
    public Task WriteAsync(RequestContext ctx, string action, string? entity = null, string? entityId = null,
                           string? details = null, AuditResult result = AuditResult.Success);
}

// Services/NotificationService.cs
public sealed class NotificationService
{
    public NotificationService(DbContextOptions<BankDbContext> dbOptions, SessionManager sessions);
    // Создаёт Notification в БД (своим контекстом), затем push notification.new владельцу; возвращает DTO.
    public Task<NotificationDto> NotifyAsync(int userId, NotificationType type, string title, string message);
}

// Services/TransferService.cs
public sealed class TransferService   // создаётся в TransferHandlers/AccountHandlers: new TransferService(s)
{
    public TransferService(ServerServices services);
    public Task<TransactionDto> TransferAsync(Session session, TransferRequest request, string ip);   // п. 8.3
    public Task<TransactionDto> DepositAsync(Session session, DepositRequest request, string ip);     // п. 8.5
}

// Net/TcpServer.cs
public sealed class TcpServer
{
    public TcpServer(ServerServices services, Dispatcher dispatcher);
    public Task RunAsync(CancellationToken ct);   // приём подключений, фоновая очистка простаивающих сессий раз в 30 с
    public Task StopAsync();                      // push «Сервер остановлен», закрытие соединений
}

// Logging/ServerConsole.cs
public sealed class ServerConsole
{
    public ServerConsole(ServerServices services, Action requestStop);
    public Task RunAsync(CancellationToken ct);   // команды help, sessions, kick, stats, stop
}

// Services/PasswordHasher.cs
public static class PasswordHasher { public static string Hash(string password); public static bool Verify(string password, string stored); }

// Services/AccountNumberGenerator.cs
public static class AccountNumberGenerator { public static Task<string> GenerateAsync(BankDbContext db); }

// Logging/Log.cs
public static class Log { public static void Info(string text); public static void Warn(string text); public static void Error(string text, Exception? ex = null); }

// Config/ServerSettings.cs  (вложенные классы по секциям appsettings.json)
public sealed class ServerSettings
{
    public ServerSection Server { get; set; } = new();      // Host, Port, MaxConnections, IdleSessionMinutes, ReadTimeoutSeconds
    public DatabaseSection Database { get; set; } = new();  // ConnectionString
    public SecuritySection Security { get; set; } = new();  // MaxFailedAttempts, LockMinutes
    public LimitsSection Limits { get; set; } = new();      // DefaultDailyLimitByn, DefaultDailyLimitForeign, MaxAccountsPerClient
    public static ServerSettings Load(string path);
}
```

**Шаблон обработчика** (эталон структуры; все группы пишутся так же):

```csharp
public sealed class AccountHandlers : IHandlerGroup
{
    private readonly ServerServices _s;
    public AccountHandlers(ServerServices s) => _s = s;

    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.AccountsMy, [Role.Customer], MyAsync);
    }

    private async Task<object?> MyAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        await using var db = _s.NewDb();
        // ... запрос EF Core, проверка владения, маппинг в DTO
        return list;
    }
}
```

Правила обработчиков: ошибки — только через `throw new ApiException(ErrorCodes.X, "сообщение")`; валидация — `Validators.*` (первая ошибка → VALIDATION); возвращаемое значение — DTO или `null`; аудит и push — после успешного коммита.

### 9.2 Клиент (`BankHub.Client`)

```csharp
// Infrastructure/ViewModelBase.cs
public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null);
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null);
    public bool IsBusy { get; protected set; }
}

// Infrastructure/RelayCommand.cs, AsyncRelayCommand.cs
public class RelayCommand : ICommand
{
    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null);
    public void RaiseCanExecuteChanged();
}
public class AsyncRelayCommand : ICommand   // блокируется на время выполнения; ApiException → ToastService.Error(...), прочие → «Непредвиденная ошибка»
{
    public AsyncRelayCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null);
    public bool IsRunning { get; }
    public void RaiseCanExecuteChanged();
}

// Infrastructure/PageViewModel.cs
public abstract class PageViewModel : ViewModelBase
{
    public abstract string Title { get; }
    public virtual Task LoadAsync() => Task.CompletedTask;   // подписка на push — здесь
    public virtual void OnLeave() { }                         // отписка — здесь
}

// Infrastructure/PagerViewModel.cs — пагинация для всех списков
public sealed class PagerViewModel : ViewModelBase
{
    public PagerViewModel(Func<Task> reloadAsync, int pageSize = 20);
    public int Page { get; set; } public int PageSize { get; } public int TotalCount { get; set; }
    public int TotalPages { get; }                 // не менее 1
    public ICommand NextCommand { get; } public ICommand PrevCommand { get; }
    public void Reset();                           // Page = 1
}

// Infrastructure/DialogViewModel.cs
public abstract class DialogViewModel : ViewModelBase
{
    public abstract string Title { get; }
    public virtual string ConfirmText => "Сохранить";
    public virtual string CancelText => "Отмена";
    public virtual bool IsDanger => false;
    public string? ServerError { get; set; }                // красная плашка в окне диалога
    public abstract Task<bool> ConfirmAsync();              // true — закрыть диалог; при ошибке валидации/сервера вернуть false
}

// Infrastructure/DialogService.cs
public sealed class DialogService
{
    public static DialogService Instance { get; }
    public Task<bool> ShowAsync(DialogViewModel viewModel);   // модальное DialogWindow; кнопки «Отмена»/основная рисует окно
    public Task<bool> ConfirmAsync(string title, string message, string confirmText = "Подтвердить", bool isDanger = false);
}

// Infrastructure/ToastService.cs
public sealed class ToastService
{
    public static ToastService Instance { get; }
    public void Success(string title, string? message = null);
    public void Info(string title, string? message = null);
    public void Warning(string title, string? message = null);
    public void Error(string title, string? message = null);
}

// Infrastructure/FileDialogService.cs
public sealed class FileDialogService { public static FileDialogService Instance { get; } public string? PickSavePath(string defaultFileName, string filter); }

// Infrastructure/AppState.cs
public static class AppState
{
    public static NetworkClient Network { get; set; }
    public static ApiClient Api { get; set; }
    public static UserDto? CurrentUser { get; set; }
    public static string? Token { get; set; }
    public static string Host { get; set; }
    public static int Port { get; set; }
    public static DateTime? PreviousLoginAt { get; set; }
    public static void Reset();                       // сброс при выходе
}

// Network/NetworkClient.cs
public sealed class NetworkClient : IDisposable
{
    public bool IsConnected { get; }
    public event Action<Frame>? PushReceived;         // в UI-потоке
    public event Action? Disconnected;                // в UI-потоке
    public Task ConnectAsync(string host, int port);  // таймаут Constants.ConnectTimeoutSeconds; NoDelay, KeepAlive
    public Task<Frame> SendAsync(string action, object? payload, string? token);   // ждёт ответ до RequestTimeoutSeconds, иначе ApiException(NetworkTimeout, "Сервер не отвечает")
    public void Close();
}

// Network/ApiClient.cs — типизированная обёртка; подписывается на NetworkClient.PushReceived и поднимает типизированные события в UI-потоке
public sealed class ApiClient
{
    public ApiClient(NetworkClient network);
    public event Action<SessionTerminatedEvent>? SessionTerminated;
    public event Action<NotificationDto>? NotificationReceived;
    public event Action<BalanceChangedEvent>? BalanceChanged;
    public event Action<ApplicationChangedEvent>? ApplicationChanged;
    public event Action<ApplicationDto>? ApplicationCreated;
    // + 40 методов (ниже)
}

// ShellViewModel.cs
public sealed class ShellViewModel : ViewModelBase
{
    public static ShellViewModel Current { get; }
    public PageViewModel? CurrentPage { get; }
    public ObservableCollection<MenuItemViewModel> MenuItems { get; }   // MenuItemViewModel { string Title; string Icon; int Badge; bool IsSelected; ICommand Command }
    public int UnreadCount { get; set; }              // колокольчик и пункт «Уведомления»
    public int NewApplicationsCount { get; set; }     // пункт «Заявки» (оператор)
    public bool IsConnectionLost { get; set; }
    public Task NavigateAsync(PageViewModel page);    // вызывает OnLeave() у прежней страницы, затем LoadAsync() у новой
}
```

**Методы `ApiClient`:** на каждое действие протокола ровно один метод; имя = имя константы `ActionNames` + `Async`; параметр — тип запроса из раздела 7, результат — тип ответа из раздела 7 (для «—» возвращается `Task`). Метод сам подставляет токен (`AppState.Token`), десериализует payload, при `ok=false` бросает `ApiException(errorCode, message)`. Полный список:

`SysPingAsync()`, `AuthLoginAsync(LoginRequest)`, `AuthRegisterAsync(RegisterRequest)`, `AuthLogoutAsync()`, `AuthChangePasswordAsync(ChangePasswordRequest)`, `ProfileGetAsync()`, `ProfileUpdateAsync(UpdateProfileRequest)`, `AccountsMyAsync()`, `AccountsTransactionsAsync(TransactionsQuery)`, `AccountsStatementAsync(StatementQuery)`, `TransfersExecuteAsync(TransferRequest)`, `AccountsDepositAsync(DepositRequest)`, `AccountsSetLimitAsync(SetLimitRequest)`, `ServicesListAsync(ServicesQuery)`, `ServicesMyAsync()`, `ServicesDisconnectAsync(IdRequest)`, `ServicesSaveAsync(ServiceEditRequest)`, `ApplicationsCreateAsync(CreateApplicationRequest)`, `ApplicationsMyAsync(ApplicationsQuery)`, `ApplicationsQueueAsync(ApplicationsQuery)`, `ApplicationsGetAsync(IdRequest)`, `ApplicationsTakeInReviewAsync(IdRequest)`, `ApplicationsDecideAsync(DecideApplicationRequest)`, `ClientsSearchAsync(ClientsQuery)`, `ClientsGetAsync(IdRequest)`, `ClientsSetBlockedAsync(SetBlockedRequest)`, `OperationsListAsync(TransactionsQuery)`, `NotificationsListAsync(NotificationsQuery)`, `NotificationsUnreadCountAsync()`, `NotificationsMarkReadAsync(IdRequest)`, `NotificationsMarkAllReadAsync()`, `ReportsApplicationsAsync(PeriodRequest)`, `ReportsOperationsAsync(PeriodRequest)`, `ReportsAdminStatsAsync()`, `UsersListAsync(UsersQuery)`, `UsersCreateAsync(CreateUserRequest)`, `UsersUpdateAsync(UpdateUserRequest)`, `UsersSetBlockedAsync(SetBlockedRequest)`, `UsersResetPasswordAsync(ResetPasswordRequest)`, `AuditListAsync(AuditQuery)`.

**Паттерн страницы** (эталон структуры; все страницы пишутся так же):

- Файлы: `Views/Pages/XxxView.xaml` (+ `.xaml.cs` с одним `InitializeComponent()`), `ViewModels/Pages/XxxViewModel.cs` (`public sealed class XxxViewModel : PageViewModel`), в `Templates.xaml` — `DataTemplate DataType="{x:Type vm:XxxViewModel}"`.
- Загрузка: `LoadAsync()` ставит `IsBusy = true`, вызывает `AppState.Api`, заполняет `ObservableCollection`, в `finally` снимает `IsBusy`; подписки на push — в начале `LoadAsync`, отписка — в `OnLeave`.
- Команды — свойства `ICommand`, создаются в конструкторе; валидация полей — через `Validators`, ошибки в свойствах `XxxError` (строка, пустая — ошибки нет).
- Обновление списка с сервера из push-события выполняется через `Application.Current.Dispatcher` только если событие приходит не из UI-потока (события `ApiClient` уже поднимаются в UI-потоке).

**Паттерн диалога:** `ViewModels/Dialogs/XxxDialogViewModel : DialogViewModel`, `Views/Dialogs/XxxDialogView.xaml` содержит только поля и тексты ошибок (кнопки и красную плашку `ServerError` рисует `DialogWindow`); вызов — `await DialogService.Instance.ShowAsync(new XxxDialogViewModel(...))`.

### 9.3 ProtocolTester (`BankHub.ProtocolTester`)

Консольная утилита, ссылается только на Shared; собственные `FrameCodec`/`Serializer` берёт из Shared. Параметры запуска: `--host 127.0.0.1 --port 5050`. Интерактивные команды:

| Команда | Действие |
| --- | --- |
| `ping` | отправляет sys.ping, печатает время ответа |
| `login <логин> <пароль>` | auth.login, запоминает токен |
| `send <action> [json]` | отправляет произвольный запрос с запомненным токеном (для проверки TC25), печатает ответ целиком |
| `push` | печатает все полученные push-кадры (фоновое чтение) |
| `load <соединений> <секунд>` | открывает N соединений, каждое шлёт sys.ping каждые 100 мс; итог: запросов, запросов/с, средняя и максимальная задержка, ошибки |
| `smoke` | (после подэтапа S6c) три соединения (ivanov, operator, admin), вызывает каждое из 40 действий хотя бы раз с корректными данными и проверяет ответ; печатает таблицу «действие — OK/FAIL»; проверяет FORBIDDEN при вызове чужих действий |
| `exit` | выход |

## 10. Клиентское приложение (WPF)

### 10.1 Инфраструктура

**Сеть.** `NetworkClient` (один TcpClient): `ConnectAsync(host, port)` с таймаутом 5 с; фоновый цикл чтения кадров; словарь ожидающих запросов `Dictionary<string, TaskCompletionSource<Frame>>`; `SendAsync` генерирует id, пишет кадр под `SemaphoreSlim`, ждёт ответ до 10 с (иначе `ApiException(NETWORK_TIMEOUT, "Сервер не отвечает")`). Каждые 30 с отправляется sys.ping. Обрыв соединения: все ожидающие запросы завершаются NETWORK_ERROR («Соединение с сервером потеряно»), поднимается `Disconnected`. Все события в UI передаются через `Dispatcher`.

**ApiClient** — по одному методу на каждое действие (раздел 9.2). Пуши session.terminated обрабатываются в `App`: закрыть главное окно, закрыть соединение, открыть окно входа с сообщением причины.

**Культура и язык.** В `App.OnStartup` (до создания окон): `CultureInfo.DefaultThreadCurrentCulture`, `DefaultThreadCurrentUICulture`, `CurrentCulture` и `CurrentUICulture` = `ru-RU`; `FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("ru-RU")))` — иначе `DatePicker` и форматы чисел покажут английские названия и разделители.

**MVVM, сервисы, навигация** — сигнатуры в разделе 9.2. Навигация: `ShellViewModel.CurrentPage`; `ContentControl` с `DataTemplate` «ViewModel → View» в `Templates.xaml`; переход на другую страницу из кода страницы — `ShellViewModel.Current.NavigateAsync(new XxxViewModel(...))`.

**Сервисы UI.** `DialogService`: `ShowAsync(DialogViewModel)` — модальное `DialogWindow` (без рамки, `AllowsTransparency`, карточка со скруглением 12 и тенью, затемнение владельца, центрирование, Esc закрывает, ширина по контенту 420–760; кнопки: слева «Отмена» (SecondaryButton), справа основная (PrimaryButton или DangerButton при `IsDanger`); красная плашка `ServerError`; Enter — основная). `ConfirmAsync(title, message, confirmText, isDanger)` → bool. `ToastService`: Success/Info/Warning/Error; стек справа внизу, максимум 3, ширина 340, цветная левая полоса, автозакрытие 4 с (ошибки 6 с), закрытие кликом (без анимаций).

**Конвертеры (`Converters.cs`):** BoolToVisibility, InverseBool, NullToVisibility, StringEmptyToVisibility, MoneyConverter (N2, культура ru-RU: «1 234,50»), LocalDateConverter (UTC → локальное, формат `dd.MM.yyyy HH:mm`, параметр `d` — только дата), EnumRuConverter (русские названия), StatusBackgroundConverter / StatusForegroundConverter (цвета бейджей), AccountNumberFormatter (группы по 4 символа через пробел), InitialsConverter (первые буквы фамилии и имени).

**Русские названия (`EnumRuConverter`):** ApplicationStatus: Новая / На рассмотрении / Одобрена / Отклонена. ApplicationType: Подключение сервиса / Открытие счёта. TransactionType: Перевод / Пополнение. TransactionStatus: Успешно / Отклонена. UserStatus: Активен / Заблокирован. ClientServiceStatus: Подключена / Отключена. Role: Клиент / Оператор / Администратор. AuditResult: Успешно / Ошибка. Цвета бейджей: Новая — синий; На рассмотрении — жёлтый; Одобрена, Успешно, Активен, Подключена — зелёный; Отклонена, Ошибка, Заблокирован — красный; Отключена — серый.

### 10.2 Дизайн-система (Colors.xaml, Icons.xaml, Typography.xaml, Buttons.xaml, Inputs.xaml, DataGrid.xaml)

Светлая современная тема, сетка 8 px, шрифт **Segoe UI**. Цвета и кисти (ключи `…Color` и `…Brush`):

| Ключ | HEX | Применение |
| --- | --- | --- |
| Primary | #2563EB | кнопки, акценты, ссылки |
| PrimaryDark | #1D4ED8 | hover/pressed |
| PrimaryLight | #DBEAFE | фон выбранных элементов, бейдж «Новая» |
| Accent | #14B8A6 | вторичный акцент, полоса выбранного пункта меню |
| Navy | #0F172A | боковая панель |
| NavyHover | #1E293B | hover/выбор в меню |
| SidebarText | #CBD5E1 | текст меню |
| Background | #F1F5F9 | фон страниц |
| Surface | #FFFFFF | карточки |
| SurfaceAlt | #F8FAFC | заголовок таблицы, hover строки |
| Border | #E2E8F0 | границы |
| BorderStrong | #CBD5E1 | границы полей ввода |
| TextPrimary | #0F172A | основной текст |
| TextSecondary | #64748B | подписи |
| Success / SuccessBg | #16A34A / #DCFCE7 |  |
| Warning / WarningBg | #D97706 / #FEF3C7 |  |
| Danger / DangerBg | #DC2626 / #FEE2E2 |  |
| Muted / MutedBg | #475569 / #E2E8F0 | серые бейджи |
| Overlay | #CC0F172A | затемнение (панель потери соединения), 80 % |

Градиентные кисти (только `…Brush`, `LinearGradientBrush`): `LoginGradientBrush` (вертикальный: #0F172A → #1E3A8A → #2563EB); `CardBynBrush` (#2563EB → #1D4ED8); `CardUsdBrush` (#0F766E → #14B8A6); `CardEurBrush` (#7C3AED → #A78BFA).

**Типографика:** Caption 12; Body 14; Subtitle 16 SemiBold; Title 22 SemiBold; Display 28 Bold (балансы). **Формы:** карточка (Card) — белый фон, радиус 12, отступ 24, тень (`DropShadowEffect` Color #0F172A, Opacity 0.08, BlurRadius 16, ShadowDepth 2); поля и кнопки — радиус 8, высота 40; бейдж — пилюля радиуса 11, высота 22, шрифт 12 SemiBold. Отступ страницы 32.

**Стили (x:Key):** PrimaryButton (фон Primary, белый текст, SemiBold, hover PrimaryDark, disabled opacity 0.5), SecondaryButton (белый фон, граница Border, текст TextPrimary, hover фон Background), DangerButton, SuccessButton, GhostButton (прозрачный, текст Primary), IconButton (36×36, круглый hover), AppTextBox и AppPasswordBox (граница BorderStrong, при фокусе — Primary; подсказка серым через присоединённое свойство `Hint.Text`; при ошибке граница Danger через `Hint.HasError`), AppComboBox, AppDatePicker, AppCheckBox, AppDataGrid (без вертикальных линий, нижняя граница строки Border, высота строки 44, заголовок: фон SurfaceAlt, текст TextSecondary SemiBold 12, hover строки SurfaceAlt, выбранная строка PrimaryLight, `IsReadOnly`, `AutoGenerateColumns=False`, `HeadersVisibility=Column`, `CanUserAddRows=False`), NavButton (RadioButton для меню), Card (Border), Badge (Border+TextBlock), PageTitle, FieldLabel (12, TextSecondary, отступ снизу 4), ErrorText (12, Danger, виден только если непустой), SectionTitle (16 SemiBold), EmptyState (иконка + текст по центру; реализуется как `Views/Controls/EmptyStateControl`), Pager (`Views/Controls/PagerControl`: «‹ Назад», «Стр. X из Y», «Вперёд ›», справа «Всего: N»). Индикатор занятости — тонкий `ProgressBar` (`IsIndeterminate`, высота 3, Primary) над контентом в `MainWindow`, виден при `ShellViewModel.CurrentPage.IsBusy`.

**Распределение стилей по файлам:** `Colors.xaml` — цвета и кисти; `Icons.xaml` — глифы; `Typography.xaml` — текстовые стили (Caption, Body, Subtitle, Title, Display), Card, Badge, PageTitle, FieldLabel, ErrorText, SectionTitle, индикатор занятости; `Buttons.xaml` — PrimaryButton, SecondaryButton, DangerButton, SuccessButton, GhostButton, IconButton, NavButton; `Inputs.xaml` — AppTextBox, AppPasswordBox, AppComboBox, AppDatePicker, AppCheckBox; `DataGrid.xaml` — AppDataGrid с RowStyle, CellStyle и ColumnHeaderStyle. Каждый файл не длиннее ~300 строк. `App.xaml` подключает через `MergedDictionaries` только уже существующие словари.

**Правило шаблонов.** Полностью переопределять `ControlTemplate` разрешено только для Button, RadioButton (NavButton), CheckBox и простых TextBox/PasswordBox (Border + ScrollViewer). `ComboBox`, `DatePicker` и `DataGrid` стилизуются Setter-ами (Background, BorderBrush, BorderThickness, Padding, MinHeight, FontSize, Foreground), а для DataGrid — через RowStyle, CellStyle, ColumnHeaderStyle; их встроенные шаблоны не заменяются.

**Иконки (`Icons.xaml`, шрифт `Segoe MDL2 Assets`, ресурсы-строки):** Home E80F, Bank E825, Send E724, Clock E121, Services E71D, Document E8A5, Bell EA8F, User E77B, Users E716, Chart E9D9, Search E721, Add E710, Edit E70F, Delete E74D, Refresh E72C, Lock E72E, Back E72B, Accept E73E, Cancel E711, Download E896, Calendar E787, Settings E713, Copy E8C8, Mail E715. Если глиф не отображается — заменить на ближайший и зафиксировать в STATE.md.

### 10.3 Окна входа/регистрации и оболочка

**LoginWindow** — 920×600, без изменения размера, по центру. Две колонки:

- **Левая (400 px):** фон `LoginGradientBrush`; логотип (глиф Bank в полупрозрачном круге 72 px), заголовок «BankServiceHub» (белый, 28 Bold), подзаголовок «Онлайн-сервисы банка в одном окне»; три строки с галочками: «Счета и переводы в реальном времени», «Заявки на сервисы без визита в банк», «Уведомления мгновенно».
- **Правая (белая, отступ 56):** заголовок «Вход в систему» (Title), поля «Логин», «Пароль» (подписи FieldLabel), ошибка под формой (ErrorText), кнопка «Войти» (PrimaryButton, на всю ширину, IsDefault), ссылка «Нет аккаунта? Зарегистрироваться» (GhostButton), раскрывающийся блок «Настройки подключения» (Host — IP или DNS-имя, Port, кнопка «Проверить соединение» — подключается и шлёт sys.ping, тост «Сервер доступен»/ошибка; «Сохранить» пишет `client.settings.json`), внизу серым 12: «Демо-доступ: admin / Admin123!, operator / Operator123!, ivanov / Client123!».

**Поведение входа:** если нет соединения — подключиться (иначе ошибка «Не удалось подключиться к серверу {host}:{port}»); отправить auth.login; при успехе открыть `MainWindow`, закрыть `LoginWindow`; тост «Добро пожаловать, {Имя Отчество}!» и, если есть PreviousLoginAt, тост-инфо «Последний вход: {дата}». Причина push session.terminated показывается на форме входа жёлтой плашкой (WarningBg).

**Регистрация** — то же окно, переключение контента (`RegisterView`): сетка в 2 колонки: «Логин», «ФИО» (на всю ширину), «Дата рождения» (DatePicker), «Паспорт», «Телефон» (подсказка +375XXXXXXXXX), «Email», «Адрес» (необязательно, на всю ширину), «Пароль», «Повторите пароль»; сообщение об ошибке под каждым полем (валидация `Validators` при потере фокуса и при отправке); кнопки «Зарегистрироваться» и «Назад ко входу». Успех: тост «Регистрация завершена. Войдите в систему», возврат ко входу с подставленным логином.

**MainWindow** — 1200×760, минимум 1000×650, `WindowStartupLocation=CenterScreen`. Две колонки: боковая панель 248 px (фон Navy) и контент.

- **Боковая панель сверху вниз:** логотип (скруглённый квадрат 36 px цвета Primary с глифом Bank) + «BankServiceHub» (белый 18 SemiBold); карточка пользователя (аватар-круг 40 px Primary с инициалами, ФИО белым 14 SemiBold с обрезкой, роль SidebarText 12); меню (NavButton: высота 44, радиус 8, глиф 18 + текст 14; hover — NavyHover; выбранный — NavyHover, белый текст и слева полоса 3 px Accent; справа красный счётчик, если `Badge` > 0); внизу индикатор подключения (точка зелёная/красная и «Подключено к {host}:{port}») и кнопка «Выйти» (GhostButton с глифом; отправляет auth.logout, закрывает соединение, открывает `LoginWindow`).
- **Контент:** шапка высотой 72 (заголовок страницы Title, справа дата вида «24 ноября 2026», для клиента — колокольчик с красным счётчиком непрочитанных, клик → «Уведомления»); ниже ProgressBar занятости и `ScrollViewer` с `ContentControl`, отступ 32.

**Меню по ролям (порядок, подпись, глиф, страница):**

- Customer: Главная (Home, DashboardPage), Счета и операции (Bank, AccountsPage), Перевод (Send, TransferPage), Сервисы (Services, ServicesPage), Мои заявки (Document, MyApplicationsPage), Уведомления (Bell, NotificationsPage, счётчик), Профиль (User, ProfilePage).
- Operator: Заявки (Document, QueuePage, счётчик новых заявок), Клиенты (Users, ClientsPage), Операции (Clock, OperationsPage), Отчёты (Chart, ReportsPage), Профиль (User, ProfilePage).
- Administrator: Обзор (Home, AdminDashboardPage), Пользователи (Users, UsersPage), Каталог сервисов (Services, ServicesAdminPage), Журнал аудита (Document, AuditPage), Профиль (User, ProfilePage).

Первая страница открывается сразу после входа. Потеря соединения: поверх окна показывается панель (фон `OverlayBrush`, карточка по центру: глиф, «Соединение с сервером потеряно», кнопка «Вернуться ко входу»).

Соглашение об именах: страница = `XxxView.xaml` + `XxxViewModel.cs` (в тексте ТЗ «DashboardPage» = `DashboardView` + `DashboardViewModel`; пространства имён по папкам). Для страниц без готового экрана в P0 пункт меню не создаётся до подэтапа, в котором появляется страница.

### 10.4 Экраны клиента (Customer)

Общее для всех страниц со списками: пагинация внизу (`PagerControl`), пустое состояние (`EmptyStateControl`), ProgressBar при загрузке; страницы подписываются на нужные push-события в `LoadAsync` и отписываются в `OnLeave`.

**DashboardPage (Главная), P0.** Приветствие Title по времени суток («Доброе утро/Добрый день/Добрый вечер, {Имя Отчество}»). Ряд карточек счетов (WrapPanel, 300×150, радиус 16, кисти `CardBynBrush` / `CardUsdBrush` / `CardEurBrush`; белый текст: бейдж валюты, номер через AccountNumberFormatter, баланс 28 Bold, «Лимит в сутки: X»); клик открывает AccountsPage с выбранным счётом. Ниже две колонки: слева карточка «Последние операции» (5 последних операций по всем счетам — `accounts.transactions` без `AccountId`, `PageSize=5`; строка: назначение, дата, сумма зелёная «+» или тёмная «−» — знак определяется по принадлежности счетов клиенту: если `ToAccountNumber` свой, а `FromAccountNumber` чужой или null — «+», иначе «−»); справа карточка «Уведомления» (счётчик непрочитанных и 3 последних, ссылка «Все»). События balance.changed и notification.new обновляют данные без перезагрузки страницы.

**AccountsPage (Счета и операции), P0.** Слева (ширина 340) вертикальный список счетов (компактные карточки, выбранная подсвечена PrimaryLight с рамкой Primary). Справа: карточка счёта (номер с кнопкой «Копировать» → тост «Номер скопирован», валюта, баланс 28 Bold, «Потрачено сегодня X из Y» с ProgressBar, при > 80 % цвет Warning, при 100 % Danger); панель фильтров («С», «По» — DatePicker; «Тип»: Все/Перевод/Пополнение; «Статус»: Все/Успешно/Отклонена; кнопки «Применить», «Сбросить», «Экспорт CSV» — последняя в P1); DataGrid: Дата, Тип, Описание, Сумма, Остаток, Статус. Описание: для исходящего «→ {ToClientName} · …{последние 4 цифры}», для входящего «← {FromClientName}», для пополнения «Пополнение счёта», далее назначение серым. Сумма: исходящая −, входящая + (зелёная), отклонённая — серая зачёркнутая. Размер страницы 20.

**Экспорт CSV (P1):** запрос accounts.statement за период фильтра (если даты не заданы — последние 30 дней), `FileDialogService.PickSavePath`, имя `statement_{номер}_{yyyyMMdd}.csv`, кодировка UTF-8 с BOM, разделитель `;`, числа в культуре ru-RU, колонки: `Дата;Тип;Контрагент;Назначение;Сумма;Валюта;Остаток;Статус`. При ошибке «слишком много операций» — тост с текстом сервера.

**TransferPage (Перевод), P0.** Карточка по центру шириной 560. Поля: «Со счёта» (ComboBox своих счетов: «BYN · BY11…0001 · 2 500,00»); переключатель-вкладки «Между своими счетами» / «Другому клиенту»; для первого — «На счёт» (ComboBox своих счетов той же валюты без источника; если нет подходящих — подсказка «Нет другого счёта в этой валюте»); для второго — «Номер счёта получателя» (TextBox, автоматически в верхний регистр, подсказка BY00BSHB0000000000000000); «Сумма» (с суффиксом валюты), под полем серым «Доступно: X · Остаток суточного лимита: Y»; «Назначение» (необязательно, 140). Кнопка «Выполнить перевод» → `ConfirmAsync` со сводкой (счёт-источник, получатель, сумма, назначение) → transfers.execute. Успех: форма заменяется панелью (зелёный круг с галочкой, «Перевод выполнен», сумма, получатель, новый остаток) с кнопками «Новый перевод» и «К истории» (открывает AccountsPage с этим счётом). Бизнес-ошибки (INSUFFICIENT_FUNDS, LIMIT_EXCEEDED, CURRENCY_MISMATCH, NOT_FOUND, VALIDATION) показываются красной плашкой над кнопкой.

**ServicesPage (Сервисы), P0.** Сегментированный переключатель «Каталог» / «Мои сервисы». *Каталог:* строка поиска (задержка ввода 300 мс), ComboBox категории (Все + 5); карточки (WrapPanel, ширина 320, высота от 190): бейдж категории, название 16 SemiBold, описание (до 3 строк), плата («Бесплатно» или «2,50 BYN / мес»), требования серым 12, внизу кнопка: подключена → неактивная «✓ Подключено» (зелёная); есть заявка → неактивная «Заявка на рассмотрении» (жёлтая); иначе PrimaryButton «Подать заявку» → `ConnectServiceDialog` (название, плата, поле «Комментарий» до 300); по успеху тост «Заявка отправлена», карточка обновляется. *Мои сервисы:* DataGrid: Сервис, Категория, Плата, Подключена (дата), Статус (бейдж), кнопка «Отключить» (только Active) → `ConfirmAsync` → services.disconnect.

**MyApplicationsPage (Мои заявки), P0.** Кнопки «Подключить сервис» (переход на каталог) и «Открыть счёт» (`OpenAccountDialog`: ComboBox валюты BYN/USD/EUR, комментарий). Фильтр по статусу (ComboBox). DataGrid: №, Тип, Объект (название сервиса или «Счёт в {валюта}»), Подана, Статус (бейдж), Комментарий оператора (обрезка, подсказка с полным текстом). Событие application.changed обновляет строку.

**NotificationsPage (Уведомления), P1.** Панель: переключатель «Только непрочитанные», кнопка «Отметить все прочитанными». Список карточек: иконка по типу, заголовок (полужирный, если не прочитано), текст, дата (LocalDateConverter), точка непрочитанного; клик по непрочитанному → notifications.markRead; внизу `PagerControl` (размер 20). notification.new добавляет карточку вверху (если первая страница) и показывает тост (тост показывает `ShellViewModel`, а не страница, чтобы он работал на любой странице); счётчики в меню и шапке обновляются.

**ProfilePage (Профиль), P0, для всех ролей.** Карточка «Личные данные»: ФИО, логин, роль (только чтение); для клиента также паспорт и дата рождения (только чтение) и редактируемые Телефон, Email, Адрес с кнопкой «Сохранить» (profile.get / profile.update; у сотрудников этого блока нет). Карточка «Смена пароля»: «Текущий пароль», «Новый пароль», «Повторите новый пароль», «Сменить пароль». Карточка «Сеанс»: дата последнего входа, сервер host:port.

### 10.5 Экраны оператора

**QueuePage (Заявки), P0.** Верх: ComboBox статуса («Все / Новые / В работе / Одобренные / Отклонённые»), строка поиска, кнопка «Обновить»; в меню — счётчик новых заявок (applications.queue со статусом New, берётся TotalCount; увеличивается на 1 при application.created). Мастер-деталь: слева (60 %) DataGrid №, Клиент, Тип, Объект, Подана, Статус; справа (40 %) карточка «Заявка №N»: клиент (кнопка «Карточка клиента» → `ClientDetailDialog`), тип, объект, дата, комментарий клиента, бейдж статуса, оператор и его комментарий. Действия по состоянию: New — «Взять в работу», а также «Одобрить»/«Отклонить»; InReview мной — поле «Комментарий» и кнопки «Одобрить» (SuccessButton), «Отклонить» (DangerButton, комментарий обязателен); InReview другим — пояснение «В работе у {ФИО}»; итоговые — только чтение. Одобрить/отклонить подтверждаются `ConfirmAsync`. application.created: строка добавляется в начало (если подходит под фильтр); тост «Новая заявка №N от {ФИО}» и счётчик +1 показывает `ShellViewModel` (работает на любой странице оператора).

**ClientsPage (Клиенты), P0.** Поиск, фильтр статуса; DataGrid: ФИО, Логин, Телефон, Паспорт, Счетов, Сервисов, Статус, Регистрация; двойной щелчок / кнопка «Открыть» → `ClientDetailDialog` (ширина 760): шапка (ФИО, бейдж статуса, кнопка «Заблокировать»/«Разблокировать» → `BlockReasonDialog` с обязательной причиной ≥ 5 при блокировке), блок контактов, таблица «Счета» (Номер, Валюта, Баланс, Лимит/сутки, кнопки «Пополнить» → `DepositDialog` (сумма, примечание) и «Лимит» → `LimitDialog` (новый лимит)), список «Сервисы» (название + бейдж статуса). После действий данные диалога перезагружаются.

**OperationsPage (Операции), P1.** Фильтры: «С», «По», Тип, Статус, «Номер счёта»; DataGrid: Дата, Тип, Отправитель (ФИО + номер), Получатель, Сумма (с валютой), Статус, Причина отказа, Инициатор; пагинация (размер 20).

**ReportsPage (Отчёты), P2.** Период (DatePicker «С»/«По», быстрые кнопки «7 дней», «30 дней», «Этот месяц»), «Сформировать». Раздел «Заявки»: плитки «Всего», «Одобрено», «Отклонено», «В обработке» (New+InReview), таблица по типам, таблица по дням (Дата, Количество). Раздел «Операции»: плитки «Успешных переводов», «Пополнений», «Отклонённых», таблица по валютам (Валюта, Переводов, Сумма переводов, Пополнений, Сумма пополнений), таблица по дням. Графиков нет.

### 10.6 Экраны администратора

**AdminDashboardPage (Обзор), P1.** Плитки: Пользователей (всего: сумма UsersByRole), Клиентов, Заблокировано, Сервисов (активных/всего), Онлайн-сессий; таблицы «Операции за 7 дней» (Дата, Количество), «Заявки по статусам» и «Пользователи по ролям» (Название, Количество). Кнопка «Обновить» (автообновления по таймеру нет).

**UsersPage (Пользователи), P0.** Поиск, фильтры роли и статуса, кнопка «Добавить сотрудника» → `UserEditDialog` (Логин, ФИО, Роль: Оператор/Администратор, Пароль). DataGrid: Логин, ФИО, Роль (бейдж), Статус (бейдж), Создан, Последний вход, колонка действий из иконок с подсказками: «Изменить» (только сотрудники; диалог ФИО и роль), «Заблокировать/Разблокировать» (не себя; для блокировки — `BlockReasonDialog`), «Сбросить пароль» (`ResetPasswordDialog`, новый пароль). Действия над собой скрыты.

**ServicesAdminPage (Каталог сервисов), P1.** Поиск, кнопка «Добавить сервис»; DataGrid: Название, Категория, Плата, Статус (Активен/Неактивен), Обновлён, действия «Изменить» и «Активировать/Деактивировать». `ServiceEditDialog`: Название, Категория (ComboBox), Плата (BYN/мес), Описание (многострочное, 100 px), Требования, флажок «Активен». Деактивированный сервис в каталоге клиента не показывается, у уже подключённых остаётся.

**AuditPage (Журнал аудита), P0.** Фильтры: «С», «По», «Логин», «Действие» (ComboBox: Все + список из п. 8.7), «Результат»; DataGrid: Время, Пользователь, Действие, Объект (Entity #EntityId), Детали (обрезка, подсказка), Результат (бейдж), IP; размер страницы 50; кнопка «Обновить».

### 10.7 Диалоги и общие правила интерфейса

Диалоги (10 шт., все наследуют `DialogViewModel`): `ConfirmDialog` (внутри `DialogService.ConfirmAsync`), `ConnectServiceDialog`, `OpenAccountDialog`, `ClientDetailDialog`, `DepositDialog`, `LimitDialog`, `BlockReasonDialog`, `UserEditDialog`, `ResetPasswordDialog`, `ServiceEditDialog`. Enter — основная кнопка, Esc — отмена. Ошибки валидации — под полями (ErrorText), серверные — красной плашкой в окне диалога; диалог не закрывается при ошибке. Все тексты на русском. Суммы везде показываются как «1 234,50 BYN». Даты — локальное время. Интерфейс не блокируется на время запроса (асинхронно), кнопки действий на время запроса отключаются. Размеры шрифтов и цвета — только из ресурсов (литералы в разметке запрещены).
## 11. Стиль кода

1. Одна публичная сущность на файл, имя файла = имя типа. Исключения (группы мелких однотипных типов в одном файле, имя файла — как в структуре решения): `Enums.cs`, `Constants.cs`, `Protocol/ActionNames.cs`, `EventNames.cs`, `ErrorCodes.cs`, `AuditActions.cs`, `Dto/*.cs`, `Config/ServerSettings.cs` (классы секций настроек), `Infrastructure/Converters.cs`. Сущности EF — по одному классу на файл. Файл не длиннее ~300 строк; длинный класс делится на `partial` или выносится во вспомогательные классы.
2. File-scoped namespace, совпадающий с папкой. Порядок членов: поля → конструкторы → свойства → публичные методы → приватные методы.
3. Приватные поля `_camelCase`; публичные члены `PascalCase`; параметры и локальные `camelCase`; интерфейсы `IName`; асинхронные методы заканчиваются на `Async`; `CancellationToken ct` — последний параметр.
4. Всегда фигурные скобки; `var` — когда тип очевиден из правой части; `is null` / `is not null`; коллекции — выражения коллекций `[...]`.
5. Без `#region`, без закомментированного кода, без `Console.WriteLine` вне `Log` и `ServerConsole`/`ProtocolTester`.
6. Исключения: бизнес-ошибки — только `ApiException`; пустой `catch` запрещён (минимум лог WARN).
7. Деньги — `decimal`; время — `DateTime.UtcNow`; JSON — только через `Serializer`.
8. XAML: стили и цвета только через `StaticResource`/`DynamicResource` из `Resources/*.xaml`; литералы цветов, размеров шрифтов и кистей в разметке страниц запрещены; отступы — кратно 8 (допустимы 4 и 12); `x:Name` — только при необходимости; привязки `Mode`/`UpdateSourceTrigger` указываются явно, где важно.
9. Код-за-формой — только `InitializeComponent`, перетаскивание окна и передача пароля из `PasswordBox` во ViewModel.
10. Комментарии: краткие, русские, только «зачем»; XML-doc `<summary>` — для каждого публичного типа и публичного метода.
## 12. Нефункциональные требования

- Отклик типовой операции при локальной БД до 1 с; одновременно до 100 соединений (проверка: `load 100 30` в ProtocolTester).
- Сервер не завершается при ошибках запроса, обрыве клиента, некорректном кадре; ресурсы соединения освобождаются.
- Все финансовые изменения — в транзакциях БД; баланс не может стать отрицательным (проверка в коде и CHECK в БД).
- Любой запрос проходит валидацию на сервере независимо от клиента.
- Интерфейс отзывчив: сетевые вызовы только асинхронные, UI-поток не блокируется.
- Слои: «сеть → диспетчер → обработчики → сервисы → данные»; бизнес-логика только на сервере, клиент не обращается к БД.
- Добавление нового действия не требует правки Dispatcher: обработчики объединены в группы `IHandlerGroup` и находятся рефлексией (`Dispatcher.RegisterAll(Assembly)`).

## 13. Тестирование

Ручное функциональное тестирование (смоук + критический путь) и проверка протокола утилитой ProtocolTester. Таблица тест-кейсов (поля: Идентификатор, Приоритет, Модуль, Сценарий, Ожидаемый результат, Статус). Начальный статус «Не выполнен»; после прогона заполняется. Каждый кейс разворачивается в нумерованные шаги с ожидаемым результатом по каждому шагу (в `docs/test-cases.md`).

| ID | Приоритет | Модуль | Сценарий | Ожидаемый результат |
| --- | --- | --- | --- | --- |
| TC1 | P0 | Вход | ivanov / Client123! | Открыто главное окно с меню клиента, тост приветствия |
| TC2 | P0 | Вход | operator / Operator123! | Меню оператора (Заявки, Клиенты, Операции, Отчёты, Профиль; в P0 доступны созданные страницы) |
| TC3 | P0 | Вход | admin / Admin123! | Меню администратора |
| TC4 | P0 | Вход | Верный логин, неверный пароль | «Неверный логин или пароль. Осталось попыток: 2» |
| TC5 | P0 | Вход | Три неверных пароля подряд | ACCOUNT_LOCKED, вход невозможен 5 минут даже с верным паролем |
| TC6 | P0 | Сеть | Вход при остановленном сервере | «Не удалось подключиться к серверу…» |
| TC7 | P0 | Регистрация | Все поля валидны | Успех; вход новым пользователем; есть счёт BYN 0,00 и услуга «Интернет-банкинг» |
| TC8 | P0 | Регистрация | Занятый логин / неверный телефон | «Логин уже занят» / «Телефон в формате +375XXXXXXXXX» |
| TC9 | P0 | Перевод | ivanov → счёт Сидоровой (BY13…0003), 50.00 BYN; второй клиент (sidorova) запущен | Успех, баланс уменьшился; у sidorova тост и баланс вырос без обновления страницы |
| TC10 | P0 | Перевод | Сумма больше баланса | INSUFFICIENT_FUNDS, в истории запись «Отклонена» |
| TC11 | P0 | Перевод | Сумма превышает остаток суточного лимита (сначала уменьшить лимит оператором) | LIMIT_EXCEEDED |
| TC12 | P0 | Перевод | BYN-счёт → номер USD-счёта | CURRENCY_MISMATCH |
| TC13 | P0 | Заявки | ivanov подаёт заявку на «Виртуальная карта» | Заявка New; у оператора тост «Новая заявка» и строка в очереди |
| TC14 | P0 | Заявки | Повторная заявка на ту же услугу | CONFLICT «Заявка уже подана» |
| TC15 | P0 | Заявки | Оператор берёт в работу и одобряет | Статус Approved; услуга в «Мои сервисы»; клиенту push-уведомление |
| TC16 | P0 | Заявки | Оператор отклоняет без комментария | VALIDATION, статус не меняется |
| TC17 | P0 | Заявки | Заявка взята оператором `operator`, оператор `operator2` пытается решить | CONFLICT «Заявка взята в работу оператором …» |
| TC18 | P0 | Операции | Оператор пополняет счёт клиента на 100.00 | Баланс вырос, у клиента push и запись «Пополнение» |
| TC19 | P0 | Блокировка | Оператор блокирует клиента с активной сессией | У клиента окно входа с сообщением; повторный вход — ACCOUNT_BLOCKED |
| TC20 | P0 | Сессии | Вход тем же пользователем со второго клиента | Первая сессия завершена сообщением «Выполнен вход с другого устройства» |
| TC21 | P1 | Сессии | IdleSessionMinutes=1, бездействие | Сессия завершена по неактивности |
| TC22 | P1 | Сеть | Команда `stop` на сервере при открытых клиентах | Клиенты получают сообщение, панель «Соединение потеряно» |
| TC23 | P1 | Выписка | Экспорт выписки CSV | Файл открывается в Excel, колонки и кодировка корректны |
| TC24 | P1 | Администрирование | Админ создаёт сервис, затем деактивирует | Клиент видит сервис в каталоге, после деактивации — нет |
| TC25 | P0 | Роли | ProtocolTester: `login ivanov …`, затем `send users.list {}` | FORBIDDEN, в аудите ACCESS_DENIED |
| TC26 | P0 | Аудит | Админ открывает журнал после TC4, TC9 | Видны LOGIN_FAILED, TRANSFER; фильтры работают |
| TC27 | P1 | Нагрузка | ProtocolTester: `load 100 30` | 0 ошибок, сервер стабилен, `stats` показывает 100 соединений (при MaxConnections = 200) |
| TC28 | P2 | Отчёты | Оператор формирует отчёты за 30 дней | Плитки и таблицы заполнены, числа совпадают с журналом операций |

## 14. Документация проекта (необязательное приложение, P2; генерируется в конце)

Описание устройства и использования готового приложения. Исполнитель выдаёт в `docs/`:

| Файл | Содержание |
| --- | --- |
| `docs/traceability-matrix.md` | Трассировочная матрица: № пожелания → пожелание заказчика → № функции → функциональное требование → Use Case (ВИ-n из п. 4.1) |
| `docs/db-description.md` | Сущности, атрибуты с типами и ключами (таблицы «Атрибут / Тип данных / Описание»), таблица связей 1:N и M:N, перечень требований п. 5.1, описание ключей (простой/составной, естественный/искусственный, альтернативные) |
| `docs/class-descriptions.md` | Описание классов (назначение, поля, свойства, конструкторы, методы) для: Frame, FrameCodec, Session, SessionManager, ClientConnection, Dispatcher, TransferService, NetworkClient, ApiClient |
| `docs/test-cases.md` | Тест-кейсы TC1–TC28 с нумерованными шагами и ожидаемым результатом по каждому шагу, статус «Не выполнен» |
| `docs/diagrams/*.puml` | context, usecase-customer, usecase-operator, usecase-admin, activity-login, activity-transfer, activity-application, er-conceptual, logical-db, physical-db, classes-server, classes-client, deployment, sequence-request-response; блок-схемы flow-login, flow-transfer, flow-application |
| `docs/screens.md` | Список окон и сообщений об ошибках: какое действие вызывает какое окно и сообщение (для скриншотов руководства пользователя) |
| `README.md` | Развёртывание (раздел 15) |

ER-диаграмму в нотации Чена человек рисует вручную в draw.io по описанию из `docs/db-description.md` (PlantUML такую нотацию не поддерживает надёжно); PlantUML-файл `er-conceptual.puml` — вспомогательный вариант.

## 15. Развёртывание и демонстрация

1. Установить Visual Studio 2026 (нагрузки «Разработка классических приложений .NET» и «Хранение и обработка данных»); .NET 10 SDK и LocalDB входят в состав. Или .NET 10 SDK отдельно и SQL Server Express.
2. При необходимости изменить строку подключения в `appsettings.json` сервера.
3. Запуск сервера: `dotnet run --project src/BankHub.Server` (первый запуск создаёт БД и демо-данные). Если схема БД изменилась после первого запуска: `dotnet run --project src/BankHub.Server -- --recreate-db` (БД пересоздаётся, демо-данные загружаются заново). Разрешить порт 5050 в брандмауэре, если клиент на другой машине.
4. Запуск клиента: `dotnet run --project src/BankHub.Client` или F5 в Visual Studio (несколько экземпляров — для демонстрации). В `client.settings.json` или на экране входа указать адрес сервера.
5. Сценарий демонстрации на защите (5–7 минут): запуск сервера и трёх клиентов (ivanov, sidorova, operator) → перевод Иванов → Сидорова (мгновенное уведомление и обновление баланса) → заявка Иванова → push оператору → одобрение → push клиенту → блокировка клиента → завершение сессии → администратор: журнал аудита → команды `sessions`, `stats` и `stop` в консоли сервера; при необходимости `load 100 30` в ProtocolTester.
6. Руководство пользователя (`docs/screens.md`): по экранам из раздела 10 со скриншотами и примерами сообщений об ошибках.

### 15.1 Демонстрация сетевой работы

Цель — наглядно показать, что приложение действительно сетевое: два независимых процесса обмениваются по TCP собственным протоколом, сервер обслуживает несколько клиентов одновременно и сам отправляет им события.

| Что показать | Чем показать |
| --- | --- |
| Сервер и клиент — разные процессы, связь только по сокету | Запущенные консоль сервера и окна клиента; команда `netstat -ano` в консоли Windows: среди строк с портом 5050 видны `LISTENING` и `ESTABLISHED` с адресами и портами клиентов |
| Собственный протокол поверх TCP | Wireshark (с Npcap), интерфейс «Adapter for loopback traffic capture» при работе на одном компьютере или сетевой интерфейс при двух компьютерах; фильтр `tcp.port == 5050`; Follow TCP Stream: перед каждым JSON-телом 4 байта длины, затем читаемый текст кадра (шифрования нет, TLS вне объёма) |
| Сервер не зависит от WPF-клиента | `ProtocolTester`: `ping`, `login ivanov Client123!`, `send accounts.my {}` — ответ приходит в консоль без графического интерфейса |
| Одновременная обработка клиентов | `ProtocolTester`: `load 100 30` (100 соединений, 30 секунд); в консоли сервера `stats` показывает число соединений, запросов, байт принято/отправлено |
| Состояние на сервере | Консольные команды сервера: `sessions` (кто подключён, с какого адреса), `stats`, `kick <login>` |
| Серверные push-события | Оператор одобряет заявку в одном окне, у клиента в другом окне мгновенно появляется уведомление без запроса со стороны клиента; в Wireshark виден кадр `"type":"push"` |
| Обработка обрыва и таймаутов | Команда `stop` на сервере: клиенты получают `session.terminated`, затем панель «Соединение потеряно»; `TC21` (простой сессии) |
| Работа через сеть, а не через localhost | Сервер на одном компьютере, клиент на другом: на сервере `ipconfig` (IPv4-адрес), правило брандмауэра `netsh advfirewall firewall add rule name="BankServiceHub" dir=in action=allow protocol=TCP localport=5050` (от имени администратора), на клиенте в `client.settings.json` или на экране входа указать IP сервера; проверка связи `Test-NetConnection <IP> -Port 5050` в PowerShell |

Рекомендуемый порядок: показать `netstat` и консоль сервера → два клиента и перевод → Wireshark с кадром запроса, ответа и push → `ProtocolTester` с `load 100 30` → при наличии второго компьютера подключение с него.


## 16. План генерации по подэтапам и передача работы

**Генерация кода начинается только после утверждения ТЗ и явной команды заказчика.** За одно сообщение выполняется ровно один подэтап. Сборка проверяется человеком после каждого подэтапа (кроме отмеченных); решение должно собираться. Подэтапы не объединяются (см. п. 16.1.1).

### 16.1 Подэтапы

| Подэтап | Приор. | Содержимое | Проверка человеком |
| --- | --- | --- | --- |
| S0 | P0 | `BankServiceHub.slnx`, `global.json`, `Directory.Build.props`, `.editorconfig`, `.gitignore`, `.csproj` для Shared, Server, ProtocolTester; временные `Program.cs` для Server и ProtocolTester (одна строка вывода); начальный `STATE.md`, `README.md` (заготовка) | Сборка пустого решения |
| S1a | P0 | Shared: `Enums.cs`, `Constants.cs`, `Protocol/*` (Frame, FrameCodec, Serializer, ActionNames, EventNames, ErrorCodes, AuditActions, ApiException) | Сборка |
| S1b | P0 | Shared: `Dto/*`, `Validation/Validators.cs` | Сборка |
| S2a | P0 | Server: `Config/ServerSettings.cs`, `Data/Entities/*`, `Data/BankDbContext.cs` | Сборка |
| S2b | P0 | Server: `PasswordHasher`, `AccountNumberGenerator`, `Data/DbSeeder.cs`, `appsettings.json` | Сборка |
| S3a | P0 | Server: `Logging/Log.cs`, `Net/ServerStats.cs`, `Services/AuditService.cs`, `Net/Session.cs`, `Net/ClientConnection.cs`, `Net/SessionManager.cs` | Сборка |
| S3b | P0 | Server: `Services/NotificationService.cs`, `Net/ServerServices.cs`, `Net/RequestContext.cs`, `Net/IHandlerGroup.cs`, `Net/Dispatcher.cs`, `Handlers/SystemHandlers.cs` (sys.ping) | Сборка |
| S3c | P0 | Server: `Net/TcpServer.cs`, `Logging/ServerConsole.cs`, `Program.cs` (окончательный, с ключом `--recreate-db`) | Запуск: БД создана, баннер, `help`, `stats` |
| S3d | P0 | ProtocolTester: `Program.cs` (команды ping, login, send, push, load) | `ping` и `load 10 5` против сервера |
| S4a | P0 | Handlers: `AuthHandlers`, `ProfileHandlers` | Проверка через ProtocolTester: login, register, logout |
| S4b | P0 | `Services/TransferService.cs` | Сборка |
| S4c | P0 | Handlers: `AccountHandlers` (**эталон обработчика**), `TransferHandlers` | Через ProtocolTester: accounts.my, transfers.execute |
| S4d | P0 | Handlers: `NotificationHandlers`, `ServiceHandlers` | Сборка |
| S5a | P0 | Handlers: `ApplicationHandlers` | Сборка |
| S5b | P0 | Handlers: `ClientHandlers`, `OperationHandlers` | Сборка |
| S6a | P0 | Handlers: `ReportHandlers` | Сборка |
| S6b | P0 | Handlers: `UserHandlers`, `AuditHandlers` — серверная часть завершена | Сборка |
| S6c | P0 | ProtocolTester: `Program.cs` (дополнение командой `smoke`, допускается переписать файл) | `smoke`: все 40 действий OK; TC25 |
| S7a | P0 | Client: `.csproj` (добавить в `.slnx`), `App.xaml(.cs)` (минимальные, с культурой ru-RU), `client.settings.json`, `Resources/Colors.xaml`, `Icons.xaml`, `Typography.xaml`, `Templates.xaml` (пустой словарь) | Сборка |
| S7b | P0 | Client: `Resources/Buttons.xaml`, `Inputs.xaml`, `DataGrid.xaml`, подключение в `App.xaml` | Сборка |
| S7c | P0 | Client Infrastructure: `ViewModelBase`, `RelayCommand`, `AsyncRelayCommand`, `PageViewModel`, `DialogViewModel`, `PagerViewModel`, `Converters`, `Hint`, `AppState` | Сборка |
| S7d | P0 | Client: `DialogService`, `DialogWindow.xaml(.cs)`, `ToastService`, `FileDialogService`, `Views/Controls/PagerControl`, `EmptyStateControl` | Сборка |
| S8a | P0 | Client: `Network/NetworkClient.cs`, `Network/ApiClient.cs` | Сборка |
| S8b | P0 | Client: `RegisterView` + `RegisterViewModel` | Сборка |
| S8c | P0 | Client: `LoginWindow` + `LoginViewModel`, `App.xaml(.cs)` (запуск LoginWindow, обработка session.terminated; после успешного входа временно показывается тост) | Вход и регистрация работают |
| S8d | P0 | Client: `MainWindow`, `ShellViewModel`, `MenuItemViewModel`, `MenuCatalog`, панель потери соединения, `App.xaml(.cs)` (окончательный: после входа открывается MainWindow) | Вход открывает оболочку, выход работает |
| S9a | P0 | `ProfileView` + `ProfileViewModel` (первая страница; **эталон страницы**), пункт меню | Профиль, смена пароля |
| S9b | P0 | `DashboardView` + `DashboardViewModel` | Главная клиента |
| S9c | P0 | `AccountsView` + `AccountsViewModel` (без экспорта CSV) | История, фильтры |
| S9d | P0 | `TransferView` + `TransferViewModel` | TC9–TC12 |
| S9e | P0 | `ServicesView` + `ServicesViewModel`, `ConnectServiceDialog` | Каталог, заявка |
| S9f | P0 | `MyApplicationsView` + `MyApplicationsViewModel`, `OpenAccountDialog` | Заявки клиента |
| S10a | P0 | Диалоги оператора: `DepositDialog` (**эталон диалога**), `LimitDialog`, `BlockReasonDialog` | Сборка |
| S10b | P0 | `ClientsView` + `ClientsViewModel`, `ClientDetailDialog` | Оператор: клиенты, пополнение, блокировка |
| S10c | P0 | `QueueView` + `QueueViewModel` | TC13–TC17 |
| S11a | P0 | `UsersView` + `UsersViewModel`, `UserEditDialog`, `ResetPasswordDialog` | Админ: пользователи |
| S11b | P0 | `AuditView` + `AuditViewModel` | TC26. **Конец P0: прогон TC1–TC20, TC25, TC26** |
| S12a | P1 | `NotificationsView` + `NotificationsViewModel` | Уведомления |
| S12b | P1 | `OperationsView` + `OperationsViewModel` | Журнал операций |
| S12c | P1 | `ServicesAdminView` + `ServicesAdminViewModel`, `ServiceEditDialog` | TC24 |
| S12d | P1 | `AdminDashboardView` + `AdminDashboardViewModel` | Обзор |
| S12e | P1 | Экспорт CSV в `AccountsView`/`AccountsViewModel` (допускается правка этих файлов) | TC23 |
| S13 | P2 | `ReportsView` + `ReportsViewModel` | TC28 |
| S14a | P2 | `README.md`, `docs/test-cases.md`, `docs/db-description.md` | — |
| S14b | P2 | `docs/traceability-matrix.md`, `docs/class-descriptions.md`, `docs/screens.md` | — |
| S14c | P2 | `docs/diagrams/*.puml` (в несколько сообщений по 4–5 диаграмм) | Рендер PlantUML |
| S15 | P2 | Итоговое ревью: сверка с ТЗ, список расхождений | — |

**Допустимые переписывания ранее выданных файлов** (единственные исключения из правила 7): `Server/Program.cs` (S0 → S3c), `ProtocolTester/Program.cs` (S0 → S3d → S6c), `BankServiceHub.slnx` (добавление клиента в S7a), `App.xaml(.cs)` (S7a → S7b → S8c → S8d), `Templates.xaml` и `MenuCatalog.cs` (дополняются на каждом подэтапе новой страницы или диалога: добавляются только новые строки), `AccountsView`/`AccountsViewModel` (S12e). Всё остальное — по правилу 7.

### 16.1.1 Какие разделы ТЗ читать на каждом подэтапе

Чтобы при передаче работы не прикладывать ТЗ целиком, для каждого подэтапа достаточно перечисленных разделов. **Всегда прикладываются:** раздел 0 (правила), раздел 11 (стиль кода), STATE.md, файлы Shared (начиная с S1b) и эталоны из STATE.md. Для клиентских подэтапов (S7a и далее) дополнительно всегда нужен п. 9.2. Ссылки вида «7 (auth.*)» означают строки таблицы раздела 7 для этих действий; «5 (Accounts)» — описание таблицы в разделе 5.

| Подэтап | Дополнительно читать |
| --- | --- |
| S0 | 2, 15 |
| S1a | 3.3, 3.3.1, 6.1, 6.2, 6.5, 6.6, 7.1, 8.7, 9.0 |
| S1b | 6.3, 6.4 |
| S2a | 3.8, 5, 6.1, 9.1 (ServerSettings) |
| S2b | 3.7, 5.2, 9.1 (PasswordHasher, AccountNumberGenerator) |
| S3a | 3.4, 3.5, 3.6, 8.7, 8.8, 9.1 |
| S3b | 3.5, 7 (введение, sys.ping), 7.1, 9.1 |
| S3c | 3.1, 3.2, 3.2.1, 3.4, 3.8, 8.8, 9.1, 15 (ключ --recreate-db) |
| S3d | 3.3, 9.0, 9.3 |
| S4a | 5 (Users, Clients), 6.4, 7 (auth.*, profile.*), 8.1, 8.2, 9.1 (шаблон обработчика) |
| S4b | 5 (Accounts, Transactions), 8.3, 8.5, 9.1 (TransferService) |
| S4c | 7 (accounts.*, transfers.*), 9.1 (шаблон обработчика) |
| S4d | 5 (Services, ClientServices, Notifications), 7 (notifications.*, services.*), 9.1 |
| S5a | 5 (Applications), 7 (applications.*), 8.4, 9.1 |
| S5b | 7 (clients.*, operations.*), 8.6, 9.1 |
| S6a | 6.3 (отчёты), 7 (reports.*), 9.1 |
| S6b | 5 (Users, AuditLogs), 7 (users.*, audit.*), 8.6, 8.7, 9.1 |
| S6c | 7 (все действия), 9.3 |
| S7a | 2, 10.1 (культура), 10.2 (Colors, Icons, Typography) |
| S7b | 10.2 (стили кнопок, полей, DataGrid; правило шаблонов) |
| S7c | 10.1 |
| S7d | 10.1, 10.2, 10.7 |
| S8a | 3.3, 7 (введение), 9.0, 10.1 |
| S8b | 6.4, 10.2, 10.3 (регистрация) |
| S8c | 10.2, 10.3 (вход) |
| S8d | 10.2, 10.3 (MainWindow, меню) |
| S9a | 6.4, 10.2, 10.4 (Профиль), паттерн страницы из 9.2 |
| S9b | 7.1, 10.2, 10.4 (Главная) |
| S9c | 6.3 (счета и операции), 10.2, 10.4 (Счета и операции) |
| S9d | 8.3, 10.2, 10.4 (Перевод) |
| S9e | 8.4, 10.2, 10.4 (Сервисы), 10.7 |
| S9f | 8.4, 10.2, 10.4 (Мои заявки), 10.7 |
| S10a | 8.5, 8.6, 10.2, 10.5 (Клиенты: диалоги), 10.7 |
| S10b | 8.5, 8.6, 10.2, 10.5 (Клиенты), 10.7 |
| S10c | 7.1, 8.4, 10.2, 10.5 (Заявки) |
| S11a | 8.6, 10.2, 10.6 (Пользователи), 10.7 |
| S11b | 8.7, 10.2, 10.6 (Журнал аудита) |
| S12a | 7.1, 10.2, 10.4 (Уведомления) |
| S12b | 10.2, 10.5 (Операции) |
| S12c | 10.2, 10.6 (Каталог сервисов), 10.7 |
| S12d | 10.2, 10.6 (Обзор) |
| S12e | 10.4 (Экспорт CSV), файлы AccountsView/AccountsViewModel |
| S13 | 6.3 (отчёты), 10.2, 10.5 (Отчёты) |
| S14a–S14c | 4.1, 5, 5.1, 9, 13, 14, 15 |
| S15 | всё ТЗ и STATE.md |

Подэтапы не объединяются. Если исполнитель считает, что соседние подэтапы помещаются в один ответ, он спрашивает об этом заказчика перед началом; без явного согласия выполняется один подэтап.

### 16.2 Передача другой нейросети

Шаблон сообщения: «Ты продолжаешь реализацию проекта по приложенному ТЗ (v1.5). Приложены: разделы ТЗ для этого подэтапа (таблица п. 16.1.1), STATE.md с выполненными подэтапами, файлы BankHub.Shared (контракт), эталонные файлы из раздела "Эталоны" STATE.md и файлы, от которых зависит следующий подэтап. Сначала НЕ пиши код: коротко своими словами перечисли (1) стек и платформу, (2) шаблон обработчика сервера и шаблон страницы клиента, (3) правила стиля из раздела 11, (4) какие записи есть в разделе «Накопленный опыт» STATE.md и как ты их учтёшь, (5) какой подэтап и какие файлы ты выдашь. После моего подтверждения выполни подэтап N. Не изменяй выданные файлы (исключения — раздел 16.1). Имена и сигнатуры бери из ТЗ (раздел 9) и из файлов Shared. Файлы выдавай полностью, без пропусков. В конце выдай обновлённый STATE.md».

**Проверка пересказа (человек):** пересказ должен содержать: `.NET 10 / C# 14`, `net10.0-windows` для клиента, file-scoped namespace, `_camelCase` для приватных полей, `ServerServices` вместо DI, `IHandlerGroup` + `Dispatcher.Register`, `PageViewModel` + `LoadAsync`/`OnLeave`, диалоги через `DialogService` без собственных кнопок, запрет литералов цветов в XAML, краткое содержание записей «Накопленного опыта» (если они есть). Если что-то перепутано — поправить и повторить пересказ, только затем давать задание.

К сообщению прикладываются: разделы ТЗ по таблице п. 16.1.1 (либо ТЗ целиком, если помещается в контекст), STATE.md, файлы Shared (`Enums.cs`, `Constants.cs`, `Protocol/*`, `Dto/*`, `Validators.cs`), эталоны (после их появления), файлы-зависимости подэтапа (перечислены в STATE.md → «Следующий шаг → зависит от»).

### 16.3 Шаблон STATE.md

Исполнитель ведёт файл и выдаёт целиком после каждого подэтапа.

```markdown
# STATE
## Статус подэтапов
| Подэтап | Статус (не начат / в работе / готов) | Примечание |
(все подэтапы из п. 16.1)
## Выданные файлы
(путь на строку; изменённые позже — с пометкой и причиной)
## Индекс публичного API
(по файлам: класс — публичные члены, одна сигнатура в строке; заполняется для всех выданных файлов, кроме Shared DTO; для Shared — только список имён типов. Размер индекса не более ~250 строк: для файлов, выданных более трёх подэтапов назад, оставлять одну строку на файл — имя класса и назначение; полные сигнатуры хранятся в контракте раздела 9 и в самих файлах.)
## Эталоны
- Обработчик сервера: Handlers/AccountHandlers.cs (после S4c)
- Страница клиента: Views/Pages/ProfileView.xaml + ViewModels/Pages/ProfileViewModel.cs (после S9a)
- Диалог клиента: Views/Dialogs/DepositDialogView.xaml + ViewModels/Dialogs/DepositDialogViewModel.cs (после S10a)
## Принятые соглашения
(фактически принятые мелкие решения: форматы, имена, порядок; одна строка на решение)
## Накопленный опыт
(ошибки компиляции/запуска и обходные пути; одна запись на случай, новые добавляются в конец, старые не удаляются)
| № | Подэтап | Симптом (текст ошибки) | Причина | Исправление | Файлы |
## Решения и отклонения от ТЗ
(пусто, если нет; формат: «что — почему — где»)
## Предложения (не реализованы)
## Известные проблемы
## Следующий шаг
(подэтап; первые файлы; зависит от: список файлов, которые нужно приложить)
```

### 16.4 Критерии приёмки

- **P0:** решение собирается без ошибок; сервер стартует, создаёт БД и демо-данные; `smoke` в ProtocolTester проходит для всех 40 действий; каждое действие раздела 7 реализовано и ограничено ролями; проходят TC1–TC20, TC25, TC26; экраны P0 присутствуют и оформлены по п. 10.2; в коде нет заглушек и литералов цветов в разметке страниц.
- **P1:** дополнительно проходят TC21–TC24, TC27; экраны P1 присутствуют.
- **P2:** проходит TC28; выданы материалы раздела 14.
- STATE.md не содержит отклонений от ТЗ либо каждое отклонение обосновано; каждая исправленная ошибка сборки или запуска отражена в разделе «Накопленный опыт».

Итоговые показатели проекта: 9 таблиц (около 80 столбцов), 3НФ с обоснованной денормализацией, 40 действий протокола, 5 событий push, 3 роли, 39 вариантов использования, 28 тест-кейсов.

## Приложение. История версий

- **1.5 (27.11.2026):** правило 13 и раздел «Накопленный опыт» в STATE.md (ошибки компиляции и обходные пути фиксируются и учитываются следующими исполнителями); обновлены п. 0 (правило 2), п. 0.2, п. 16.2, п. 16.3, п. 16.4.

- **1.4 (27.11.2026):** исключения из правила «одна сущность на файл» (п. 11.1); п. 9.0 — сигнатуры `Serializer`, `Frame`, `FrameCodec`, `ApiException`; уточнено правило о публичных членах вне раздела 9; `MaxConnections` = 200; ключ сервера `--recreate-db` и правило пересоздания БД; стили клиента разбиты на `Typography/Buttons/Inputs/DataGrid.xaml`; правило шаблонов для ComboBox, DatePicker, DataGrid; культура ru-RU; крупные подэтапы разделены (S4b–S4d, S7a–S7d, S8b–S8d, S10a–S10c); таблица 16.1.1 дополнена.
- **1.3 (25.11.2026):** платформа .NET 10, таблица 16.1.1, раздел 15.1 (демонстрация сетевой работы), раздел 14 (документация).
- **1.2:** контракт внутренних API (раздел 9), приоритеты P0/P1/P2, ProtocolTester, подэтапы вместо этапов.

