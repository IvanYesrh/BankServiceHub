#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Блок-схемы алгоритмов (рисунки 3.1–3.6) в нотации ГОСТ 19.701-90.

Запуск:  PYTHONPATH=<pkgs> python3 gen_figs.py
Результат: figures/fig-3-1-flow-login.png … fig-3-6-flow-billing.png
"""
import os

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Rectangle, Polygon, Ellipse, FancyBboxPatch
from PIL import ImageFont

from common import FIG, fit_scale, update_manifest

FONT_REG = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
DPI = 200
_fonts = {}

GAP = 12.0          # расстояние между блоками в столбце
X_SIDE = 185.0      # центр побочного столбца
X_THIRD = 325.0     # центр третьего столбца (ветвь «нет» вложенного условия)
X_LOOP = -110.0     # линия возврата в начало цикла
X_EXIT = -126.0     # линия выхода из цикла с условием в начале
LINE_H = 13.0


def text_w(s, size):
    key = round(size, 2)
    if key not in _fonts:
        _fonts[key] = ImageFont.truetype(FONT_REG, int(round(size * 4)))
    return _fonts[key].getlength(s) / 4.0


def wrap(text, maxw, fs):
    lines = []
    for para in text.split('\n'):
        cur = ''
        for word in para.split(' '):
            trial = (cur + ' ' + word).strip()
            if cur and text_w(trial, fs) > maxw:
                lines.append(cur)
                cur = word
            else:
                cur = trial
        lines.append(cur)
    return lines


class Node:
    def __init__(self, kind, text, cx, cy, w, h, fs):
        self.kind, self.text, self.cx, self.cy, self.w, self.h, self.fs = kind, text, cx, cy, w, h, fs

    @property
    def top(self):
        return self.cy - self.h / 2

    @property
    def bottom(self):
        return self.cy + self.h / 2

    @property
    def left(self):
        return self.cx - self.w / 2

    @property
    def right(self):
        return self.cx + self.w / 2


class Flow:
    def __init__(self, fs=9.0, w_main=160.0, w_side=130.0, w_third=110.0):
        self.fs = fs
        self.w_main, self.w_side, self.w_third = w_main, w_side, w_third
        self.y = 8.0
        self.last = None
        self.items = []      # (x, y) всех нарисованных точек для границ
        self.fig = plt.figure(figsize=(1, 1), dpi=DPI)
        self.ax = self.fig.add_axes([0, 0, 1, 1])
        self.ax.axis('off')

    # ------------------------------------------------------------------ примитивы
    def _pt(self, x, y):
        self.items.append((x, y))

    def _arrow(self, p1, p2):
        self.ax.plot([p1[0], p2[0]], [p1[1], p2[1]], color='black', lw=0.8, zorder=1)
        self._head(p1, p2)

    def _head(self, p1, p2, size=6.0, width=3.6):
        import math
        dx, dy = p2[0] - p1[0], p2[1] - p1[1]
        ln = math.hypot(dx, dy) or 1.0
        ux, uy = dx / ln, dy / ln
        bx, by = p2[0] - ux * size, p2[1] - uy * size
        self.ax.add_patch(Polygon([p2, (bx - uy * width / 2, by + ux * width / 2),
                                   (bx + uy * width / 2, by - ux * width / 2)],
                                  closed=True, fc='black', ec='black', lw=0.3, zorder=2))
        self._pt(*p2)

    def _path(self, pts):
        xs, ys = zip(*pts)
        self.ax.plot(xs, ys, color='black', lw=0.8, solid_joinstyle='miter', zorder=1)
        for p in pts:
            self._pt(*p)
        self._head(pts[-2], pts[-1])

    def _label(self, x, y, text, ha='left', va='center'):
        self.ax.text(x, y, text, ha=ha, va=va, fontsize=self.fs - 1,
                     bbox=dict(fc='white', ec='none', pad=0.5), zorder=4)
        self._pt(x, y)

    def _size(self, kind, text, width):
        fs = self.fs
        if kind == 'term':
            return max(96.0, text_w(text, fs) + 28), 24.0
        if kind == 'conn':
            return 22.0, 22.0
        if kind == 'cond':
            lines = wrap(text, width * 0.62, fs)
            return width + 20, max(38.0, len(lines) * LINE_H + 18)
        lines = wrap(text, width - 16, fs)
        return width, max(24.0, len(lines) * LINE_H + 11)

    def _draw(self, kind, text, cx, cy, width):
        w, h = self._size(kind, text, width)
        n = Node(kind, text, cx, cy, w, h, self.fs)
        ax = self.ax
        if kind == 'term':
            ax.add_patch(FancyBboxPatch((cx - w / 2 + 9, cy - h / 2 + 3), w - 18, h - 6,
                                        boxstyle='round,pad=3,rounding_size=10', fc='white',
                                        ec='black', lw=0.8, zorder=3))
            ax.text(cx, cy, text, ha='center', va='center', fontsize=self.fs, zorder=4)
        elif kind == 'conn':
            ax.add_patch(Ellipse((cx, cy), w, h, fc='white', ec='black', lw=0.8, zorder=3))
            ax.text(cx, cy, text, ha='center', va='center', fontsize=self.fs, zorder=4)
        elif kind == 'cond':
            ax.add_patch(Polygon([(cx, cy - h / 2), (cx + w / 2, cy), (cx, cy + h / 2), (cx - w / 2, cy)],
                                 closed=True, fc='white', ec='black', lw=0.8, zorder=3))
            ax.text(cx, cy, '\n'.join(wrap(text, w * 0.62, self.fs)), ha='center', va='center',
                    fontsize=self.fs, linespacing=1.1, zorder=4)
        elif kind == 'data':
            k = 12.0
            ax.add_patch(Polygon([(cx - w / 2 + k, cy - h / 2), (cx + w / 2, cy - h / 2),
                                  (cx + w / 2 - k, cy + h / 2), (cx - w / 2, cy + h / 2)],
                                 closed=True, fc='white', ec='black', lw=0.8, zorder=3))
            ax.text(cx, cy, '\n'.join(wrap(text, w - 30, self.fs)), ha='center', va='center',
                    fontsize=self.fs, linespacing=1.1, zorder=4)
        else:
            ax.add_patch(Rectangle((cx - w / 2, cy - h / 2), w, h, fc='white', ec='black', lw=0.8,
                                   zorder=3))
            ax.text(cx, cy, '\n'.join(wrap(text, w - 16, self.fs)), ha='center', va='center',
                    fontsize=self.fs, linespacing=1.1, zorder=4)
        for px in (cx - w / 2, cx + w / 2):
            for py in (cy - h / 2, cy + h / 2):
                self._pt(px, py)
        return n

    # ------------------------------------------------------------------ основной столбец
    def add(self, kind, text):
        w, h = self._size(kind, text, self.w_main)
        cy = self.y + h / 2
        if self.last is not None:
            self._arrow((0, self.last.bottom), (0, self.y))
            if getattr(self, 'next_label', ''):
                self._main_label((self.last.bottom + self.y) / 2, self.next_label)
        self.next_label = ''
        n = self._draw(kind, text, 0, cy, self.w_main)
        self.y += h + GAP
        self.last = n
        return n

    def _main_label(self, y, text):
        """Подпись перехода в основном столбце; после слияния с побочной ветвью — слева."""
        if getattr(self, 'merge_left', False):
            self._label(-6, y, text, ha='right')
        else:
            self._label(6, y, text)
        self.merge_left = False

    def term(self, text):
        return self.add('term', text)

    def data(self, text):
        return self.add('data', text)

    def proc(self, text):
        return self.add('proc', text)

    def _side(self, nodes, start, label, y_merge, s=1):
        """Побочная ветвь: первый узел — на уровне условия, остальные — ниже."""
        x = s * X_SIDE
        prev_pt = start
        prev_node = None
        for node in nodes:
            if node[0] == 'merge':
                self._path([(prev_node.cx, prev_node.bottom), (prev_node.cx, y_merge), (0, y_merge)])
                return
            if node[0] == 'cond':
                w, h = self._size('cond', node[1], self.w_side)
                if prev_node is None:
                    cy = start[1]
                    self._arrow(prev_pt, (x - s * w / 2, cy))
                    self._label((prev_pt[0] + x - s * w / 2) / 2, cy - 7, label, ha='center')
                else:
                    cy = self.y_side + h / 2
                    self._arrow((prev_node.cx, prev_node.bottom), (prev_node.cx, self.y_side))
                    self._label(prev_node.cx + 6, (prev_node.bottom + self.y_side) / 2,
                                node[4] if len(node) > 4 else 'да')
                d = self._draw('cond', node[1], x, cy, self.w_side)
                # вложенная ветвь — в третьем столбце
                nested_label = node[3] if len(node) > 3 else 'нет'
                self._branch(node[2], (d.right if s > 0 else d.left, cy), nested_label, s * X_THIRD,
                             self.w_third, s)
                prev_node = d
                self.y_side = cy + h / 2 + GAP
                continue
            kind, text = node[0], node[1]
            dx = node[2] if len(node) > 2 else 0.0      # сдвиг узла по горизонтали
            w, h = self._size(kind, text, self.w_side)
            if prev_node is None:
                cy = start[1]
                self._arrow(prev_pt, (x + dx - s * w / 2, cy))
                self._label((prev_pt[0] + x + dx - s * w / 2) / 2, cy - 7, label, ha='center')
            else:
                cy = self.y_side + h / 2
                self._arrow((prev_node.cx, prev_node.bottom), (x + dx, self.y_side))
            n = self._draw(kind, text, x + dx, cy, self.w_side)
            prev_node = n
            self.y_side = cy + h / 2 + GAP

    def _branch(self, nodes, start, label, x, width, s=1):
        prev = start
        prev_node = None
        y = start[1]
        for node in nodes:
            kind, text = node[0], node[1]
            w, h = self._size(kind, text, width)
            if prev_node is None:
                cy = start[1]
                self._arrow(prev, (x - s * w / 2, cy))
                self._label((prev[0] + x - s * w / 2) / 2, cy - 7, label, ha='center')
            else:
                cy = y + h / 2
                self._arrow((prev_node.cx, prev_node.bottom), (prev_node.cx, y))
            n = self._draw(kind, text, x, cy, width)
            prev_node = n
            y = cy + h / 2 + GAP

    def cond(self, text, side=None, side_label='нет', main_label='да', loop=None, loop_label='да',
             while_exit=False, side_pos='right'):
        w, h = self._size('cond', text, self.w_main)
        cy = self.y + h / 2
        if self.last is not None:
            self._arrow((0, self.last.bottom), (0, self.y))
            if main_label:
                self._main_label((self.last.bottom + self.y) / 2, main_label)
        d = self._draw('cond', text, 0, cy, self.w_main)
        y_merge = cy + h / 2 + GAP / 2
        self.merge_left = False
        if side:
            self.y_side = cy
            sgn = 1 if side_pos == 'right' else -1
            self._side(side, (d.right if sgn > 0 else d.left, cy), side_label, y_merge, sgn)
            self.merge_left = any(n[0] == 'merge' for n in side)   # линия слияния идёт в (0, y_merge)
        if loop is not None:                      # возврат в начало цикла (условие в конце)
            self._path([(d.left, cy), (X_LOOP, cy), (X_LOOP, loop), (self.loop_node.left, loop)])
            self._label(X_LOOP + 5, (cy + loop) / 2, loop_label)
        self.y += h + GAP
        self.last = d
        self.cond_node = d
        if while_exit:
            self.while_cond = d
            self.next_label = 'да'
        return d

    def loop_start(self):
        """Запомнить первый блок тела цикла (для возврата по условию в конце)."""
        self.loop_node = self.last

    def loop_end(self):
        """Завершить тело цикла с условием в начале: возврат к условию и выход вниз."""
        d = self.while_cond
        y_join = self.last.bottom + GAP / 2
        self._path([(self.last.left, self.last.cy), (X_LOOP, self.last.cy), (X_LOOP, d.cy),
                    (d.left, d.cy)])
        self._path([(X_LOOP, d.cy), (X_EXIT, d.cy), (X_EXIT, y_join), (0, y_join), (0, self.y)])
        self._label(X_EXIT + 5, (d.cy + y_join) / 2, 'нет')
        self.last = None
        self.next_label = ''

    def finish(self, error=None, conn='А'):
        w, h = self._size('term', 'Конец', self.w_main)
        cy = self.y + h / 2
        if self.last is not None:
            self._arrow((0, self.last.bottom), (0, self.y))
        end = self._draw('term', 'Конец', 0, cy, self.w_main)
        if error:
            cw, ch = self._size('conn', conn, self.w_side)
            ew, eh = self._size('proc', error, self.w_side)
            ccy = cy - (eh - h) / 2
            c = self._draw('conn', conn, X_SIDE, ccy - eh / 2 - GAP - ch / 2, self.w_side)
            e = self._draw('proc', error, X_SIDE, ccy, self.w_side)
            self._arrow((c.cx, c.bottom), (e.cx, e.top))
            self._arrow((e.left, e.cy), (end.right, end.cy))
        self.y += h + 8
        return end

    def save(self, name):
        xs = [p[0] for p in self.items]
        ys = [p[1] for p in self.items]
        m = 6.0
        x0, x1, y0, y1 = min(xs) - m, max(xs) + m, min(ys) - m, max(ys) + m
        W, H = x1 - x0, y1 - y0
        self.fig.set_size_inches(W / 72.0, H / 72.0)
        self.ax.set_xlim(x0, x1)
        self.ax.set_ylim(y1, y0)
        path = os.path.join(FIG, name + '.png')
        self.fig.savefig(path, dpi=DPI, facecolor='white')
        plt.close(self.fig)
        k = fit_scale(W, H)
        update_manifest(name, W * k, H * k)
        print('%-24s %4.0fx%-4.0f пт  кегль %.1f пт' % (name, W * k, H * k, self.fs * k))


A = 'А'


def flow_login():
    f = Flow()
    f.term('Начало')
    f.data('Ввод логина и пароля')
    f.proc('Проверка формата данных')
    f.cond('Данные корректны?', side=[('conn', A)])
    f.proc('Поиск пользователя по логину')
    f.cond('Пользователь найден?', side=[('conn', A)])
    f.cond('Роль — клиент?', side=[('proc', 'Сотрудник: проверка сервиса не требуется'), ('merge',)])
    f.cond('Учётная запись доступна?', side=[('conn', A)])
    f.proc('Проверка пароля (PBKDF2)')
    f.cond('Пароль верный?', side=[
        ('proc', 'Счётчик неудачных попыток + 1'),
        ('cond', 'Попыток ≥ 3?', [('proc', 'Блокировка входа на 5 минут'), ('conn', A)], 'да', 'нет'),
        ('conn', A, 42)])
    f.proc('Сброс счётчика, время входа')
    f.cond('Сервис «Интернет-банкинг» активен?', side=[('conn', A)])
    f.proc('Завершение прежней сессии')
    f.proc('Создание сессии, запись в аудит')
    f.data('Ответ: токен, роль, ФИО')
    f.finish('Ответ клиенту: код ошибки и сообщение')
    f.save('fig-3-1-flow-login')


def flow_transfer():
    f = Flow()
    f.term('Начало')
    f.data('Ввод: счёт списания, счёт получателя, сумма, назначение')
    f.proc('Проверка сессии, роли, данных, валют')
    f.cond('Данные корректны и клиент проверен?',
           side=[('proc', 'Операция «Отклонена»'), ('conn', A)])
    f.proc('Расчёт комиссии: 1 %, от 0,50 до 50,00 BYN')
    f.proc('Проверка остатка и суточного лимита')
    f.cond('Средств и лимита хватает?', side=[('proc', 'Операция «Отклонена»'), ('conn', A)])
    f.proc('Выдача и проверка одноразового кода (для любой суммы)')
    f.cond('Код верный?', side=[('conn', A)])
    f.proc('Транзакция: списание, зачисление, запись операции')
    f.loop_start()
    f.cond('Комиссия больше нуля?', main_label='нет',
           side=[('proc', 'Списание комиссии на счёт банка'), ('merge',)], side_label='да')
    f.cond('Конфликт версии и попыток < 3?', loop=f.loop_node.cy, loop_label='да',
           main_label='нет')
    f.proc('Аудит, уведомления, push balance.changed')
    f.data('Ответ: реквизиты операции, остаток, комиссия')
    f.finish('Ответ клиенту: код ошибки и сообщение')
    f.save('fig-3-2-flow-transfer')


def flow_payment():
    f = Flow()
    f.term('Начало')
    f.data('Ввод: счёт списания, поставщик, лицевой счёт, сумма')
    f.proc('Проверка сессии, роли, данных, счёта в BYN')
    f.cond('Данные корректны и клиент проверен?',
           side=[('proc', 'Операция «Отклонена»'), ('conn', A)])
    f.proc('Проверка остатка и суточного лимита')
    f.cond('Средств и лимита хватает?', side=[('proc', 'Операция «Отклонена»'), ('conn', A)])
    f.proc('Выдача и проверка одноразового кода (для любой суммы)')
    f.cond('Код верный?', side=[('conn', A)])
    f.proc('Транзакция: списание со счёта, запись операции')
    f.loop_start()
    f.cond('Конфликт версии и попыток < 3?', loop=f.loop_node.cy, loop_label='да',
           main_label='нет')
    f.cond('Сохранить как шаблон?', main_label='нет',
           side=[('proc', 'Сохранение шаблона платежа'), ('merge',)], side_label='да')
    f.cond('Задан период автоплатежа?', main_label='нет',
           side=[('proc', 'Создание автоплатежа'), ('merge',)], side_label='да')
    f.proc('Аудит, уведомление, push balance.changed')
    f.data('Ответ: квитанция, остаток на счёте')
    f.finish('Ответ клиенту: код ошибки и сообщение')
    f.save('fig-3-3-flow-payment')


def flow_application():
    f = Flow()
    f.term('Начало')
    f.data('Выбор заявки из очереди, решение оператора')
    f.proc('Проверка прав оператора и состояния заявки')
    f.cond('Заявка свободна?', side=[('conn', A)])
    f.proc('Статус «На рассмотрении», назначение оператора')
    f.cond('Заявка одобрена?', side=[('proc', 'Статус «Отклонена», причина отказа'), ('merge',)])
    f.cond('Сервис платный?', side=[('proc', 'Открытие счёта клиенту'), ('merge',)])
    f.proc('Списание платы за первый месяц')
    f.cond('Списание выполнено?',
           side=[('proc', 'Сервис приостановлен, повтор через 24 часа'), ('merge',)])
    f.proc('Подключение сервиса клиенту')
    f.proc('Аудит, уведомление, push application.changed')
    f.data('Ответ: статус заявки, комментарий оператора')
    f.finish('Ответ оператору: код ошибки и сообщение')
    f.save('fig-3-4-flow-application')


def flow_card():
    f = Flow()
    f.term('Начало')
    f.data('Выбор счёта для выпуска карты')
    f.proc('Проверка сессии, роли и данных клиента')
    f.cond('Клиент проверен?', side=[('conn', A)])
    f.cond('Сервис «Виртуальная карта» активен?', side=[('conn', A)])
    f.cond('Счёт принадлежит клиенту?', side=[('conn', A)])
    f.cond('Карт меньше трёх и на счёт карты нет?', side=[('conn', A)])
    f.proc('Генерация номера (16 цифр, Луна) и CVV')
    f.loop_start()
    f.cond('Номер уникален?', loop=f.loop_node.cy, loop_label='нет', main_label='да')
    f.proc('Срок 3 года, хеш CVV (PBKDF2)')
    f.proc('Сохранение карты, запись в аудит')
    f.data('Ответ: маска номера, срок, CVV — один раз')
    f.finish('Ответ клиенту: код ошибки и сообщение')
    f.save('fig-3-5-flow-card')


def flow_billing():
    f = Flow()
    f.term('Начало')
    f.proc('Планировщик: выбор подключений по сроку')
    f.cond('Есть подключения к обработке?', while_exit=True, main_label='')
    f.proc('Выбор счёта клиента в BYN с наибольшим остатком')
    f.cond('Остаток не меньше абонентской платы?',
           side=[('proc', 'Статус «Приостановлена», повтор через 24 ч'),
                 ('merge',)])
    f.proc('Списание платы, начисление «Оплачено»')
    f.proc('Статус «Подключена», срок + 30 дней')
    f.loop_end()
    f.proc('Сводка: обработано, списано, сумма')
    f.finish()
    f.save('fig-3-6-flow-billing')


def main():
    flow_login()
    flow_transfer()
    flow_payment()
    flow_application()
    flow_card()
    flow_billing()


if __name__ == '__main__':
    main()
