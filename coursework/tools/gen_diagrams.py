#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Генерация исходных текстов диаграмм PlantUML для пояснительной записки.

Запуск:  python3 gen_diagrams.py
Результат: файлы coursework/diagrams/fig-*.puml (рендер — tools/node/render_all.sh).
"""
import os

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'diagrams')

HEAD = """skinparam shadowing false
skinparam defaultTextAlignment center
skinparam defaultFontSize 12
skinparam ArrowFontSize 11
"""

D = {}

# ---------------------------------------------------------------- глава 1
D['fig-1-1-process'] = r"""@startuml
title Бизнес-процесс обслуживания клиента в системе BankServiceHub
""" + HEAD + r"""skinparam ActivityFontSize 12
|Клиент|
|Приложение|
|Сервер|
start
|Клиент|
:Вход или регистрация;
|Приложение|
:Открытие оболочки;
|Клиент|
:Выбор операции;
|Приложение|
:Отправка запроса;
|Сервер|
:Проверка сессии и прав;
if (Операция клиента с деньгами?) then (да)
  :Выдача одноразового кода\nв «СМС-центр»;
  |Клиент|
  :Ввод кода в окне\nподтверждения;
  |Сервер|
  :Проверка кода;
else (нет)
endif
:Операция в транзакции;
:Запись в журнал аудита;
|Приложение|
:Обновление экрана;
|Клиент|
:Получение результата;
stop
@enduml
"""

# ---------------------------------------------------------------- глава 2
D['fig-2-1-context'] = r"""@startuml
title Контекстная диаграмма системы BankServiceHub
""" + HEAD + r"""skinparam componentStyle rectangle
skinparam actorStyle awesome
skinparam ComponentFontSize 12
top to bottom direction
actor "Клиент" as Client
actor "Оператор" as Operator
actor "Администратор" as Admin
rectangle " " {
  component "WPF-клиент\nBankHub.Client" as Wpf
  component "TCP-сервер\nBankHub.Server" as Server
  component "ProtocolTester" as Tester
  component "BankHub.Shared\n(DTO, протокол)" as Shared
  note "Система BankServiceHub: один пользователь — одна активная сессия.\nPush-события: notification.new, balance.changed,\napplication.created, application.changed, session.terminated." as N
}
database "SQL Server LocalDB\n16 таблиц" as Db
Client --> Wpf : счета, переводы,\nплатежи, заявки
Operator --> Wpf : заявки, клиенты,\nоперации, отчёты
Admin --> Wpf : пользователи,\nкаталог, аудит
Wpf --> Server : TCP 5050\n4 байта длины + JSON
Tester --> Server : TCP 5050
Server --> Db : EF Core 10
Wpf ..> Shared : использует
Server ..> Shared : использует
Tester ..> Shared : использует
Client -[hidden,norank]right- Operator
Operator -[hidden,norank]right- Admin
Wpf -[hidden,norank]right- Server
Shared -[hidden,norank]right- Tester
Wpf -[hidden]down- Shared
Server -[hidden]down- Tester
Shared -[hidden]down- N
Tester -[hidden]down- Db
@enduml
"""


def usecase(title, actor, packages):
    """Компактная диаграмма вариантов использования: актёр слева, пакеты в столбец."""
    s = ['@startuml', 'title ' + title, HEAD.rstrip(),
         'skinparam packageStyle rectangle',
         'skinparam ActorFontSize 12',
         'skinparam usecaseFontSize 12',
         'skinparam PackageFontSize 12',
         'skinparam nodesep 14',
         'skinparam ranksep 40',
         'left to right direction',
         'actor "%s" as Actor' % actor,
         'rectangle "BankServiceHub" {']
    ids = []
    for pi, (pname, cases) in enumerate(packages):
        s.append('  package "%s" {' % pname)
        for ci, case in enumerate(cases):
            uid = 'UC%d_%d' % (pi, ci)
            ids.append(uid)
            s.append('    usecase "%s" as %s' % (case, uid))
        s.append('  }')
    s.append('}')
    for uid in ids:
        s.append('Actor --> %s' % uid)
    s.append('@enduml')
    return '\n'.join(s) + '\n'


D['fig-2-2-uc-customer-1'] = usecase(
    'Варианты использования клиента: доступ, счета и операции',
    'Клиент банка',
    [('Доступ и профиль', ['Регистрация', 'Вход и выход', 'Смена пароля',
                           'Контактные данные', 'Уведомления', 'СМС-центр']),
     ('Счета и операции', ['Счета и баланс', 'История операций', 'Выписка и экспорт',
                           'Перевод между своими счетами', 'Перевод другому клиенту',
                           'Аналитика'])])

D['fig-2-3-uc-customer-2'] = usecase(
    'Варианты использования клиента: платежи, карты, сервисы и заявки',
    'Клиент банка',
    [('Платежи и карты', ['Платёж поставщику', 'Шаблоны платежей', 'Автоплатежи',
                          'Выпуск карты', 'Блокировка карты', 'Оплата с карты']),
     ('Сервисы и заявки', ['Каталог сервисов', 'Мои сервисы', 'Заявка на сервис',
                           'Заявка на счёт', 'Отзыв заявки']),
     ('Подтверждение и CVV (S18)', ['Подтверждение операции кодом', 'Новый CVV в SMS'])])

D['fig-2-4-uc-operator'] = usecase(
    'Варианты использования оператора банка',
    'Оператор банка',
    [('Очередь заявок', ['Просмотр очереди', 'Взять в работу', 'Одобрить или отклонить',
                         'Вернуть в очередь']),
     ('Клиенты', ['Поиск и карточка клиента', 'Блокировка клиента',
                  'Пополнение счёта', 'Изменение лимита', 'Проверка клиента']),
     ('Операции и отчёты', ['Журнал операций', 'Отчёты по заявкам и операциям',
                            'Аналитика банка', 'Счёт банка'])])

D['fig-2-5-uc-admin'] = usecase(
    'Варианты использования администратора',
    'Администратор',
    [('Пользователи', ['Список пользователей', 'Создание сотрудника', 'Изменение сотрудника',
                       'Блокировка пользователя', 'Сброс пароля']),
     ('Каталог и аудит', ['Управление каталогом сервисов', 'Журнал аудита',
                          'Сводная статистика', 'Аналитика банка', 'Счёт банка'])])

D['fig-2-6-act-transfer'] = r"""@startuml
title Диаграмма деятельности: перевод средств
""" + HEAD + r"""skinparam ActivityFontSize 12
|Клиент|
|Сервер|
start
|Клиент|
:Ввод реквизитов\nи отправка запроса;
|Сервер|
:Проверка сессии, роли,\nданных клиента и валют;
if (Данные корректны?) then (нет)
  :Отказ, операция «Отклонена»;
  stop
