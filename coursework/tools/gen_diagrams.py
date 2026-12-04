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
:Открытие оболочки и отправка запроса;
|Сервер|
:Проверка сессии и прав;
if (Нужен код подтверждения?) then (да)
  :Выдача и проверка\nодноразового кода;
else (нет)
endif
:Операция в транзакции,\nзапись в журнал аудита;
|Приложение|
:Обновление экрана\nпо ответу или push-событию;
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
rectangle "Система BankServiceHub" {
  component "WPF-клиент\nBankHub.Client" as Wpf
  component "TCP-сервер\nBankHub.Server" as Server
  component "ProtocolTester" as Tester
  component "BankHub.Shared\n(DTO, протокол)" as Shared
}
database "SQL Server LocalDB\n(15 таблиц)" as Db
Client --> Wpf : счета, переводы,\nплатежи, заявки
Operator --> Wpf : заявки, клиенты,\nоперации, отчёты
Admin --> Wpf : пользователи,\nкаталог, аудит
Wpf -right-> Server : TCP 5050\n(4 байта + JSON)
Tester -up-> Server : TCP 5050
Server -down-> Db : EF Core 10
Wpf ..> Shared
Server ..> Shared
Tester ..> Shared
Client -[hidden]right- Operator
Operator -[hidden]right- Admin
@enduml
"""

D['fig-2-2-uc-customer'] = r"""@startuml
title Варианты использования клиента банка
""" + HEAD + r"""skinparam packageStyle rectangle
skinparam ActorFontSize 12
skinparam usecaseFontSize 11
skinparam PackageFontSize 12
skinparam nodesep 8
skinparam ranksep 20
top to bottom direction
actor "Клиент банка" as C1
rectangle "BankServiceHub (клиентский контур)" {
  package "Доступ и счета" as P1 {
    usecase "Регистрация, вход и профиль" as U1
    usecase "Счета, история и выписка" as U2
    usecase "Переводы и аналитика" as U3
    usecase "Уведомления и СМС-центр" as U4
  }
  package "Платежи, карты и сервисы" as P2 {
    usecase "Платежи, шаблоны, автоплатежи" as U5
    usecase "Выпуск, блокировка и оплата картой" as U6
    usecase "Каталог и мои сервисы" as U7
    usecase "Подача и отзыв заявок" as U8
  }
}
C1 --> U1
C1 --> U2
C1 --> U3
C1 --> U4
C1 --> U5
C1 --> U6
C1 --> U7
C1 --> U8
U1 -[hidden]down- U2
U2 -[hidden]down- U3
U3 -[hidden]down- U4
U5 -[hidden]down- U6
U6 -[hidden]down- U7
U7 -[hidden]down- U8
U1 -[hidden]right- U5
U2 -[hidden]right- U6
U3 -[hidden]right- U7
U4 -[hidden]right- U8
@enduml
"""

D['fig-2-3-uc-staff'] = r"""@startuml
title Варианты использования оператора и администратора банка
""" + HEAD + r"""skinparam packageStyle rectangle
skinparam ActorFontSize 12
skinparam usecaseFontSize 11
skinparam PackageFontSize 12
skinparam nodesep 8
skinparam ranksep 20
top to bottom direction
actor "Оператор банка" as Op
actor "Администратор" as Adm
rectangle "BankServiceHub (служебный контур)" {
  package "Работа оператора" as PO {
    usecase "Очередь заявок: взять, одобрить, отклонить" as O1
    usecase "Поиск, карточка и проверка клиента" as O2
    usecase "Пополнение счёта, лимит, блокировка" as O3
    usecase "Журнал операций, отчёты и аналитика" as O4
  }
  package "Работа администратора" as PA {
    usecase "Создание и блокировка сотрудников" as A1
    usecase "Сброс пароля пользователя" as A2
    usecase "Управление каталогом сервисов" as A3
    usecase "Журнал аудита и сводная статистика" as A4
  }
}
Op --> O1
Op --> O2
Op --> O3
Op --> O4
Adm --> A1
Adm --> A2
Adm --> A3
Adm --> A4
Op -[hidden]right- Adm
O1 -[hidden]down- O2
O2 -[hidden]down- O3
O3 -[hidden]down- O4
A1 -[hidden]down- A2
A2 -[hidden]down- A3
A3 -[hidden]down- A4
O1 -[hidden]right- A1
O2 -[hidden]right- A2
O3 -[hidden]right- A3
O4 -[hidden]right- A4
@enduml
"""

D['fig-2-6-act-transfer'] = r"""@startuml
title Диаграмма деятельности: перевод средств
""" + HEAD + r"""skinparam ActivityFontSize 12
|Клиент|
|Сервер|
start
|Клиент|
:Ввод реквизитов и отправка запроса;
|Сервер|
:Проверка сессии, роли, данных клиента и валют;
if (Данные корректны и средства в пределах лимита?) then (нет)
  :Отказ, операция «Отклонена»;
  stop
