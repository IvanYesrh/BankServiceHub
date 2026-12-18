# Описание ключевых классов

Документ описывает двадцать классов, определяющих работу сетевого ядра: протокол (`Frame`, `FrameCodec`), серверную обработку соединений и сессий (`Session`, `SessionManager`, `ClientConnection`, `Dispatcher`), денежные операции (`TransferService`), расчёты с клиентами за сервисы (`BillingService`, расширения S16a и S16b), комиссию за перевод (`CommissionCalculator`, расширение S16c), уведомления и SMS-информирование (`NotificationService`, расширение S16d), выписку как документ (`StatementDocuments`, расширение S16e), одноразовые коды подтверждения (`OtpService`, расширение S16f), платежи в пользу поставщиков услуг (`PaymentService`, расширение S16h), автоплатежи по расписанию (`AutoPaymentScheduler`, расширение S16i), виртуальные карты (`CardService`, расширение S16j), ключ идемпотентности и проверку схемы БД (`RequestKey`, `SchemaGuard`, расширение S17), аналитику (`AnalyticsHandlers`, расширение S17), графики клиента (`ChartControl`, расширение S17) и клиентскую сетевую часть (`NetworkClient`, `ApiClient`). Для каждого класса указаны назначение, поля, свойства, конструкторы и методы.

Общие соглашения проекта: пространства имён повторяют папки, классы `sealed`, XML-документация и сообщения на русском, даты — UTC, асинхронные методы завершаются `Async` и принимают `CancellationToken` последним параметром (где он нужен).

## 1. Frame — кадр протокола

**Файл:** `src/BankHub.Shared/Protocol/Frame.cs`, пространство имён `BankHub.Shared.Protocol`.

**Назначение:** единица обмена между клиентом и сервером. Один кадр — один запрос (`type = "req"`), один ответ (`"res"`) или одно серверное событие (`"push"`). Класс только хранит данные и умеет создавать кадры нужного вида; сериализацией занимается `Serializer`, передачей — `FrameCodec`.

**Поля (константы):**

| Член | Вид | Назначение |
| --- | --- | --- |
| `TypeRequest` | `private const string` = `"req"` | значение `Type` для запроса |
| `TypeResponse` | `private const string` = `"res"` | значение `Type` для ответа |
| `TypePush` | `private const string` = `"push"` | значение `Type` для push-события |

**Свойства:**

| Свойство | Тип | Назначение |
| --- | --- | --- |
| `Type` | `string` | тип кадра: `req`, `res`, `push` |
| `Id` | `string?` | идентификатор запроса; в ответе совпадает с идентификатором запроса |
| `Action` | `string?` | имя действия (только в запросе) |
| `Event` | `string?` | имя события (только в push) |
| `Token` | `string?` | токен сессии (в запросе, кроме `auth.login`, `auth.register`, `sys.ping`) |
| `Ok` | `bool?` | признак успеха (только в ответе) |
| `ErrorCode` | `string?` | код ошибки при `ok = false` |
| `Message` | `string?` | сообщение об ошибке на русском |
| `Payload` | `JsonElement?` | данные: параметры запроса, результат или данные события |

**Конструктор:** неявный (без параметров) — объект заполняется свойствами при десериализации и в фабричных методах.

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `CreateRequest(string action, object? payload, string? token)` | `Frame` | создаёт запрос с новым `Id` (GUID `N`), `Type = "req"` |
| `CreateOk(string id, object? payload)` | `Frame` | успешный ответ с `Ok = true` |
| `CreateError(string id, string errorCode, string message)` | `Frame` | ответ с ошибкой: `Ok = false`, `ErrorCode`, `Message` |
| `CreatePush(string eventName, object? payload)` | `Frame` | push-кадр: `Type = "push"`, заполнено `Event` |
| `ToPayload(object? payload)` | `JsonElement?` (private static) | превращает объект в `JsonElement` через `Serializer`; `null` остаётся `null` |

**Особенности:** свойства, не относящиеся к типу кадра, остаются `null` и не пишутся в JSON (настройка сериализатора «null не пишется»). Именно поэтому один класс обслуживает все три вида кадров.

## 2. FrameCodec — кодек кадров

**Файл:** `src/BankHub.Shared/Protocol/FrameCodec.cs`, пространство имён `BankHub.Shared.Protocol`.

**Назначение:** единственное место, где кадр превращается в байты и обратно. Формат: 4 байта длины тела в big-endian, затем тело — JSON UTF-8.

**Поля:** `HeaderSize` — `private const int` = 4 (размер префикса длины).

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `WriteFrameAsync(Stream stream, Frame frame, CancellationToken ct = default)` | `Task<int>` | сериализует кадр, проверяет размер, пишет префикс и тело одним вызовом `WriteAsync`; возвращает число записанных байт |
| `ReadFrameAsync(Stream stream, Action<int>? onBytesRead = null, CancellationToken ct = default)` | `Task<Frame?>` | читает ровно один кадр; `null` — поток корректно закрыт между кадрами; `onBytesRead` вызывается один раз после целого кадра |
| `ReadExactAsync(Stream stream, byte[] buffer, int count, CancellationToken ct)` | `Task<bool>` (private static) | дочитывает буфер до конца; `false`, если поток закрылся до первого байта |

**Исключения:** `InvalidOperationException` — кадр больше `Constants.MaxFrameBytes` при записи; `InvalidDataException` — недопустимая длина или некорректный JSON при чтении; `EndOfStreamException` — поток закрыт посреди кадра.

**Особенности:** буферы берутся из `ArrayPool<byte>` и возвращаются в `finally`; тело читается с контролем длины, поэтому «мусорный» префикс не приводит к выделению гигантского массива. Оба метода используются и сервером (`ClientConnection`), и клиентом (`NetworkClient`), и утилитой `ProtocolTester`.

## 3. Session — сессия пользователя

**Файл:** `src/BankHub.Server/Net/Session.cs`, пространство имён `BankHub.Server.Net`.

**Назначение:** данные авторизованного пользователя, привязанного к конкретному TCP-соединению. Создаётся только через `SessionManager.Create`.

**Свойства:**

| Свойство | Тип | Назначение |
| --- | --- | --- |
| `Token` | `string` (`required`) | токен сессии — GUID в формате `N` |
| `UserId` | `int` (`required`) | идентификатор пользователя |
| `Login` | `string` (`required`) | логин |
| `Role` | `Role` (`required`) | роль: Customer, Operator, Administrator |
| `FullName` | `string` (`required`) | ФИО для журналов и отчётов |
| `ClientId` | `int?` | профиль клиента (только для роли Customer) |
| `Connection` | `ClientConnection` (`required`) | соединение, которому принадлежит сессия |
| `CreatedAt` | `DateTime` | время создания (UTC), по умолчанию `DateTime.UtcNow` |
| `LastActivityAt` | `DateTime` | время последнего запроса (UTC); `sys.ping` его не обновляет |

**Конструктор:** неявный; обязательные свойства задаются инициализаторами (`required`), что не даёт создать сессию без токена, роли и соединения.

**Особенности:** сессия не хранит пароль и не переживает перезапуск сервера; срок жизни определяется `SessionManager` и настройками `IdleSessionMinutes`.

## 4. SessionManager — хранилище сессий и рассылка событий

**Файл:** `src/BankHub.Server/Net/SessionManager.cs`, пространство имён `BankHub.Server.Net`.

**Назначение:** хранит активные сессии в двух индексах (по токену и по пользователю), обеспечивает правило «одна сессия на пользователя», завершает сессии с push-уведомлением и рассылает события `notification.new`, `balance.changed`, `application.changed`, `application.created`, `session.terminated`.

**Поля:**

| Поле | Тип | Назначение |
| --- | --- | --- |
| `_byToken` | `ConcurrentDictionary<string, Session>` | поиск сессии по токену |
| `_byUserId` | `ConcurrentDictionary<int, Session>` | поиск сессии по пользователю (одна активная) |
| `_audit` | `AuditService` | запись причин завершения сессий |

**Свойства:** `Count` (`int`) — число активных сессий (используется консолью и статистикой).

**Конструктор:** `SessionManager(AuditService audit)` — сервис аудита обязателен.

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `Create(int userId, string login, Role role, string fullName, int? clientId, ClientConnection connection)` | `Session` | создаёт сессию, удаляя прежнюю сессию пользователя и сессию этого соединения без push; записывает в оба индекса и в `connection.Session` |
| `GetByToken(string token)` | `Session?` | поиск по токену |
| `GetByUserId(int userId)` | `Session?` | сессия пользователя, если он в сети |
| `All()` | `IReadOnlyCollection<Session>` | снимок всех сессий (для команды `sessions`) |
| `Remove(Session session)` | `void` | удаляет сессию из индексов и отвязывает от соединения |
| `TerminateAsync(Session session, string reason, string? auditAction, bool closeConnection = false)` | `Task` | удаляет сессию, шлёт push `session.terminated` с причиной, при необходимости пишет аудит и закрывает соединение |
| `TerminateUserAsync(int userId, string reason, string? auditAction)` | `Task` | завершает сессию пользователя, если он в сети |
| `SendToUserAsync(int userId, string eventName, object payload)` | `Task` | push конкретному пользователю; офлайн-пользователь пропускается |
| `SendToRoleAsync(Role role, string eventName, object payload)` | `Task` | push всем онлайн-пользователям роли (например, операторам о новой заявке) |
| `TerminateAllAsync(string reason)` | `Task` | завершает все сессии с закрытием соединений (команда `stop`) |
| `SafeSendAsync(Session session, Frame frame)` | `Task` (private static) | отправка push с подавлением ошибок ввода-вывода: обрыв соединения не должен ломать рассылку остальным |

**Особенности:** правило «одна сессия на пользователя» реализовано в `Create`, а push о замене отправляет вызывающий код (обработчик `auth.login`) до создания новой сессии — так клиент узнаёт причину «Выполнен вход с другого устройства».

