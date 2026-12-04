#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Схемы базы данных: логические (2 рисунка) и физические (2 рисунка) в два контура.

Запуск:  PYTHONPATH=<pkgs> python3 gen_db_figs.py
Результат: figures/fig-2-21-logical-db-1.png, fig-2-22-logical-db-2.png,
           figures/fig-2-24-physical-db-1.png, fig-2-25-physical-db-2.png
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


def rows_of(t, physical):
    rows = []
    for cname, ctype, flags in t['cols']:
        marks = ''.join(' «%s»' % f for f in flags if f in ('PK', 'FK', 'UQ'))
        if physical:
            rows.append((cname, '%s : %s%s' % (cname, ctype, marks), 'PK' in flags))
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
        self.head_h = 2 * row_h + 6
        w = max(text_w(r[1], fs, r[2]) for r in self.rows)
        w = max(w, text_w(name, fs + 0.8, True), text_w(self.ru, fs))
        self.w = w + 2 * pad
        self.h = self.head_h + len(self.rows) * row_h
        self.x = self.y = 0.0

    def draw(self, ax):
        x, y, w, h = self.x, self.y, self.w, self.h
        ax.add_patch(Rectangle((x, y), w, h, fc='white', ec='black', lw=0.8, zorder=2))
        ax.add_patch(Rectangle((x, y), w, self.head_h, fc='#E6E6E6', ec='black', lw=0.8, zorder=3))
        ax.text(x + w / 2, y + self.row_h * 0.72, self.name, ha='center', va='center',
                fontsize=self.fs + 0.8, fontweight='bold', zorder=4)
        ax.text(x + w / 2, y + self.row_h * 1.70, self.ru, ha='center', va='center',
                fontsize=self.fs - 0.2, zorder=4)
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


def arrow_head(ax, p_from, p_to, size=5.5, width=3.4):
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
    ax.plot(xs, ys, color='black', lw=0.75, solid_joinstyle='miter', zorder=1)
    arrow_head(ax, pts[-2], pts[-1])


def label(ax, x, y, lines, fs, ha='center', va='center'):
    ax.text(x, y, '\n'.join(lines), ha=ha, va=va, fontsize=fs, linespacing=1.1,
            bbox=dict(fc='white', ec='none', pad=0.8), zorder=6)


def draw_schema(name, title, physical, columns, links, note=None, fs=8.5, gap_x=48.0):
    row_h = round(fs * 1.36, 1)
    pad = 5.5
    gap_y = 24.0
    boxes = {}
    for c, col in enumerate(columns):
        for r, tname in enumerate(col):
            b = Box(tname, physical, fs, row_h, pad)
            b.col = c
            boxes[tname] = b
    col_w = [max(boxes[t].w for t in col) for col in columns]
    n_rows = max(len(col) for col in columns)
    row_h_max = [max(boxes[col[r]].h for col in columns if len(col) > r) for r in range(n_rows)]
    x0 = 8.0
    y0 = 26.0
    col_x = [x0 + sum(col_w[:c]) + c * gap_x for c in range(len(columns))]
    row_y = [y0 + sum(row_h_max[:r]) + r * gap_y for r in range(n_rows)]
    for c, col in enumerate(columns):
        for r, tname in enumerate(col):
            b = boxes[tname]
            b.x = col_x[c] + (col_w[c] - b.w) / 2
            b.y = row_y[r]
    W = x0 * 2 + sum(col_w) + gap_x * (len(columns) - 1)
    H = row_y[-1] + row_h_max[-1] + 12
    note_h = 0.0
    if note:
        note_h = len(note) * (row_h + 0.4) + 10
        H += note_h + 10

    fig = plt.figure(figsize=(W / 72.0, H / 72.0), dpi=DPI)
    ax = fig.add_axes([0, 0, 1, 1])
    ax.set_xlim(0, W)
    ax.set_ylim(H, 0)
    ax.axis('off')
    ax.text(W / 2, 4, title, ha='center', va='top', fontsize=fs + 2.2, fontweight='bold')
    for b in boxes.values():
        b.draw(ax)

    for lk in links:
        ch, pa = boxes[lk['child']], boxes[lk['parent']]
        kind = lk['kind']
        lines = lk.get('label', [])
        if kind == 'h':
            y = max(ch.y, pa.y) + min(ch.h, pa.h) * lk.get('yfrac', 0.45)
            if ch.x < pa.x:
                p1, p2 = (ch.x + ch.w, y), (pa.x, y)
            else:
                p1, p2 = (ch.x, y), (pa.x + pa.w, y)
            polyline(ax, [p1, p2])
            if lines:
                label(ax, (p1[0] + p2[0]) / 2, y - 8, lines, fs - 0.6)
        elif kind == 'v':
            x = ch.cx + lk.get('xoff', 0)
            if ch.y > pa.y:
                p1, p2 = (x, ch.y), (x, pa.y + pa.h)
            else:
                p1, p2 = (x, ch.y + ch.h), (x, pa.y)
            polyline(ax, [p1, p2])
            if lines:
                label(ax, x + 4, (p1[1] + p2[1]) / 2, lines, fs - 0.6, ha='left')
        elif kind == 'c':
            c_left = min(ch.col, pa.col)
            xc = col_x[c_left] + col_w[c_left] + lk.get('xc', gap_x / 2)
            ys = ch.y + ch.h * lk.get('yfrac', 0.5)
            ye = pa.y + pa.h * lk.get('yfrac_p', 0.7)
            xs = ch.x + ch.w if ch.cx < xc else ch.x
            xe = pa.x + pa.w if pa.cx < xc else pa.x
            polyline(ax, [(xs, ys), (xc, ys), (xc, ye), (xe, ye)])
            if lines:
                label(ax, xc, (ys + ye) / 2, lines, fs - 0.6)

    if note:
        ny = row_y[-1] + row_h_max[-1] + 10
        nw = min(W - 2 * x0, max(text_w(s, fs - 0.4) for s in note) * 1.03 + 16)
        nw = max(nw, W - 2 * x0)
        ax.add_patch(Rectangle((x0, ny), nw, note_h, fc='#FFFDE7', ec='black', lw=0.6, zorder=2))
        for i, s in enumerate(note):
            ax.text(x0 + 6, ny + 5 + (i + 0.5) * (row_h + 0.4), s, ha='left', va='center',
                    fontsize=fs - 0.4, zorder=4)

    path = os.path.join(FIG, name + '.png')
    fig.savefig(path, dpi=DPI, facecolor='white')
    plt.close(fig)
    k = fit_scale(W, H)
    update_manifest(name, W * k, H * k)
    print('%-26s %4.0fx%-4.0f пт  кегль %.1f пт' % (name, W * k, H * k, fs * k))


