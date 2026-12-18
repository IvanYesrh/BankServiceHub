# Описание базы данных BankServiceHub

СУБД — SQL Server (LocalDB), база `BankServiceHub`, доступ через EF Core (`BankDbContext`, создаётся на каждый запрос). Миграций нет: схема создаётся по модели (`EnsureCreated`), при изменении схемы сервер запускается с ключом `--recreate-db`. Если база осталась от прежней версии, сервер при старте проверяет поля, добавленные расширениями S17 и S18 (`SchemaGuard`), и вместо ошибки SQL объясняет, что базу нужно пересоздать.

Общие правила:

- все первичные ключи — простые искусственные (`int IDENTITY`), кроме `AuditLogs.Id` (`bigint`);
- даты хранятся в UTC (`datetime2`), кроме `Clients.BirthDate` (`date`); при чтении даты получают `Kind=Utc` (ValueConverter в `BankDbContext`);
- деньги — `decimal(18,2)`, плата за сервис — `decimal(10,2)`;
- перечисления хранятся как `int` (значения — раздел 6.1 ТЗ);
- все внешние ключи — `OnDelete(DeleteBehavior.Restrict)`, кроме `AuditLogs.UserId` (`SetNull`); физическое удаление в приложении не используется;
- итоговая характеристика схемы — 3НФ с обоснованной денормализацией.

Итого: 16 таблиц, 156 столбцов (9 таблиц ТЗ + `ServiceCharges` из расширения S16b, `OtpCodes` из расширения S16f, справочник платежей `Payees` с шаблонами `PaymentTemplates` из расширения S16h, автоплатежами `AutoPayments` из расширения S16i и виртуальными картами `Cards` из расширения S16j; столбец `Notifications.Channel` добавлен расширением S16d, столбцы `Clients.Verification`, `VerifiedAt`, `VerifiedByUserId` — расширением S16g, `Transactions.PayeeId` и `Transactions.PayerAccount` — расширением S16h, `Cards.CvvHash`, `OtpCodes.Target` и `Transactions.RequestKey` — расширением S17, таблица `BankAccounts` и столбцы `Transactions.FromBankAccountId`, `Transactions.ToBankAccountId` — расширением S18).

## 1. Users — пользователи системы

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор пользователя |
| Login | nvarchar(20), NOT NULL, UNIQUE | логин для входа (4–20 символов) |
| PasswordHash | nvarchar(200), NOT NULL | хеш PBKDF2 в формате `v1.<iterations>.<saltBase64>.<hashBase64>` |
| Role | int, NOT NULL | роль: 1 — клиент, 2 — оператор, 3 — администратор |
| Status | int, NOT NULL, default 1 | статус: 1 — активен, 2 — заблокирован |
| FullName | nvarchar(100), NOT NULL | ФИО |
| FailedAttempts | int, NOT NULL, default 0 | число неудачных попыток входа подряд |
| LockedUntil | datetime2, NULL | до какого момента вход временно заблокирован |
| CreatedAt | datetime2, NOT NULL | дата создания |
| LastLoginAt | datetime2, NULL | дата последнего успешного входа |

## 2. Clients — профили клиентов банка

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор клиента |
| UserId | int, NOT NULL, FK → Users.Id, UNIQUE | пользователь, связанный с профилем (1:1) |
| Passport | nvarchar(9), NOT NULL, UNIQUE | серия и номер паспорта (`MP1234567`) |
| BirthDate | date, NOT NULL | дата рождения |
| Phone | nvarchar(13), NOT NULL, UNIQUE | телефон в формате `+375XXXXXXXXX` |
| Email | nvarchar(100), NOT NULL | адрес электронной почты |
| Address | nvarchar(200), NULL | адрес проживания |
| CreatedAt | datetime2, NOT NULL | дата регистрации |
| Verification | int, NOT NULL, default 1, индекс | статус проверки клиента банком (расширение S16g): 1 — на проверке, 2 — проверен, 3 — в обслуживании отказано |
| VerifiedAt | datetime2, NULL | дата проверки; NULL, пока клиент не проверен |
| VerifiedByUserId | int, NULL, FK → Users.Id | оператор, проверивший клиента (расширение S16g) |

