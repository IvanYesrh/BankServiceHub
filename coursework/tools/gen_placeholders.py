#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Рамки-заглушки для скриншотов (рисунки 3.7–3.29) и блоки текста к ним.

Запуск:  PYTHONPATH=<pkgs> python3 gen_placeholders.py
Результат: figures/shot-*.png (23 файла), text/gen/shots.txt.
"""
import os

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Rectangle, Circle, FancyBboxPatch

from common import FIG, GEN, update_manifest, write_text
from shots import SHOTS, file_name

DPI = 200
W, H = 400.0, 250.0
GREY = '#D9D9D9'
LIGHT = '#F2F2F2'


def draw_frame(shot_id, title, role, kind):
    fig = plt.figure(figsize=(W / 72.0, H / 72.0), dpi=DPI)
    ax = fig.add_axes([0, 0, 1, 1])
    ax.set_xlim(0, W)
    ax.set_ylim(H, 0)
    ax.axis('off')

    # окно приложения
    ax.add_patch(FancyBboxPatch((5, 5), W - 10, H - 10, boxstyle='round,pad=0,rounding_size=4',
                                fc='white', ec='black', lw=0.9, zorder=1))
    ax.add_patch(Rectangle((5, 5), W - 10, 15, fc=GREY, ec='black', lw=0.9, zorder=2))
    ax.text(12, 12.5, 'BankServiceHub — %s' % title, ha='left', va='center', fontsize=7.5, zorder=3)
    for i in range(3):
        ax.add_patch(Circle((W - 14 - i * 9, 12.5), 2.6, fc='white', ec='black', lw=0.6, zorder=3))

    x0, y0 = 5, 20
    cw, ch = W - 10, H - 25
    if kind == 'window':
        # форма без оболочки: два поля ввода и кнопка
        ax.add_patch(Rectangle((x0 + 60, y0 + 34), 130, 96, fc=LIGHT, ec='#9E9E9E', lw=0.6, zorder=2))
        for i in range(2):
            ax.add_patch(Rectangle((x0 + 74, y0 + 62 + i * 24), 102, 12, fc='white',
                                   ec='#9E9E9E', lw=0.6, zorder=3))
        ax.add_patch(Rectangle((x0 + 74, y0 + 112), 46, 11, fc=GREY, ec='#9E9E9E', lw=0.6, zorder=3))
        ax.add_patch(Rectangle((x0 + 215, y0 + 34), 120, 96, fc=LIGHT, ec='#9E9E9E', lw=0.6, zorder=2))
        for i in range(3):
            ax.add_patch(Rectangle((x0 + 229, y0 + 58 + i * 22), 92, 10, fc='white',
                                   ec='#9E9E9E', lw=0.6, zorder=3))
        cx, cy = W / 2, y0 + 158
    else:
        # оболочка: меню слева, шапка, карточки и таблица
        sw = 62
        ax.add_patch(Rectangle((x0, y0), sw, ch, fc=LIGHT, ec='#9E9E9E', lw=0.6, zorder=2))
        for i in range(8):
            ax.add_patch(Rectangle((x0 + 8, y0 + 12 + i * 16), 44, 7, fc=GREY, ec='none', zorder=3))
        ax.add_patch(Rectangle((x0 + 8, y0 + ch - 26), 44, 7, fc=GREY, ec='none', zorder=3))
        hx = x0 + sw
        ax.add_patch(Rectangle((hx, y0), cw - sw, 16, fc='white', ec='#9E9E9E', lw=0.6, zorder=2))
        ax.add_patch(Circle((hx + cw - sw - 14, y0 + 8), 5, fc=GREY, ec='#9E9E9E', lw=0.6, zorder=3))
        ax.add_patch(Rectangle((hx + cw - sw - 62, y0 + 5), 40, 6, fc=GREY, ec='none', zorder=3))
        for i in range(3):
            ax.add_patch(Rectangle((hx + 10 + i * 106, y0 + 24), 98, 34, fc=LIGHT,
                                   ec='#9E9E9E', lw=0.6, zorder=2))
            ax.add_patch(Rectangle((hx + 16 + i * 106, y0 + 30), 50, 5, fc=GREY, ec='none', zorder=3))
            ax.add_patch(Rectangle((hx + 16 + i * 106, y0 + 43), 70, 8, fc=GREY, ec='none', zorder=3))
        ty = y0 + 66
        ax.add_patch(Rectangle((hx + 10, ty), cw - sw - 20, 12, fc=GREY, ec='#9E9E9E', lw=0.6, zorder=2))
        for i in range(6):
            ax.add_patch(Rectangle((hx + 10, ty + 12 + i * 13), cw - sw - 20, 13, fc='white',
                                   ec='#BDBDBD', lw=0.5, zorder=2))
        cx, cy = hx + (cw - sw) / 2, y0 + 132
        if kind == 'dialog':
            dw, dh = 190, 112
            dx, dy = cx - dw / 2, y0 + 54
            ax.add_patch(Rectangle((x0 + sw, y0), cw - sw, ch, fc='#00000010', ec='none', zorder=4))
            ax.add_patch(Rectangle((dx, dy), dw, dh, fc='white', ec='black', lw=0.9, zorder=5))
            ax.add_patch(Rectangle((dx, dy), dw, 14, fc=GREY, ec='black', lw=0.9, zorder=6))
            for i in range(3):
                ax.add_patch(Rectangle((dx + 12, dy + 26 + i * 17), dw - 24, 11, fc=LIGHT,
                                       ec='#9E9E9E', lw=0.6, zorder=6))
            ax.add_patch(Rectangle((dx + dw - 100, dy + dh - 20), 42, 11, fc=GREY, ec='#9E9E9E',
                                   lw=0.6, zorder=6))
            ax.add_patch(Rectangle((dx + dw - 54, dy + dh - 20), 42, 11, fc=GREY, ec='#9E9E9E',
                                   lw=0.6, zorder=6))

    # подпись на рамке
    ax.text(cx, cy, title, ha='center', va='center', fontsize=12, fontweight='bold', zorder=8,
            bbox=dict(fc='white', ec='black', lw=0.7, pad=5))
    if kind == 'dialog':
        cy = y0 + 186
    ax.text(cx, cy + 22, 'Роль: %s' % role, ha='center', va='center', fontsize=8.5, zorder=8,
            bbox=dict(fc='white', ec='none', pad=2))
    ax.text(cx, cy + 36, 'Место для снимка экрана', ha='center', va='center', fontsize=8,
            color='#616161', zorder=8, bbox=dict(fc='white', ec='none', pad=2))
    ax.text(W / 2, H - 9, 'Кадр %s' % shot_id, ha='center', va='center', fontsize=7,
            color='#616161', zorder=8)

    name = file_name(shot_id)
    fig.savefig(os.path.join(FIG, name + '.png'), dpi=DPI, facecolor='white')
    plt.close(fig)
    update_manifest(name, W, H)
    return name


def gen_text():
    out = []
    for shot_id, title, role, kind, caption, items in SHOTS:
        out.append('[shot id=%s] %s' % (shot_id, caption))
        for it in items:
            out.append('- %s' % it)
        out.append('[/shot]')
    write_text(os.path.join(GEN, 'shots.txt'), '\n'.join(out) + '\n')


def main():
    keep = {file_name(s[0]) + '.png' for s in SHOTS}
    for fn in list(os.listdir(FIG)):
        if fn.startswith('shot-') and fn.endswith('.png') and fn not in keep:
            os.remove(os.path.join(FIG, fn))
    for shot in SHOTS:
        draw_frame(*shot[:4])
    gen_text()
    print('frames %d' % len(SHOTS))


if __name__ == '__main__':
    main()
