# -*- coding: utf-8 -*-
"""Рисунок 2.1 — диаграмма вариантов использования."""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__)))
from dlib import Diagram

d = Diagram('fig-2-1-usecase', 1720, 1090)

# граница системы
d.box(250, 40, 1220, 990, 'Система управления онлайн-сервисами банка',
      preset='frame')

# --- акторы -----------------------------------------------------------
anonym = d.box(60, 70, 70, 110, 'Аноним', preset='actor')
client = d.box(60, 430, 70, 110, 'Клиент', preset='actor')
staff = d.box(1520, 590, 70, 110, 'Сотрудник', preset='actor')
oper = d.box(1520, 420, 70, 110, 'Оператор', preset='actor')
admin = d.box(1520, 760, 70, 110, 'Администратор', preset='actor')

# обобщение акторов (полый треугольник у родителя)
d.edge(None, None, '', preset='gen', start=(1555, 530), end=(1555, 590))
d.edge(None, None, '', preset='gen', start=(1555, 760), end=(1555, 700))

# --- варианты использования ------------------------------------------
reg = d.box(320, 80, 170, 60, 'Регистрация', preset='uc')
login = d.box(860, 90, 170, 60, 'Вход в систему', preset='uc')

acc = d.box(560, 400, 200, 60, 'Просмотр счетов<br/>и баланса', preset='uc')
trn = d.box(560, 530, 200, 60, 'Перевод другому<br/>клиенту', preset='uc')
cat = d.box(560, 660, 200, 60, 'Каталог сервисов<br/>и мои сервисы', preset='uc')
sub = d.box(560, 790, 200, 60, 'Подключение сервиса<br/>по заявке', preset='uc')
apps = d.box(560, 920, 200, 60, 'Просмотр и отзыв<br/>заявок', preset='uc')
otp = d.box(980, 530, 170, 60, 'Подтверждение<br/>операции кодом', preset='uc')

queue = d.box(1210, 400, 200, 60, 'Очередь заявок', preset='uc')
review = d.box(1210, 530, 200, 60, 'Рассмотрение заявки', preset='uc')
card = d.box(1210, 660, 200, 60, 'Карточка клиента', preset='uc')
users = d.box(1210, 790, 200, 60, 'Управление<br/>пользователями', preset='uc')
audit = d.box(1210, 920, 200, 60, 'Журнал аудита', preset='uc')

# --- ассоциации акторов с ВИ ------------------------------------------
d.edge(anonym, reg, preset='assoc')
d.edge(client, acc, preset='assoc')
d.edge(client, trn, preset='assoc')
d.edge(client, cat, preset='assoc')
d.edge(client, sub, preset='assoc')
d.edge(client, apps, preset='assoc')
d.edge(client, login, preset='assoc')

d.edge(None, None, preset='assoc',
       start=(1520, 475), points=[(1455, 475), (1455, 102)], end=(1030, 102))
d.edge(oper, queue, preset='assoc')
d.edge(oper, review, preset='assoc')
d.edge(None, None, preset='assoc',
       start=(1520, 475), end=(1410, 690))          # Оператор → Карточка

d.edge(None, None, preset='assoc',
       start=(1520, 815), points=[(1430, 815), (1430, 150)], end=(1030, 150))
d.edge(None, None, preset='assoc',
       start=(1520, 815), end=(1410, 820))          # Администратор → Управление
d.edge(admin, audit, preset='assoc')

# --- включение --------------------------------------------------------
# Перевод —include→ Вход
d.edge(None, None, '«include»', preset='include',
       start=(760, 535), points=[(800, 535), (800, 300), (965, 300)],
       end=(965, 150))
# Подключение —include→ Вход (маршрут слева от клиентской колонки)
d.edge(None, None, '«include»', preset='include',
       start=(560, 820), points=[(520, 820), (520, 300), (925, 300)],
       end=(925, 150))
# Рассмотрение —include→ Очередь
d.edge(None, None, '«include»', preset='include',
       start=(1360, 530), end=(1360, 460))

# --- расширение -------------------------------------------------------
d.edge(None, None, '«extend»<br/>[сумма ≥ 1000 BYN]', preset='extend',
       start=(980, 560), end=(760, 560))

out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                   '..', 'diagrams', 'fig-2-1-usecase.drawio')
d.save(out)
print(out)