Новый клиент регистрируется со статусом `Verification = 1` (на проверке) и до проверки оператором не может выполнять переводы — сервер отвечает `CLIENT_NOT_VERIFIED`. Демонстрационные клиенты `ivanov` и `sidorova` создаются уже проверенными оператором «Петрова А.С.» (`DbSeeder`).

## 3. Services — каталог сервисов банка

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор сервиса |
| Name | nvarchar(80), NOT NULL, UNIQUE | название (3–80 символов) |
| Description | nvarchar(500), NOT NULL | описание (10–500 символов) |
| Category | nvarchar(30), NOT NULL | категория из `Constants.ServiceCategories` |
| MonthlyFee | decimal(10,2), NOT NULL, CHECK ≥ 0 | плата в BYN за месяц (0 — бесплатно) |
| Requirements | nvarchar(300), NULL | требования к подключению |
| IsActive | bit, NOT NULL | сервис показывается в каталоге клиента |
| CreatedAt | datetime2, NOT NULL | дата создания |
| UpdatedAt | datetime2, NOT NULL | дата последнего изменения |

## 4. ClientServices — подключения сервисов клиентами (M:N)

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор подключения |
| ClientId | int, NOT NULL, FK → Clients.Id | клиент |
| ServiceId | int, NOT NULL, FK → Services.Id | сервис |
| Status | int, NOT NULL | статус: 1 — подключён, 2 — отключён, 3 — приостановлен (расширение S16b) |
| ConnectedAt | datetime2, NOT NULL | дата подключения |
| DisconnectedAt | datetime2, NULL | дата отключения |
| LastChargedAt | datetime2, NULL | дата последнего начисления абонентской платы (S16b); NULL у бесплатных сервисов |
| NextChargeAt | datetime2, NULL | дата следующего начисления (S16b); проверяется планировщиком сервера |

Уникальный отфильтрованный индекс `(ClientId, ServiceId) WHERE [Status] = 1` — одновременно активным может быть только одно подключение клиента к сервису; история отключений сохраняется. Приостановленное подключение (`Status = 3`) в этот фильтр не попадает, но повторная заявка на подключение такого сервиса отклоняется в обработчике заявки.

Индекс `(Status, NextChargeAt)` — выборка подключений, у которых наступил срок оплаты (планировщик начислений, S16b).

## 5. Accounts — счета клиентов

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор счёта |
| ClientId | int, NOT NULL, FK → Clients.Id | владелец счёта |
| Number | nvarchar(24), NOT NULL, UNIQUE | номер: `BY` + 2 цифры + `BSHB` + 16 цифр |
| Currency | nvarchar(3), NOT NULL | валюта: BYN, USD или EUR |
| Balance | decimal(18,2), NOT NULL, CHECK ≥ 0 | баланс |
| DailyLimit | decimal(18,2), NOT NULL, CHECK > 0 | суточный лимит расходных операций |
| OpenedAt | datetime2, NOT NULL | дата открытия |
| RowVersion | rowversion | версия строки для обнаружения параллельных изменений |

## 6. Applications — заявки клиентов

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | номер заявки |
| ClientId | int, NOT NULL, FK → Clients.Id | автор заявки |
| Type | int, NOT NULL | тип: 1 — подключение сервиса, 2 — открытие счёта |
| ServiceId | int, NULL, FK → Services.Id | сервис (для заявки на подключение) |
| Currency | nvarchar(3), NULL | валюта (для заявки на открытие счёта) |
| ClientComment | nvarchar(300), NULL | комментарий клиента |
| Status | int, NOT NULL | статус: 1 — новая, 2 — на рассмотрении, 3 — одобрена, 4 — отклонена, 5 — отозвана клиентом (S17) |
| OperatorId | int, NULL, FK → Users.Id | оператор, взявший заявку в работу |
| OperatorComment | nvarchar(300), NULL | комментарий оператора (причина отказа ≥ 5 символов) |
| CreatedAt | datetime2, NOT NULL | дата подачи |
| UpdatedAt | datetime2, NOT NULL | дата последнего изменения |
| DecidedAt | datetime2, NULL | дата решения |

Индекс `(Status, CreatedAt)` — выборка очереди по статусу с сортировкой по дате. В очередь оператора заявки клиентов с активным сервисом «Премиум-поддержка 24/7» ставятся первыми (признак `ApplicationDto.IsPriority`, расширение S17); отозванная заявка (`Status = 5`) решению не подлежит.