endif
:Расчёт комиссии, проверка\nостатка и лимита;
if (Хватает средств и лимита?) then (нет)
  :Отказ, операция «Отклонена»;
  stop
endif
:Запрос и проверка одноразового кода\n(с S18 — для любой суммы);
repeat
  :Транзакция: списание, зачисление,\nзапись операции, комиссия на счёт банка;
repeat while (Конфликт версии строки\nи попыток меньше трёх?) is (да) not (нет)
:Аудит, push balance.changed,\nуведомления;
|Клиент|
:Обновление остатков\nи истории операций;
stop
@enduml
"""

D['fig-2-7-act-application'] = r"""@startuml
title Диаграмма деятельности: обработка заявки клиента
""" + HEAD + r"""skinparam ActivityFontSize 12
|Клиент|
|Оператор|
|Сервер|
start
|Клиент|
:Заявка на сервис\nили открытие счёта;
|Сервер|
:Заявка «Новая»,\npush операторам;
|Оператор|
:Выбор заявки и решение;
|Сервер|
if (Заявка уже в работе?) then (да)
  :Отказ: заявка\nу другого оператора;
  stop
endif
:Статус «На рассмотрении»;
if (Заявка одобрена?) then (да)
  if (Сервис платный?) then (да)
    :Списание платы\nза первый месяц;
    if (Списание выполнено?) then (нет)
      :Сервис приостановлен,\nповтор через 24 часа;
    endif
  endif
  :Подключение сервиса\nили открытие счёта;
else (нет)
  :Статус «Отклонена»,\nпричина отказа;