## 5. ClientConnection — одно TCP-соединение

**Файл:** `src/BankHub.Server/Net/ClientConnection.cs`, пространство имён `BankHub.Server.Net`.

**Назначение:** обслуживает один принятый сокет: читает кадры-запросы с таймаутом, передаёт их диспетчеру, пишет ответы и push, считает байты и запросы, закрывает соединение и сообщает об этом серверу.

**Поля:**

| Поле | Тип | Назначение |
| --- | --- | --- |
| `_client` | `TcpClient` | сокет соединения |
| `_stream` | `NetworkStream` | поток чтения и записи |
| `_handler` | `Func<Frame, ClientConnection, Task<Frame>>` | обработчик запроса (`Dispatcher.HandleAsync`), передан делегатом |
| `_stats` | `ServerStats` | счётчики соединений, запросов, байт |
| `_settings` | `ServerSection` | настройки (`ReadTimeoutSeconds`) |
| `_writeLock` | `SemaphoreSlim(1, 1)` | сериализует запись: ответы и push не перемешиваются |
| `_cts` | `CancellationTokenSource` | отмена чтения при закрытии |
| `_lastReceivedTicks` | `long` | время последнего кадра (UTC, тики) |
| `_closed` | `int` | флаг закрытия (0/1), меняется через `Interlocked` |

**Конструктор:** `ClientConnection(TcpClient client, Func<Frame, ClientConnection, Task<Frame>> handler, ServerStats stats, ServerSection settings)` — включает `NoDelay` и `KeepAlive`, запоминает `RemoteAddress` до закрытия сокета и генерирует короткий `Id`.

**Свойства:**

| Свойство | Тип | Назначение |
| --- | --- | --- |
| `OnClosed` | `Func<ClientConnection, Task>?` | вызывается один раз в конце `RunAsync` (сервер удаляет сессию и пишет аудит `DISCONNECT`) |
| `Id` | `string` | короткий идентификатор для логов |
| `RemoteAddress` | `string` | адрес клиента `ip:port` |
| `Session` | `Session?` | сессия, созданная на этом соединении (`null` до входа) |
| `LastReceivedAt` | `DateTime` | время последнего кадра (UTC) |

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `SendAsync(Frame frame, CancellationToken ct = default)` | `Task` | запись кадра под блокировкой; в закрытое соединение запись молча пропускается |
| `RunAsync(CancellationToken ct)` | `Task` | цикл обработки: читает кадры, обновляет время активности, отвечает на запросы последовательно; любая ошибка ввода-вывода или протокола закрывает только это соединение |
| `Close()` | `void` | идемпотентное закрытие: отменяет чтение и закрывает сокет |
| `ReadWithTimeoutAsync(CancellationToken ct)` | `Task<Frame?>` (private) | чтение кадра с `CancelAfter(ReadTimeoutSeconds)` |
| `HandleSafeAsync(Frame request)` | `Task<Frame>` (private) | вызов обработчика с подстраховкой: исключение превращается в ответ с ошибкой |
| `NotifyClosedAsync()` | `Task` (private) | однократный вызов `OnClosed` |

**Особенности:** запросы одного соединения обрабатываются строго по очереди — это упрощает порядок ответов и не мешает параллельности между соединениями. Флаг `_closed` проверяется дважды (до и после получения блокировки записи), чтобы не писать в закрытый поток.

## 6. Dispatcher — маршрутизация запросов

**Файл:** `src/BankHub.Server/Net/Dispatcher.cs`, пространство имён `BankHub.Server.Net`.

**Назначение:** реестр действий протокола и единая точка проверок: действие известно → токен принадлежит этому соединению → роль допустима → обработчик вызывается. Все исключения превращаются в кадр-ответ, поэтому сервер не падает из-за одного запроса.

**Поля:**

| Поле | Тип | Назначение |
| --- | --- | --- |
| `_services` | `ServerServices` | сервисы, передаваемые обработчикам и контексту запроса |
| `_routes` | `Dictionary<string, Route>` | маршруты по имени действия (`StringComparer.Ordinal`) |

**Вложенный тип:** `Route(Role[]? Roles, Func<RequestContext, Task<object?>> Handler)` — `private sealed record`; `Roles = null` означает анонимный доступ.

**Конструктор:** `Dispatcher(ServerServices services)`.

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `Register(string action, Role[]? roles, Func<RequestContext, Task<object?>> handler)` | `void` | регистрирует действие; повторная регистрация — `InvalidOperationException` |
| `RegisterAll(Assembly assembly)` | `void` | находит все `IHandlerGroup` в сборке, создаёт их через `Activator.CreateInstance(type, _services)` в порядке `FullName` и вызывает `Register`; пишет в лог число групп и действий |
| `HandleAsync(Frame request, ClientConnection connection)` | `Task<Frame>` | точка входа: проверки, создание `RequestContext`, вызов обработчика, формирование `ok`/`error` |
| `Authenticate(Frame request, ClientConnection connection)` | `Session` (private) | токен обязателен, сессия существует и `ReferenceEquals(session.Connection, connection)` |
| `CheckRoleAsync(Session session, Role[] roles, string action, ClientConnection connection)` | `Task` (private) | при недопустимой роли пишет аудит `ACCESS_DENIED` и бросает `FORBIDDEN` |

**Особенности:** после успешной авторизации обновляется `Session.LastActivityAt`; `ApiException` даёт ответ с его кодом и сообщением, любое другое исключение логируется и превращается в `INTERNAL_ERROR` «Внутренняя ошибка сервера». Регистрация обработчиков рефлексией позволяет добавить действие без правки диспетчера (п. 12 ТЗ).

## 7. TransferService — перевод и пополнение

**Файл:** `src/BankHub.Server/Services/TransferService.cs` и `TransferService.Helpers.cs` (`sealed partial class`), пространство имён `BankHub.Server.Services`.

**Назначение:** денежные операции — перевод между счетами (п. 8.3 ТЗ) и пополнение счёта оператором (п. 8.5). Содержит все проверки, работу с транзакцией БД, повтор при конфликте версий, запись аудита и рассылку push.

**Поля и константы:**

| Член | Тип | Назначение |
| --- | --- | --- |
| `MaxAttempts` | `private const int` = 3 | число попыток при конфликте параллельного изменения |
| `DefaultTransferPurpose` | `private const string` = «Перевод» | назначение, если клиент его не указал |
| `DefaultDepositPurpose` | `private const string` = «Пополнение счёта» | назначение пополнения |
| `ConflictMessage` | `private const string` | текст ошибки `CONFLICT`, если все попытки исчерпаны |
| `Ru` | `private static readonly CultureInfo` | `ru-RU` для форматирования сумм |
| `_s` | `ServerServices` | доступ к БД, аудиту, уведомлениям, сессиям, настройкам (в том числе секция `Commission`, S16c) |
| `_billing` | `BillingService` | возобновление сервисов после пополнения (S16b) |
| `_otp` | `OtpService` | выдача и проверка одноразового кода подтверждения (S16f–S18) |

**Конструктор:** `TransferService(ServerServices services)`.

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `TransferAsync(Session session, TransferRequest request, string ip)` | `Task<TransactionDto>` | перевод: валидация суммы, номера счёта и назначения; проверка владельца и существования счетов; запрет перевода на тот же счёт; проверка совпадения валют; расчёт комиссии по `CommissionCalculator` (0 между своими счетами); в транзакции — проверка остатка с учётом комиссии и суточного лимита, изменение балансов, запись операций `Transfer` и `Commission`, коммит; затем аудит, push и DTO с полем `Commission` |
| `DepositAsync(Session session, DepositRequest request, string ip)` | `Task<TransactionDto>` | пополнение: проверки суммы и счёта, списание со счёта банка в валюте счёта клиента и зачисление на счёт клиента в одной транзакции (S18), запись операции `Deposit` с `FromBankAccountId`, аудит, push клиенту, DTO |
| `FindReplayAsync(Session session, string requestKey, AccountInfo from, AccountInfo to)` | `Task<TransactionDto?>` (private) | повтор запроса с тем же ключом идемпотентности: возвращает уже созданную операцию, деньги второй раз не списываются (S17) |
| `InsufficientMessage(...)`, `LimitMessage(...)` | `string` (private static) | тексты ошибок остатка и лимита с суммами и валютой счёта |
| `RejectAsync(Session, string ip, AccountInfo, AccountInfo, decimal, string, string reason, string code, string message)` | `Task<ApiException>` (private) | сохраняет отклонённую операцию с причиной, пишет аудит и возвращает готовое исключение для `throw await …` |
| `LoadInfoAsync(BankDbContext db, Expression<Func<Account, bool>> predicate)` | `Task<AccountInfo?>` (private static) | читает счёт с владельцем без отслеживания |
| `SpentTodayAsync(...)` | `Task<decimal>` (в `TransferService.Helpers.cs`) | сумма успешных переводов со счёта за текущие сутки (по локальному времени сервера) |
| `PublishTransferAsync(...)`, `PublishDepositAsync(...)` | `Task` (private) | аудит, `balance.changed` обоим владельцам, `notification.new` получателю и инициатору |
| `ToTransferDto(...)`, `ToDepositDto(...)` | `TransactionDto` (private static) | собирают DTO с именами сторон и маскировкой чужих ФИО; у пополнения отправитель — «Банк» и номер счёта банка (S18) |
| `Money(decimal value)` | `string` (private static) | форматирует сумму «1 200,50» |
| `MaskName(string fullName)` | `string` (`internal static`) | «Иванов И. И.» для показа чужих имён |

**Вложенный тип:** `AccountInfo(int Id, int ClientId, int UserId, string Number, string Currency, string OwnerName)` — `private sealed record`, снимок данных счёта для проверок и DTO.