## 7. Transactions — операции по счетам

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор операции |
| Type | int, NOT NULL | тип: 1 — перевод, 2 — пополнение, 3 — плата за услугу (S16a, S16b), 4 — комиссия за перевод (S16c), 5 — платёж в пользу поставщика услуг (S16h) |
| FromAccountId | int, NULL, FK → Accounts.Id | счёт отправителя (у пополнения NULL) |
| ToAccountId | int, NULL, FK → Accounts.Id | счёт получателя (у платежа в пользу поставщика NULL) |
| FromBankAccountId | int, NULL, FK → BankAccounts.Id | счёт банка — источник пополнения счёта клиента (расширение S18) |
| ToBankAccountId | int, NULL, FK → BankAccounts.Id | счёт банка — получатель комиссии или платы за сервис (расширение S18) |
| PayeeId | int, NULL, FK → Payees.Id | поставщик услуг для платежа (расширение S16h) |
| PayerAccount | nvarchar(30), NULL | лицевой счёт плательщика у поставщика (расширение S16h) |
| Amount | decimal(18,2), NOT NULL, CHECK > 0 | сумма |
| Currency | nvarchar(3), NOT NULL | валюта операции (денормализация) |
| Purpose | nvarchar(140), NULL | назначение платежа |
| Status | int, NOT NULL | статус: 1 — успешно, 2 — отклонена |
| RejectReason | nvarchar(100), NULL | причина отказа |
| FromBalanceAfter | decimal(18,2), NULL | остаток на счёте отправителя после операции (снимок) |
| ToBalanceAfter | decimal(18,2), NULL | остаток на счёте получателя после операции (снимок) |
| InitiatedByUserId | int, NOT NULL, FK → Users.Id | инициатор операции (клиент или сотрудник) |
| RequestKey | nvarchar(64), NULL | ключ идемпотентности клиентского запроса (расширение S17): повтор с тем же ключом возвращает созданную операцию |
| CreatedAt | datetime2, NOT NULL | дата и время операции |

Индексы `(FromAccountId, CreatedAt)` и `(ToAccountId, CreatedAt)` — выписка и история по счёту, `(FromBankAccountId, CreatedAt)` и `(ToBankAccountId, CreatedAt)` — операции по счёту банка (расширение S18), `(PayeeId, CreatedAt)` — история платежей конкретному поставщику, уникальный отфильтрованный индекс `(InitiatedByUserId, RequestKey) WHERE RequestKey IS NOT NULL` — защита от двойного списания при повторной отправке запроса (расширение S17). Отклонённые операции сохраняются наравне с успешными.

Плата за услугу (`Type = 3`, расширения S16a и S16b) — списание абонентской платы за сервис: `FromAccountId` — счёт списания в BYN, `ToAccountId` пуст, а с расширения S18 получателем указан счёт банка в `ToBankAccountId` (`ToBalanceAfter` — остаток счёта банка после зачисления). За первый месяц плату инициирует оператор, одобривший заявку; ежемесячные начисления делает фоновый планировщик и записывает их от имени клиента — владельца подключения. Схема таблицы при этих операциях не меняется.

Комиссия за перевод (`Type = 4`, расширение S16c) — отдельная операция списания со счёта отправителя в момент перевода другому клиенту: та же дата и время, что у перевода, `ToAccountId` пуст, с расширения S18 получателем указан счёт банка в `ToBankAccountId`, `FromBalanceAfter` — остаток после списания суммы и комиссии, назначение «Комиссия за перевод 100,00 BYN». Между своими счетами комиссия не создаётся. Ставка и границы задаются секцией `Commission` в `appsettings.json`, поэтому в БД они не хранятся: история фиксирует уже рассчитанную сумму.

Платёж в пользу поставщика услуг (`Type = 5`, расширение S16h) — списание со счёта клиента в адрес внешнего поставщика из справочника «ЕРИП»: `FromAccountId` — счёт списания в BYN, `ToAccountId` пуст, заполнены `PayeeId` и лицевой счёт плательщика `PayerAccount`. Получатель денег находится вне банка, поэтому счёт получателя не создаётся — связь идёт через справочник `Payees`. Суточный лимит счёта общий для переводов и платежей: `SpentTodayAsync` суммирует успешные операции типов 1 и 5 за текущие сутки.