endif
:Аудит, уведомление,\npush application.changed;
|Клиент|
:Получение уведомления;
stop
@enduml
"""

D['fig-2-8-seq-request'] = r"""@startuml
title Последовательность обработки запроса и push-события
""" + HEAD + r"""skinparam ParticipantFontSize 12
skinparam sequenceMessageFontSize 12
skinparam maxMessageSize 110
autonumber
actor "Пользователь" as User
participant "Клиент" as Cli
participant "Сервер" as Srv
database "БД" as Db
== Вход ==
User -> Cli : логин и пароль
Cli -> Srv : auth.login
Srv -> Db : поиск пользователя, проверка PBKDF2
Db --> Srv : пользователь
Srv --> Cli : токен, роль, ФИО
Cli -> Cli : открыть оболочку по роли
== Запрос с токеном ==
User -> Cli : «Выполнить перевод»
Cli -> Srv : transfers.execute + токен
Srv -> Srv : сессия по токену, проверка роли
Srv -> Db : транзакция: счета, лимит, операция
Db --> Srv : TransactionDto
Srv --> Cli : ответ ok = true
Cli -> Cli : «Перевод выполнен», обновить историю
== Push-событие вне запроса ==
Srv --> Cli : push balance.changed
Cli -> Srv : notifications.unreadCount
Srv --> Cli : число непрочитанных
== Завершение сессии ==
Srv --> Cli : push session.terminated
Cli -> Cli : закрыть оболочку, окно входа
@enduml
"""

D['fig-2-9-comm-transfer'] = r"""@startuml
title Диаграмма коммуникации: перевод средств
""" + HEAD + r"""skinparam componentStyle rectangle
skinparam ComponentFontSize 12
top to bottom direction
component "TransferViewModel" as VM
component "ApiClient" as Api
component "NetworkClient" as Net
component "Dispatcher" as Disp
component "TransferHandlers" as H
component "TransferService" as Svc
component "OtpService" as Otp
database "BankDbContext" as Db
component "SessionManager" as Ses
VM -> Api : "1: ExecuteAsync"
Api -> Net : "2: SendAsync"
Net -> Disp : "3: кадр req"
Disp -> H : "4: handler"
H -> Svc : "5: TransferAsync"
Svc -> Otp : "5.1: Issue, Verify"
Svc -> Db : "5.2: транзакция"
Svc -> Ses : "5.3: push"
note bottom of Ses
  Ответ возвращается по цепочке 6–10: TransferService,
  TransferHandlers, Dispatcher, NetworkClient, ApiClient,
  TransferViewModel.
end note
VM -[hidden]right- Api
Api -[hidden]right- Net
Disp -[hidden]right- H
H -[hidden]right- Svc
Otp -[hidden]right- Db
Db -[hidden]right- Ses
VM -[hidden]down- Disp
Api -[hidden]down- H
Net -[hidden]down- Svc
Disp -[hidden]down- Otp
H -[hidden]down- Db
Svc -[hidden]down- Ses
@enduml
"""

D['fig-2-10-state-application'] = r"""@startuml
title Диаграмма состояний: заявка клиента
""" + HEAD + r"""skinparam stateFontSize 12
[*] --> New : подать заявку
New --> InReview : взять в работу
New --> Cancelled : отозвать
InReview --> Approved : одобрить
InReview --> Rejected : отклонить
InReview --> New : вернуть в очередь
Cancelled --> [*]
Rejected --> [*]
Approved --> [*]
New : Новая
InReview : На рассмотрении
Approved : Одобрена
Rejected : Отклонена
Cancelled : Отозвана
@enduml
"""

D['fig-2-11-state-card'] = r"""@startuml
title Диаграмма состояний: виртуальная карта
""" + HEAD + r"""skinparam stateFontSize 12
[*] --> Active : выпуск карты
Active --> Blocked : клиент блокирует
Blocked --> Active : клиент разблокирует
Active --> Expired : срок действия истёк
Blocked --> Expired : срок действия истёк
Expired --> [*]
Active : Активна
Blocked : Заблокирована
Expired : Срок действия истёк
note right of Active
  Оплата с карты доступна
  при подключённом сервисе
end note
note right of Blocked
  Оплата невозможна
  до разблокировки