**Особенности (S17):** запрос принимает `RequestId` — ключ идемпотентности (`RequestKey.Normalize`, до 64 символов); повтор с тем же ключом возвращает созданную операцию. Проверки остатка и лимита выполняются до выдачи кода подтверждения, поэтому код не выдаётся на заведомо невыполнимый перевод. Порог подтверждения зависит от валюты счёта (`Otp.Threshold` для BYN, `Otp.ForeignThreshold` для остальных валют), а код привязан к счёту получателя; с расширения S18 оба порога равны 0 — код нужен для любой суммы. Комиссия за перевод другому клиенту с расширения S18 — отдельная операция с получателем на счёте банка (`ToBankAccountId`), а пополнение — перевод со счёта банка (`FromBankAccountId`). Проверки остатка и лимита выполняются внутри транзакции по перечитанным счетам, поэтому параллельные переводы не уводят баланс в минус; при `DbUpdateConcurrencyException` (несовпадение `RowVersion`) попытка повторяется до трёх раз. Отклонённая операция сохраняется отдельной записью со статусом «Отклонена» и причиной. Действия после коммита (аудит, push) не должны превращать успешную операцию в ошибку — их сбои гасятся внутри `Publish*Async`. Комиссия (S16c) считается один раз до транзакции: сумма и комиссия списываются одной транзакцией БД двумя операциями, поэтому в выписке видно и перевод, и плату за него, а push баланса отправляет остаток после обеих сумм; суточный лимит по-прежнему учитывает только сумму перевода.

## 8. NetworkClient — транспорт клиента

**Файл:** `src/BankHub.Client/Network/NetworkClient.cs`, пространство имён `BankHub.Client.Network`.

**Назначение:** TCP-соединение клиентского приложения: подключение с таймаутом, отправка запросов с ожиданием ответа по `Id`, приём push-кадров, контроль живости через `sys.ping`, событие обрыва. Не знает о DTO и кодах ошибок — возвращает кадр как есть.

**Поля и константы:**

| Член | Тип | Назначение |
| --- | --- | --- |
| `_state` | `ConnectionState?` | текущее соединение (атомарно заменяется) |
| `TypeResponse`, `TypePush` | `private const string` | ожидаемые типы кадров |
| `LostMessage` | `private const string` = «Соединение с сервером потеряно» | текст ошибки обрыва |
| `TimeoutMessage` | `private const string` = «Сервер не отвечает» | текст ошибки таймаута |

**Свойства и события:**

| Член | Тип | Назначение |
| --- | --- | --- |
| `IsConnected` | `bool` | признак живого соединения |
| `PushReceived` | `event Action<Frame>?` | push-кадр сервера (в UI-потоке) |
| `Disconnected` | `event Action?` | обрыв не по инициативе клиента; после `Close()` не возникает |

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `ConnectAsync(string host, int port)` | `Task` | проверяет адрес и порт, закрывает прежнее соединение, подключается с `ConnectTimeoutSeconds`, включает `NoDelay`/`KeepAlive`, запускает циклы чтения и `ping` |
| `SendAsync(string action, object? payload, string? token)` | `Task<Frame>` | отправляет запрос и ждёт ответ до `RequestTimeoutSeconds`; при обрыве — `NETWORK_ERROR`, при таймауте — `NETWORK_TIMEOUT` |
| `Close()` | `void` | закрывает соединение без события `Disconnected`, ожидающие запросы завершаются `NETWORK_ERROR` |
| `Dispose()` | `void` | то же, что `Close()` |
| `SendCoreAsync(...)`, `WriteAsync(...)` | `Task` (private) | регистрация ожидания в `Pending` и запись кадра под блокировкой |
| `ReadLoopAsync(ConnectionState state)` | `Task` (private) | читает кадры: ответы раздаёт ожидающим по `Id`, push поднимает в `PushReceived` |
| `Handle(ConnectionState state, Frame frame)` | `void` (private) | разбор кадра: `res` отдаётся ожидающему по `Id`, `push` поднимается в UI-поток |
| `PingLoopAsync(ConnectionState state)` | `Task` (private) | периодический `sys.ping` для проверки живости |
| `Abort(ConnectionState state, bool byUser)` | `void` (private static) | закрывает сокет, завершает ожидающие запросы, поднимает `Disconnected` при обрыве не пользователем |
| `RaiseOnUi(Action action)`, `InvokeSafely(Action action)` | `void` (private static) | выполнение обработчиков в UI-потоке с защитой от исключений |

**Вложенный тип:** `ConnectionState` (`private sealed class`) — сокет, поток, `CancellationTokenSource`, `SemaphoreSlim` записи, словарь `Pending` ожидающих ответов, признак `ClosedByUser`, потокобезопасное закрытие `TryClose()`.

**Особенности:** ответы сопоставляются по `Frame.Id`, `type` ответа проверяется; один `NetworkClient` обслуживает всё приложение и переиспользуется при повторном входе; после закрытия ожидающие запросы не «висят», а завершаются исключением.

## 9. ApiClient — типизированный API клиента

**Файл:** `src/BankHub.Client/Network/ApiClient.cs`, пространство имён `BankHub.Client.Network`.

**Назначение:** обёртка над `NetworkClient`: один метод на каждое из 60 действий протокола (последние три — `cards.cvvRequest`, `bank.accounts`, `bank.transactions` — добавлены расширением S18), автоматическая подстановка токена из `AppState.Token`, превращение `ok = false` в `ApiException`, разбор push-кадров в типизированные события.

**Поле:** `_network` (`NetworkClient`) — транспорт, на push-кадры которого подписывается конструктор.

**Конструктор:** `ApiClient(NetworkClient network)` — проверяет `null` и подписывается на `PushReceived`.

**События:**

| Событие | Тип данных | Когда возникает |
| --- | --- | --- |
| `SessionTerminated` | `SessionTerminatedEvent` | сервер завершил сессию (блокировка, вход с другого устройства, простой, остановка) |
| `NotificationReceived` | `NotificationDto` | push `notification.new` |
| `BalanceChanged` | `BalanceChangedEvent` | push `balance.changed` |
| `ApplicationChanged` | `ApplicationChangedEvent` | push `application.changed` |
| `ApplicationCreated` | `ApplicationDto` | push `application.created` (оператор) |

**Методы (60, по одному на действие; в таблице — основные группы):**

| Группа | Методы | Возвращают |
| --- | --- | --- |
| Система и вход | `SysPingAsync`, `AuthLoginAsync`, `AuthRegisterAsync`, `AuthLogoutAsync`, `AuthChangePasswordAsync` | `PingResult`, `LoginResult`, `UserDto`, `Task`, `Task` |
| Профиль | `ProfileGetAsync`, `ProfileUpdateAsync` | `ClientDto` |
| Счета | `AccountsMyAsync`, `AccountsTransactionsAsync`, `AccountsStatementAsync` | `List<AccountDto>`, `PagedResult<TransactionDto>`, `List<TransactionDto>` |
| Деньги | `TransfersExecuteAsync`, `AccountsDepositAsync`, `AccountsSetLimitAsync` | `TransactionDto`, `TransactionDto`, `AccountDto` |
| Сервисы | `ServicesListAsync`, `ServicesMyAsync`, `ServicesDisconnectAsync`, `ServicesSaveAsync` | `List<ServiceDto>`, `List<ClientServiceDto>`, `Task`, `ServiceDto` |
| Заявки | `ApplicationsCreateAsync`, `ApplicationsMyAsync`, `ApplicationsQueueAsync`, `ApplicationsGetAsync`, `ApplicationsTakeInReviewAsync`, `ApplicationsDecideAsync` | `ApplicationDto`, `PagedResult<ApplicationDto>`, `ApplicationDto` |
| Клиенты | `ClientsSearchAsync`, `ClientsGetAsync`, `ClientsSetBlockedAsync` | `PagedResult<ClientListItemDto>`, `ClientDetailDto`, `Task` |
| Платежи | `PaymentsPayeesAsync`, `PaymentsExecuteAsync`, `PaymentsTemplatesAsync`, `PaymentsTemplateDeleteAsync`, `PaymentsSchedulesAsync`, `PaymentsScheduleSaveAsync`, `PaymentsScheduleDeleteAsync` | `List<PayeeDto>`, `TransactionDto`, `List<PaymentTemplateDto>`, `Task`, `List<AutoPaymentDto>`, `AutoPaymentDto`, `Task` |
| Карты | `CardsMyAsync`, `CardsIssueAsync`, `CardsRevealAsync`, `CardsPayAsync`, `CardsCvvRequestAsync` (S18), `CardsSetBlockedAsync` | `List<CardDto>`, `IssueCardResult`, `CardRevealDto`, `TransactionDto`, `CardCvvResultDto`, `CardDto` |
| Счёт банка (S18) | `BankAccountsAsync`, `BankTransactionsAsync` | `List<BankAccountDto>`, `PagedResult<TransactionDto>` |
| Аналитика | `AnalyticsPersonalAsync`, `AnalyticsBankAsync` | `PersonalAnalyticsDto`, `BankAnalyticsDto` |
| Журнал и уведомления | `OperationsListAsync`, `NotificationsListAsync`, `NotificationsUnreadCountAsync`, `NotificationsMarkReadAsync`, `NotificationsMarkAllReadAsync` | `PagedResult<TransactionDto>`, `PagedResult<NotificationDto>`, `int`, `Task` |
| Отчёты | `ReportsApplicationsAsync`, `ReportsOperationsAsync`, `ReportsAdminStatsAsync` | `ApplicationsReportDto`, `OperationsReportDto`, `AdminStatsDto` |
| Пользователи | `UsersListAsync`, `UsersCreateAsync`, `UsersUpdateAsync`, `UsersSetBlockedAsync`, `UsersResetPasswordAsync` | `PagedResult<UserDto>`, `UserDto`, `Task` |
| Аудит | `AuditListAsync` | `PagedResult<AuditLogDto>` |