Пополнение (`Type = 2`) с расширения S18 — это перевод со счёта банка на счёт клиента: `FromAccountId` пуст, источник указан в `FromBankAccountId` (счёт банка в валюте счёта клиента), `FromBalanceAfter` — остаток счёта банка после списания, `ToBalanceAfter` — остаток счёта клиента. Операции со счётом банка суточный лимит клиента не расходуют и в `SpentTodayAsync` не попадают.

## 8. Notifications — уведомления пользователей

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор уведомления |
| UserId | int, NOT NULL, FK → Users.Id | получатель |
| Type | int, NOT NULL | тип: 1 — статус заявки, 2 — поступление, 3 — пополнение, 4 — системное, 5 — плата за услугу (S16a), 6 — код подтверждения операции (S16f), 7 — выполненный платёж (S16h) |
| Title | nvarchar(100), NOT NULL | заголовок |
| Message | nvarchar(400), NOT NULL | текст |
| IsRead | bit, NOT NULL, default 0 | уведомление прочитано |
| Channel | int, NOT NULL, default 1 | канал доставки: 1 — в приложении, 2 — SMS (расширение S16d) |
| CreatedAt | datetime2, NOT NULL | дата создания |

Индекс `(UserId, IsRead)` — список уведомлений и счётчик непрочитанных; индекс `(UserId, Channel, CreatedAt)` — журнал «СМС-центра»: записи канала SMS по клиенту в порядке убывания даты.

Записи канала SMS (расширение S16d) создаются автоматически вместе с уведомлением о движении по счёту, если у клиента подключена услуга «SMS-информирование»: текст начинается с «BankServiceHub: », длина ограничена 160 символами, `IsRead` сразу `1` — SMS не участвуют в счётчике непрочитанных. Телефон в записи не дублируется: журнал берёт его из `Clients.Phone`, поэтому один и тот же номер виден и в профиле, и в «СМС-центре».

## 9. AuditLogs — журнал аудита

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | bigint, PK, IDENTITY | идентификатор записи |
| UserId | int, NULL, FK → Users.Id (SetNull) | пользователь, если он известен |
| Login | nvarchar(20), NULL | логин на момент события (снимок) |
| Action | nvarchar(40), NOT NULL | код действия из `AuditActions` (36 значений) |
| Entity | nvarchar(30), NULL | имя сущности, к которой относится действие |
| EntityId | nvarchar(30), NULL | идентификатор сущности |
| Details | nvarchar(500), NULL | подробности (сумма, причина, объект) |
| Result | int, NOT NULL | результат: 1 — успешно, 2 — ошибка |
| IpAddress | nvarchar(45), NOT NULL | IP-адрес клиента |
| CreatedAt | datetime2, NOT NULL | дата и время события |

Индекс по `CreatedAt` — выборка журнала за период.

Записи планировщика начислений (S16b) пишутся без пользователя (`UserId` и `Login` пусты), в поле `IpAddress` — значение `system`.

## 10. ServiceCharges — ежемесячные начисления за сервисы (расширение S16b)

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор начисления |
| ClientServiceId | int, NOT NULL, FK → ClientServices.Id | подключение, за которое начислена плата |
| Amount | decimal(18,2), NOT NULL, CHECK ≥ 0 | сумма начисления в BYN |
| Currency | nvarchar(3), NOT NULL | валюта начисления (всегда BYN) |
| PeriodStart | datetime2, NOT NULL | начало оплачиваемого периода |
| PeriodEnd | datetime2, NOT NULL | конец оплачиваемого периода |
| Status | int, NOT NULL | результат: 1 — оплачено, 2 — не удалось списать |
| FailureReason | nvarchar(100), NULL | причина неудачи («Недостаточно средств» и т. п.) |
| TransactionId | int, NULL, FK → Transactions.Id (SetNull) | операция списания при успехе |
| CreatedAt | datetime2, NOT NULL | дата и время попытки начисления |

Индексы `(ClientServiceId, CreatedAt)` и `CreatedAt` — история начислений по подключению и отчёт «Доходы от услуг» за период. Неудачные попытки сохраняются наравне с успешными: по ним видно задолженность клиента и время следующей попытки (`ClientServices.NextChargeAt`).

