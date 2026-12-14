# -*- coding: utf-8 -*-
"""Рисунки 2.2 и 2.3 — диаграммы последовательности."""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__)))
from dlib import Diagram

FS = 'fontSize=24;'      # подписи сообщений
FH = 'fontSize=20;'      # заголовки лайфлайнов


def lifeline(d, cx, name, top=40, h=56, bottom=990, actor=False):
    """Заголовок + пунктирная ось."""
    if actor:
        d.box(cx - 35, 20, 70, 110, name, preset='actor', style_extra='fontSize=16;')
        y0 = 135
    else:
        d.box(cx - 100, top, 200, h, name, preset='lifeline', style_extra=FH)
        y0 = top + h
    d.box(cx - 1, y0, 2, bottom - y0, '', preset='vline')


def bar(d, cx, y0, y1):
    d.box(cx - 7, y0, 14, y1 - y0, '', preset='activation')


def msg(d, x1, x2, y, label, dashed=False):
    d.edge(None, None, label, preset='ret' if dashed else 'msg',
           start=(x1, y), end=(x2, y), style_extra=FS)


def frame(d, x, y, w, h, label, frag=True):
    d.box(x, y, w, h, label, preset='frag' if frag else 'frame')


# ==================================================================== рис. 2.2
def seq_transfer():
    d = Diagram('fig-2-2-seq-transfer', 1620, 1060)
    C = dict(client=140, app=360, disp=580, fac=800, ts=1020, rep=1240, db=1460)
    BOT = 990
    for k, v in C.items():
        if k == 'client':
            lifeline(d, v, 'Клиент', actor=True, bottom=BOT)
        else:
            lifeline(d, v, {'app': ':Клиентское<br/>Приложение',
                            'disp': ':Request<br/>Dispatcher',
                            'fac': ':BankService<br/>Facade',
                            'ts': ':Transfer<br/>Service',
                            'rep': ':Repository',
                            'db': ':БазаДанных'}[k], bottom=BOT)

    # активации (отложенные старты — «вложенность»)
    bar(d, C['app'], 170, 955)
    bar(d, C['disp'], 215, 915)
    bar(d, C['fac'], 260, 875)
    bar(d, C['ts'], 305, 835)
    bar(d, C['rep'], 350, 795)
    bar(d, C['db'], 395, 755)

    M = [
        (180, 'client', 'app', '1: данные перевода', False),
        (225, 'app', 'disp', '2: transfers.execute', False),
        (270, 'disp', 'fac', '3: executeTransfer()', False),
        (315, 'fac', 'ts', '4: validate()', False),
        (360, 'ts', 'rep', '5: остаток и лимит', False),
        (405, 'rep', 'db', '6: SELECT счетов', False),
        (445, 'db', 'rep', '7: данные счетов', True),
        (485, 'rep', 'ts', '8: проверки ОК', True),
        (530, 'ts', 'rep', '9: execute()', False),
        (575, 'rep', 'db', '10: транзакция', False),
        (615, 'db', 'rep', '11: COMMIT — успех', True),
        (655, 'rep', 'ts', '12: успех', True),
        (700, 'ts', 'rep', '13: уведомления', False),
        (745, 'rep', 'db', '14: уведомления в БД', False),
        (790, 'ts', 'fac', '15: результат', True),
        (835, 'fac', 'disp', '16: ответ', True),
        (880, 'disp', 'app', '17: кадр-ответ', True),
        (925, 'app', 'client', '18: новый баланс', False),
    ]
    for y, a, b, lab, dr in M:
        msg(d, C[a], C[b], y, lab, dr)

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       '..', 'diagrams', 'fig-2-2-seq-transfer.drawio')
    d.save(out)
    print(out)