endif
if (Сумма >= порога подтверждения?) then (да)
  :Выдача и проверка одноразового кода;
endif
repeat
  :Транзакция: списание суммы и комиссии,\nзачисление и запись операции;
repeat while (Конфликт версии строки и попыток < 3?) is (да) not (нет)
:Аудит, push balance.changed и уведомления;
|Клиент|
:Обновление остатков и истории операций;
stop
@enduml
"""

D['fig-2-8-seq-request'] = r"""@startuml
title Последовательность обработки запроса и push-события
""" + HEAD + r"""skinparam ParticipantFontSize 12
skinparam sequenceMessageFontSize 11
skinparam maxMessageSize 130
autonumber
actor "Пользователь" as User
participant "Клиент" as Cli
participant "Сервер" as Srv
database "БД" as Db
== Вход и запрос с токеном ==
User -> Cli : логин, пароль и операция
Cli -> Srv : auth.login -> токен, роль
Cli -> Srv : transfers.execute + токен
Srv -> Db : проверка сессии и транзакция перевода
Db --> Srv : TransactionDto
Srv --> Cli : ответ ok = true
== Асинхронное push-событие ==
Srv --> Cli : push balance.changed / session.terminated
Cli -> Cli : обновление экрана или возврат ко входу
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
Svc -> Otp : "5.1: Verify"
Svc -> Db : "5.2: транзакция"
Svc -> Ses : "5.3: push"
VM -[hidden]right- Api
Api -[hidden]right- Net
Disp -[hidden]right- H
H -[hidden]right- Svc
Otp -[hidden]right- Db
Db -[hidden]right- Ses
VM -[hidden]down- Disp
Disp -[hidden]down- Otp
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
:Подача заявки на сервис или счёт;
|Сервер|
:Статус «Новая», push операторам;
|Оператор|
:Взятие заявки в работу и решение;
|Сервер|
if (Заявка уже занята?) then (да)
  :Отказ: заявка у другого оператора;
  stop
endif
if (Заявка одобрена?) then (да)
  :Подключение сервиса (с оплатой 1-го месяца)\nили открытие счёта;
else (нет)
  :Статус «Отклонена», причина отказа;