Первое начисление за платный сервис создаётся вместе с платой за подключение (S16a), дальше — по одной записи на каждую попытку планировщика.

## 11. OtpCodes — одноразовые коды подтверждения операций (расширение S16f)

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор кода |
| UserId | int, NOT NULL, FK → Users.Id | пользователь, которому выдан код |
| Code | nvarchar(6), NOT NULL | код из шести цифр (строка, чтобы сохранялись ведущие нули) |
| Purpose | nvarchar(16), NOT NULL | назначение: `TRANSFER` — подтверждение перевода, `PAYMENT` — подтверждение платежа или оплаты с карты (S17), `CARD_CVV` — подтверждение запроса нового CVV карты (S18) |
| Amount | decimal(18,2), NOT NULL | сумма операции, к которой привязан код (у запроса нового CVV — 0) |
| Target | nvarchar(64), NOT NULL | получатель операции (счёт получателя, поставщик и лицевой счёт, маска карты) или идентификатор карты для запроса CVV: код нельзя применить к другой операции (расширения S17, S18) |
| Attempts | int, NOT NULL, default 0, CHECK ≥ 0 | число неверных вводов |
| IsUsed | bit, NOT NULL, default false | код использован, просрочен или заблокирован |
| CreatedAt | datetime2, NOT NULL | дата и время выдачи |
| ExpiresAt | datetime2, NOT NULL | момент, после которого код недействителен |

Индексы `(UserId, IsUsed)` — поиск действующего кода при проверке, `(UserId, CreatedAt)` — история кодов пользователя. Действующим считается последний выданный неиспользованный код: при выдаче нового прежние помечаются использованными, поэтому старый код не сработает. Срок действия задаётся `Constants.OtpTtlMinutes`, число попыток — `Constants.OtpMaxAttempts`; блокировка после исчерпания попыток тоже выражается признаком `IsUsed`.

Код выдаётся только после проверок остатка и суточного лимита, привязан к назначению, сумме и получателю (`Target`) и не перевыпускается, пока действует прежний (расширение S17). Сам код в открытом виде хранится сознательно: система учебная, коды живут минуты и одноразовые. В промышленной системе вместо кода хранился бы его хеш.

## 12. Payees — справочник поставщиков услуг (расширение S16h)

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор поставщика |
| Code | nvarchar(10), NOT NULL, UNIQUE | код услуги в системе расчётов (как код услуги в ЕРИП) |
| Name | nvarchar(80), NOT NULL, UNIQUE | название поставщика («Минскводоканал», «А1») |
| Category | nvarchar(30), NOT NULL | категория из `Constants.PayeeCategories` |
| Description | nvarchar(200), NULL | пояснение для клиента (что оплачивается) |
| IsActive | bit, NOT NULL, default 1 | поставщик показывается в справочнике клиента |
| CreatedAt | datetime2, NOT NULL | дата добавления в справочник |

Уникальность кода и названия не даёт завести дубли услуг; индекс `(Category, IsActive)` — выборка справочника по категории (фильтр страницы «Платежи»). Неактивный поставщик остаётся в истории операций: платёж по нему выполнить нельзя, но старые записи читаются.

## 13. PaymentTemplates — шаблоны платежей клиентов (расширение S16h)

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор шаблона |
| ClientId | int, NOT NULL, FK → Clients.Id | владелец шаблона |
| PayeeId | int, NOT NULL, FK → Payees.Id | поставщик услуг |
| PayerAccount | nvarchar(30), NOT NULL | лицевой счёт плательщика у поставщика |
| Amount | decimal(18,2), NULL | сумма последнего платежа по шаблону (подставляется в форму) |
| CreatedAt | datetime2, NOT NULL | дата создания |
| UpdatedAt | datetime2, NOT NULL | дата последнего платежа по шаблону |

Уникальный индекс `(ClientId, PayeeId, PayerAccount)` — один шаблон на пару «поставщик + лицевой счёт»: повторный платёж с галочкой «Сохранить как шаблон» не создаёт дубль, а обновляет сумму и дату. Список шаблонов сортируется по `UpdatedAt`: сверху то, чем клиент пользуется чаще всего.

