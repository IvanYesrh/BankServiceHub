#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""ER-диаграммы по Чену (два контура предметной области).

Запуск:  PYTHONPATH=<pkgs> python3 gen_er_chen.py
Результат: figures/fig-2-17-er-core.png, figures/fig-2-18-er-ops.png
"""
import os

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Rectangle, Polygon, Ellipse
from PIL import ImageFont

from common import FIG, fit_scale, update_manifest

FONT_REG = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
FONT_BOLD = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
DPI = 200
_fonts = {}


def text_w(s, size, bold=False):
    key = (bold, round(size, 2))
    if key not in _fonts:
        _fonts[key] = ImageFont.truetype(FONT_BOLD if bold else FONT_REG, int(round(size * 4)))
    return _fonts[key].getlength(s) / 4.0


W = 467.0
CX = [68.0, 233.5, 399.0]
X_LEFT, X_RIGHT = 6.0, 461.0
ROW_H, HCOR = 108.0, 38.0
Y0 = 26.0
ENT_H = 26.0
FS_ATTR = 7.8
FS_ENT = 8.8
FS_REL = 7.8
ROW_GAP = 16.0

ATTRS = {
    'Users': ('Пользователи', ['Id', 'Login', 'Role', 'Status']),
    'Clients': ('Клиенты', ['Id', 'UserId', 'Passport', 'Phone']),
    'Accounts': ('Счета', ['Id', 'ClientId', 'Number', 'Balance']),
    'Services': ('Сервисы', ['Id', 'Name', 'MonthlyFee', 'IsActive']),
    'ClientServices': ('Подключения', ['Id', 'ClientId', 'ServiceId', 'Status']),
    'Applications': ('Заявки', ['Id', 'ClientId', 'ServiceId', 'Status']),
    'ServiceCharges': ('Начисления', ['Id', 'ClientServiceId', 'Amount', 'Status']),
    'AuditLogs': ('Журнал аудита', ['Id', 'UserId', 'Action', 'Result']),
    'Notifications': ('Уведомления', ['Id', 'UserId', 'Title', 'Channel']),
    'OtpCodes': ('Коды OTP', ['Id', 'UserId', 'Code', 'IsUsed']),
    'Transactions': ('Операции', ['Id', 'FromAccountId', 'ToAccountId', 'Amount']),
    'Cards': ('Карты', ['Id', 'AccountId', 'Number', 'Status']),
    'Payees': ('Поставщики', ['Id', 'Code', 'Name', 'Category']),
    'PaymentTemplates': ('Шаблоны', ['Id', 'ClientId', 'PayeeId', 'Amount']),
    'AutoPayments': ('Автоплатежи', ['Id', 'AccountId', 'PayeeId', 'NextRunAt']),
}


def row_top(r):
    return Y0 + r * (ROW_H + HCOR)


def hcor_y(r):
    return row_top(r) + ROW_H + HCOR / 2


class Ent:
    def __init__(self, key, col, row):
        self.key = key
        self.ru, self.attrs = ATTRS[key]
        self.cx = CX[col]
        self.y0 = row_top(row)
        self.w = max(92.0, text_w(self.ru, FS_ENT, True) + 14, text_w(key, FS_ATTR) + 14)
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
                               lw=0.8, zorder=3))
        ax.text(self.cx, self.y0 + 8.5, self.ru, ha='center', va='center', fontsize=FS_ENT,
                fontweight='bold', zorder=4)
        ax.text(self.cx, self.y0 + 19.0, self.key, ha='center', va='center', fontsize=FS_ATTR,
                zorder=4)
        sx = self.cx - 39.0
        y_last = self.y1 + 10.5 + (len(self.attrs) - 0.5) * ROW_GAP
        ax.plot([sx, sx], [self.y1, y_last], color='black', lw=0.65, zorder=1)
        for i, a in enumerate(self.attrs):
            y = self.y1 + 10.5 + (i + 0.5) * ROW_GAP
            ew = text_w(a, FS_ATTR) + 12
            eh = 14.0
            ex = sx + 5 + ew / 2
            ax.plot([sx, sx + 5], [y, y], color='black', lw=0.65, zorder=1)
            ax.add_patch(Ellipse((ex, y), ew, eh, fc='white', ec='black', lw=0.65, zorder=3))
            ax.text(ex, y, a, ha='center', va='center', fontsize=FS_ATTR, zorder=4)
            if a == 'Id':
                tw = text_w(a, FS_ATTR)
                ax.plot([ex - tw / 2, ex + tw / 2], [y + 4.2, y + 4.2], color='black', lw=0.65,
                        zorder=4)


class Rel:
    def __init__(self, verb, d, v1, p1, v2, p2, c1, c2):
        self.verb, self.d = verb, d
        self.v1, self.p1, self.v2, self.p2 = v1, p1, v2, p2
        self.c1, self.c2 = c1, c2
        self.hw = text_w(verb, FS_REL) / 2 + 10
        self.hh = 11.5

    def vertex(self, v):
        dx, dy = self.d
        return {'L': (dx - self.hw, dy), 'R': (dx + self.hw, dy),
                'T': (dx, dy - self.hh), 'B': (dx, dy + self.hh)}[v]

    def draw(self, ax):
        dx, dy = self.d
        ax.add_patch(Polygon([(dx, dy - self.hh), (dx + self.hw, dy), (dx, dy + self.hh),
                              (dx - self.hw, dy)], closed=True, fc='#FFFDE7', ec='black',
                             lw=0.75, zorder=3))
        ax.text(dx, dy, self.verb, ha='center', va='center', fontsize=FS_REL, zorder=4)
        pts1 = self.p1 + [self.vertex(self.v1)]
        pts2 = [self.vertex(self.v2)] + self.p2
        for pts in (pts1, pts2):
            xs, ys = zip(*pts)
            ax.plot(xs, ys, color='black', lw=0.75, solid_joinstyle='miter', zorder=2)
        for (px, py), (qx, qy), card in ((pts1[0], pts1[1], self.c1), (pts2[-1], pts2[-2], self.c2)):
            if abs(px - qx) >= abs(py - qy):
                lx = px + (9 if qx > px else -9)
                ax.text(lx, py - 6.5, card, ha='center', va='center', fontsize=FS_ATTR - 0.5,
                        bbox=dict(fc='white', ec='none', pad=0.4), zorder=5)
            else:
                ly = py + (7 if qy > py else -7)
                ax.text(px + 8, ly, card, ha='left', va='center', fontsize=FS_ATTR - 0.5,
                        bbox=dict(fc='white', ec='none', pad=0.4), zorder=5)


def draw_diagram(name, title, nrows, entities, rels):
    ents = {k: Ent(k, c, r) for k, c, r in entities}
    H = row_top(nrows - 1) + ROW_H + 8
    fig = plt.figure(figsize=(W / 72.0, H / 72.0), dpi=DPI)
    ax = fig.add_axes([0, 0, 1, 1])
    ax.set_xlim(0, W)
    ax.set_ylim(H, 0)
    ax.axis('off')
    ax.text(W / 2, 4, title, ha='center', va='top', fontsize=10.5, fontweight='bold')
    for e in ents.values():
        e.draw(ax)
    for r in rels:
        r.draw(ax)
    path = os.path.join(FIG, name + '.png')
    fig.savefig(path, dpi=DPI, facecolor='white')
    plt.close(fig)
    k = fit_scale(W, H)
    update_manifest(name, W * k, H * k)
    print('%-24s %4.0fx%-4.0f пт  кегль %.1f пт' % (name, W * k, H * k, FS_ATTR * k))


def main():
    # ---------------------------------------------------------------- Контур 1
    ents1 = [
        ('Users', 0, 0), ('Clients', 1, 0), ('Services', 2, 0),
        ('AuditLogs', 0, 1), ('Applications', 1, 1), ('ClientServices', 2, 1),
        ('Notifications', 0, 2), ('OtpCodes', 1, 2), ('ServiceCharges', 2, 2),
    ]
    E = {k: Ent(k, c, r) for k, c, r in ents1}
    y0, y1 = hcor_y(0), hcor_y(1)
    rels1 = [
        Rel('имеет', (151, E['Users'].cy - 5), 'L', [E['Users'].R(dy=-5)],
            'R', [E['Clients'].L(dy=-5)], '1', '0..1'),
        Rel('пишет', (68, y0), 'L', [E['Users'].L(dy=-5), (12, E['Users'].cy - 5), (12, y0)],
            'B', [E['AuditLogs'].T()], '1', '0..M'),
        Rel('увед.', (68, y1), 'L', [E['Users'].L(dy=6), (5, E['Users'].cy + 6), (5, y1)],
            'B', [E['Notifications'].T()], '1', '0..M'),
        Rel('код', (151, y1), 'T', [E['Users'].R(dy=6), (151, E['Users'].cy + 6)],
            'R', [(233.5, y1), E['OtpCodes'].T()], '1', '0..M'),
        Rel('подаёт', (233.5, y0), 'R', [E['Clients'].R(dy=5), (316, E['Clients'].cy + 5), (316, y0)],
            'B', [E['Applications'].T()], '1', '0..M'),
        Rel('подкл.', (316, E['Applications'].cy), 'L', [E['Applications'].R()],
            'R', [E['ClientServices'].L()], '0..1', '0..M'),
        Rel('включает', (399, y0), 'R', [E['Services'].R(), (X_RIGHT, E['Services'].cy), (X_RIGHT, y0)],
            'B', [E['ClientServices'].T()], '1', '0..M'),
        Rel('начисл.', (399, y1), 'R', [E['ClientServices'].R(), (X_RIGHT, E['ClientServices'].cy), (X_RIGHT, y1)],
            'B', [E['ServiceCharges'].T()], '1', '0..M'),
    ]
    draw_diagram('fig-2-17-er-core',
                 'ER-диаграмма: пользователи, клиенты, заявки и онлайн-сервисы',
                 3, ents1, rels1)

    # ---------------------------------------------------------------- Контур 2
    ents2 = [
        ('Clients', 0, 0), ('Accounts', 1, 0), ('Cards', 2, 0),
        ('PaymentTemplates', 0, 1), ('Transactions', 1, 1), ('AutoPayments', 2, 1),
        ('Payees', 1, 2),
    ]
    E2 = {k: Ent(k, c, r) for k, c, r in ents2}
    y0, y1 = hcor_y(0), hcor_y(1)
    rels2 = [
        Rel('открывает', (151, E2['Clients'].cy - 6), 'L', [E2['Clients'].R(dy=-6)],
            'R', [E2['Accounts'].L(dy=-6)], '1', '0..M'),
        Rel('карта', (316, E2['Accounts'].cy - 7), 'L', [E2['Accounts'].R(dy=-7)],
            'R', [E2['Cards'].L(dy=-7)], '1', '0..M'),
        Rel('шаблон', (68, y0), 'L', [E2['Clients'].L(), (X_LEFT, E2['Clients'].cy), (X_LEFT, y0)],
            'B', [E2['PaymentTemplates'].T()], '1', '0..M'),
        Rel('операция', (233.5, y0), 'L', [E2['Accounts'].L(dy=6), (175, E2['Accounts'].cy + 6), (175, y0)],
            'B', [E2['Transactions'].T()], '1', '0..M'),
        Rel('автоплат.', (399, y0), 'L', [E2['Accounts'].R(dy=7), (350, E2['Accounts'].cy + 7), (350, y0)],
            'B', [E2['AutoPayments'].T()], '1', '0..M'),
        Rel('поставщик', (125, y1), 'L', [E2['PaymentTemplates'].L(), (X_LEFT, E2['PaymentTemplates'].cy), (X_LEFT, y1)],
            'R', [(175, y1), (175, E2['Payees'].cy), E2['Payees'].L()], '0..M', '1'),
        Rel('платёж', (233.5, y1), 'T', [E2['Transactions'].R(), (305, E2['Transactions'].cy), (305, y1 - 15), (233.5, y1 - 15)],
            'B', [E2['Payees'].T()], '0..M', '0..1'),
        Rel('расписание', (345, y1), 'R', [E2['AutoPayments'].R(), (X_RIGHT, E2['AutoPayments'].cy), (X_RIGHT, y1)],
            'L', [(300, y1), (300, E2['Payees'].cy), E2['Payees'].R()], '0..M', '1'),
    ]
    draw_diagram('fig-2-18-er-ops',
                 'ER-диаграмма: счета, карты, операции и платежи поставщикам',
                 3, ents2, rels2)


if __name__ == '__main__':
    main()