**Закрытые методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `CallAsync<T>(string action, object? payload, bool anonymous = false)` | `Task<T>` | отправляет запрос, проверяет наличие данных, десериализует; пустой или некорректный payload — `BAD_REQUEST` |
| `ExecuteAsync(string action, object? payload)` | `Task` | действие без результата |
| `RequestAsync(string action, object? payload, bool anonymous)` | `Task<Frame>` | подставляет токен (кроме анонимных), при `ok != true` бросает `ApiException` с кодом и текстом сервера |
| `OnPush(Frame frame)` | `void` (private) | разбирает `Event` и поднимает соответствующее событие |
| `Raise<T>(Frame frame, Action<T>? handler)` | `void` (private static) | десериализует данные события; ошибка одного подписчика не мешает остальным |

**Особенности:** клиент нигде не работает с `Frame` напрямую — только через эти методы; коды ошибок сервера не переводятся, их текст показывается пользователю как есть (например, «Заявка взята в работу оператором Кузнецов А. В.»). Подписка на push происходит один раз в конструкторе, поэтому `ApiClient` создаётся вместе с транспортом в `AppState`.

## 10. BillingService — абонентская плата за сервисы (S16a, S16b)

**Файл:** `src/BankHub.Server/Services/BillingService.cs`, пространство имён `BankHub.Server.Services`.

**Назначение:** расчёты с клиентом за онлайн-сервисы. S16a — списание платы за первый месяц в момент одобрения заявки на подключение платного сервиса. S16b — ежемесячные начисления по расписанию (`ChargeDueAsync`), приостановка обслуживания при нехватке средств (`ClientServiceStatus.Suspended`) и возобновление после пополнения счёта (`TryResumeAfterDepositAsync`). Расширение: в ТЗ v1.5 плата за сервис только отображалась.

**Поля (константы):**

| Член | Вид | Назначение |
| --- | --- | --- |
| `BaseCurrency` | `private const string` = `"BYN"` | валюта, в которой задана плата за сервис |
| `NoAccountMessage` | `private const string` | текст ошибки, если у клиента нет счёта в BYN |
| `SystemIp` | `private const string` = `"system"` | значение `IpAddress` в аудите для действий планировщика (запроса клиента нет) |
| `Ru` | `private static readonly CultureInfo` | формат сумм `N2` в русской культуре |

**Свойства:** нет (класс без состояния, кроме ссылки на `ServerServices`).

**Конструкторы:**

| Конструктор | Назначение |
| --- | --- |
| `BillingService(ServerServices services)` | сохраняет зависимости сервера: уведомления, аудит, сессии, контекст БД |

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `ChargeOnConnectAsync(BankDbContext db, Application application, Service service, ClientService connection, int operatorUserId, DateTime now)` | `Task<FeeCharge?>` | списание платы за первый месяц в уже открытой транзакции решения и запись `ServiceCharge` со статусом «оплачено»; `null` для бесплатного сервиса; `ApiException(Conflict)`, если у клиента нет счёта в BYN; `ApiException(InsufficientFunds)` с суммой платы и остатком, если средств не хватает |
| `PublishChargeAsync(Session session, string ip, int clientUserId, FeeCharge charge)` | `Task` | после коммита: аудит `SERVICE_FEE`, уведомление `ServiceFee` («Плата за услугу»), push `balance.changed`; сбой ловится и пишется как WARN |
| `ChargeDueAsync(bool force, CancellationToken ct)` | `Task<ChargeRunResult>` | выбирает подключения активных и приостановленных платных сервисов, у которых `NextChargeAt` наступил (`force` — все); каждое обрабатывает отдельной транзакцией через `ChargeConnectionAsync`; возвращает число обработанных, списанных, приостановленных и сумму списаний |
| `TryResumeAfterDepositAsync(int clientId, CancellationToken ct)` | `Task<int>` | сразу после пополнения пробует списать долг по приостановленным платным подключениям клиента; возвращает число возобновлённых сервисов |
| `ChargeConnectionAsync(int connectionId, DateTime now, CancellationToken ct)` (private) | `Task<ChargeOutcome>` | одно начисление: списание (успех — `Paid`, `LastChargedAt`/`NextChargeAt` сдвигаются, статус возвращается в «подключён») либо запись `Failed`, `Suspended` и повтор через `RetryHours` |
| `PublishMonthlyAsync(...)` / `PublishSuspensionAsync(...)` (private) | `Task` | после коммита: аудит `SERVICE_CHARGE`, уведомление и push `balance.changed` (списание), уведомление о приостановке — только при переходе из работы в приостановку |

**Вложенные записи:** `FeeCharge(BankTransaction Transaction, int AccountId, string AccountNumber, decimal BalanceAfter)` — снимок списания для публикации после коммита; `ChargeRunResult(int Processed, int Charged, int Suspended, decimal Total)` — итог прогона начислений для лога и консольной команды `charge`; `ChargeOutcome(bool Processed, bool Charged, bool Suspended, decimal Amount)` (private) — результат обработки одного подключения.

**Особенности:**

- счёт списания выбирается среди BYN-счетов клиента с наибольшим остатком (`OrderByDescending(Balance)`), поэтому при нехватке средств на нём платить нечем в принципе;
- плата не начисляется повторно: списание происходит только в момент перехода заявки в статус «Одобрена»;
- изменение баланса и запись операции входят в транзакцию решения, поэтому отказ по средствам не оставляет ни подключения, ни операции;
- `MonthlyFee` из каталога читается на момент решения: изменение тарифа администратором действует на последующие подключения;
- ежемесячное начисление идёт в собственной транзакции на подключение: сбой одного подключения не мешает остальным, параллельные прогоны (планировщик и команда `charge`) разрешаются `DbUpdateConcurrencyException`;
- период начислений (`PeriodDays`), интервал проверки (`CheckIntervalSeconds`) и повтор при нехватке средств (`RetryHours`) задаются секцией `Billing` в `appsettings.json`;
- каждая попытка, в том числе неудачная, сохраняется в `ServiceCharges`: по ним видно задолженность клиента и работу планировщика.

## 11. CommissionCalculator — комиссия за перевод (S16c)

**Файл:** `src/BankHub.Shared/Commission/CommissionCalculator.cs`, пространство имён `BankHub.Shared`, `public static class`.

**Назначение:** единственный расчёт комиссии банка за перевод другому клиенту. Используется и сервером (списание), и клиентом (предупреждение с суммой до отправки), поэтому формула вынесена в общую библиотеку и не дублируется. Расширение S16c: в ТЗ v1.5 комиссия за переводы не предусмотрена.

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `Calculate(decimal amount, decimal percent, decimal min, decimal max)` | `decimal` | комиссия: percent % от суммы, округление до копеек «от нуля», затем нижняя и верхняя границы; нулевая ставка или нулевая сумма → 0 |
| `TotalDebit(decimal amount, decimal commission)` | `decimal` | итог к списанию со счёта отправителя |
| `Describe(decimal percent, decimal min, decimal max)` | `string` | правило для интерфейса: «Комиссия 1 % от суммы, но не менее 0,50 и не более 50,00» |

**Особенности:** границы заданы в валюте перевода (курсовых пересчётов в учебной системе нет); нулевые границы означают «без ограничения»; клиент получает ставку и границы от сервера в `sys.ping` (`PingResult.CommissionPercent`, `CommissionMin`, `CommissionMax`), поэтому изменение настроек `Commission` в `appsettings.json` сразу меняет и расчёт на клиенте.

## 12. NotificationService — уведомления и SMS-информирование (S16d)

**Файл:** `src/BankHub.Server/Services/NotificationService.cs`, пространство имён `BankHub.Server.Services`.

**Назначение:** единственная точка создания уведомлений: запись в `Notifications` своим контекстом БД, push `notification.new` владельцу и, с расширения S16d, дублирование сообщения на канал SMS при подключённой услуге «SMS-информирование». Расширение: в ТЗ v1.5 уведомления существуют только внутри приложения.

**Поля (константы):**

| Член | Вид | Назначение |
| --- | --- | --- |
| `SmsServiceName` | `public const string` = `"SMS-информирование"` | название услуги каталога, подключение которой включает SMS |
| `SmsTitle` | `private const string` | заголовок записи журнала (в SMS заголовка нет) |
| `SmsPrefix` | `private const string` = `"BankServiceHub: "` | префикс текста SMS |
| `SmsMaxLength` | `private const int` = 160 | предельная длина одного SMS |

**Свойства:** `SmsLengthLimit` (`static int`) — длина лимита для проверок и документации.

**Конструкторы:**

| Конструктор | Назначение |
| --- | --- |
| `NotificationService(DbContextOptions<BankDbContext> dbOptions, SessionManager sessions)` | параметры БД и менеджер сессий (push) |

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `NotifyAsync(int userId, NotificationType type, string title, string message)` | `Task<NotificationDto>` | создаёт уведомление канала `InApp`, отправляет push `notification.new`, затем пробует отправить SMS; возвращает DTO для сокета и тестов |
| `TrySendSmsAsync(int userId, NotificationType type, string message, DateTime createdAt)` | `Task<bool>` | если у клиента подключено «SMS-информирование» (`ClientServiceStatus.Active`) и тип относится к движениям по счёту — пишет запись канала `Sms` с `IsRead = true`; `true`, если запись создана |
| `IsSmsType(NotificationType type)` (private static) | `bool` | SMS только для `TransferIn`, `Deposit`, `ServiceFee`; решения по заявкам остаются в приложении |
| `SendSecuritySmsAsync(int userId, string message, DateTime createdAt)` | `Task<bool>` | служебное SMS с кодом подтверждения (`NotificationType.Otp`): пишется в журнал независимо от подключения услуги «SMS-информирование» (S16f) |
| `SendSecuritySmsAsync(int userId, NotificationType type, string title, string message, DateTime createdAt)` | `Task<bool>` | то же для сообщения с заданным типом и заголовком: код подтверждения или новый CVV карты (`NotificationType.CardSecurityCode`, S18) |