## 14. AutoPayments — автоплатежи по расписанию (расширение S16i)

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор автоплатежа |
| ClientId | int, NOT NULL, FK → Clients.Id | владелец расписания |
| AccountId | int, NOT NULL, FK → Accounts.Id | счёт списания (только BYN) |
| PayeeId | int, NOT NULL, FK → Payees.Id | поставщик услуг |
| PayerAccount | nvarchar(30), NOT NULL | лицевой счёт плательщика у поставщика |
| Amount | decimal(18,2), NOT NULL | сумма одного списания |
| PeriodDays | int, NOT NULL | период повторения: 7, 14 или 30 дней (`Constants.AutoPaymentPeriods`) |
| NextRunAt | datetime2, NOT NULL | дата ближайшего списания; после неудачи сдвигается на `RetryHours` часов |
| LastRunAt | datetime2, NULL | дата последнего исполнения (NULL — ещё не выполнялся) |
| LastResult | nvarchar(100), NULL | результат последнего исполнения: «Успешно» или причина отказа |
| IsActive | bit, NOT NULL, default 1 | автоплатёж включён: планировщик его выполняет |
| CreatedAt | datetime2, NOT NULL | дата настройки расписания |

Уникальный индекс `(ClientId, PayeeId, PayerAccount)` — одно расписание на пару «поставщик + лицевой счёт»; повторная настройка обновляет сумму и период, а не создаёт дубль. Индекс `(IsActive, NextRunAt)` — выборка планировщиком (`PaymentService.RunDueAsync`): включённые автоплатежи, у которых наступил срок. Расписание не зависит от шаблона платежа: удаление шаблона не выключает автоплатёж, клиент управляет им отдельно. `LastRunAt` и `LastResult` хранят результат последней попытки, чтобы страница «Платежи» показывала состояние без обращения к журналу операций.

## 15. Cards — виртуальные карты клиентов (расширение S16j)

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор карты |
| ClientId | int, NOT NULL, FK → Clients.Id | владелец карты |
| AccountId | int, NOT NULL, FK → Accounts.Id | счёт, к которому привязана карта (валюта карты — валюта счёта) |
| Number | char/nvarchar(16), NOT NULL, UNIQUE | полный 16-значный номер с контрольной цифрой по алгоритму Луна |
| HolderName | nvarchar(100), NOT NULL | держатель карты (ФИО клиента на момент выпуска) |
| ExpiresAt | datetime2, NOT NULL | последний день срока действия (выпуск + `Constants.CardValidityYears` лет) |
| Status | int, NOT NULL, default 1 | хранимый статус: `Active` (1) или `Blocked` (2); `Expired` вычисляется по сроку |
| BlockReason | nvarchar(100), NULL | причина блокировки, если клиент её указал |
| CvvHash | nvarchar(200), NOT NULL | хеш CVV (PBKDF2 с солью, расширение S17): сам код не хранится и показывается клиенту один раз — в ответе на выпуск карты; запрос нового CVV (`cards.cvvRequest`, S18) перезаписывает хеш, а новый код приходит только в SMS |
| CreatedAt | datetime2, NOT NULL | дата выпуска |

Уникальный индекс `Number` — номер карты не повторяется (генератор проверяет его в БД, до 10 попыток). Индексы `(ClientId, CreatedAt)` — список карт клиента, `(AccountId, Status)` — проверка «одна карта на счёт» и поиск действующей карты счёта. В списке карт в протокол уходит только маска «**** **** **** 1234»; полный номер владелец получает отдельным действием `cards.reveal` с записью в аудит (`CARD_REVEAL`, расширение S17). CVV не хранится: в БД лежит только PBKDF2-хеш, поэтому после выпуска код восстановить нельзя — клиент видит его один раз. Оплата с карты (`cards.pay`) списывает деньги со счёта карты и проверяет CVV по хешу. Забытый CVV восстановить нельзя, но можно запросить новый (`cards.cvvRequest`, расширение S18): сервер выпускает новый код, перезаписывает `CvvHash` (прежний CVV перестаёт действовать) и отправляет новый код в «СМС-центр»; в журнале аудита остаётся запись `CARD_CVV_SMS`, по которой считается лимит — не чаще `Constants.CvvSmsDailyLimit` успешных отправок за сутки.

## 16. BankAccounts — счета банка (расширение S18)