end note
@enduml
"""

CLS = """skinparam classAttributeIconSize 0
skinparam ClassFontSize 12
skinparam ClassAttributeFontSize 11
skinparam PackageFontSize 12
hide empty members
"""

D['fig-2-12-cls-server-net'] = r"""@startuml
title Диаграмма классов: сетевой слой сервера
""" + HEAD + CLS + r"""top to bottom direction
class TcpServer {
  +TcpServer(services, dispatcher)
  +RunAsync(ct) : Task
  +StopAsync() : Task
}
class ClientConnection {
  +Id : string
  +RemoteAddress : string
  +Session : Session?
  +SendAsync(frame, ct) : Task
  +RunAsync(ct) : Task
  +Close() : void
}
class Dispatcher {
  +Register(action, roles, handler)
  +RegisterAll(assembly)
  +HandleAsync(request, connection) : Frame
}
interface IHandlerGroup {
  +Register(d : Dispatcher)
}
class RequestContext {
  +Request : Frame
  +Connection : ClientConnection
  +Services : ServerServices
  +Session : Session?
  +Ip : string
  +Payload() : T
  +RequireSession() : Session
}
class SessionManager {
  +Count : int
  +Create(userId, login, role, ...) : Session
  +GetByToken(token) : Session?
  +TerminateAsync(session, reason, ...)
  +SendToUserAsync(userId, event, payload)
  +SendToRoleAsync(role, event, payload)
}
class ServerServices {
  +Settings : ServerSettings
  +Sessions : SessionManager
  +Audit : AuditService
  +Notifications : NotificationService
  +Stats : ServerStats
  +NewDb() : BankDbContext
}
class Session {
  +Token : string
  +UserId : int
  +Login : string
  +Role : Role
  +ClientId : int?
  +LastActivityAt : DateTime
}
TcpServer --> ClientConnection : создаёт
TcpServer --> Dispatcher
ClientConnection --> Dispatcher : HandleAsync
Dispatcher --> IHandlerGroup : регистрирует
Dispatcher ..> RequestContext : формирует
Dispatcher --> SessionManager : аутентификация
RequestContext --> ServerServices
SessionManager --> Session : управляет
TcpServer -[hidden]right- ClientConnection
ClientConnection -[hidden]right- Dispatcher
IHandlerGroup -[hidden]right- RequestContext
RequestContext -[hidden]right- SessionManager
ServerServices -[hidden]right- Session
TcpServer -[hidden]down- IHandlerGroup
IHandlerGroup -[hidden]down- ServerServices
ClientConnection -[hidden]down- RequestContext
RequestContext -[hidden]down- Session
Dispatcher -[hidden]down- SessionManager
@enduml
"""

D['fig-2-13-cls-server-services'] = r"""@startuml
title Диаграмма классов: сервисы сервера
""" + HEAD + CLS + r"""top to bottom direction
class BillingScheduler {
  +RunAsync(ct) : Task
}
class BillingService {
  +ChargeOnConnectAsync(...)
  +IsServiceActiveAsync(...) : bool
  +RequireServiceAsync(...)
  +ChargeDueAsync(force, ct)
  +TryResumeAfterDepositAsync(...)
}
class AutoPaymentScheduler {
  +RunAsync(ct) : Task
}
class CardService {
  +ListAsync(session)
  +IssueAsync(...)
  +RevealAsync(...)
  +RequestCvvAsync(...)
  +SetBlockedAsync(...)
}
class TransferService {
  +TransferAsync(...)
  +DepositAsync(...)
}
class PaymentService {
  +ListPayeesAsync(query)
  +ExecuteAsync(...)
  +PayWithCardAsync(...)
  +SaveScheduleAsync(...)
  +RunDueAsync(force, ct)
}
class PasswordHasher {
  +{static} Hash(password)
  +{static} Verify(password, stored)
}
class NotificationService {
  +NotifyAsync(userId, type, ...)
  +SendBalanceChangedAsync(...)
  +TrySendSmsAsync(...) : bool
}
class OtpService {
  +IssueAsync(...)
  +VerifyAsync(...)
  +{static} RequiredMessage(...)
}
class BankAccountService {
  +{static} RequireAsync(db, currency)
  +ListAsync()
}
class AuditService {
  +WriteAsync(...)
}
BillingScheduler --> BillingService : вызывает
AutoPaymentScheduler --> PaymentService : вызывает
note bottom of AuditService
  Все сервисы обращаются к OtpService, NotificationService,
  AuditService и BankAccountService через контейнер ServerServices.
