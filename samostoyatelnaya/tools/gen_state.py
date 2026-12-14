# -*- coding: utf-8 -*-
"""Рисунки 2.7 и 2.8 — диаграммы состояний (Transfer и Application)."""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__)))
from dlib import Diagram

FS = 'fontSize=20;'


def state(d, x, y, w, text, h=70):
    return d.box(x, y, w, h, text, preset='state', style_extra='fontSize=16;')


def dot(d, cx, cy, r=14):
    d.box(cx - r, cy - r, 2 * r, 2 * r, '', preset='initial')


def fin(d, cx, cy, r=18):
    d.box(cx - r, cy - r, 2 * r, 2 * r, '', preset='final')
    d.box(cx - 5, cy - 5, 10, 10, '', preset='initial')


def t(d, x1, y1, x2, y2, label='', points=None, dashed=False):
    d.edge(None, None, label, preset='ret' if dashed else 'trans',
           start=(x1, y1), end=(x2, y2), points=points, style_extra=FS)


# ==================================================================== рис. 2.7
def state_transfer():
    d = Diagram('fig-2-7-state-transfer', 1420, 560)

    dot(d, 54, 145)
    state(d, 110, 110, 200, 'Создана')
    state(d, 520, 110, 300, 'Ожидает подтверждения')
    state(d, 1050, 110, 220, 'Исполнена')
    state(d, 100, 330, 220, 'Отклонена')
    state(d, 560, 330, 220, 'Отменена')
    fin(d, 1330, 145)
    fin(d, 1330, 379)

    t(d, 68, 145, 110, 145)                                  # начальное → Создана
    t(d, 310, 145, 520, 145, 'сумма ≥ 1000 BYN')             # → подтверждение
    t(d, 820, 145, 1050, 145, 'код и лимиты ОК')              # → Исполнена
    t(d, 1270, 145, 1312, 145)                               # Исполнена → конечное
    # отказы и отмена
    t(d, 210, 180, 210, 330, 'лимит превышен')               # Создана → Отклонена
    t(d, 590, 180, 320, 365, 'неверный код ×3')              # подтверждение → Отклонена
    t(d, 670, 180, 670, 330, 'отмена, таймаут 5 мин')        # подтверждение → Отменена
    t(d, 320, 365, 1330, 397, '', points=[(400, 470), (1270, 470)])  # Отклонена → конечное
    t(d, 780, 365, 1312, 379)                                # Отменена → конечное

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       '..', 'diagrams', 'fig-2-7-state-transfer.drawio')
    d.save(out)
    print(out)


# ==================================================================== рис. 2.8
def state_application():
    d = Diagram('fig-2-8-state-application', 1540, 620)

    dot(d, 54, 155)
    state(d, 110, 120, 180, 'Новая')
    state(d, 460, 120, 300, 'На рассмотрении')
    state(d, 920, 120, 200, 'Одобрена')
    state(d, 1260, 120, 240, 'Обработана')
    state(d, 500, 400, 220, 'Отклонена')
    state(d, 870, 400, 240, 'Отозвана')
    fin(d, 1540, 155)

    t(d, 68, 155, 110, 155)                                  # начальное → Новая
    t(d, 290, 155, 460, 155, 'взята в работу')               # → На рассмотрении
    t(d, 760, 155, 920, 155, 'одобрить')                     # → Одобрена
    t(d, 1120, 155, 1260, 155, 'подключено')                 # → Обработана
    t(d, 1500, 155, 1522, 155)                               # → конечное
    t(d, 610, 190, 610, 400, 'отклонить')                    # → Отклонена
    t(d, 720, 190, 990, 400, 'отзыв клиентом')               # → Отозвана (диагональ)
    t(d, 720, 435, 1522, 169, 'отклонена')                   # Отклонена → конечное
    t(d, 1110, 435, 1540, 173)                               # Отозвана → конечное

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       '..', 'diagrams', 'fig-2-8-state-application.drawio')
    d.save(out)
    print(out)


state_transfer()
state_application()