**Особенности:**

- текст SMS усекается до 160 символов и получает префикс банка; заголовок — название услуги;
- телефон в записи не хранится: журнал «СМС-центра» подставляет `Clients.Phone` при выдаче (`NotificationHandlers`), поэтому смена номера в профиле сразу видна в истории;
- `IsRead = true` у SMS: непрочитанные считаются только по каналу `InApp`, «Отметить все прочитанными» журнал не меняет;
- сбой поиска подключения или записи SMS логируется как WARN и не отменяет ни уведомление, ни саму банковскую операцию;
- отдельного кода аудита у отправки SMS нет: она всегда сопровождает операцию, которая уже аудируется (`TRANSFER`, `DEPOSIT`, `SERVICE_FEE`, `SERVICE_CHARGE`), и не является самостоятельным действием пользователя.

## 13. StatementDocuments — выписка как документ (S16e)

**Файл:** `src/BankHub.Client/Infrastructure/StatementDocuments.cs`, пространство имён `BankHub.Client.Infrastructure`, `public static class`.

**Назначение:** единственное место, где выписка превращается в файл: CSV для таблиц (п. 10.4 ТЗ) и HTML для чтения и печати. Используется кнопкой «Экспорт CSV» страницы «Счета и операции» и диалогом «Выписка по счёту», поэтому форматы не расходятся. Сами остатки и обороты считает сервер (`accounts.statement` → `StatementDto`, расширение S16e): клиент только форматирует.

**Поля (константы):**

| Член | Вид | Назначение |
| --- | --- | --- |
| `DocumentTitle` | `public const string` = `"Выписка по счёту"` | заголовок диалога и HTML-документа |
| `CsvSeparator` | `private const string` = `";"` | разделитель CSV (Excel в ru-RU) |
| `Ru` | `private static readonly CultureInfo` | формат чисел `0.00` в русской культуре для CSV |

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `BuildCsv(IReadOnlyList<TransactionDto> rows)` | `string` | CSV из 8 колонок: «Дата;Тип;Контрагент;Назначение;Сумма;Валюта;Остаток;Статус»; экранирование `;`, кавычек и переводов строк |
| `BuildHtml(StatementDto statement)` | `string` | HTML-документ: шапка (банк, счёт, период, дата формирования, число операций), плитки «Остаток на начало / Приход / Расход / Остаток на конец», таблица операций с № и статусами, примечание о том, что обороты считаются по успешным операциям |
| `AccountText(string number, string currency)` | `string` | номер счёта группами по четыре цифры и валюта: «BY11 BSHB 1000 0000 0000 0001 · BYN» |
| `PeriodText(DateTime from, DateTime to)` | `string` | период: «01.11.2026 — 30.11.2026» |
| `FileName(StatementDto statement, string extension)` | `string` | имя файла по умолчанию: `statement_<номер>_<дата по>.csv` / `.html` |

**Правила выписки (реализованы на сервере, повторены в документе):**

- обороты по приходу и расходу и остатки считаются только по успешным операциям: отклонённые строки видны в таблице, но остаток не меняют;
- остаток на конец восстанавливается от текущего баланса счёта (`ClosingBalance = Balance − движения после периода`), остаток на начало — от остатка на конец (`OpeningBalance = ClosingBalance − приход + расход`), поэтому итоги сходятся при любом периоде, а при `To = сегодня` остаток на конец равен балансу;
- период — до 366 календарных дней и до 1000 операций, даты обязательны, `To` не раньше `From`;
- суммы в HTML показываются со знаком направления, отклонённые строки — серым и зачёркнутым; в CSV суммы без разделителей разрядов и с запятой, чтобы Excel видел числа;
- HTML — один самодостаточный файл со встроенными стилями: открывается в браузере и печатается без настроек, внешних ресурсов нет.

## 14. OtpService — одноразовые коды подтверждения (S16f–S18)

**Файл:** `src/BankHub.Server/Services/OtpService.cs`, пространство имён `BankHub.Server.Services`, `public sealed class`.

**Назначение:** подтверждение перевода, платежа, оплаты с карты и запроса нового CVV одноразовым кодом. Пороги из настроек (`Otp.Threshold` для BYN, `Otp.ForeignThreshold` для иностранной валюты) с расширения S18 равны 0 — код нужен для любой суммы; при положительном пороге код требуется, когда сумма его достигает. `TransferService`, `PaymentService` или `CardService` вызывает сервис: без кода — для выдачи нового кода, с кодом — для проверки. Код живёт `Constants.OtpTtlMinutes` минут, используется один раз и блокируется после `Constants.OtpMaxAttempts` неверных вводов; текст кода уходит клиенту записью канала SMS в «СМС-центр», поэтому в демо-режиме его видно прямо в приложении.

**Поля (константы):**

| Член | Вид | Назначение |
| --- | --- | --- |
| `TransferPurpose` | `public const string` = `"TRANSFER"` | назначение кода — подтверждение перевода |
| `PaymentPurpose` | `public const string` = `"PAYMENT"` | назначение кода — подтверждение платежа или оплаты с карты (S17) |
| `CardCvvPurpose` | `public const string` = `"CARD_CVV"` | назначение кода — подтверждение запроса нового CVV карты (S18) |
| `Ru` | `private static readonly CultureInfo` | время в аудите и сообщениях в русской культуре |

**Конструктор:** `OtpService(ServerServices services)` — общие службы сервера (БД, уведомления, аудит).

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `IssueAsync(Session session, string purpose, decimal amount, string target, string details, string ip)` | `Task` | если действующий код на ту же операцию (назначение, сумма, получатель) уже выдан — не перевыпускает его; иначе закрывает прежние коды того же назначения, создаёт новый `OtpCode` с `Target`, пишет SMS через `NotificationService.SendSecuritySmsAsync` и аудит `OTP_ISSUE` |
| `VerifyAsync(Session session, string purpose, decimal amount, string target, string code, string details, string ip)` | `Task` | проверяет действующий код: наличие, срок, совпадение кода, суммы и получателя; успех помечает код использованным и пишет `OTP_SUCCESS`, ошибка увеличивает счётчик попыток, пишет `OTP_FAILED` и бросает `ApiException(VALIDATION)` |
| `FailAttemptAsync(...)` | `Task<ApiException>` | `private`: неверная попытка увеличивает счётчик, после `Constants.OtpMaxAttempts` попыток код блокируется |
| `DenyAsync(...)` | `Task<ApiException>` | `private`: фиксирует неудачную проверку в аудите и возвращает ошибку для клиента |
| `NextCode()` | `string` | `private static`: шесть цифр из `RandomNumberGenerator` (непредсказуемая последовательность) |
| `RequiredMessage(string operation, decimal threshold, string currency)` | `string` (`public static`) | текст ответа `OTP_REQUIRED`: что подтверждается и где взять код; при пороге 0 сумма не называется (S18) |

**Правила подтверждения:**

- код требуется, когда сумма операции не меньше порога в валюте счёта (`OtpSection.For(currency)`: BYN и иностранная валюта — разные пороги); порог 0 с расширения S18 означает, что код нужен для любой суммы;
- код выдаётся после проверок остатка и суточного лимита: на заведомо невыполнимую операцию код не выдаётся (S17);
- код привязан к назначению, сумме и получателю (`Target` — счёт получателя, `поставщик:лицевой счёт`, `маска карты:поставщик:лицевой счёт` или идентификатор карты для запроса CVV): тем же кодом нельзя подтвердить другую сумму или операцию в пользу другого получателя (S17, S18);
- действующим считается последний выданный код — при выдаче нового прежние закрываются; пока действует код на ту же операцию, новый не выдаётся и SMS не отправляется (повторное нажатие «Выполнить перевод» открывает окно подтверждения, но не плодит сообщений);
- код приходит клиенту всегда, независимо от подключения услуги «SMS-информирование»: без него операцию не выполнить, поэтому это не информационная рассылка.

**Сущность `OtpCode`** (`src/BankHub.Server/Data/Entities/OtpCode.cs`, таблица `OtpCodes`): `Id`, `UserId`, `Code`, `Purpose`, `Amount`, `Target` (S17), `Attempts`, `IsUsed`, `CreatedAt`, `ExpiresAt`; индексы `(UserId, IsUsed)` и `(UserId, CreatedAt)`, ограничение `Attempts >= 0`.

## 15. PaymentService — платежи в пользу поставщиков услуг (S16h)

**Файл:** `src/BankHub.Server/Services/PaymentService.cs`, пространство имён `BankHub.Server.Services`, `public sealed class`.

**Назначение:** платежи внешним поставщикам услуг (ЖКХ, связь, транспорт, обучение, страхование) по справочнику в духе ЕРИП. Платёж — это списание со счёта клиента в пользу поставщика вне банка, поэтому счёт получателя не создаётся: у операции заполнены `PayeeId` и лицевой счёт плательщика `PayerAccount`. Сервис ведёт справочник и шаблоны, выполняет платёж в транзакции с повторами и рассылает уведомления после коммита.

**Поля (константы):**

| Член | Вид | Назначение |
| --- | --- | --- |
| `MaxAttempts` | `private const int` = 3 | число попыток при конфликте параллельного изменения счёта |
| `PaymentCurrency` | `private const string` = `"BYN"` | платежи выполняются только со счёта в BYN |
| `DirectionOut` | `private const string` = `"Out"` | направление операции в DTO |
| `ConflictMessage` | `private const string` | текст ошибки `CONFLICT` после исчерпания попыток |
| `Ru` | `private static readonly CultureInfo` | суммы в аудите и уведомлениях в русской культуре |