end note
TransferService --> BankAccountService : пополнение, комиссия (S18)
BillingService --> BankAccountService : плата за сервис (S18)
CardService --> OtpService : код на новый CVV (S18)
BillingScheduler -[hidden]right- BillingService
BillingService -[hidden]right- AutoPaymentScheduler
CardService -[hidden]right- TransferService
TransferService -[hidden]right- PaymentService
PasswordHasher -[hidden]right- NotificationService
NotificationService -[hidden]right- OtpService
OtpService -[hidden]right- BankAccountService
BillingScheduler -[hidden]down- CardService
CardService -[hidden]down- PasswordHasher
PasswordHasher -[hidden]down- AuditService
BillingService -[hidden]down- TransferService
TransferService -[hidden]down- NotificationService
AutoPaymentScheduler -[hidden]down- PaymentService
AutoPaymentScheduler -[hidden]down- BankAccountService
PaymentService -[hidden]down- OtpService
@enduml
"""

D['fig-2-14-cls-client-net'] = r"""@startuml
title Диаграмма классов: сетевой слой клиента
""" + HEAD + CLS + r"""top to bottom direction
class ApiClient {
  +SysPingAsync() : PingResult
  +AuthLoginAsync(req) : LoginResult
  +AccountsMyAsync() : List
  +TransfersExecuteAsync(req) : TransactionDto
  +UnreadCountAsync() : int
}
class NetworkClient {
  +IsConnected : bool
  +event PushReceived : Action
  +event Disconnected : Action
  +ConnectAsync(host, port) : Task
  +SendAsync(action, payload, token) : Frame
  +Close() : void
}
class FrameCodec {
  +{static} WriteFrameAsync(...) : int
  +{static} ReadFrameAsync(...) : Frame?
}
class Frame {
  +Type : string
  +Id : string?
  +Action : string?
  +Token : string?
  +Ok : bool?
  +ErrorCode : string?
  +Payload : JsonElement?
}
class AppState {
  +{static} Network : NetworkClient
  +{static} Api : ApiClient
  +{static} CurrentUser : UserDto?
  +{static} Token : string?
  +{static} Reset() : void
}
ApiClient --> NetworkClient
NetworkClient ..> FrameCodec
FrameCodec --> Frame
note bottom of AppState
  AppState хранит ссылки на NetworkClient и ApiClient,
  текущего пользователя и токен сессии.
end note
ApiClient -[hidden]right- NetworkClient
FrameCodec -[hidden]right- Frame
ApiClient -[hidden]down- FrameCodec
NetworkClient -[hidden]down- Frame
Frame -[hidden]down- AppState
@enduml
"""

D['fig-2-15-cls-client-infra'] = r"""@startuml
title Диаграмма классов: инфраструктура клиента
""" + HEAD + CLS + r"""top to bottom direction
abstract class ViewModelBase {
  +IsBusy : bool
  #OnPropertyChanged(name)
  #SetProperty(field, value) : bool
}
abstract class PageViewModel {
  +Title : string
  +LoadAsync() : Task
  +OnLeave() : void
}
abstract class DialogViewModel {
  +Title : string
  +ConfirmText : string
  +CancelText : string
  +IsDanger : bool
  +ConfirmAsync() : bool
}
class PagerViewModel {
  +Page : int
  +TotalCount : int
  +TotalPages : int
  +NextCommand : ICommand
  +PrevCommand : ICommand
  +Reset() : void
}
class RelayCommand {
  +CanExecute(parameter) : bool
  +Execute(parameter) : void
  +RaiseCanExecuteChanged()
}
class AsyncRelayCommand {
  +IsRunning : bool
  +CanExecute(parameter) : bool
  +Execute(parameter) : void
  +RaiseCanExecuteChanged()
}
class DialogService {
  +ShowAsync(viewModel) : bool
  +ShowNonModalAsync(viewModel) : bool
  +HasPendingConfirmation : bool
  +ConfirmAsync(title, message) : bool
}
class OtpWindow {
  +DataContext : DialogHostViewModel
}
class ToastService {
  +Success(title, message)
  +Info(title, message)
  +Warning(title, message)
  +Error(title, message)
}
PageViewModel --|> ViewModelBase
DialogViewModel --|> ViewModelBase
PagerViewModel --|> ViewModelBase
DialogService --> DialogViewModel
DialogService --> OtpWindow : окно кода (S18)
PagerViewModel --> RelayCommand
PagerViewModel --> AsyncRelayCommand
note bottom of ToastService
  Команды RelayCommand и AsyncRelayCommand реализуют
  интерфейс ICommand; ToastService выводит всплывающие
  сообщения без привязки к моделям представления.