# ==================================================================== рис. 2.3
def seq_application():
    d = Diagram('fig-2-3-seq-application', 1780, 2340)
    C = dict(ca=140, nt=350, oa=560, dp=770, fc=980, as_=1190, rp=1400, db=1610)
    BOT = 2270
    names = dict(ca=':Клиентское<br/>Приложение', nt=':Notification<br/>Service',
                 oa=':Операторское<br/>Приложение', dp=':Request<br/>Dispatcher',
                 fc=':BankService<br/>Facade', as_=':Application<br/>Service',
                 rp=':Repository', db=':БазаДанных')
    for k in ('ca', 'nt', 'oa', 'dp', 'fc', 'as_', 'rp', 'db'):
        lifeline(d, C[k], names[k], bottom=BOT)

    # ---------------- фаза A: создание заявки -------------------------
    bar(d, C['ca'], 175, 605)
    bar(d, C['dp'], 190, 605)
    bar(d, C['fc'], 235, 560)
    bar(d, C['as_'], 280, 510)
    bar(d, C['rp'], 325, 470)
    bar(d, C['db'], 370, 430)
    bar(d, C['nt'], 635, 700)

    A = [
        (200, 'ca', 'dp', '1: applications.create', False),
        (245, 'dp', 'fc', '2: createApplication()', False),
        (290, 'fc', 'as_', '3: create(клиент)', False),
        (335, 'as_', 'rp', '4: INSERT: Новая', False),
        (380, 'rp', 'db', '5: INSERT заявки', False),
        (420, 'db', 'rp', '6: id заявки', True),
        (460, 'rp', 'as_', '7: заявка создана', True),
        (500, 'as_', 'fc', '8: id, статус', True),
        (545, 'fc', 'dp', '9: ответ', True),
        (590, 'dp', 'ca', '10: кадр-ответ (Новая)', True),
    ]
    for y, a, b, lab, dr in A:
        msg(d, C[a], C[b], y, lab, dr)

    # opt: push оператору
    frame(d, 270, 615, 960, 100, 'opt [оператор подключён]')
    msg(d, C['as_'], C['nt'], 645, '11: notify(новая заявка)', False)
    msg(d, C['nt'], C['oa'], 685, '12: push: создана', False)

    # ---------------- цикл разбора очереди ---------------------------
    frame(d, 40, 740, 1670, 1500,
          'loop [в очереди есть заявки]')

    bar(d, C['oa'], 775, 1180)
    bar(d, C['dp'], 775, 1180)
    bar(d, C['fc'], 820, 1145)
    bar(d, C['as_'], 865, 1105)
    bar(d, C['rp'], 910, 1060)
    bar(d, C['db'], 955, 1015)

    L = [
        (785, 'oa', 'dp', '13: takeInReview(id)', False),
        (830, 'dp', 'fc', '14: takeInReview()', False),
        (875, 'fc', 'as_', '15: обработать заявку', False),
        (920, 'as_', 'rp', '16: обновить статус', False),
        (965, 'rp', 'db', '17: UPDATE в БД', False),
        (1005, 'db', 'rp', '18: OK', True),
        (1045, 'rp', 'as_', '19: статус обновлён', True),
        (1085, 'as_', 'fc', '20: взято в работу', True),
        (1125, 'fc', 'dp', '21: результат', True),
        (1165, 'dp', 'oa', '22: кадр-ответ', True),
    ]
    for y, a, b, lab, dr in L:
        msg(d, C[a], C[b], y, lab, dr)

    # break: отзыв клиентом
    bar(d, C['ca'], 1220, 1330)
    bar(d, C['dp'], 1220, 1330)
    bar(d, C['fc'], 1265, 1330)
    bar(d, C['as_'], 1305, 1330)
    frame(d, 40, 1190, 1250, 150, 'break [получен отзыв клиентом]')
    msg(d, C['ca'], C['dp'], 1230, '23: кадр<br/>applications.cancel', False)
    msg(d, C['dp'], C['fc'], 1275, '24: cancel(заявка)', False)
    msg(d, C['fc'], C['as_'], 1315, '25: UPDATE: Отозвана', False)

    # ---------------- alt: решение оператора --------------------------
    frame(d, 40, 1355, 1670, 860, 'alt')
    d.box(55, 1385, 150, 26, '[одобрить]', preset='box',
          style_extra='fontSize=22;fillColor=#ffffff;strokeColor=none;')

    bar(d, C['oa'], 1390, 1750)
    bar(d, C['dp'], 1390, 1750)
    bar(d, C['fc'], 1435, 1710)
    bar(d, C['as_'], 1480, 1670)
    bar(d, C['rp'], 1525, 1630)
    bar(d, C['db'], 1570, 1600)

    B1 = [
        (1400, 'oa', 'dp', '26: decide(approve)', False),
        (1445, 'dp', 'fc', '27: decide()', False),
        (1490, 'fc', 'as_', '28: approve()', False),
        (1535, 'as_', 'rp', '29: решение, плата', False),
        (1580, 'rp', 'db', '30: INSERT + UPDATE', False),
        (1620, 'db', 'rp', '31: OK', True),
        (1660, 'rp', 'as_', '32: подключено', True),
        (1700, 'as_', 'fc', '33: результат', True),
        (1740, 'fc', 'dp', '34: ответ', True),
    ]
    for y, a, b, lab, dr in B1:
        msg(d, C[a], C[b], y, lab, dr)
    # push клиенту (после ответа — чтобы не пересекать активации)
    bar(d, C['nt'], 1775, 1845)
    bar(d, C['ca'], 1815, 1845)
    msg(d, C['as_'], C['nt'], 1785, '35: notify(решение)', False)
    msg(d, C['nt'], C['ca'], 1825, '36: push: Одобрена', False)

    # разделитель веток
    d.box(55, 1865, 1640, 2, '', preset='hline')
    d.box(55, 1875, 150, 26, '[отклонить]', preset='box',
          style_extra='fontSize=22;fillColor=#ffffff;strokeColor=none;')

    bar(d, C['oa'], 1910, 1950)
    bar(d, C['dp'], 1910, 2015)
    bar(d, C['fc'], 1955, 1985)
    bar(d, C['as_'], 2000, 2105)

    B2 = [
        (1915, 'oa', 'dp', '37: decide(reject)', False),
        (1960, 'dp', 'fc', '38: decide()', False),
        (2005, 'fc', 'as_', '39: reject(причина)', False),
        (2050, 'as_', 'rp', '40: UPDATE: Отклонена', False),
        (2095, 'as_', 'nt', '41: notify(решение)', False),
    ]
    for y, a, b, lab, dr in B2:
        msg(d, C[a], C[b], y, lab, dr)
    bar(d, C['nt'], 2135, 2200)
    bar(d, C['ca'], 2165, 2200)
    msg(d, C['nt'], C['ca'], 2175, '42: push: Отклонена', False)

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       '..', 'diagrams', 'fig-2-3-seq-application.drawio')
    d.save(out)
    print(out)


seq_transfer()
seq_application()