**Конструктор:** `PaymentService(ServerServices services)` — общие службы (БД, аудит, уведомления, сессии); создаёт `BillingService` (проверка активных услуг) и `OtpService` (коды подтверждения).

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `ListPayeesAsync(PayeesQuery query)` | `Task<List<PayeeDto>>` | активные поставщики с поиском по названию и коду и фильтром по категории, сортировка по категории и названию |
| `ListTemplatesAsync(Session session)` | `Task<List<PaymentTemplateDto>>` | шаблоны клиента сессии с названием и категорией поставщика, по убыванию даты последнего платежа |
| `DeleteTemplateAsync(Session session, int templateId, string ip)` | `Task` | удаляет свой шаблон (чужой не отличается от несуществующего — `NOT_FOUND`), пишет аудит `PAYMENT_TEMPLATE_DELETE` |
| `ExecuteAsync(Session session, PaymentRequest request, string ip)` | `Task<TransactionDto>` | платёж: валидация, проверка клиента (S16g), поставщика и счёта, транзакция со списанием и шаблоном, публикация событий |
| `UpsertTemplateAsync(...)` | `Task` | `private static`: один шаблон на пару «поставщик + лицевой счёт» — создаёт или обновляет сумму и дату |
| `RejectAsync(...)` | `Task<ApiException>` | `private`: сохраняет отклонённую операцию отдельным контекстом и пишет аудит `PAYMENT` с результатом `Failure` |
| `ExecuteCoreAsync(Session session, string ip, PaymentOrder order)` | `Task<TransactionDto>` (private) | общая часть платежа со счёта и с карты: повтор по ключу, предпроверки остатка и лимита, код подтверждения, списание в транзакции, шаблон и расписание (S17) |
| `PayWithCardAsync(Session session, CardPayRequest request, string ip)` | `Task<TransactionDto>` | оплата с виртуальной карты: сервис «Виртуальная карта», срок, блокировка, CVV по хешу, счёт карты в BYN, затем общий `ExecuteCoreAsync` с аудитом `CARD_PAY` (S17) |
| `FindReplayAsync(Session session, string requestKey, Payee payee, PayeeInfo account)` | `Task<TransactionDto?>` (private) | повтор запроса с тем же ключом идемпотентности возвращает созданную операцию (S17) |
| `PublishAsync(...)` | `Task` | `private`: после коммита пишет аудит `PAYMENT` или `CARD_PAY`, уведомление `NotificationType.Payment` и push `balance.changed`; сбой не отменяет платёж |
| `ToDto(...)` | `TransactionDto` | `private static`: операция → DTO с направлением `Out`, остатком и реквизитами поставщика |
| `LoadAccountAsync(...)` | `Task<PayeeInfo?>` | `private static`: минимальные сведения о счёте списания |
| `RequireClientId(Session session)` | `int` | `private static`: у сотрудников нет профиля клиента — `FORBIDDEN` |
| `ListSchedulesAsync(Session session)` | `Task<List<AutoPaymentDto>>` | автоплатежи клиента по возрастанию ближайшего списания (S16i) |
| `SaveScheduleAsync(Session session, AutoPaymentRequest request, string ip)` | `Task<AutoPaymentDto>` | создаёт расписание по шаблону или паре «поставщик + лицевой счёт», включает, выключает и меняет период; аудит `AUTO_PAYMENT_EDIT` |
| `DeleteScheduleAsync(Session session, int scheduleId, string ip)` | `Task` | удаляет свой автоплатёж (чужой — `NOT_FOUND`), аудит `AUTO_PAYMENT_EDIT` |
| `RunDueAsync(bool force, CancellationToken ct)` | `Task<AutoPaymentRunResult>` | прогон: по сроку или все включённые (`force`), возвращает обработано/выполнено/отклонено/сумму |
| `ChargeScheduleAsync(int scheduleId, CancellationToken ct)` | `Task<AutoPaymentOutcome>` | `private`: один автоплатёж в транзакции — проверки, списание, операция, сдвиг срока |
| `PublishScheduleAsync(...)` | `Task` | `private`: аудит `AUTO_PAYMENT`, уведомление `Payment`/`System` и push `balance.changed`; сбой не отменяет списание |
| `ToScheduleDto(AutoPayment a)` | `AutoPaymentDto` | `private static`: расписание → DTO с номером счёта и названием поставщика |
| `ValidateRepeat(int repeatDays)` | `string?` | `private static`: 0 или период из `Constants.AutoPaymentPeriods` |
| `UpsertScheduleAsync(...)` | `Task` | `private static`: одно расписание на пару «поставщик + лицевой счёт» — создаёт или обновляет |

**Правила платежа:**

- порядок проверок: сумма, лицевой счёт и назначение (`Validators`) → статус клиента (`CLIENT_NOT_VERIFIED`) → активный сервис («Автоплатежи» для расписаний, «Виртуальная карта» для оплаты с карты — `SERVICE_NOT_ACTIVE`) → поставщик (`NOT_FOUND`) → счёт (`NOT_FOUND`/`FORBIDDEN`) → валюта (`CURRENCY_MISMATCH`) → остаток (`INSUFFICIENT_FUNDS`) → суточный лимит (`LIMIT_EXCEEDED`);
- платёж и оплата с карты подтверждаются одноразовым кодом (`OTP_REQUIRED`); с расширения S18 код нужен для любой суммы; код привязан к поставщику и лицевому счёту и выдаётся после проверок остатка и лимита (S17, S18);
- `RequestId` — ключ идемпотентности: повтор с тем же ключом возвращает созданную операцию и не списывает деньги второй раз (S17);
- суточный лимит общий с переводами: `TransferService.SpentTodayAsync` суммирует успешные операции типов `Transfer` и `Payment` за текущие сутки;
- комиссия за платёж не взимается: у операции нет записи `Commission`;
- при `SaveTemplate = true` шаблон создаётся или обновляется в той же транзакции, что и платёж; без флага шаблон не перезаписывается;
- отказ по остатку или лимиту сохраняется как отклонённая операция с причиной, аудит пишется с результатом `Failure`;
- после коммита клиент получает уведомление «Платёж выполнен», при подключённом «SMS-информировании» — SMS, а все открытые окна клиента обновляют остаток по push `balance.changed`;
- при `RepeatDays > 0` в той же транзакции создаётся или обновляется автоплатёж (S16i): период из `Constants.AutoPaymentPeriods`, ближайшее списание — через период от платежа.

**Автоплатёж (`RunDueAsync`):** планировщик берёт включённые расписания с `NextRunAt <= now` (при `force` — все включённые) и обрабатывает каждое в отдельной транзакции. Проверки повторяют обычный платёж: клиент `Verified`, счёт принадлежит клиенту и в BYN, остатка хватает, суточный лимит (`TransferService.SpentTodayAsync`) не превышен. Успех — операция типа `Payment` с назначением «Автоплатёж: …», `LastResult = "Успешно"` и `NextRunAt = now + PeriodDays`; отказ — деньги не списываются, `LastResult` содержит причину (до 100 символов), `NextRunAt = now + RetryHours`. После коммита пишется аудит `AUTO_PAYMENT` (успех — `Success`, отказ — `Failure`), уведомление `Payment` или `System` и push `balance.changed`; инициатор операции — пользователь клиента, IP в аудите — `system`.

**Вложенный тип:** `PaymentOrder` — `private sealed record` с параметрами операции (клиент, счёт, поставщик, лицевой счёт, сумма, назначение, шаблон, период, код, ключ идемпотентности, действие аудита, источник оплаты).

**Сущности:** `Payee` (таблица `Payees`: `Id`, `Code`, `Name`, `Category`, `Description`, `IsActive`, `CreatedAt`; уникальны код и название) и `PaymentTemplate` (таблица `PaymentTemplates`: `Id`, `ClientId`, `PayeeId`, `PayerAccount`, `Amount`, `CreatedAt`, `UpdatedAt`; уникальный индекс `(ClientId, PayeeId, PayerAccount)`). Группа обработчиков — `Handlers/PaymentHandlers.cs`, действия `payments.*` доступны только роли `Customer`.
## 16. AutoPaymentScheduler — планировщик автоплатежей (S16i)

**Файл:** `src/BankHub.Server/Services/AutoPaymentScheduler.cs`, пространство имён `BankHub.Server.Services`, `public sealed class`.

**Назначение:** фоновая служба, которая периодически выполняет автоплатежи клиентов. Устроена так же, как `BillingScheduler` (S16b), но запускается отдельной задачей и работает с собственным интервалом из секции `AutoPayments` конфигурации: расписание клиента — это обычный платёж поставщику, поэтому вся бизнес-логика живёт в `PaymentService`, а планировщик отвечает только за ритм и устойчивость к сбоям.

**Поля:**

| Член | Вид | Назначение |
| --- | --- | --- |
| `_s` | `private readonly ServerServices` | общие службы: настройки и фабрика `BankDbContext` |

**Конструктор:** `AutoPaymentScheduler(ServerServices services)`.

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `RunAsync(CancellationToken ct)` | `Task` | цикл `PeriodicTimer` с интервалом `AutoPayments:CheckIntervalSeconds` (не меньше 10 с), на каждом такте — `PaymentService.RunDueAsync(false, ct)` |

**Поведение:**

- первый прогон выполняется сразу после старта, дальше — по таймеру; при `OperationCanceledException` цикл завершается и пишет в лог «Планировщик автоплатежей остановлен»;
- исключение отдельного прогона логируется (`Log.Error`) и не останавливает сервер — следующий такт продолжает работу;
- повтор после неудачи задаёт не планировщик, а `PaymentService`: `NextRunAt = now + RetryHours` (по умолчанию 24 ч);
- ручной прогон доступен командой консоли `autopay [force]`, которая вызывает тот же `RunDueAsync` и печатает сводку.