| Атрибут | Тип данных | Описание |
| --- | --- | --- |
| Id | int, PK, IDENTITY | идентификатор счёта банка |
| Number | nvarchar(24), NOT NULL, UNIQUE | номер в формате счёта клиента: `BY00BSHB` + 16 цифр |
| Currency | nvarchar(3), NOT NULL, UNIQUE | валюта: BYN, USD или EUR; один счёт банка на валюту |
| Balance | decimal(18,2), NOT NULL | остаток собственных средств банка; может быть отрицательным (овердрафт) |
| OpenedAt | datetime2, NOT NULL | дата открытия |
| RowVersion | rowversion | версия строки для обнаружения параллельных изменений |

Счёт банка не принадлежит клиенту: на него не распространяется суточный лимит и проверка «баланс ≥ 0» — вклады клиентов являются обязательствами банка, поэтому отрицательный остаток означает овердрафт. Со счёта банка в валюте счёта клиента выполняется пополнение (`Transactions.FromBankAccountId`), на него зачисляются комиссия за перевод другому клиенту и плата за подключённые сервисы (`Transactions.ToBankAccountId`). Отсутствие счёта банка в нужной валюте — ошибка демо-данных (`CONFLICT` с подсказкой пересоздать базу ключом `--recreate-db`), а не повод создавать счёт на лету.

## Связи

| Связь | Тип | Реализация | Правило удаления |
| --- | --- | --- | --- |
| Users — Clients | 1:1 | `Clients.UserId` UNIQUE | Restrict |
| Clients — Accounts | 1:N | `Accounts.ClientId` | Restrict |
| Clients — Applications | 1:N | `Applications.ClientId` | Restrict |
| Clients — Services | M:N | `ClientServices` (ClientId, ServiceId) | Restrict |
| Services — Applications | 1:N | `Applications.ServiceId` (NULL для открытия счёта) | Restrict |
| Users — Applications | 1:N | `Applications.OperatorId` (оператор решения) | Restrict |
| Accounts — Transactions | 1:N (дважды) | `Transactions.FromAccountId`, `Transactions.ToAccountId` | Restrict |
| BankAccounts — Transactions | 1:N (дважды) | `Transactions.FromBankAccountId`, `Transactions.ToBankAccountId` | Restrict |
| Users — Transactions | 1:N | `Transactions.InitiatedByUserId` | Restrict |
| Users — Notifications | 1:N | `Notifications.UserId` | Restrict |
| Users — AuditLogs | 1:N | `AuditLogs.UserId` | SetNull |
| Users — OtpCodes | 1:N | `OtpCodes.UserId` | Restrict |
| ClientServices — ServiceCharges | 1:N | `ServiceCharges.ClientServiceId` | Restrict |
| Transactions — ServiceCharges | 1:N | `ServiceCharges.TransactionId` (NULL у неудачных попыток) | SetNull |
| Payees — Transactions | 1:N | `Transactions.PayeeId` (NULL у переводов и пополнений) | Restrict |
| Payees — PaymentTemplates | 1:N | `PaymentTemplates.PayeeId` | Restrict |
| Clients — PaymentTemplates | 1:N | `PaymentTemplates.ClientId` | Restrict |
| Clients — AutoPayments | 1:N | `AutoPayments.ClientId` | Restrict |
| Accounts — AutoPayments | 1:N | `AutoPayments.AccountId` | Restrict |
| Payees — AutoPayments | 1:N | `AutoPayments.PayeeId` | Restrict |
| Clients — Cards | 1:N | `Cards.ClientId` | Restrict |
| Accounts — Cards | 1:N | `Cards.AccountId` | Restrict |

## Ключи