end note
ViewModelBase -[hidden]right- PageViewModel
RelayCommand -[hidden]right- DialogViewModel
AsyncRelayCommand -[hidden]right- DialogService
ViewModelBase -[hidden]down- RelayCommand
RelayCommand -[hidden]down- AsyncRelayCommand
PageViewModel -[hidden]down- DialogViewModel
DialogViewModel -[hidden]down- DialogService
DialogService -[hidden]down- ToastService
AsyncRelayCommand -[hidden]down- PagerViewModel
PagerViewModel -[hidden]right- ToastService
ToastService -[hidden]right- OtpWindow
@enduml
"""

D['fig-2-16-deployment'] = r"""@startuml
title Диаграмма развёртывания
""" + HEAD + r"""skinparam componentStyle rectangle
skinparam ComponentFontSize 12
skinparam NodeFontSize 12
top to bottom direction
node "Компьютер клиента (Windows 10/11)" {
  component "BankHub.Client.exe\nWPF, .NET 10" as Client
  artifact "client.settings.json\nHost, Port" as ClientCfg
  component "ProtocolTester.exe" as Tester
}
node "Компьютер сервера (Windows 10/11)" {
  component "BankHub.Server.exe\nпорт 5050" as Server
  artifact "appsettings.json" as ServerCfg
  folder "logs\server-yyyyMMdd.log" as Logs
}
node "SQL Server LocalDB" {
  database "БД BankServiceHub\n16 таблиц" as Db
}
Client --> ClientCfg : читает
Server --> ServerCfg : читает
Server --> Logs : пишет
Client --> Server : TCP 5050\n4 байта длины + JSON
Tester --> Server : TCP 5050
Server --> Db : EF Core 10
note bottom of Db
  Первый запуск: EnsureCreated + DbSeeder.
  Ключ --recreate-db пересоздаёт базу данных.
end note
Client -[hidden]right- ClientCfg
ClientCfg -[hidden]right- Tester
Server -[hidden]right- ServerCfg
ServerCfg -[hidden]right- Logs
Client -[hidden]down- Server
Server -[hidden]down- Db
@enduml
"""

D['fig-2-27-navigation'] = r"""@startuml
title Схема навигации приложения
""" + HEAD + r"""skinparam rectangleFontSize 12
top to bottom direction
rectangle "Окно входа\nлогин, пароль,\nнастройки подключения" as Login
rectangle "Регистрация\nнового клиента" as Reg
rectangle "Оболочка\nменю роли, шапка,\nобласть страницы" as Shell
rectangle "Клиент\nГлавная\nСчета и операции\nПеревод\nПлатежи\nКарты\nАналитика\nСервисы\nМои заявки\nУведомления\nСМС-центр\nПрофиль" as C
rectangle "Оператор\nЗаявки\nКлиенты\nОперации\nОтчёты\nАналитика банка\nСчёт банка\nПрофиль" as O
rectangle "Администратор\nОбзор\nАналитика банка\nСчёт банка\nПользователи\nКаталог сервисов\nЖурнал аудита\nПрофиль" as A
rectangle "Диалоги (14) и окно кода\nподтверждение, выписка,\nквитанция, карточка клиента" as D
Login -[norank]right-> Reg : «Зарегистрироваться»
Reg -[norank]left-> Login : «Назад»
Login -down-> Shell : успешный вход
Shell -down-> C : роль клиента
Shell -down-> O : роль оператора
Shell -down-> A : роль администратора
C -down-> D : открываются поверх страницы
O -down-> D
A -down-> D
Shell -[norank]up-> Login : «Выйти», потеря соединения
Login -[hidden,norank]right- Reg
C -[hidden,norank]right- O
O -[hidden,norank]right- A
@enduml
"""


def main():
    os.makedirs(OUT, exist_ok=True)
    for name in list(os.listdir(OUT)):
        if name.startswith('fig-') and name.endswith('.puml') and name[:-5] not in D:
            os.remove(os.path.join(OUT, name))
    for name, text in D.items():
        with open(os.path.join(OUT, name + '.puml'), 'w', encoding='utf-8') as f:
            f.write(text)
    print('written %d diagrams to %s' % (len(D), os.path.normpath(OUT)))


if __name__ == '__main__':
    main()