endif
:Аудит, уведомление и push application.changed;
|Клиент|
:Получение уведомления;
stop
@enduml
"""

D['fig-2-10-state-application'] = r"""@startuml
title Диаграмма состояний: заявка клиента
""" + HEAD + r"""skinparam stateFontSize 12
left to right direction
[*] --> New : подать
New --> InReview : взять в работу
New --> Cancelled : отозвать
InReview --> Approved : одобрить
InReview --> Rejected : отклонить
InReview --> New : вернуть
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
left to right direction
[*] --> Active : выпуск карты
Active --> Blocked : блокировка
Blocked --> Active : разблокировка
Active --> Expired : истёк срок
Blocked --> Expired : истёк срок
Expired --> [*]
Active : Активна
Blocked : Заблокирована
Expired : Срок действия истёк
@enduml
"""

CLS = """skinparam classAttributeIconSize 0
skinparam ClassFontSize 12
skinparam ClassAttributeFontSize 11
skinparam PackageFontSize 12
hide empty members
"""

D['fig-2-12-cls-server'] = r"""@startuml
title Диаграмма классов серверной части системы
""" + HEAD + CLS + r"""top to bottom direction
class TcpServer {
  +RunAsync(ct) : Task
  +StopAsync() : Task
}
class ClientConnection {
  +Id : string
  +Session : Session?
  +SendAsync(frame, ct) : Task
}
class Dispatcher {
  +Register(action, roles, handler)
  +HandleAsync(req, conn) : Frame
}
class SessionManager {
  +Create(...) : Session
  +GetByToken(token) : Session?
  +SendToUserAsync(userId, ev, data)
}
class ServerServices {
  +Sessions : SessionManager
  +Audit : AuditService
  +Notifications : NotificationService
  +NewDb() : BankDbContext
}
class TransferService {
  +TransferAsync(...)
  +DepositAsync(...)
}
class PaymentService {
  +ExecuteAsync(...)
  +PayWithCardAsync(...)
}
class BillingService {
  +ChargeOnConnectAsync(...)
  +ChargeDueAsync(force, ct)
}
TcpServer -right-> ClientConnection
ClientConnection -right-> Dispatcher
Dispatcher -down-> SessionManager
Dispatcher -down-> ServerServices
ServerServices ..> TransferService
ServerServices ..> PaymentService
ServerServices ..> BillingService
SessionManager -[hidden]right- ServerServices
TransferService -[hidden]right- PaymentService
PaymentService -[hidden]right- BillingService
ServerServices -[hidden]down- PaymentService
@enduml
"""

D['fig-2-14-cls-client'] = r"""@startuml
title Диаграмма классов клиентского приложения
""" + HEAD + CLS + r"""top to bottom direction
class AppState {
  +{static} Network : NetworkClient
  +{static} Api : ApiClient
  +{static} CurrentUser : UserDto?
  +{static} Token : string?
}
class ApiClient {
  +AuthLoginAsync(req)
  +AccountsMyAsync()
  +TransfersExecuteAsync(req)
}
class NetworkClient {
  +ConnectAsync(host, port) : Task
  +SendAsync(action, data, token) : Frame
  +event PushReceived : Action
}
class FrameCodec {
  +{static} WriteFrameAsync(...) : int
  +{static} ReadFrameAsync(...) : Frame?
}
abstract class ViewModelBase {
  +IsBusy : bool
  #SetProperty(field, value) : bool
}
abstract class PageViewModel {
  +Title : string
  +LoadAsync() : Task
}
abstract class DialogViewModel {
  +Title : string
  +ConfirmAsync() : bool
}
class DialogService {
  +ShowAsync(vm) : bool
}
AppState -right-> ApiClient
ApiClient -right-> NetworkClient
NetworkClient -right..> FrameCodec
PageViewModel -up-|> ViewModelBase
DialogViewModel -up-|> ViewModelBase
DialogService -left-> DialogViewModel
AppState -[hidden]down- ViewModelBase
ViewModelBase -[hidden]right- PageViewModel
PageViewModel -[hidden]right- DialogViewModel
@enduml
"""

D['fig-2-16-deployment'] = r"""@startuml
title Диаграмма развёртывания компонентов системы
""" + HEAD + r"""skinparam componentStyle rectangle
skinparam ComponentFontSize 12
skinparam NodeFontSize 12
top to bottom direction
node "Компьютер клиента (Windows 10/11)" {
  component "BankHub.Client.exe\n(WPF, .NET 10)" as Client
  artifact "client.settings.json" as ClientCfg
  component "ProtocolTester.exe" as Tester
}
node "Компьютер сервера (Windows 10/11)" {
  component "BankHub.Server.exe\n(порт 5050)" as Server
  artifact "appsettings.json" as ServerCfg
  database "SQL Server LocalDB\n(БД BankServiceHub)" as Db
}
Client -right-> ClientCfg
Server -right-> ServerCfg
Server -right-> Db : EF Core 10
Client -down-> Server : TCP 5050 (4 байта + JSON)
Tester -down-> Server : TCP 5050
@enduml
"""

D['fig-2-27-navigation'] = r"""@startuml
title Схема навигации пользовательского интерфейса
""" + HEAD + r"""skinparam rectangleFontSize 12
top to bottom direction
rectangle "Окно входа и регистрации" as Login
rectangle "Оболочка приложения (меню роли, шапка)" as Shell
rectangle "Клиент (11 страниц):\nГлавная, Счета, Перевод,\nПлатежи, Карты, Сервисы,\nМои заявки, Аналитика" as C
rectangle "Оператор (5 страниц):\nЗаявки, Клиенты,\nОперации, Отчёты,\nАналитика банка" as O
rectangle "Администратор (5 страниц):\nОбзор, Пользователи,\nКаталог сервисов,\nЖурнал аудита" as A
rectangle "Модальные диалоги (14): код OTP, выписка, квитанция, карточка клиента" as D
Login -down-> Shell : успешный вход
Shell -down-> C : клиент
Shell -down-> O : оператор
Shell -down-> A : администратор
C -down-> D
O -down-> D
A -down-> D
C -[hidden]right- O
O -[hidden]right- A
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