**Связанные типы:** сущность `AutoPayment` (таблица `AutoPayments`: `Id`, `ClientId`, `AccountId`, `PayeeId`, `PayerAccount`, `Amount`, `PeriodDays`, `NextRunAt`, `LastRunAt`, `LastResult`, `IsActive`, `CreatedAt`; уникальный индекс `(ClientId, PayeeId, PayerAccount)`, индекс `(IsActive, NextRunAt)`), DTO `AutoPaymentDto` и запрос `AutoPaymentRequest` в `Shared/Dto/Payments.cs`, на клиенте — `AutoPaymentRowViewModel` и блок «Автоплатежи» страницы `PaymentsView`.

## 17. CardService — виртуальные карты клиента (S16j–S18)

**Файл:** `src/BankHub.Server/Services/CardService.cs`, пространство имён `BankHub.Server.Services`, `public sealed class`.

**Назначение:** выпуск и обслуживание виртуальных карт. Карта привязывается к счёту клиента и наследует его валюту, номер генерируется по алгоритму Луна и уникален (ограничение БД). В списке клиент видит только маску; полный номер выдаётся отдельным действием `cards.reveal` с записью в аудит, а CVV — только в ответе на выпуск (в БД хранится PBKDF2-хеш). С карты можно оплатить покупку в пользу поставщика услуг (`cards.pay`). Клиент может заблокировать карту (операции приостанавливаются) и разблокировать её; истёкшая карта остаётся в списке только для истории.

**Поля (константы):**

| Член | Вид | Назначение |
| --- | --- | --- |
| `NumberLength` | `private const int` = 16 | длина номера карты |
| `MaxGenerateAttempts` | `private const int` = 10 | попытки генерации уникального номера |
| `CvvLength` | `private const int` = 3 | длина CVV (S17) |
| `Ru` | `private static readonly CultureInfo` | срок действия в аудите по-русски |

**Конструктор:** `CardService(ServerServices services)`.

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `ListAsync(Session session)` | `Task<List<CardDto>>` | карты клиента по убыванию даты выпуска; статус `Expired` вычисляется по сроку |
| `IssueAsync(Session session, IssueCardRequest request, string ip)` | `Task<IssueCardResult>` | выпуск: активный сервис «Виртуальная карта», проверенный клиент, свой счёт, лимит карт, одна карта на счёт; номер по Луну, срок — последний день месяца через `Constants.CardValidityYears` лет; возвращает карту и CVV, который показывается один раз; аудит `CARD_ISSUE` и уведомление `Card` (S17) |
| `RevealAsync(Session session, int cardId, string ip)` | `Task<CardRevealDto>` | полные реквизиты своей карты: номер, срок, держатель, счёт; аудит `CARD_REVEAL` (S17) |
| `PayAsync(Session session, CardPayRequest request, string ip)` | `Task<TransactionDto>` | оплата с карты: проверки и списание выполняет `PaymentService.PayWithCardAsync` (S17) |
| `RequestCvvAsync(Session session, CardCvvRequest request, string ip)` | `Task<CardCvvResultDto>` | запрос нового CVV в SMS (S18): активный сервис «Виртуальная карта», своя неистёкшая карта, лимит `Constants.CvvSmsDailyLimit` успешных отправок за сутки (`CONFLICT`); без кода — выдача кода и `OTP_REQUIRED`, с кодом — новый CVV, перезапись `CvvHash`, SMS `CardSecurityCode` в «СМС-центр» и аудит `CARD_CVV_SMS`; сам CVV в ответе не возвращается |
| `SetBlockedAsync(Session session, CardBlockRequest request, string ip)` | `Task<CardDto>` | блокировка и разблокировка: истёкшую карту менять нельзя (`CONFLICT`), повтор того же состояния — `CONFLICT`, причина необязательна (до 100 символов); аудит `CARD_BLOCK`/`CARD_UNBLOCK` и уведомление |
| `WriteAuditAsync(...)` | `Task` | `private`: запись аудита после изменения карты; сбой журнала не отменяет операцию |
| `ToDto(...)` | `CardDto` | `private static`: карта → DTO с маской и вычисленным статусом |
| `Mask(string number)` | `string` | `private static`: «**** **** **** 1234» |
| `GenerateNumberAsync(db)` | `Task<string>` | `private static`: 16 цифр с префиксом 4 и контрольной цифрой по Луну, проверка уникальности в БД |
| `LuhnCheckDigit(int[] digits)` | `int` | `private static`: контрольная цифра |
| `RequireClientId(Session session)` | `int` | `private static`: у сотрудников нет профиля клиента — `FORBIDDEN` |

**Правила карты:**

- выпуск, показ реквизитов и оплата доступны при активном сервисе «Виртуальная карта» (`SERVICE_NOT_ACTIVE`) и только проверенному клиенту (`CLIENT_NOT_VERIFIED`), карта привязывается к счёту клиента (`FORBIDDEN` для чужого);
- одна карта на счёт (действующая или заблокированная, но не истёкшая) и не больше `Constants.MaxCardsPerClient` карт у клиента — иначе `CONFLICT`;
- срок действия — последний день месяца через `Constants.CardValidityYears` лет; после него карта получает статус `Expired` и не меняет состояние;
- блокировка и разблокировка идемпотентно-строгие: повтор возвращает `CONFLICT`, а разблокировка очищает причину;
- после изменения — аудит (`CARD_ISSUE`, `CARD_BLOCK`, `CARD_UNBLOCK`, `CARD_REVEAL`, `CARD_PAY`) и уведомление `NotificationType.Card`; сбой этих шагов не отменяет операцию;
- CVV не хранится: в `Cards.CvvHash` лежит PBKDF2-хеш с солью, сверка идёт по хешу, неверный CVV даёт `VALIDATION` без списания (S17);
- оплата с карты выполняется только с карты в BYN и списывает деньги со счёта карты; код подтверждения требуется для любой суммы (S17, S18);
- забытый CVV восстановить нельзя, но можно запросить новый в SMS (`cards.cvvRequest`, S18): запрос подтверждается одноразовым кодом, прежний CVV перестаёт действовать, новый код приходит только в «СМС-центр» и в открытом виде нигде не хранится; неудачные попытки кода лимит не расходуют.

**Связанные типы:** сущность `Card` (таблица `Cards`, поле `CvvHash`), DTO `CardDto`, `IssueCardResult`, `CardRevealDto`, `CardCvvResultDto`, запросы `IssueCardRequest`, `CardBlockRequest`, `CardPayRequest` и `CardCvvRequest` в `Shared/Dto/Cards.cs`, перечисление `CardStatus` в `Shared/Enums.cs`, на клиенте — страница `CardsView`, `CardsViewModel`, `CardRowViewModel`, диалоги `IssueCardDialogView` и `CardPayDialogView`.

## 18. RequestKey и SchemaGuard — ключ идемпотентности и проверка схемы БД (S17)

**Файлы:** `src/BankHub.Server/Services/RequestKey.cs` (`internal static class`) и `src/BankHub.Server/Data/SchemaGuard.cs` (`public static class`).

**`RequestKey`** — нормализация ключа идемпотентности клиентского запроса: `MaxLength` = 64 (совпадает с ограничением столбца `Transactions.RequestKey`), метод `Normalize(string? value)` обрезает пробелы, отклоняет ключ длиннее 64 символов и с любым символом, кроме латинских букв, цифр, дефиса и подчёркивания (`VALIDATION`), а пустой ключ превращает в `null` — обычный запрос без защиты от повтора. Ключ сохраняется в операции, а уникальный отфильтрованный индекс `(InitiatedByUserId, RequestKey) WHERE RequestKey IS NOT NULL` не даёт создать вторую операцию.

**`SchemaGuard`** — проверка при старте сервера, что существующая база соответствует модели: `FindMissingAsync(BankDbContext db)` спрашивает `INFORMATION_SCHEMA.COLUMNS` про поля `Cards.CvvHash`, `OtpCodes.Target`, `Transactions.RequestKey` (S17), `BankAccounts.Balance`, `Transactions.FromBankAccountId` и `Transactions.ToBankAccountId` (S18) и возвращает список отсутствующих. Миграций в проекте нет (схема создаётся `EnsureCreated`), поэтому при непустом списке сервер пишет понятное сообщение и предлагает ключ `--recreate-db` вместо ошибки SQL посреди работы.

## 19. AnalyticsHandlers — аналитика (S17)

**Файл:** `src/BankHub.Server/Handlers/AnalyticsHandlers.cs`, пространство имён `BankHub.Server.Handlers`, `public sealed class : IHandlerGroup`.

**Назначение:** агрегаты для графиков клиента и сотрудников. Сервер считает показатели по таблице операций, клиент только рисует их.

**Методы:**

| Метод | Возвращает | Назначение |
| --- | --- | --- |
| `PersonalAsync(RequestContext ctx)` | `Task<object?>` → `PersonalAnalyticsDto` | `analytics.personal` (роль `Customer`): по счёту клиента за период — приход, расход, сальдо и число операций в валюте счёта, расходы и доходы по видам операций, приход и расход по каждому дню (нули включительно), топ-5 поставщиков и получателей (имена маскируются), остатки по всем счетам |
| `BankAsync(RequestContext ctx)` | `Task<object?>` → `BankAnalyticsDto` | `analytics.bank` (роли `Operator`, `Administrator`): клиенты по статусам проверки, заявки по статусам, успешные и отклонённые операции, оборот и доход банка в BYN (оплаченные начисления за сервисы и комиссии), активные подключения по сервисам, число операций по дням |
| `ValidatePeriod(AnalyticsRequest request)` | `(DateTime From, DateTime To)` (private static) | период по календарным датам, включительно, не длиннее `Constants.ReportMaxDays` |
| `TypeName`, `ClientStatusName`, `ApplicationStatusName` | `string` (private static) | русские подписи видов операций и статусов |

