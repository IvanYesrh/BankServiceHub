# -*- coding: utf-8 -*-
"""Рисунки 2.4 и 2.5 — диаграммы кооперации (communication diagram).

Объекты размещены в два ряда; сообщения — стрелки между границами объектов,
номера совпадают с диаграммами последовательности (2.2, 2.3).
Зазоры между объектами (260) шире подписей, чтобы те не наезжали на боксы.
"""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__)))
from dlib import Diagram

FS = 'fontSize=24;'


def obj(d, x, y, w, h, name, actor=False):
    if actor:
        return d.box(x, y, 80, 110, name, preset='actor', style_extra='fontSize=16;')
    return d.box(x, y, w, h, name, preset='lifeline', style_extra='fontSize=20;')


def m(d, x1, y1, x2, y2, label, dashed=False, points=None):
    d.edge(None, None, label, preset='ret' if dashed else 'msg',
           start=(x1, y1), end=(x2, y2), points=points, style_extra=FS)


# ==================================================================== рис. 2.4
def coop_transfer():
    d = Diagram('fig-2-4-coop-transfer', 1660, 800)
    # ряд 1 (зазоры 260: 120→380, 620→880, 1120→1380)
    obj(d, 40, 30, 0, 0, 'Клиент', actor=True)
    obj(d, 380, 60, 240, 76, ':Клиентское<br/>Приложение')
    obj(d, 880, 60, 240, 76, ':Request<br/>Dispatcher')
    obj(d, 1380, 60, 240, 76, ':BankService<br/>Facade')
    # ряд 2
    obj(d, 380, 640, 240, 76, ':Transfer<br/>Service')
    obj(d, 880, 640, 240, 76, ':Repository')
    obj(d, 1380, 640, 240, 76, ':БазаДанных')

    # цепочка запроса (верхний ряд): два сообщения на связь
    m(d, 120, 78, 380, 78, '1: данные перевода')
    m(d, 380, 118, 120, 118, '18: новый баланс')
    m(d, 620, 78, 880, 78, '2: transfers.execute')
    m(d, 880, 118, 620, 118, '17: кадр-ответ', dashed=True)
    m(d, 1120, 78, 1380, 78, '3: executeTransfer()')
    m(d, 1380, 118, 1120, 118, '16: ответ', dashed=True)

    # фасад → сервис: ортогональные маршруты через центр
    m(d, 1500, 136, 500, 640, '4: validate()',
      points=[(1500, 380), (500, 380)])
    m(d, 1440, 136, 560, 640, '15: результат', dashed=True,
      points=[(1440, 460), (560, 460)])

    # нижний ряд: проверки и транзакция
    m(d, 620, 670, 880, 670, '5: остаток и лимит')
    m(d, 620, 710, 880, 710, '9: execute()')
    m(d, 1120, 670, 1380, 670, '6: SELECT счетов')
    m(d, 1380, 710, 1120, 710, '11: COMMIT', dashed=True)

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       '..', 'diagrams', 'fig-2-4-coop-transfer.drawio')
    d.save(out)
    print(out)


# ==================================================================== рис. 2.5
def coop_application():
    d = Diagram('fig-2-5-coop-application', 1900, 800)
    # ряд 1 (зазоры 260: 300→560, 820→1080, 1340→1600)
    obj(d, 60, 60, 240, 76, ':Клиентское<br/>Приложение')
    obj(d, 560, 60, 240, 76, ':Request<br/>Dispatcher')
    obj(d, 1080, 60, 240, 76, ':BankService<br/>Facade')
    obj(d, 1600, 60, 240, 76, ':Application<br/>Service')
    # ряд 2
    obj(d, 60, 660, 240, 76, ':Notification<br/>Service')
    obj(d, 560, 660, 240, 76, ':Операторское<br/>Приложение')
    obj(d, 1080, 660, 240, 76, ':Repository')
    obj(d, 1600, 660, 240, 76, ':БазаДанных')

    # создание заявки (верхний ряд) + кадр-ответ
    m(d, 300, 78, 560, 78, '1: applications.create')
    m(d, 560, 118, 300, 118, '10: кадр-ответ', dashed=True)
    m(d, 820, 78, 1080, 78, '2: createApplication')
    m(d, 1340, 78, 1600, 78, '3: create(клиент)')

    # ApplicationService → Repository → БазаДанных
    m(d, 1720, 136, 1210, 660, '4: INSERT: Новая',
      points=[(1720, 400), (1210, 400)])
    m(d, 1340, 690, 1600, 690, '5: INSERT заявки')
    m(d, 1600, 730, 1340, 730, '6: id заявки', dashed=True)

    # push оператору
    m(d, 300, 690, 560, 690, '12: push: создана')

    # цикл разбора очереди: оператор → диспетчер (вертикаль)
    m(d, 690, 660, 690, 136, '13: takeInReview')

    # ветка одобрения
    m(d, 1340, 118, 1600, 118, '26: decide(approve)')
    m(d, 1660, 136, 1270, 660, '29: решение+плата',
      points=[(1660, 480), (1270, 480)])

    # push клиенту
    m(d, 180, 660, 180, 136, '36: push: Одобрена')

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       '..', 'diagrams', 'fig-2-5-coop-application.drawio')
    d.save(out)
    print(out)


coop_transfer()
coop_application()