| Таблица | Первичный ключ | Тип ключа | Альтернативные ключи |
| --- | --- | --- | --- |
| Users | Id | простой, искусственный | Login |
| Clients | Id | простой, искусственный | UserId, Passport, Phone |
| Services | Id | простой, искусственный | Name |
| ClientServices | Id | простой, искусственный | составной уникальный отфильтрованный (ClientId, ServiceId) WHERE Status = 1 |
| Accounts | Id | простой, искусственный | Number |
| Applications | Id | простой, искусственный | — |
| Transactions | Id | простой, искусственный | составной уникальный отфильтрованный (InitiatedByUserId, RequestKey) WHERE RequestKey IS NOT NULL (S17) |
| Notifications | Id | простой, искусственный | — |
| AuditLogs | Id | простой, искусственный (bigint) | — |
| ServiceCharges | Id | простой, искусственный | — |
| OtpCodes | Id | простой, искусственный | — |
| Payees | Id | простой, искусственный | Code, Name |
| PaymentTemplates | Id | простой, искусственный | составной уникальный (ClientId, PayeeId, PayerAccount) |
| AutoPayments | Id | простой, искусственный | составной уникальный (ClientId, PayeeId, PayerAccount) |
| Cards | Id | простой, искусственный | Number |
| BankAccounts | Id | простой, искусственный | Number, Currency |

Составных первичных ключей нет: связь M:N реализована сущностью `ClientServices` с собственным ключом, потому что подключение имеет атрибуты (статус, даты) и историю.

## Денормализация

| Поле | Что дублирует | Зачем |
| --- | --- | --- |
| `Transactions.Currency` | валюту счёта | история не должна меняться при изменении справочника валют |
| `Transactions.FromBalanceAfter` / `ToBalanceAfter` | баланс после операции | выписка и отчёты показывают состояние счёта на момент операции |
| `AuditLogs.Login` | логин пользователя | запись аудита остаётся читаемой после переименования или удаления связи |
| `Services.MonthlyFee` (в `ClientServices` не дублируется) | — | плата берётся из каталога на момент подключения только для отображения; изменение платы не меняет историю подключений |

## Требования к проектированию БД (п. 5.1 ТЗ) и их реализация

| № | Требование | Реализация |
| --- | --- | --- |
| 1 | Пользователи трёх ролей, логин уникален | `Users.Role`, `UNIQUE(Login)` |
| 2 | Профиль клиента: паспорт, дата рождения, телефон, email, адрес; паспорт и телефон уникальны | `Clients`, `UNIQUE(Passport)`, `UNIQUE(Phone)` |
| 3 | До 5 счетов в BYN, USD, EUR | `Accounts` + `Limits:MaxAccountsPerClient`, проверка валюты в `Constants.Currencies` |
| 4 | Уникальный 24-символьный номер, баланс ≥ 0, лимит > 0 | `UNIQUE(Number)`, `CK_Accounts_Balance`, `CK_Accounts_DailyLimit` |
| 5 | Операция фиксируется с суммой, валютой, статусом, назначением и остатками | `Transactions` + снимки остатков |
| 6 | Отклонённые операции сохраняются с причиной | `Transactions.Status`, `RejectReason` |
| 7 | Каталог сервисов: название, категория, описание, плата, требования, активность | `Services` |
| 8 | Подключение и отключение сервисов с историей, одно активное подключение | `ClientServices` + отфильтрованный уникальный индекс |
| 9 | Заявки проходят статусы и фиксируют оператора и комментарий | `Applications.Status`, `OperatorId`, `OperatorComment`, `DecidedAt` |
| 10 | Уведомления с признаком прочтения | `Notifications.IsRead` |
| 11 | Журнал аудита с логином, IP, результатом и временем | `AuditLogs` |
| 12 | Обнаружение параллельных изменений, без физического удаления | `Accounts.RowVersion`, `BankAccounts.RowVersion`, `DeleteBehavior.Restrict`, `SetNull` только для аудита |

## Начальные данные

`DbSeeder` выполняется, если таблица `Users` пуста: 5 пользователей (`admin`, `operator`, `operator2`, `ivanov`, `sidorova`), 3 счёта клиентов и 3 счёта банка (S18: BYN 995 702,50; USD 99 700,00; EUR 100 000,00), 7 услуг каталога (S17: у каждой есть проверяемый эффект — `ServiceNames`), 9 подключений, 2 заявки, 10 операций (3 открытия счетов со счёта банка, 4 платы за сервисы, пополнение, перевод и комиссия), 4 оплаченных начисления `ServiceCharges`, по 2 уведомления каждому клиенту, 8 поставщиков услуг (S16h), 3 шаблона платежей, 2 автоплатежа (S16i) и 2 виртуальные карты (S16j; демо-CVV обеих — `123`). Полный перечень — п. 5.2 ТЗ и `README.md`.