**Особенности:** все суммы личной аналитики выражены в валюте счёта, поэтому валюты не смешиваются; оборот и доход банка считаются только в BYN; дни периода считаются по местному времени сервера так же, как границы периода; чужой счёт даёт `NOT_FOUND`, обратный или длинный период — `VALIDATION`.

## 20. ChartControl — графики клиента (S17)

**Файл:** `src/BankHub.Client/Controls/ChartControl.cs`, пространство имён `BankHub.Client.Controls`, `public sealed class : FrameworkElement`.

**Назначение:** собственный элемент отрисовки графиков без внешних библиотек: столбчатая (`Bar`), линейная (`Line`) и круговая (`Pie`) диаграммы с подписями осей, сеткой, легендой, подсказками при наведении и пустым состоянием.

**Свойства зависимости:** `Kind` (`ChartKind`), `Series` (`IEnumerable` из `ChartSeries`), `ValueFormat` (формат чисел, по умолчанию `N0`), `ShowValues` (подписи значений над столбцами), `EmptyText` (текст при пустых данных).

**Связанные типы:** `ChartPoint` (`Label`, `Value`, `Tooltip`, `Color`), `ChartSeries` (`Name`, `Color`, `Points`), `ChartPalette` (палитра и готовые цвета доходов и расходов). Элемент используется на страницах «Аналитика» (`AnalyticsView`) и «Аналитика банка» (`BankAnalyticsView`).

## 21. BankAccountService и BankAccountHandlers — счёт банка (S18)

**Файлы:** `src/BankHub.Server/Services/BankAccountService.cs` (`public sealed class`) и `src/BankHub.Server/Handlers/BankAccountHandlers.cs` (`public sealed class : IHandlerGroup`), пространства имён `BankHub.Server.Services` и `BankHub.Server.Handlers`.

**Назначение:** собственные средства банка по валютам и операции, которые проходят через счёт банка: пополнения счетов клиентов, комиссии за переводы и плата за подключённые сервисы. Счёт банка не принадлежит клиенту, суточный лимит на него не распространяется, остаток может быть отрицательным (овердрафт).

| Член | Вид | Назначение |
| --- | --- | --- |
| `OwnerName` | `public const string` = «Банк» | имя владельца счёта банка в операциях и отчётах |
| `RequireAsync(BankDbContext db, string currency, CancellationToken ct)` | `Task<BankAccount>` (`public static`) | счёт банка в валюте операции; отсутствие — `CONFLICT` с подсказкой пересоздать базу ключом `--recreate-db` |
| `ListAsync()` | `Task<List<BankAccountDto>>` | счета банка для сотрудников: по одному на валюту, в порядке BYN, USD, EUR |
| `AccountsAsync(RequestContext ctx)` | `Task<object?>` | `bank.accounts` (роли `Operator`, `Administrator`) |
| `TransactionsAsync(RequestContext ctx)` | `Task<object?>` | `bank.transactions`: операции по счёту банка за период и вид, постранично; направление и остаток считаются по счёту банка, имена сторон — полные; чужой счёт — `NOT_FOUND` |

**Особенности:** пополнение счёта клиента (`TransferService.DepositAsync`) списывает сумму со счёта банка, а комиссия за перевод и плата за сервис (`BillingService`) зачисляются на счёт банка в той же транзакции, что и операция клиента. В `TransactionMapper.ToDto` счёт банка подставляется вместо отсутствующего счёта клиента, а направление и `BalanceAfter` считаются по `FromBankAccountId`/`ToBankAccountId`. Поиск по номеру счёта в журнале операций (`operations.list`) учитывает и номера счетов банка. Сущность `BankAccount` (таблица `BankAccounts`): `Id`, `Number`, `Currency`, `Balance`, `OpenedAt`, `RowVersion`; уникальны номер и валюта.

## 22. OtpWindow, DialogService и страница «Счёт банка» — клиент (S18)

**Файлы:** `src/BankHub.Client/Infrastructure/OtpWindow.xaml(.cs)`, `Infrastructure/DialogService.cs`, `ViewModels/Dialogs/OtpDialogViewModel.cs`, `ViewModels/Pages/BankAccountViewModel.cs`, `BankAccountRowViewModel.cs`, `BankOperationRowViewModel.cs`, `Views/Pages/BankAccountView.xaml(.cs)`.

**`OtpWindow`** — отдельное окно ввода одноразового кода: в отличие от модального `DialogWindow` не блокирует главное окно и его меню. `DataContext` — тот же `DialogHostViewModel`; `Enter` срабатывает на кнопке «Подтвердить» (`IsDefault`), `Esc` обрабатывается в `PreviewKeyDown`, потому что в не-модальном окне `IsCancel` не срабатывает.

**`DialogService`:** `ShowNonModalAsync(DialogViewModel)` показывает `OtpWindow` в правом верхнем углу главного окна и возвращает `Task<bool>`, который завершается после закрытия окна; `HasPendingConfirmation` — открыто ли окно (пока открыто, новые операции не отправляются, а модальные диалоги не открываются); `ActivatePendingConfirmation()` — показать окно поверх; `CloseNonModal()` — закрыть окно при выходе из аккаунта, завершении сессии и потере соединения. Одновременно открыто не больше одного окна подтверждения: второй вызов показывает уже открытое и возвращает `false`.

**`OtpDialogViewModel`** — общий для перевода, платежа, оплаты с карты и запроса нового CVV: фабрики `ForTransfer`, `ForPayment`, `ForCardPay`, `ForCardCvv` передают функцию повтора операции с кодом. Результат — `Result` (`TransactionDto` или `CardCvvResultDto`), `TransactionResult`, `CvvResult`. Ошибки кода (`VALIDATION`, `OTP_REQUIRED`) показываются под полем, прочие бизнес-ошибки — плашкой `FailureMessage`; кнопка «Открыть «СМС-центр»» переводит оболочку на журнал SMS.

**Страница «Счёт банка»** (`BankAccountViewModel : PageViewModel`) — у оператора и администратора: карточки счетов банка по валютам (`BankAccountRowViewModel`: остаток, номер, дата открытия, «Собственные средства»/«Овердрафт»), фильтры периода и вида операции, таблица операций (`BankOperationRowViewModel`: дата, вид, назначение, клиент-контрагент, сумма со знаком, остаток счёта банка, инициатор) и пагинатор `PagerViewModel`. Действия: `bank.accounts`, `bank.transactions`.

## Сводка

| Класс | Слой | Где используется |
| --- | --- | --- |
| `Frame` | Shared / протокол | клиент, сервер, `ProtocolTester` |
| `FrameCodec` | Shared / протокол | `ClientConnection`, `NetworkClient`, `TesterConnection` |
| `Session` | Server / сеть | `SessionManager`, `Dispatcher` → `RequestContext`, все обработчики |
| `SessionManager` | Server / сеть | `ServerServices`, `TcpServer`, обработчики входа и блокировки, консоль |
| `ClientConnection` | Server / сеть | `TcpServer` (по одной задаче на соединение) |
| `Dispatcher` | Server / сеть | `TcpServer` → `ClientConnection.RunAsync` |
| `TransferService` | Server / бизнес-логика | `TransferHandlers`, `AccountHandlers` |
| `CommissionCalculator` | Shared / бизнес-логика | `TransferService` (списание), `TransferViewModel` (предупреждение до отправки) |
| `BillingService` | Server / бизнес-логика | `ApplicationHandlers` (одобрение заявки на подключение), `BillingScheduler` (ежемесячные начисления), `TransferService` (возобновление после пополнения), `ServerConsole` (команда `charge`) |
| `NotificationService` | Server / бизнес-логика | `TransferService`, `BillingService`, `ApplicationHandlers` (уведомления и SMS) |
| `OtpService` | Server / бизнес-логика | `TransferService`, `PaymentService` и `CardService` (подтверждение перевода, платежа, оплаты с карты и запроса нового CVV) |
| `PaymentService` | Server / бизнес-логика | `PaymentHandlers` (`payments.payees`, `payments.execute`, `payments.templates`, `payments.templateDelete`, `payments.schedules`, `payments.scheduleSave`, `payments.scheduleDelete`), `CardService` (оплата с карты), `AutoPaymentScheduler`, `ServerConsole` (команда `autopay`) |
| `AutoPaymentScheduler` | Server / фоновая служба | `Program` (запуск рядом с `BillingScheduler`), `PaymentService.RunDueAsync` |
| `CardService` | Server / бизнес-логика | `CardHandlers` (`cards.my`, `cards.issue`, `cards.setBlocked`, `cards.reveal`, `cards.pay`, `cards.cvvRequest`) |
| `BankAccountService` | Server / бизнес-логика | `TransferService` (пополнение и комиссия), `BillingService` (плата за сервис), `BankAccountHandlers` |
| `BankAccountHandlers` | Server / обработчики | `Dispatcher` (`bank.accounts`, `bank.transactions`) |
| `OtpWindow`, `DialogService` | Client / окна | `OtpDialogViewModel`, страницы «Перевод», «Платежи», «Карты» |
| `BankAccountViewModel` | Client / страница | пункт меню «Счёт банка» у оператора и администратора |
| `RequestKey` | Server / бизнес-логика | `TransferService`, `PaymentService` (ключ идемпотентности) |
| `SchemaGuard` | Server / данные | `Program` (проверка схемы БД при старте) |
| `AnalyticsHandlers` | Server / обработчики | `Dispatcher` (`analytics.personal`, `analytics.bank`) |
| `ChartControl` | Client / элементы | `AnalyticsView`, `BankAnalyticsView` |
| `StatementDocuments` | Client / документы | `AccountsViewModel` («Экспорт CSV»), `StatementDialogViewModel` (CSV и HTML выписки) |
| `NetworkClient` | Client / транспорт | `AppState`, `ApiClient`, экран входа |
| `ApiClient` | Client / API | все ViewModel-и страницы и диалоги |
