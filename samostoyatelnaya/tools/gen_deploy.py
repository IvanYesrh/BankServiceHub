# -*- coding: utf-8 -*-
"""Рисунок 2.12 — диаграмма размещения."""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__)))
from dlib import Diagram


def node(d, x, y, w, h, name, stereo='device'):
    """Узел: рамка + строка имени со стереотипом."""
    d.box(x, y, w, h, '', preset='node', style_extra='fillColor=#ffffff;')
    d.box(x, y, w, 56, '«%s»<br/>%s' % (stereo, name), preset='clshead',
          style_extra='fontSize=15;')
    return dict(x=x, y=y, w=w, h=h,
                top=(x + w / 2, y), bot=(x + w / 2, y + h),
                left=(x, y + h / 2), right=(x + w, y + h / 2))


def art(d, x, y, w, text, h=48):
    return d.box(x, y, w, h, text, preset='artifact', style_extra='fontSize=14;')


def chan(d, a, b, label, points=None):
    d.edge(None, None, label, preset='link', start=a, end=b, points=points,
           style_extra='fontSize=14;fontStyle=1;strokeWidth=2;')


def deployment():
    d = Diagram('fig-2-12-deployment', 1460, 800)

    n1 = node(d, 60, 80, 340, 170, 'Рабочее место клиента')
    art(d, 80, 150, 300, 'Клиентское приложение')
    n2 = node(d, 60, 340, 340, 170, 'Рабочее место сотрудника')
    art(d, 80, 410, 300, 'Операторское и административное ПО')
    n3 = node(d, 540, 240, 240, 110, 'Коммутатор локальной сети',
              stereo='switch')
    n4 = node(d, 900, 60, 400, 340, 'Сервер приложений')
    art(d, 920, 130, 360, 'Модуль сетевого протокола (TCP, 5050)')
    art(d, 920, 186, 360, 'Диспетчер запросов и BankServiceFacade')
    art(d, 920, 242, 360, 'Сервисы: TransferService, ApplicationService')
    art(d, 920, 298, 360, 'Служба уведомлений, журнал аудита')
    n5 = node(d, 900, 480, 400, 200, 'Сервер базы данных')
    art(d, 920, 560, 360, 'Хранилище данных (таблицы)')

    chan(d, n1['right'], n3['left'], 'TCP/IP')
    chan(d, n2['right'], (540, 400), 'TCP/IP')
    chan(d, n3['right'], (900, 200), 'TCP, порт 5050')
    chan(d, n4['bot'], n5['top'], 'SQL')

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       '..', 'diagrams', 'fig-2-12-deployment.drawio')
    d.save(out)
    print(out)


deployment()
