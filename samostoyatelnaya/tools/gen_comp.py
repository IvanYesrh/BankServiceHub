# -*- coding: utf-8 -*-
"""Рисунок 2.11 — диаграмма компонентов."""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__)))
from dlib import Diagram


def comp(d, x, y, w, h, name):
    d.box(x, y, w, h, '', preset='comp')
    d.box(x, y, w, 52, '«component»<br/>%s' % name, preset='clshead',
          style_extra='fontSize=15;')
    return dict(x=x, y=y, w=w, h=h,
                top=(x + w / 2, y), bot=(x + w / 2, y + h),
                left=(x, y + h / 2), right=(x + w, y + h / 2))


def dep(d, a, b, label='', points=None):
    d.edge(None, None, label, preset='dep', start=a, end=b, points=points)


def components():
    d = Diagram('fig-2-11-components', 1400, 920)

    c1 = comp(d, 60, 80, 300, 90, 'Клиентское приложение')
    c2 = comp(d, 60, 260, 300, 90, 'Модуль сетевого протокола')
    c3 = comp(d, 560, 80, 300, 90, 'Диспетчер запросов')
    c4 = comp(d, 560, 260, 300, 110, 'Фасад и сервисы')
    c5 = comp(d, 960, 80, 300, 90, 'Служба уведомлений')
    c6 = comp(d, 560, 470, 300, 90, 'Слой доступа к данным')
    c7 = comp(d, 960, 260, 300, 90, 'Журнал аудита')
    c8 = comp(d, 560, 660, 300, 90, 'Хранилище данных')

    # интерфейс (предоставляемый): «леденец» у диспетчера
    d.box(522, 115, 20, 20, '', preset='final')
    d.box(455, 113, 67, 4, '', preset='hline')
    d.box(330, 110, 120, 26, 'ICommandHandler', preset='box',
          style_extra='fontSize=13;fillColor=#ffffff;strokeColor=none;')

    dep(d, c1['bot'], c2['top'])                             # приложение → протокол
    dep(d, c2['right'], c3['left'],
        'TCP/JSON', points=[(460, 305), (460, 125)])         # протокол → диспетчер
    dep(d, c3['bot'], c4['top'])                             # диспетчер → фасад
    dep(d, c4['bot'], c6['top'], 'запросы')                  # фасад → доступ к данным
    dep(d, c6['bot'], c8['top'])                             # доступ → хранилище
    dep(d, c4['right'], c5['left'],
        'уведомления', points=[(910, 315), (910, 125)])      # фасад → уведомления
    dep(d, c4['right'], c7['left'], 'аудит')                 # фасад → журнал
    # обратный push-канал в обход снизу
    d.edge(None, None, 'push-уведомления', preset='dep',
           start=(1110, 170), end=(60, 125),
           points=[(1320, 170), (1320, 820), (30, 820), (30, 125)])

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       '..', 'diagrams', 'fig-2-11-components.drawio')
    d.save(out)
    print(out)


components()
