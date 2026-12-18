#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""ER-диаграммы по Чену (рисунки 2.17–2.20): четыре предметные области.

Запуск:  PYTHONPATH=<pkgs> python3 gen_er_chen.py
Результат: figures/fig-2-17-er-users.png … fig-2-20-er-payments.png
"""
import os

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Rectangle, Polygon, Ellipse

from common import FIG, fit_scale, update_manifest

FONT_REG = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
FONT_BOLD = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
DPI = 200
_fonts = {}


def text_w(s, size, bold=False):
    key = (bold, round(size, 2))
    if key not in _fonts:
        _fonts[key] = __import__('PIL.ImageFont', fromlist=['ImageFont']).truetype(
            FONT_BOLD if bold else FONT_REG, int(round(size * 4)))
    return _fonts[key].getlength(s) / 4.0


# ----------------------------------------------------------------------------- геометрия
W = 467.0
MARGIN = 10.0
CX = [60.0, 407.0]            # центры двух столбцов
X_LEFT, X_RIGHT = 5.0, 462.0  # линии обхода слева и справа
ROW_H, HCOR = 156.0, 44.0
Y0 = 30.0
ENT_H = 32.0
FS_ATTR = 8.0
FS_ENT = 9.5
FS_REL = 8.0
ROW_GAP = 22.0

_XLIM = (0.0, W)                  # видимый диапазон по X (расширяется для широких диаграмм)

ATTRS = {
    'Users': ('Пользователи', ['Id', 'Login', 'PasswordHash', 'Role', 'Status']),
    'Clients': ('Клиенты', ['Id', 'UserId', 'Passport', 'Phone', 'Verification']),
    'Accounts': ('Счета', ['Id', 'ClientId', 'Number', 'Balance', 'DailyLimit']),
    'Cards': ('Карты', ['Id', 'ClientId', 'AccountId', 'Number', 'CvvHash']),
    'AuditLogs': ('Журнал аудита', ['Id', 'UserId', 'Action', 'Result', 'CreatedAt']),
    'Notifications': ('Уведомления', ['Id', 'UserId', 'Type', 'Title', 'IsRead']),
    'OtpCodes': ('Коды OTP', ['Id', 'UserId', 'Code', 'Target', 'ExpiresAt']),
    'BankAccounts': ('Счета банка', ['Id', 'Number', 'Currency', 'Balance', 'OpenedAt']),
    'Transactions': ('Операции', ['Id', 'Type', 'FromAccountId', 'ToAccountId', 'Amount']),
    'Services': ('Сервисы', ['Id', 'Name', 'Category', 'MonthlyFee', 'IsActive']),
    'ClientServices': ('Подключения', ['Id', 'ClientId', 'ServiceId', 'Status', 'NextChargeAt']),
    'Applications': ('Заявки', ['Id', 'ClientId', 'ServiceId', 'Type', 'Status']),
    'ServiceCharges': ('Начисления', ['Id', 'ClientServiceId', 'Amount', 'PeriodStart', 'Status']),
    'Payees': ('Поставщики', ['Id', 'Code', 'Name', 'Category', 'IsActive']),
    'PaymentTemplates': ('Шаблоны', ['Id', 'ClientId', 'PayeeId', 'PayerAccount', 'Amount']),
    'AutoPayments': ('Автоплатежи', ['Id', 'ClientId', 'PayeeId', 'Amount', 'NextRunAt']),
}


def row_top(r):
    return Y0 + r * (ROW_H + HCOR)


def hcor_y(r):
    """Центр горизонтального коридора под строкой r."""
    return row_top(r) + ROW_H + HCOR / 2


class Ent:
    def __init__(self, key, col, row):
        self.key = key
        self.ru, self.attrs = ATTRS[key]
        self.cx = CX[col]
        self.y0 = row_top(row)
        self.w = max(100.0, text_w(self.ru, FS_ENT, True) + 18, text_w(key, FS_ATTR) + 18)
        self.x0 = self.cx - self.w / 2
        self.x1 = self.cx + self.w / 2
        self.y1 = self.y0 + ENT_H
        self.cy = self.y0 + ENT_H / 2

    def L(self, dy=0.0):
        return (self.x0, self.cy + dy)

    def R(self, dy=0.0):
        return (self.x1, self.cy + dy)

    def T(self, dx=0.0):
        return (self.cx + dx, self.y0)

    def B(self, dx=0.0):
        return (self.cx + dx, self.y1)

    def draw(self, ax):
        ax.add_patch(Rectangle((self.x0, self.y0), self.w, ENT_H, fc='#E6E6E6', ec='black',
                               lw=0.9, zorder=3))
        ax.text(self.cx, self.y0 + 11, self.ru, ha='center', va='center', fontsize=FS_ENT,
                fontweight='bold', zorder=4)
        ax.text(self.cx, self.y0 + 23.5, self.key, ha='center', va='center', fontsize=FS_ATTR,
                zorder=4)
        sx = self.cx - 43.0                       # вертикальная шина атрибутов
        y_last = self.y1 + 14 + (len(self.attrs) - 0.5) * ROW_GAP
        ax.plot([sx, sx], [self.y1, y_last], color='black', lw=0.7, zorder=1)
        for i, a in enumerate(self.attrs):
            y = self.y1 + 14 + (i + 0.5) * ROW_GAP
            ew = text_w(a, FS_ATTR) + 16
            eh = 19.0
            ex = sx + 6 + ew / 2
            ax.plot([sx, sx + 6], [y, y], color='black', lw=0.7, zorder=1)
            ax.add_patch(Ellipse((ex, y), ew, eh, fc='white', ec='black', lw=0.7, zorder=3))
            ax.text(ex, y, a, ha='center', va='center', fontsize=FS_ATTR, zorder=4)
            if a == 'Id':                         # ключевой атрибут подчёркнут
                tw = text_w(a, FS_ATTR)
                ax.plot([ex - tw / 2, ex + tw / 2], [y + 4.6, y + 4.6], color='black', lw=0.7,
                        zorder=4)


class Rel:
    def __init__(self, verb, d, v1, p1, v2, p2, c1, c2):
        self.verb, self.d = verb, d
        self.v1, self.p1, self.v2, self.p2 = v1, p1, v2, p2
        self.c1, self.c2 = c1, c2
        self.hw = text_w(verb, FS_REL) / 2 + 14
        self.hh = 15.0

    def vertex(self, v):
        dx, dy = self.d
        return {'L': (dx - self.hw, dy), 'R': (dx + self.hw, dy),
                'T': (dx, dy - self.hh), 'B': (dx, dy + self.hh)}[v]

    def draw(self, ax):
        dx, dy = self.d
        ax.add_patch(Polygon([(dx, dy - self.hh), (dx + self.hw, dy), (dx, dy + self.hh),
                              (dx - self.hw, dy)], closed=True, fc='#FFFDE7', ec='black',
                             lw=0.8, zorder=3))
        ax.text(dx, dy, self.verb, ha='center', va='center', fontsize=FS_REL, zorder=4)
        for pts in (self.p1 + [self.vertex(self.v1)], [self.vertex(self.v2)] + self.p2):
            xs, ys = zip(*pts)
            ax.plot(xs, ys, color='black', lw=0.8, solid_joinstyle='miter', zorder=2)
        ends = ((self.p1[0], self.p1[1] if len(self.p1) > 1 else self.vertex(self.v1), self.c1),
                (self.p2[-1], self.p2[-2] if len(self.p2) > 1 else self.vertex(self.v2), self.c2))
        for (px, py), (qx, qy), card in ends:
            # подпись кардинальности у конца линии, примыкающего к сущности
            if abs(px - qx) >= abs(py - qy):
                tw = text_w(card, FS_ATTR)
                lx = px + (7 if qx > px else -7)
                lx = min(max(lx, _XLIM[0] + tw / 2 + 1.0), _XLIM[1] - tw / 2 - 1.0)
                ax.text(lx, py - 7, card, ha='center', va='center', fontsize=FS_ATTR,
                        bbox=dict(fc='white', ec='none', pad=0.6), zorder=5)
            else:
                ly = py + (7 if qy > py else -7)
                ax.text(px + 8, ly, card, ha='left', va='center', fontsize=FS_ATTR,
                        bbox=dict(fc='white', ec='none', pad=0.6), zorder=5)


def draw_diagram(name, title, nrows, entities, rels, w=W):
    global _XLIM
    _XLIM = ((W - w) / 2.0, (W + w) / 2.0)
    ents = {}
    for key, col, row in entities:
        ents[key] = Ent(key, col, row)
    H = row_top(nrows - 1) + ROW_H + 12
    fig = plt.figure(figsize=(w / 72.0, H / 72.0), dpi=DPI)
    ax = fig.add_axes([0, 0, 1, 1])
    ax.set_xlim(*_XLIM)
    ax.set_ylim(H, 0)
    ax.axis('off')
    fs = 11.5                              # заголовок ужимается в ширину рисунка
    tw = text_w(title, fs, True)
    if tw > w - 2 * MARGIN:
        fs = max(8.0, fs * (w - 2 * MARGIN) / tw)
    ax.text(W / 2, 5, title, ha='center', va='top', fontsize=fs, fontweight='bold')
    for e in ents.values():
        e.draw(ax)
    for r in rels:
        r.draw(ax)
    path = os.path.join(FIG, name + '.png')
    fig.savefig(path, dpi=DPI, facecolor='white')
    plt.close(fig)
    k = fit_scale(w, H)
    update_manifest(name, w * k, H * k)
    print('%-24s %4.0fx%-4.0f пт  кегль %.1f пт' % (name, w * k, H * k, FS_ATTR * k))


def main():
    # ---------------------------------------------------------------- 2.17 пользователи, клиенты, счета, карты, аудит
    USR, CLI, AUD, ACC, CRD = (Ent(k, c, r) for k, c, r in (
        ('Users', 0, 0), ('Clients', 1, 0), ('AuditLogs', 0, 1), ('Accounts', 1, 1), ('Cards', 1, 2)))
    y0, y1 = hcor_y(0), hcor_y(1)
    rels = [
        Rel('имеет', (233.5, 40), 'L', [USR.R(dy=-6)], 'R', [CLI.L(dy=-6)], '1', '0..1'),
        Rel('записывает', (60, y0), 'L', [USR.L(), (X_LEFT, USR.cy), (X_LEFT, y0)], 'B', [AUD.T()],
            '1', '0..M'),
        Rel('открывает', (407, y0), 'R', [CLI.R(), (X_RIGHT, CLI.cy), (X_RIGHT, y0)], 'B', [ACC.T()],
            '1', '0..M'),
        Rel('обслуживает', (407, y1), 'R', [ACC.R(), (X_RIGHT, ACC.cy), (X_RIGHT, y1)], 'B', [CRD.T()],
            '1', '0..M'),
        Rel('выпускает', (300, y1), 'T', [CLI.L(dy=10), (300, CLI.cy + 10), (300, y1 - 15)], 'B',
            [(300, CRD.cy), CRD.L()], '1', '0..M'),
    ]
    draw_diagram('fig-2-17-er-users', 'ER-диаграмма: пользователи, клиенты, счета, карты, аудит',
                 3, [('Users', 0, 0), ('Clients', 1, 0), ('AuditLogs', 0, 1), ('Accounts', 1, 1),
                     ('Cards', 1, 2)], rels)

    # ---------------------------------------------------------------- 2.18 уведомления, коды, операции, счета банка
    U, N, B, T, O, A = (Ent(k, c, r) for k, c, r in (
        ('Users', 0, 0), ('Notifications', 1, 0), ('BankAccounts', 0, 1), ('Transactions', 1, 1),
        ('OtpCodes', 0, 2), ('Accounts', 1, 2)))
    y0, y1 = hcor_y(0), hcor_y(1)
    rels = [
        Rel('получает', (233.5, 36), 'L', [U.R(dy=-10)], 'R', [N.L(dy=-10)], '1', '0..M'),
        Rel('запрашивает', (60, y1), 'L', [U.L(), (X_LEFT, U.cy), (X_LEFT, y1)], 'B', [O.T()], '1', '0..M'),
        Rel('инициирует', (233.5, y0), 'T', [U.R(dy=12), (233.5, U.cy + 12), (233.5, y0 - 15)], 'B',
            [(233.5, y0 + 15), (370, y0 + 15), (370, T.y0)], '1', '0..M'),
        Rel('пополняет', (190, T.cy - 6), 'R', [T.L(dy=-6)], 'L', [B.R(dy=-6)], '0..1', '0..M'),
        Rel('получает доход', (292, T.cy + 8), 'R', [T.L(dy=8)], 'L', [B.R(dy=8)], '0..1', '0..M'),
        Rel('списывает', (330, y1), 'T', [T.B(dx=-40), (367, y1 - 19), (330, y1 - 19)], 'B',
            [(385, A.y0)], '0..1', '0..M'),
        Rel('зачисляет', (420, y1), 'T', [T.R(dy=10), (X_RIGHT, T.cy + 10), (X_RIGHT, y1 - 19),
                                           (420, y1 - 19), (420, y1 - 15)], 'B', [(430, A.y0)],
            '0..1', '0..M'),
    ]
    draw_diagram('fig-2-18-er-operations',
                 'ER-диаграмма: уведомления, коды подтверждения, операции, счета банка',
                 3, [('Users', 0, 0), ('Notifications', 1, 0), ('BankAccounts', 0, 1),
                     ('Transactions', 1, 1), ('OtpCodes', 0, 2), ('Accounts', 1, 2)], rels,
                 w=482.0)                      # запас по бокам для подписей кардинальности

    # ---------------------------------------------------------------- 2.19 сервисы и заявки
    S, C, CS, AP, SC = (Ent(k, c, r) for k, c, r in (
        ('Services', 0, 0), ('Clients', 1, 0), ('ClientServices', 0, 1), ('Applications', 1, 1),
        ('ServiceCharges', 0, 2)))
    y0, y1 = hcor_y(0), hcor_y(1)
    rels = [
        Rel('включает', (60, y0), 'L', [S.L(), (X_LEFT, S.cy), (X_LEFT, y0)], 'B', [CS.T()], '1', '0..M'),
        Rel('подаёт', (407, y0), 'R', [C.R(), (X_RIGHT, C.cy), (X_RIGHT, y0)], 'B', [AP.T()], '1', '0..M'),
        Rel('указывает', (290, y0), 'T', [S.R(dy=-6), (290, S.cy - 6), (290, y0 - 15)], 'B',
            [(290, AP.cy), AP.L()], '0..1', '0..M'),
        Rel('подключает', (180, y0), 'T', [C.L(dy=6), (180, C.cy + 6), (180, y0 - 15)], 'B',
            [(180, CS.cy), CS.R()], '1', '0..M'),
        Rel('начисляется', (60, y1), 'L', [CS.L(), (X_LEFT, CS.cy), (X_LEFT, y1)], 'B', [SC.T()],
            '1', '0..M'),
    ]
    draw_diagram('fig-2-19-er-services', 'ER-диаграмма: сервисы, подключения, заявки, начисления',
                 3, [('Services', 0, 0), ('Clients', 1, 0), ('ClientServices', 0, 1),
                     ('Applications', 1, 1), ('ServiceCharges', 0, 2)], rels)

    # ---------------------------------------------------------------- 2.20 платежи
    C, P, PT, AU = (Ent(k, c, r) for k, c, r in (
        ('Clients', 0, 0), ('Payees', 1, 0), ('PaymentTemplates', 0, 1), ('AutoPayments', 1, 1)))
    y0 = hcor_y(0)
    rels = [
        Rel('сохраняет', (60, y0), 'L', [C.L(), (X_LEFT, C.cy), (X_LEFT, y0)], 'B', [PT.T()], '1', '0..M'),
        Rel('получает', (407, y0), 'R', [P.R(), (X_RIGHT, P.cy), (X_RIGHT, y0)], 'B', [AU.T()], '1', '0..M'),
        Rel('настраивает', (290, y0), 'T', [C.R(dy=-6), (290, C.cy - 6), (290, y0 - 15)], 'B',
            [(290, AU.cy), AU.L()], '1', '0..M'),
        Rel('получает', (180, y0), 'T', [P.L(dy=6), (180, P.cy + 6), (180, y0 - 15)], 'B',
            [(180, PT.cy), PT.R()], '1', '0..M'),
    ]
    draw_diagram('fig-2-20-er-payments', 'ER-диаграмма: поставщики, шаблоны, автоплатежи',
                 2, [('Clients', 0, 0), ('Payees', 1, 0), ('PaymentTemplates', 0, 1),
                     ('AutoPayments', 1, 1)], rels)


if __name__ == '__main__':
    main()