# Контур 1 (9 таблиц в 3 столбца по 3 строки): пользователи, клиенты, заявки и сервисы
C1_COLS = [
    ['Users', 'Notifications', 'OtpCodes'],
    ['Clients', 'Applications', 'AuditLogs'],
    ['Services', 'ClientServices', 'ServiceCharges'],
]
C1_LINKS = [
    dict(child='Clients', parent='Users', kind='h', yfrac=0.42, label=['1:0..1']),
    dict(child='Notifications', parent='Users', kind='v', label=['1:0..M']),
    dict(child='OtpCodes', parent='Users', kind='c', xc=16, yfrac=0.45, yfrac_p=0.82),
    dict(child='AuditLogs', parent='Users', kind='c', xc=30, yfrac=0.45, yfrac_p=0.68),
    dict(child='Applications', parent='Clients', kind='v', label=['1:0..M']),
    dict(child='Applications', parent='Services', kind='c', xc=18, yfrac=0.35, yfrac_p=0.75),
    dict(child='ClientServices', parent='Clients', kind='c', xc=32, yfrac=0.35, yfrac_p=0.55),
    dict(child='ClientServices', parent='Services', kind='v', label=['1:0..M']),
    dict(child='ServiceCharges', parent='ClientServices', kind='v', label=['1:0..M']),
]
C1_NOTE = [
    'Ограничения: Services.MonthlyFee >= 0; ServiceCharges.Amount >= 0; OtpCodes.Attempts >= 0.',
    'Уникальность: Users.Login; Clients.UserId, Passport, Phone; Services.Name; (ClientId, ServiceId) при Status = 1.',
]

# Контур 2 (6 таблиц в 3 столбца по 2 строки): счета, карты, операции и платежи
C2_COLS = [
    ['Accounts', 'Cards'],
    ['Transactions', 'AutoPayments'],
    ['Payees', 'PaymentTemplates'],
]
C2_LINKS = [
    dict(child='Cards', parent='Accounts', kind='v', label=['1:0..M']),
    dict(child='Transactions', parent='Accounts', kind='h', yfrac=0.45, label=['0..1:0..M']),
    dict(child='AutoPayments', parent='Accounts', kind='c', xc=22, yfrac=0.45, yfrac_p=0.80),
    dict(child='Transactions', parent='Payees', kind='h', yfrac=0.45, label=['0..1:0..M']),
    dict(child='AutoPayments', parent='Payees', kind='c', xc=24, yfrac=0.45, yfrac_p=0.80),
    dict(child='PaymentTemplates', parent='Payees', kind='v', label=['1:0..M']),
]
C2_NOTE = [
    'Ограничения: Accounts.Balance >= 0; Accounts.DailyLimit > 0; Transactions.Amount > 0.',
    'Уникальность: Accounts.Number; Cards.Number; Payees.Code, Name; (InitiatedByUserId, RequestKey).',
    'Внешние связи с контуром 1: Accounts.ClientId, Cards.ClientId, PaymentTemplates.ClientId, AutoPayments.ClientId → Clients.',
]


def main():
    for old in ('fig-2-21-logical-db-a.png', 'fig-2-22-logical-db-b.png', 'fig-2-23-logical-db-c.png',
                'fig-2-24-physical-db-a.png', 'fig-2-25-physical-db-b.png', 'fig-2-26-physical-db-c.png'):
        fp = os.path.join(FIG, old)
        if os.path.exists(fp):
            os.remove(fp)

    draw_schema('fig-2-21-logical-db-1',
                'Логическая схема БД: клиентский и сервисный контуры',
                False, C1_COLS, C1_LINKS, None, fs=9.5, gap_x=44.0)
    draw_schema('fig-2-22-logical-db-2',
                'Логическая схема БД: контур счетов, карт и платежей',
                False, C2_COLS, C2_LINKS, None, fs=9.5, gap_x=44.0)
    draw_schema('fig-2-24-physical-db-1',
                'Физическая схема БД: клиентский и сервисный контуры',
                True, C1_COLS, C1_LINKS, C1_NOTE, fs=8.8, gap_x=42.0)
    draw_schema('fig-2-25-physical-db-2',
                'Физическая схема БД: контур счетов, карт и платежей',
                True, C2_COLS, C2_LINKS, C2_NOTE, fs=8.8, gap_x=42.0)


if __name__ == '__main__':
    main()
