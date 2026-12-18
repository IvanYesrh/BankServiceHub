#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Схемы базы данных (рисунки 2.21–2.26): логические и физические, контуры A, B, C.

Запуск:  PYTHONPATH=<pkgs> python3 gen_db_figs.py
Результат: figures/fig-2-21-logical-db-a.png … fig-2-26-physical-db-c.png
"""
import os

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Rectangle, Polygon
from PIL import ImageFont

import gen_db
from common import FIG, fit_scale, update_manifest

FONT_REG = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
FONT_BOLD = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
DPI = 200
_cache = {}


def text_w(s, size, bold=False):
    key = (bold, round(size, 2))
    if key not in _cache:
        _cache[key] = ImageFont.truetype(FONT_BOLD if bold else FONT_REG, int(round(size * 4)))
    return _cache[key].getlength(s) / 4.0


def esc(t):
    return t.replace('(', '&#40;').replace(')', '&#41;')   # не используется в matplotlib


def rows_of(t, physical):
    rows = []
    for cname, ctype, flags in t['cols']:
        marks = ''.join(' «%s»' % f for f in flags if f in ('PK', 'FK', 'UQ'))
        if physical:
            ident = ' IDENTITY' if 'PK' in flags else ''
            rows.append((cname, '%s : %s%s%s' % (cname, ctype, ident, marks), 'PK' in flags))
        else:
            rows.append((cname, '%s%s' % (cname, marks), 'PK' in flags))
    return rows


class Box:
    def __init__(self, name, physical, fs, row_h, pad):
        self.name = name
        t = gen_db.BY_NAME[name]
        self.rows = rows_of(t, physical)
        self.ru = t['ru']
        self.fs = fs
        self.row_h = row_h
        self.pad = pad
        self.head_h = 2 * row_h + 8
        w = max(text_w(r[1], fs, r[2]) for r in self.rows)
        w = max(w, text_w(name, fs + 1, True), text_w(self.ru, fs))
        self.w = w + 2 * pad
        self.h = self.head_h + len(self.rows) * row_h
        self.x = self.y = 0.0

    def draw(self, ax):
        x, y, w, h = self.x, self.y, self.w, self.h
        ax.add_patch(Rectangle((x, y), w, h, fc='white', ec='black', lw=0.8, zorder=2))
        ax.add_patch(Rectangle((x, y), w, self.head_h, fc='#E6E6E6', ec='black', lw=0.8, zorder=3))
        ax.text(x + w / 2, y + self.row_h * 0.75, self.name, ha='center', va='center',
                fontsize=self.fs + 1, fontweight='bold', zorder=4)
        ax.text(x + w / 2, y + self.row_h * 1.75, self.ru, ha='center', va='center',
                fontsize=self.fs, zorder=4)
        for i, (_, text, bold) in enumerate(self.rows):
            ax.text(x + self.pad, y + self.head_h + (i + 0.5) * self.row_h, text,
                    ha='left', va='center', fontsize=self.fs,
                    fontweight='bold' if bold else 'normal', zorder=4)

    @property
    def cx(self):
        return self.x + self.w / 2

    @property
    def cy(self):
        return self.y + self.h / 2


def arrow_head(ax, p_from, p_to, size=6.0, width=3.6):
    import math
    dx, dy = p_to[0] - p_from[0], p_to[1] - p_from[1]
    ln = math.hypot(dx, dy) or 1.0
    ux, uy = dx / ln, dy / ln
    bx, by = p_to[0] - ux * size, p_to[1] - uy * size
    ax.add_patch(Polygon([(p_to[0], p_to[1]), (bx - uy * width / 2, by + ux * width / 2),
                          (bx + uy * width / 2, by - ux * width / 2)],
                         closed=True, fc='black', ec='black', lw=0.4, zorder=5))


def polyline(ax, pts):
    xs, ys = zip(*pts)
    ax.plot(xs, ys, color='black', lw=0.8, solid_joinstyle='miter', zorder=1)
    arrow_head(ax, pts[-2], pts[-1])


def label(ax, x, y, lines, fs, ha='center', va='center'):
    ax.text(x, y, '\n'.join(lines), ha=ha, va=va, fontsize=fs, linespacing=1.15,
            bbox=dict(fc='white', ec='none', pad=1.2), zorder=6)


def draw_schema(name, title, physical, columns, links, note=None, fs=9.0):
    """columns — список столбцов (списки таблиц сверху вниз); links — описание связей."""
    row_h = round(fs * 1.42, 1)
    pad = 6.0
    gap_x = 128.0
    gap_y = 30.0
    boxes = {}
    for col in columns:
        for tname in col:
            boxes[tname] = Box(tname, physical, fs, row_h, pad)
    col_w = [max(boxes[t].w for t in col) for col in columns]
    n_rows = max(len(col) for col in columns)
    row_h_max = []
    for r in range(n_rows):
        hs = [boxes[col[r]].h for col in columns if len(col) > r]
        row_h_max.append(max(hs))
    x0 = 8.0
    y0 = 28.0
    col_x = [x0 + sum(col_w[:c]) + c * gap_x for c in range(len(columns))]
    row_y = [y0 + sum(row_h_max[:r]) + r * gap_y for r in range(n_rows)]
    for c, col in enumerate(columns):
        for r, tname in enumerate(col):
            b = boxes[tname]
            b.x = col_x[c] + (col_w[c] - b.w) / 2
            b.y = row_y[r]
    W = x0 * 2 + sum(col_w) + gap_x * (len(columns) - 1)
    H = row_y[-1] + row_h_max[-1] + y0
    note_h = 0.0
    if note:
        note_h = len(note) * (row_h + 0.5) + 12
        H += note_h + 14

    fig = plt.figure(figsize=(W / 72.0, H / 72.0), dpi=DPI)
    ax = fig.add_axes([0, 0, 1, 1])
    ax.set_xlim(0, W)
    ax.set_ylim(H, 0)
    ax.axis('off')
    ax.text(W / 2, 5, title, ha='center', va='top', fontsize=fs + 2.5, fontweight='bold')
    for b in boxes.values():
        b.draw(ax)

    right_of = lambda c: col_x[c] + col_w[c]
    for lk in links:
        ch, pa = boxes[lk['child']], boxes[lk['parent']]
        kind = lk['kind']
        lines = lk.get('label', [])
        if kind == 'h':                      # по горизонтали между столбцами
            y = ch.y + min(ch.h, pa.h) / 2 + lk.get('yoff', 0)
            left, right = (pa, ch) if pa.x < ch.x else (ch, pa)
            p1, p2 = (left.x + left.w, y), (right.x, y)
            polyline(ax, [p1, p2])
            if lines:
                label(ax, (p1[0] + p2[0]) / 2, y - (len(lines) * row_h) / 2 - 3, lines, fs - 0.5)
        elif kind == 'v':                    # по вертикали внутри столбца
            x = ch.cx + lk.get('xoff', 0)
            p1, p2 = (x, ch.y), (x, pa.y + pa.h)
            polyline(ax, [p1, p2])
            if lines:
                # подпись со стороны центра рисунка, чтобы она не выходила за край
                if x > W / 2:
                    label(ax, x - 5, (p1[1] + p2[1]) / 2, lines, fs - 0.5, ha='right')
                else:
                    label(ax, x + 5, (p1[1] + p2[1]) / 2, lines, fs - 0.5, ha='left')
        else:                                # 'c' — через коридор между столбцами
            xc = right_of(0) + lk['xc']
            ys = ch.y + ch.h * lk.get('yfrac', 0.5)
            ye = pa.y + pa.h * lk.get('yfrac_p', 0.85)
            side = lk.get('side', 'right')
            xs = ch.x + ch.w if side == 'right' else ch.x
            polyline(ax, [(xs, ys), (xc, ys), (xc, ye), (pa.x + pa.w, ye)])
            if lines:
                lx = (xs + xc) / 2 + lk.get('lx', 0)
                label(ax, lx, ys - row_h * 0.5 - 3, lines, fs - 0.5)

    if note:
        ny = row_y[-1] + row_h_max[-1] + 14
        nw = max(text_w(s, fs - 0.5) for s in note) * 1.03 + 18
        ax.add_patch(Rectangle((x0, ny), nw, note_h, fc='#FFFDE7', ec='black', lw=0.6, zorder=2))
        for i, s in enumerate(note):
            ax.text(x0 + 7, ny + 6 + (i + 0.5) * (row_h + 0.5), s, ha='left', va='center',
                    fontsize=fs - 0.5, zorder=4)
        W = max(W, nw + 2 * x0)
        fig.set_size_inches(W / 72.0, H / 72.0)
        ax.set_xlim(0, W)

    path = os.path.join(FIG, name + '.png')
    fig.savefig(path, dpi=DPI, facecolor='white')
    plt.close(fig)
    k = fit_scale(W, H)
    update_manifest(name, W * k, H * k)
    print('%-26s %4.0fx%-4.0f пт  кегль %.1f пт' % (name, W * k, H * k, fs * k))


A_COLS = [['Users', 'Notifications', 'OtpCodes'], ['Clients', 'Accounts', 'AuditLogs']]
A_LINKS = [
    dict(child='Clients', parent='Users', kind='h', yoff=-6,
         label=['UserId — 1 : 0..1', 'VerifiedBy — 1 : 0..M']),
    dict(child='Accounts', parent='Clients', kind='v', label=['ClientId — 1 : 0..M']),
    dict(child='Notifications', parent='Users', kind='v', label=['UserId — 1 : 0..M']),
    dict(child='OtpCodes', parent='Users', kind='c', xc=30, side='right', yfrac_p=0.82,
         label=['UserId', '1 : 0..M']),
    dict(child='AuditLogs', parent='Users', kind='c', xc=62, side='left', yfrac_p=0.62,
         label=['UserId', '0..1 : 0..M']),
]
A_NOTE = [
    'Ограничения: Accounts.Balance >= 0; Accounts.DailyLimit > 0; OtpCodes.Attempts >= 0.',
    'По умолчанию: Users.Status = 1; Users.FailedAttempts = 0; Clients.Verification = 1;',
    'Notifications.IsRead = 0; Notifications.Channel = 1; OtpCodes.Attempts = 0; OtpCodes.IsUsed = 0.',
    'Уникальность: Users.Login; Clients.UserId, Passport, Phone; Accounts.Number.',
]

B_COLS = [['Services', 'Applications'], ['ClientServices', 'ServiceCharges']]
B_LINKS = [
    dict(child='ClientServices', parent='Services', kind='h', yoff=-6,
         label=['ServiceId — 1 : 0..M']),
    dict(child='Applications', parent='Services', kind='v', label=['ServiceId — 0..1 : 0..M']),
    dict(child='ServiceCharges', parent='ClientServices', kind='v',
         label=['ClientServiceId — 1 : 0..M']),
]
B_NOTE = [
    'Ограничения: Services.MonthlyFee >= 0; ServiceCharges.Amount >= 0.',
    'Уникальность: Services.Name; (ClientId, ServiceId) при Status = 1.',
    'Внешние связи: Applications.ClientId, ClientServices.ClientId → Clients;',
    'Applications.OperatorId → Users; ServiceCharges.TransactionId → Transactions.',
]

C_COLS = [['Cards', 'Payees', 'AutoPayments'], ['BankAccounts', 'Transactions', 'PaymentTemplates']]
C_LINKS = [
    dict(child='Transactions', parent='Payees', kind='h', yoff=-6,
         label=['PayeeId — 0..1 : 0..M']),
    dict(child='Transactions', parent='BankAccounts', kind='v', xoff=30,
         label=['FromBankAccountId, ToBankAccountId', '0..1 : 0..M']),
    dict(child='AutoPayments', parent='Payees', kind='v', label=['PayeeId — 1 : 0..M']),
    dict(child='PaymentTemplates', parent='Payees', kind='c', xc=62, side='left', yfrac_p=0.25,
         label=['PayeeId', '1 : 0..M']),
]
C_NOTE = [
    'Ограничение: Transactions.Amount > 0. По умолчанию: Payees.IsActive = 1; Cards.Status = 1.',
    'Уникальность: Payees.Code, Name; Cards.Number; BankAccounts.Number, Currency;',
    '(ClientId, PayeeId, PayerAccount); (InitiatedByUserId, RequestKey). Внешние связи:',
    'FromAccountId, ToAccountId → Accounts; InitiatedByUserId → Users; ClientId → Clients;',
    'FromBankAccountId, ToBankAccountId → BankAccounts. На BankAccounts.Balance ограничений нет.',
]


def main():
    for key, n_log, n_phys, cols, links, note in (
            ('a', 21, 24, A_COLS, A_LINKS, A_NOTE),
            ('b', 22, 25, B_COLS, B_LINKS, B_NOTE),
            ('c', 23, 26, C_COLS, C_LINKS, C_NOTE)):
        draw_schema('fig-2-%d-logical-db-%s' % (n_log, key),
                    'Логическая схема БД (контур %s)' % key.upper(), False, cols, links, None, fs=10.0)
        draw_schema('fig-2-%d-physical-db-%s' % (n_phys, key),
                    'Физическая схема БД (контур %s)' % key.upper(), True, cols, links, note, fs=9.0)


if __name__ == '__main__':
    main()
