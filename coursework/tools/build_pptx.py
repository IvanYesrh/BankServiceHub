#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Сборка презентации для защиты курсового проекта BankServiceHub в формате .pptx.

Запуск:  PYTHONPATH=<pkgs> python3 build_pptx.py
Результат: Защита_курсового_проекта_BankServiceHub.pptx (в корне репозитория)

Структура слайдов следует методическим указаниям (титульный; актуальность и
цель/задачи; сравнительный анализ; формулы; средства; контекстная диаграмма;
бизнес-актеры; диаграммы вариантов использования по ролям; диаграммы
деятельности/взаимодействия/состояний; схемы ресурсов и работы; ER-, логическая
и физическая модели БД; блок-схемы; тестирование; скриншоты; заключение).
Оформление: светлый фон, чёрный текст, рисунки — из coursework/figures.
"""
import os
import sys

# python-pptx и Pillow ставятся setup.sh в coursework/_cache/pkgs
sys.path.insert(0, os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))), '_cache', 'pkgs'))

from PIL import Image  # noqa: E402
from pptx import Presentation  # noqa: E402
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR, MSO_AUTO_SIZE, PP_ALIGN
from pptx.oxml.ns import qn
from pptx.oxml import parse_xml
from pptx.util import Emu, Inches, Pt

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import FIG, ROOT  # noqa: E402

OUT = os.path.join(os.path.dirname(ROOT), 'Защита_курсового_проекта_BankServiceHub.pptx')

# ----------------------------------------------------------------------------- оформление
FONT = 'Segoe UI'
INK = '111827'        # основной чёрный текст
ACCENT = '1E3A8A'     # тёмно-синий: надзаголовки, линейки, акценты
MUTED = '374151'      # серый пояснительный текст
CARD = 'F8FAFC'       # заливка карточек
HEAD = 'F3F4F6'       # заливка шапки таблицы
BAND = 'F9FAFB'       # чередование строк таблицы
BORDER = 'E5E7EB'     # линии таблицы

SLIDE_W, SLIDE_H = 13.333, 7.5
M = 0.58              # левое поле контентных слайдов
CW = 12.17            # ширина контентной полосы
RULE_Y = 1.09         # линейка под заголовком
BODY_TOP = 1.42       # верх контентной области
BODY_BOTTOM = 6.98    # низ контентной области
CAP_H = 0.30          # высота подписи под рисунком

prs = Presentation()
prs.slide_width = Inches(SLIDE_W)
prs.slide_height = Inches(SLIDE_H)
BLANK = prs.slide_layouts[6]


# ----------------------------------------------------------------------------- примитивы
def new_slide():
    return prs.slides.add_slide(BLANK)


def _style_run(run, size, bold, color, font=FONT):
    f = run.font
    f.name = font
    f.size = Pt(size)
    f.bold = bold
    f.color.rgb = RGBColor.from_string(color)


def textbox(slide, x, y, w, h, paras, size=12, bold=False, color=INK,
            align=PP_ALIGN.LEFT, anchor=MSO_ANCHOR.TOP, line=1.0, space=0,
            margin=0.02):
    """paras: список абзацев; абзац — str, (текст, стиль) или dict:
    {'runs': [str | (текст, стиль)], 'align': ..., 'space': ..., 'line': ...},
    где стиль — dict(size=..., bold=..., color=...)."""
    tb = slide.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    tf = tb.text_frame
    tf.word_wrap = True
    tf.auto_size = MSO_AUTO_SIZE.NONE
    tf.vertical_anchor = anchor
    tf.margin_left = tf.margin_right = Inches(margin)
    tf.margin_top = tf.margin_bottom = Inches(0)
    if isinstance(paras, str):
        paras = [paras]
    for i, item in enumerate(paras):
        p = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        p.alignment = align
        p.line_spacing = line
        p.space_before = Pt(0)
        p.space_after = Pt(space)
        if isinstance(item, str):
            runs = [(item, {})]
        elif isinstance(item, dict):
            runs = item.get('runs', [])
            p.alignment = item.get('align', align)
            p.line_spacing = item.get('line', line)
            p.space_after = Pt(item.get('space', space))
        else:
            runs = [item]
        for r in runs:
            if isinstance(r, str):
                text, st = r, {}
            else:
                text, st = r
            run = p.add_run()
            run.text = text
            _style_run(run,
                       st.get('size', size), st.get('bold', bold),
                       st.get('color', color), st.get('font', FONT))
    return tb


def card(slide, x, y, w, h, fill=CARD, line=None):
    sh = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE,
                                Inches(x), Inches(y), Inches(w), Inches(h))
    sh.shadow.inherit = False
    sh.fill.solid()
    sh.fill.fore_color.rgb = RGBColor.from_string(fill)
    if line:
        sh.line.color.rgb = RGBColor.from_string(line)
        sh.line.width = Pt(0.75)
    else:
        sh.line.fill.background()
    return sh


def picture(slide, name, x, y, w, h):
    """Вписать рисунок в прямоугольник (x, y, w, h) с сохранением пропорций."""
    path = os.path.join(FIG, name)
    iw, ih = Image.open(path).size
    ratio = iw / ih
    if ratio > w / h:
        nw, nh = w, w / ratio
    else:
        nh, nw = h, h * ratio
    left, top = x + (w - nw) / 2, y + (h - nh) / 2
    slide.shapes.add_picture(path, Inches(left), Inches(top),
                             Inches(nw), Inches(nh))
    return left, top, nw, nh


def header(slide, kicker, title, centered=False):
    """Надзаголовок, заголовок и линейка контентного слайда."""
    align = PP_ALIGN.CENTER if centered else PP_ALIGN.LEFT
    textbox(slide, M, 0.42, CW, 0.24, [kicker], size=10.5, bold=True,
            color=ACCENT, align=align)
    textbox(slide, M, 0.66, CW, 0.44, [title], size=21, bold=True,
            color=INK, align=align)
    card(slide, M, RULE_Y, CW, 0.022, fill=ACCENT)


def caption(slide, x, w, text, y=6.66):
    textbox(slide, x, y, w, CAP_H, [text], size=9.5, color=MUTED,
            align=PP_ALIGN.CENTER)


# ----------------------------------------------------------------------------- таблицы
def _set_cell_border(cell, color=BORDER, w_pt=0.75):
    tc_pr = cell._tc.get_or_add_tcPr()
    for tag in ('a:lnB', 'a:lnT', 'a:lnR', 'a:lnL'):  # итоговый порядок: L,R,T,B
        ln = parse_xml(
            '<a:%s xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"'
            ' w="%d" cap="flat" cmpd="sng">'
            '<a:solidFill><a:srgbClr val="%s"/></a:solidFill>'
            '<a:prstDash val="solid"/></a:%s>'
            % (tag.split(':')[1], int(w_pt * 12700), color, tag.split(':')[1]))
        tc_pr.insert(0, ln)


def table(slide, x, y, col_w, rows, aligns=None, size=10.5, head_size=10.5,
          row_h=0.36, head_h=0.5, first_col_left=True):
    """rows[0] — шапка. col_w — ширины столбцов в дюймах."""
    n_rows, n_cols = len(rows), len(col_w)
    gtable = slide.shapes.add_table(n_rows, n_cols, Inches(x), Inches(y),
                                    Inches(sum(col_w)),
                                    Inches(head_h + row_h * (n_rows - 1)))
    tbl = gtable.table
    # «без стиля»: заливку и границы задаём явно
    tbl.first_row = False
    tbl.horz_banding = False
    for el in tbl._tbl.tblPr.findall(qn('a:tableStyleId')):
        tbl._tbl.tblPr.remove(el)
    tbl._tbl.tblPr.append(parse_xml(
        '<a:tableStyleId xmlns:a="http://schemas.openxmlformats.org/'
        'drawingml/2006/main">{2D5ABB26-0587-4C30-8999-92F81FD0307C}'
        '</a:tableStyleId>'))
    for j, wv in enumerate(col_w):
        tbl.columns[j].width = Inches(wv)
    for i in range(n_rows):
        tbl.rows[i].height = Inches(head_h if i == 0 else row_h)
    if aligns is None:
        aligns = [PP_ALIGN.LEFT] + [PP_ALIGN.CENTER] * (n_cols - 1)
        if not first_col_left:
            aligns = [PP_ALIGN.CENTER] * n_cols
    for i, row in enumerate(rows):
        for j, val in enumerate(row):
            cell = tbl.cell(i, j)
            cell.margin_left = cell.margin_right = Inches(0.06)
            cell.margin_top = cell.margin_bottom = Inches(0.02)
            cell.vertical_anchor = MSO_ANCHOR.MIDDLE
            cell.fill.solid()
            cell.fill.fore_color.rgb = RGBColor.from_string(
                HEAD if i == 0 else (BAND if i % 2 == 0 else 'FFFFFF'))
            _set_cell_border(cell)
            tf = cell.text_frame
            tf.word_wrap = True
            p = tf.paragraphs[0]
            p.alignment = aligns[j]
            p.line_spacing = 1.0
            run = p.add_run()
            run.text = str(val)
            _style_run(run, head_size if i == 0 else size, i == 0, INK)
    return gtable


# ----------------------------------------------------------------------------- слайд 1
def slide_title():
    s = new_slide()
    textbox(s, -0.3, 0.44, SLIDE_W + 0.6, 0.26,
            ['МИНИСТЕРСТВО ОБРАЗОВАНИЯ РЕСПУБЛИКИ БЕЛАРУСЬ'],
            size=11, bold=True, color=INK, align=PP_ALIGN.CENTER)
    textbox(s, -0.3, 0.72, SLIDE_W + 0.6, 0.32,
            ['УО «ПОЛЕССКИЙ ГОСУДАРСТВЕННЫЙ УНИВЕРСИТЕТ»'],
            size=15, bold=True, color=ACCENT, align=PP_ALIGN.CENTER)
    textbox(s, -0.3, 1.08, SLIDE_W + 0.6, 0.26,
            ['Факультет инженерный · Кафедра информационных технологий '
             'и интеллектуальных систем'],
            size=11, color=MUTED, align=PP_ALIGN.CENTER)

    textbox(s, M, 2.42, CW, 0.3,
            ['КУРСОВОЙ ПРОЕКТ · Дисциплина «Программирование сетевых приложений»'],
            size=12.5, bold=True, color=ACCENT, align=PP_ALIGN.CENTER)
    textbox(s, 1.2, 2.86, SLIDE_W - 2.4, 1.5,
            [{'runs': ['Сетевая программная система управления '
                       'онлайн-сервисами банка']}],
            size=27, bold=True, color=INK, align=PP_ALIGN.CENTER, line=1.1)
    card(s, (SLIDE_W - 2.2) / 2, 4.55, 2.2, 0.03, fill=ACCENT)

    textbox(s, M, 5.6, 8.4, 0.9, [
        {'runs': [('Выполнил: ', {'bold': True}),
                  ('студент 3 курса, группа 24ИТ-3 — ', {}),
                  ('Антипов С. В.', {'bold': True})], 'space': 6},
        {'runs': [('Руководитель: ', {'bold': True}),
                  ('старший преподаватель — ', {}),
                  ('Кисель Т. В.', {'bold': True})]},
    ], size=12.5, color=INK)
    textbox(s, SLIDE_W - M - 3.0, 6.7, 3.0, 0.3, ['Пинск, 2026'],
            size=12.5, bold=True, color=INK, align=PP_ALIGN.RIGHT)


# ----------------------------------------------------------------------------- слайд 2
def slide_actual():
    s = new_slide()
    header(s, 'ВВЕДЕНИЕ', 'Актуальность и практическая значимость')
    y, h = 1.6, 4.6
    w = (CW - 0.35) / 2
    for i, (title, body) in enumerate([
        ('Актуальность работы',
         'Банки переводят обслуживание физических лиц в онлайн: счета, переводы, '
         'платежи и карты работают через интернет-банк. Разрозненные приложения '
         'и ручная обработка заявок приводят к задержкам, ошибкам и отсутствию '
         'прозрачного журнала действий. Целостная сетевая система с одной базой '
         'данных и серверной проверкой прав снимает эти недостатки.'),
        ('Практическая значимость',
         'Разработанная система — прототип ядра дистанционного банковского '
         'обслуживания: один сервер обслуживает несколько клиентских приложений, '
         'каждое действие фиксируется в журнале аудита. Область применения — '
         'банки и финансовые организации, предоставляющие услуги физическим '
         'лицам через сеть Интернет.'),
    ]):
        x = M + i * (w + 0.35)
        card(s, x, y, w, h)
        textbox(s, x + 0.25, y + 0.3, w - 0.5, 0.35, [title],
                size=15, bold=True, color=ACCENT)
        textbox(s, x + 0.25, y + 0.8, w - 0.5, h - 1.1, [body],
                size=13.5, color=INK, line=1.25)


# ----------------------------------------------------------------------------- слайд 3
def slide_goal():
    s = new_slide()
    header(s, 'ВВЕДЕНИЕ', 'Цель, задачи, объект и предмет исследования')
    w = (CW - 0.35) / 2
    # объект и предмет
    for i, (label, text_) in enumerate([
        ('Объект исследования',
         'Деятельность коммерческого банка по предоставлению физическим лицам '
         'онлайн-сервисов в системе дистанционного банковского обслуживания.'),
        ('Предмет исследования',
         'Процессы дистанционного обслуживания: ведение счетов, переводы, '
         'платежи, виртуальные карты, подключение сервисов, обработка заявок '
         'и уведомление клиентов.'),
    ]):
        x = M + i * (w + 0.35)
        card(s, x, 1.5, w, 1.25)
        textbox(s, x + 0.2, 1.64, w - 0.4, 0.26, [label],
                size=13, bold=True, color=ACCENT)
        textbox(s, x + 0.2, 1.94, w - 0.4, 0.75, [text_],
                size=11.5, color=INK, line=1.15)
    # цель
    card(s, M, 2.95, CW, 0.95)
    textbox(s, M + 0.2, 3.08, CW - 0.4, 0.26, ['Цель курсового проекта'],
            size=13, bold=True, color=ACCENT)
    textbox(s, M + 0.2, 3.36, CW - 0.4, 0.5,
            ['Проектирование и разработка сетевой программной системы управления '
             'онлайн-сервисами банка, доступной клиентам, операторам и '
             'администраторам через единый сервер с общей базой данных.'],
            size=12.5, color=INK, line=1.15)
    # задачи
    textbox(s, M, 4.12, CW, 0.28, ['Основные задачи проекта'],
            size=13, bold=True, color=ACCENT)
    tasks = [
        'Изучить предметную область ДБО и бизнес-процессы обслуживания банка.',
        'Выполнить обзор и сравнительный анализ систем интернет-банкинга.',
        'Сформулировать требования и выбрать модель сетевого взаимодействия.',
        'Спроектировать архитектуру, UML-модели и схему базы данных.',
        'Разработать сервер, клиент, сетевой протокол и базу данных.',
        'Разработать алгоритмы ключевых операций и выполнить их реализацию.',
        'Составить тест-кейсы и руководство пользователя для трёх ролей.',
    ]
    textbox(s, M + 0.05, 4.48, CW - 0.1, 2.4,
            [{'runs': [('•  ', {'color': ACCENT, 'bold': True}), t],
              'space': 5} for t in tasks],
            size=12.5, color=INK, line=1.05)


# ----------------------------------------------------------------------------- слайд 4
def slide_analogs():
    s = new_slide()
    header(s, 'ГЛАВА 1 · АНАЛИЗ ПРЕДМЕТНОЙ ОБЛАСТИ',
           'Сравнительный анализ программ-аналогов')
    rows = [
        ['Критерий', 'Беларусбанк', 'Приорбанк', 'Белинвестбанк',
         'Альфа Банк (INSNC)', 'BankServiceHub (проект)'],
        ['Переводы между своими счетами', '+', '+', '+', '+', '+'],
        ['Переводы другим клиентам', '+', '+', '+', '+', '+'],
        ['Платежи поставщикам услуг', '+', '+', '+', '+', '+'],
        ['Автоплатежи по расписанию', 'н/д', '+', '+', 'н/д', '+'],
        ['Виртуальные карты', '+', '+', 'н/д', '+', '+'],
        ['Каталог сервисов с абонентской платой', 'н/д', 'н/д', 'н/д', 'н/д', '+'],
        ['Заявки и их обработка оператором', 'н/д', 'н/д', 'н/д', 'н/д', '+'],
        ['Подтверждение операций одноразовым кодом', 'н/д', '+', '+', 'н/д', '+'],
        ['Push-уведомления', 'н/д', 'н/д', 'н/д', '+', '+'],
        ['Аналитика доходов и расходов', 'н/д', 'н/д', 'н/д', '+', '+'],
        ['Журнал аудита для сотрудников', 'н/д', 'н/д', 'н/д', 'н/д', '+'],
        ['Открытые исходные тексты и протокол', '–', '–', '–', '–', '+'],
    ]
    table(s, M, 1.5, [3.35, 1.6, 1.6, 1.75, 1.95, 1.92], rows,
          size=10.5, head_size=10.5, row_h=0.35, head_h=0.55)
    textbox(s, M, 6.5, CW, 0.3,
            ['н/д — данных о функции в открытых источниках нет; '
             '– — функция отсутствует.'],
            size=9.5, color=MUTED)


# ----------------------------------------------------------------------------- слайд 5
def slide_formulas():
    s = new_slide()
    header(s, 'ГЛАВА 3 · АЛГОРИТМЫ И РАСЧЁТЫ',
           'Расчётные формулы, использованные в программе')
    w = (CW - 0.35) / 2
    items = [
        ('1. Комиссия за перевод другому клиенту',
         'C = max(0,50; min(50,00; 0,01 · A))',
         'A — сумма перевода: 1 % в валюте перевода, но не менее 0,50 и не '
         'более 50,00. При переводе между своими счетами комиссия не '
         'взимается (C = 0).'),
        ('2. Проверка остатка счёта',
         'B ≥ A + C',
         'B — остаток счёта списания: на счёте должно хватить на сумму '
         'перевода и комиссию, иначе операция отклоняется.'),
        ('3. Проверка суточного лимита',
         'S_сут + A ≤ L',
         'S_сут — сумма переводов и платежей за текущие сутки без учёта '
         'комиссии, L — суточный лимит счёта. При превышении операция '
         'отклоняется.'),
        ('4. Хеширование пароля и CVV',
         'H = PBKDF2-HMAC-SHA256(Salt, значение)',
         'В базе данных и журнале хранится только хеш с солью: пароль и CVV '
         'открытым текстом не сохраняются и по сети в БД не передаются.'),
    ]
    for i, (label, formula, expl) in enumerate(items):
        x = M + (i % 2) * (w + 0.35)
        y = 1.5 + (i // 2) * 1.86
        card(s, x, y, w, 1.72)
        textbox(s, x + 0.22, y + 0.14, w - 0.44, 0.26, [label],
                size=12.5, bold=True, color=ACCENT)
        textbox(s, x + 0.22, y + 0.44, w - 0.44, 0.34, [formula],
                size=15, bold=True, color=INK)
        textbox(s, x + 0.22, y + 0.84, w - 0.44, 0.8, [expl],
                size=10.5, color=MUTED, line=1.15)
    # пятая формула на всю ширину
    y = 1.5 + 2 * 1.86
    card(s, M, y, CW, 1.3)
    textbox(s, M + 0.22, y + 0.13, 5.5, 0.26,
            ['5. Контрольная цифра номера карты (алгоритм Луна)'],
            size=12.5, bold=True, color=ACCENT)
    textbox(s, M + 0.22, y + 0.45, 5.4, 0.34,
            ['d = (10 − (S mod 10)) mod 10'],
            size=15, bold=True, color=INK)
    textbox(s, 6.4, y + 0.2, CW - 6.0, 0.95,
            ['S — взвешенная сумма цифр номера: нечётные позиции умножаются '
             'на 2 (при удвоении > 9 вычитается 9), чётные — на 1. Номер '
             'состоит из 16 цифр, последняя (d) — контрольная; при совпадении '
             'с существующим номером выпуск повторяется.'],
            size=10.5, color=MUTED, line=1.15)


# ----------------------------------------------------------------------------- слайд 6
def slide_tools():
    s = new_slide()
    header(s, 'ГЛАВА 3 · ИНСТРУМЕНТЫ РАЗРАБОТКИ',
           'Программные средства разработки приложения')
    rows = [
        ['Средство', 'Версия', 'Назначение и обоснование выбора'],
        ['Язык C#', '14', 'Статическая типизация, асинхронные методы; единый язык '
         'сервера, клиента и утилиты'],
        ['Платформа .NET', '10', 'Среда выполнения; сервер и утилита кроссплатформенны, '
         'клиент собирается под Windows'],
        ['Windows Presentation Foundation', '.NET 10', 'Графический интерфейс клиента: '
         'разметка XAML, привязки данных, стили и ресурсы'],
        ['Шаблон MVVM', '—', 'Архитектура клиента: разделение разметки '
         'и логики от элементов управления'],
        ['Entity Framework Core', '10', 'Доступ к базе данных через модель классов, '
         'автоматическая генерация запросов'],
        ['SQL Server LocalDB', '2022', 'СУБД: ограничения, индексы и тип rowversion '
         'без отдельной установки сервера'],
        ['System.Net.Sockets', '.NET 10', 'Асинхронные TCP-соединения сервера и клиента '
         '(порт 5050)'],
        ['System.Text.Json', '.NET 10', 'Сериализация кадров протокола: '
         '4 байта длины + JSON'],
        ['PlantUML', '1.2025', 'Текстовое описание диаграмм UML'],
        ['Python', '3.11', 'Генерация схем базы данных, ER-диаграмм, блок-схем '
         'и рамок для снимков экрана'],
        ['Visual Studio', '2026', 'Среда разработки, отладка, работа с разметкой XAML'],
        ['Git', '—', 'Контроль версий и история изменений'],
    ]
    table(s, M, 1.5, [3.1, 1.15, 7.92], rows,
          aligns=[PP_ALIGN.LEFT, PP_ALIGN.CENTER, PP_ALIGN.LEFT],
          size=10.5, row_h=0.36, head_h=0.44)
    textbox(s, M, 6.5, CW, 0.32,
            ['Четыре проекта: BankHub.Shared (общая библиотека), BankHub.Server, '
             'BankHub.Client и BankHub.ProtocolTester — объединены решением '
             'BankServiceHub.slnx.'],
            size=10.5, color=MUTED)


# ----------------------------------------------------------------------------- слайд 7
def slide_context():
    s = new_slide()
    header(s, 'ГЛАВА 2 · ПРОЕКТИРОВАНИЕ СИСТЕМЫ',
           'Контекстная диаграмма работы приложения')
    picture(s, 'fig-2-1-context.png', M, BODY_TOP, 6.4, 5.5)
    x, w = 7.35, 5.4
    notes = [
        ('Входные данные',
         'Учётные данные и параметры запросов: суммы, фильтры, реквизиты. '
         'Команды трёх ролей по протоколу TCP: кадр — 4 байта длины + JSON.'),
        ('Выходные данные',
         'Выписки, отчёты и аналитика; уведомления и push-события; статусы '
         'операций и записи журнала аудита.'),
        ('Внешние участники и среда',
         'Клиент, оператор, администратор; SQL Server LocalDB — 16 таблиц; '
         'утилита ProtocolTester подключается тому же протоколу.'),
    ]
    for i, (label, body) in enumerate(notes):
        y = 1.55 + i * 1.8
        card(s, x, y, w, 1.65)
        textbox(s, x + 0.2, y + 0.16, w - 0.4, 0.26, [label],
            size=13, bold=True, color=ACCENT)
        textbox(s, x + 0.2, y + 0.48, w - 0.4, 1.0, [body],
                size=11.5, color=INK, line=1.2)


# ----------------------------------------------------------------------------- слайд 8
def slide_actors():
    s = new_slide()
    header(s, 'ГЛАВА 1 · РОЛИ И ИХ ФУНКЦИИ',
           'Бизнес-актеры и их функциональные обязанности')
    w = (CW - 0.5) / 3
    roles = [
        ('Клиент', [
            'Регистрация, вход, смена пароля, профиль',
            'Счета, история операций, выписка, экспорт CSV/HTML',
            'Переводы между счетами и другим клиентам',
            'Платежи поставщикам, шаблоны и автоплатежи',
            'Виртуальные карты: выпуск, блокировка, оплата',
            'Каталог сервисов, заявки на сервис и на счёт',
            'Уведомления, СМС-центр, личная аналитика',
        ]),
        ('Оператор', [
            'Очередь заявок: взятие в работу, решение, возврат',
            'Поиск клиентов и карточка клиента',
            'Проверка данных клиента',
            'Пополнение счёта и изменение суточного лимита',
            'Блокировка и разблокировка клиента',
            'Журнал операций, отчёты, аналитика банка',
            'Счёт банка и операции по нему',
        ]),
        ('Администратор', [
            'Сводная статистика банка',
            'Управление пользователями и сотрудниками',
            'Управление каталогом сервисов',
            'Журнал аудита с фильтрами',
            'Аналитика банка',
            'Счёт банка и операции по нему',
        ]),
    ]
    for i, (role, funcs) in enumerate(roles):
        x = M + i * (w + 0.25)
        card(s, x, 1.5, w, 5.3)
        textbox(s, x + 0.22, 1.68, w - 0.44, 0.32, [role],
                size=16, bold=True, color=ACCENT)
        card(s, x + 0.22, 2.06, w - 0.44, 0.018, fill=BORDER)
        textbox(s, x + 0.22, 2.2, w - 0.44, 0.24,
                ['Функциональные обязанности'], size=10.5, bold=True,
                color=MUTED)
        textbox(s, x + 0.22, 2.52, w - 0.44, 4.1,
                [{'runs': [('•  ', {'color': ACCENT, 'bold': True}), f],
                  'space': 7} for f in funcs],
                size=11.5, color=INK, line=1.1)


# ----------------------------------------------------------------------------- слайд 9
def _row_widths(figs, h, gap):
    """Ширины рисунков ряда при общей высоте h; начало ряда центрируется."""
    widths = []
    for f in figs:
        iw, ih = Image.open(os.path.join(FIG, f)).size
        widths.append(h * iw / ih)
    total = sum(widths) + gap * (len(figs) - 1)
    return widths, (SLIDE_W - total) / 2


def slide_uc_customer():
    s = new_slide()
    header(s, 'ГЛАВА 2 · ПРОЕКТИРОВАНИЕ СИСТЕМЫ',
           'Диаграмма вариантов использования: клиент')
    figs = ['fig-2-2-uc-customer-1.png', 'fig-2-3-uc-customer-2.png']
    caps = ['Доступ, счета и операции', 'Платежи, карты, сервисы и заявки']
    h, gap = 5.15, 0.55
    widths, x = _row_widths(figs, h, gap)
    for f, cap, wv in zip(figs, caps, widths):
        left, _, iw, _ = picture(s, f, x, BODY_TOP, wv, h)
        caption(s, left, iw, cap)
        x = left + wv + gap


# ----------------------------------------------------------------------------- слайд 10/11
def slide_uc_role(figure, title, kicker_role, notes, cap):
    s = new_slide()
    header(s, 'ГЛАВА 2 · ПРОЕКТИРОВАНИЕ СИСТЕМЫ', title)
    top, h = BODY_TOP, 5.15
    # диаграмма слева, пояснение справа
    box_w = 5.6
    left, _, iw, ih = picture(s, figure, M + 0.3, top, box_w, h)
    x = M + 0.3 + box_w + 0.6
    w = SLIDE_W - M - x
    card(s, x, 2.15, w, 3.6)
    textbox(s, x + 0.25, 2.37, w - 0.5, 0.3, [kicker_role],
            size=14, bold=True, color=ACCENT)
    card(s, x + 0.25, 2.75, w - 0.5, 0.018, fill=BORDER)
    textbox(s, x + 0.25, 2.91, w - 0.5, 2.6,
            [{'runs': [('•  ', {'color': ACCENT, 'bold': True}), n],
              'space': 7} for n in notes],
            size=12, color=INK, line=1.15)
    caption(s, left, iw, cap)


# ----------------------------------------------------------------------------- слайд 12
def slide_activity():
    s = new_slide()
    header(s, 'ГЛАВА 2 · ПОВЕДЕНЧЕСКОЕ МОДЕЛИРОВАНИЕ',
           'Диаграммы деятельности')
    figs = ['fig-2-6-act-transfer.png', 'fig-2-7-act-application.png']
    caps = ['Перевод средств', 'Обработка заявки клиента']
    h, gap = 5.15, 0.6
    widths, x = _row_widths(figs, h, gap)
    for f, cap, wv in zip(figs, caps, widths):
        left, _, iw, _ = picture(s, f, x, BODY_TOP, wv, h)
        caption(s, left, iw, cap)
        x = left + wv + gap


# ----------------------------------------------------------------------------- слайд 13
def slide_interaction():
    s = new_slide()
    header(s, 'ГЛАВА 2 · ПОВЕДЕНЧЕСКОЕ МОДЕЛИРОВАНИЕ',
           'Диаграммы последовательности и коммуникации')
    h, gap = 5.15, 0.6
    # последовательность — вертикальная, коммуникация — широкая: разная высота,
    # поэтому подбираем ширину коммуникации и выравниваем рисунки по низу
    iw_seq = h * 1464 / 2825
    comm_w = 6.6
    total = iw_seq + gap + comm_w
    x0 = (SLIDE_W - total) / 2
    left, _, iw, ih = picture(s, 'fig-2-8-seq-request.png',
                              x0, BODY_TOP, iw_seq, h)
    comm_h = comm_w * 1151 / 2148
    comm_top = BODY_TOP + h - comm_h
    left2, _, iw2, _ = picture(s, 'fig-2-9-comm-transfer.png',
                               left + iw + gap, comm_top, comm_w, comm_h)
    caption(s, left, iw, 'Обработка запроса и push-события')
    caption(s, left2, iw2, 'Перевод средств: кооперация объектов')


# ----------------------------------------------------------------------------- слайд 14
def slide_states():
    s = new_slide()
    header(s, 'ГЛАВА 2 · ПОВЕДЕНЧЕСКОЕ МОДЕЛИРОВАНИЕ',
           'Диаграммы состояний')
    figs = ['fig-2-10-state-application.png', 'fig-2-11-state-card.png']
    caps = ['Заявка клиента', 'Виртуальная карта']
    h, gap = 5.15, 0.6
    widths, x = _row_widths(figs, h, gap)
    for f, cap, wv in zip(figs, caps, widths):
        left, _, iw, _ = picture(s, f, x, BODY_TOP, wv, h)
        caption(s, left, iw, cap)
        x = left + wv + gap


# ----------------------------------------------------------------------------- слайд 15
def slide_resources():
    s = new_slide()
    header(s, 'ГЛАВА 2 · АРХИТЕКТУРА И ИНТЕРФЕЙС',
           'Схема ресурсов и схема работы программы')
    figs = ['fig-2-16-deployment.png', 'fig-2-27-navigation.png']
    caps = ['Схема ресурсов: диаграмма развёртывания',
            'Схема работы приложения: навигация']
    h, gap = 4.95, 0.6
    widths, x = _row_widths(figs, h, gap)
    for f, cap, wv in zip(figs, caps, widths):
        left, _, iw, _ = picture(s, f, x, BODY_TOP, wv, h)
        caption(s, left, iw, cap, y=6.55)
        x = left + wv + gap


# ----------------------------------------------------------------------------- слайд 16/17
def slide_er(title, figs, caps):
    s = new_slide()
    header(s, 'ГЛАВА 2 · ПРОЕКТИРОВАНИЕ БАЗЫ ДАННЫХ', title)
    h, gap = 5.15, 0.6
    widths, x = _row_widths(figs, h, gap)
    for fig, cap, wv in zip(figs, caps, widths):
        left, _, iw, _ = picture(s, fig, x, BODY_TOP, wv, h)
        caption(s, left, iw, cap)
        x = left + wv + gap


# ----------------------------------------------------------------------------- слайд 18/19
def slide_db_model(title, figs, caps, note=None):
    s = new_slide()
    header(s, 'ГЛАВА 2 · ПРОЕКТИРОВАНИЕ БАЗЫ ДАННЫХ', title)
    top, h = BODY_TOP, 5.1 if note else 5.15
    # вычисляем ширину ряда с сохранением пропорций при фиксированной высоте
    widths = []
    for f in figs:
        iw, ih = Image.open(os.path.join(FIG, f)).size
        widths.append(h * iw / ih)
    gap = 0.45
    x = (SLIDE_W - (sum(widths) + gap * (len(figs) - 1))) / 2
    for f, cap, wv in zip(figs, caps, widths):
        left, _, iw, _ = picture(s, f, x, top, wv, h)
        caption(s, left, iw, cap, y=(6.55 if note else 6.66))
        x = left + wv + gap
    if note:
        textbox(s, M, 6.92, CW, 0.3, [note], size=10, color=MUTED,
                align=PP_ALIGN.CENTER)


# ----------------------------------------------------------------------------- слайд 20/21
def slide_flows(title, figs, caps):
    s = new_slide()
    header(s, 'ГЛАВА 3 · ПРОГРАММНАЯ РЕАЛИЗАЦИЯ', title)
    top, h = BODY_TOP, 5.15
    widths = []
    for f in figs:
        iw, ih = Image.open(os.path.join(FIG, f)).size
        widths.append(h * iw / ih)
    gap = 0.55
    x = (SLIDE_W - (sum(widths) + gap * (len(figs) - 1))) / 2
    for f, cap, wv in zip(figs, caps, widths):
        left, _, iw, _ = picture(s, f, x, top, wv, h)
        caption(s, left, iw, cap)
        x = left + wv + gap


# ----------------------------------------------------------------------------- слайд 22
def slide_testing():
    s = new_slide()
    header(s, 'ГЛАВА 3 · ТЕСТИРОВАНИЕ',
           'Тестирование программного обеспечения')
    card(s, M, 1.5, CW, 0.85)
    textbox(s, M + 0.25, 1.68, CW - 0.5, 0.5,
            ['Проведено ручное функциональное тестирование (метод «чёрного '
             'ящика»), автоматическая проверка протокола и нагрузочное '
             'тестирование.'],
            size=13.5, color=INK, line=1.15)
    w = (CW - 0.5) / 3
    blocks = [
        ('Функциональное тестирование',
         '49 тест-кейсов по трём ролям: вход и регистрация, переводы и '
         'платежи, карты, заявки, права доступа, журнал аудита, '
         'идемпотентность операций.'),
        ('Автоматическая проверка протокола',
         'Утилита BankHub.ProtocolTester: команда smoke вызывает все 60 '
         'действий протокола и 14 проверок доступа по ролям.'),
        ('Нагрузочное тестирование',
         'Команда load: 100 одновременных соединений в течение 30 секунд, '
         'запросы sys.ping каждые 100 мс — ошибок нет.'),
    ]
    for i, (label, body) in enumerate(blocks):
        x = M + i * (w + 0.25)
        card(s, x, 2.6, w, 2.6)
        textbox(s, x + 0.22, 2.8, w - 0.44, 0.6, [label],
                size=13.5, bold=True, color=ACCENT, line=1.1)
        textbox(s, x + 0.22, 3.5, w - 0.44, 1.5, [body],
                size=12, color=INK, line=1.25)
    card(s, M, 5.5, CW, 1.0)
    textbox(s, M, 5.72, CW, 0.6,
            ['Все 49 тест-кейсов пройдены успешно (100 %).'],
            size=17, bold=True, color=ACCENT, align=PP_ALIGN.CENTER)


# ----------------------------------------------------------------------------- слайд 23
def slide_shots():
    s = new_slide()
    header(s, 'ГЛАВА 3 · ПОЛЬЗОВАТЕЛЬСКИЙ ИНТЕРФЕЙС',
           'Скриншоты приложения')
    shots = [
        ('shot-01.png', 'Окно входа'),
        ('shot-04.png', 'Главная страница клиента'),
        ('shot-06.png', 'Перевод и подтверждение кодом'),
        ('shot-07.png', 'Платежи поставщикам услуг'),
        ('shot-14.png', 'Заявки (оператор)'),
        ('shot-17.png', 'Обзор и статистика (администратор)'),
    ]
    w, h = 3.85, 3.85 / 1.6
    gap_x, gap_y = (CW - 3 * w) / 2, 0.28
    for i, (name, cap) in enumerate(shots):
        x = M + (i % 3) * (w + gap_x)
        y = 1.5 + (i // 3) * (h + gap_y + CAP_H - 0.06)
        picture(s, name, x, y, w, h)
        caption(s, x, w, cap, y=y + h + 0.03)


# ----------------------------------------------------------------------------- слайд 24
def slide_conclusion():
    s = new_slide()
    header(s, 'ИТОГИ КУРСОВОГО ПРОЕКТА', 'Заключение', centered=True)
    items = [
        ('Цель достигнута:',
         ' спроектирована и разработана сетевая программная система '
         'BankServiceHub для клиентов, операторов и администраторов через '
         'единый сервер с общей базой данных.'),
        ('Выполнено проектирование:',
         ' контекстная диаграмма, четыре диаграммы вариантов использования, '
         'диаграммы деятельности, взаимодействия и состояний; ER-диаграммы, '
         'логическая и физическая схемы БД (16 таблиц, 156 столбцов, '
         '24 индекса).'),
        ('Разработано:',
         ' четыре проекта, протокол из 60 действий, WPF-клиент с 21 страницей '
         'и 14 диалогами, шесть алгоритмов с блок-схемами, руководство '
         'пользователя для трёх ролей.'),
        ('Проверено:',
         ' составлены 49 тест-кейсов с ожидаемыми результатами, '
         'все тесты пройдены успешно.'),
    ]
    y0, bh = 2.35, 0.86
    for i, (lead, rest) in enumerate(items):
        y = y0 + i * (bh + 0.14)
        card(s, 1.67, y, 10.0, bh)
        textbox(s, 1.9, y + 0.13, 9.55, bh - 0.2,
                [{'runs': [('%d. ' % (i + 1), {'bold': True, 'color': ACCENT}),
                           (lead, {'bold': True}), (rest, {})]}],
                size=12.5, color=INK, line=1.15, anchor=MSO_ANCHOR.MIDDLE)
    textbox(s, M, 6.5, CW, 0.4, ['Спасибо за внимание!'],
            size=16, bold=True, color=ACCENT, align=PP_ALIGN.CENTER)


# ----------------------------------------------------------------------------- сборка
def build():
    slide_title()                                                            # 1
    slide_actual()                                                           # 2
    slide_goal()                                                             # 3
    slide_analogs()                                                          # 4
    slide_formulas()                                                         # 5
    slide_tools()                                                            # 6
    slide_context()                                                          # 7
    slide_actors()                                                           # 8
    slide_uc_customer()                                                      # 9
    slide_uc_role('fig-2-4-uc-operator.png',                                 # 10
                  'Диаграмма вариантов использования: оператор', 'Оператор банка',
                  ['Очередь заявок: взятие в работу, решение, возврат',
                   'Поиск клиентов, карточка и проверка данных',
                   'Пополнение счёта, суточный лимит, блокировка',
                   'Журнал операций, отчёты и аналитика банка',
                   'Счёт банка и операции по нему'],
                  'Варианты использования оператора')
    slide_uc_role('fig-2-5-uc-admin.png',                                    # 11
                  'Диаграмма вариантов использования: администратор',
                  'Администратор банка',
                  ['Сводная статистика и аналитика банка',
                   'Управление пользователями и сотрудниками',
                   'Управление каталогом сервисов',
                   'Журнал аудита с фильтрами по действиям',
                   'Счёт банка и операции по нему'],
                  'Варианты использования администратора')
    slide_activity()                                                         # 12
    slide_interaction()                                                      # 13
    slide_states()                                                           # 14
    slide_resources()                                                        # 15
    slide_er('ER-диаграмма (нотация П. Чена): пользователи, счета и операции',  # 16
             ['fig-2-17-er-users.png', 'fig-2-18-er-operations.png'],
             ['Пользователи, клиенты, счета, карты, аудит',
              'Уведомления, коды подтверждения, операции'])
    slide_er('ER-диаграмма (нотация П. Чена): сервисы и платежи',             # 17
             ['fig-2-19-er-services.png', 'fig-2-20-er-payments.png'],
             ['Сервисы, подключения, заявки, начисления',
              'Поставщики, шаблоны, автоплатежи'])
    slide_db_model('Логическая модель БД (третья нормальная форма): контуры A, B, C',  # 18
                   ['fig-2-21-logical-db-a.png', 'fig-2-22-logical-db-b.png',
                    'fig-2-23-logical-db-c.png'],
                   ['Контур A: пользователи и операции',
                    'Контур B: сервисы и заявки',
                    'Контур C: платежи и карты'],
                   note='16 таблиц · 156 столбцов · 26 внешних ключей · '
                        'связи 1 : 0..1 и 1 : 0..M')
    slide_db_model('Физическая модель БД (Microsoft SQL Server): контуры A, B, C',  # 19
                   ['fig-2-24-physical-db-a.png', 'fig-2-25-physical-db-b.png',
                    'fig-2-26-physical-db-c.png'],
                   ['Контур A', 'Контур B', 'Контур C'],
                   note='24 индекса · int IDENTITY · decimal(18,2) · '
                        'datetime2 (UTC) · rowversion · правила удаления Restrict')
    slide_flows('Блок-схемы алгоритмов (часть 1)',                            # 20
                ['fig-3-1-flow-login.png', 'fig-3-2-flow-transfer.png',
                 'fig-3-3-flow-payment.png'],
                ['1. Алгоритм входа в систему', '2. Алгоритм перевода средств',
                 '3. Алгоритм платежа поставщику'])
    slide_flows('Блок-схемы алгоритмов (часть 2)',                            # 21
                ['fig-3-4-flow-application.png', 'fig-3-5-flow-card.png',
                 'fig-3-6-flow-billing.png'],
                ['4. Алгоритм обработки заявки', '5. Алгоритм выпуска карты',
                 '6. Алгоритм начисления платы'])
    slide_testing()                                                          # 22
    slide_shots()                                                            # 23
    slide_conclusion()                                                       # 24

    prs.core_properties.title = 'Сетевая программная система управления ' \
                                'онлайн-сервисами банка — защита курсового проекта'
    prs.core_properties.author = 'Антипов С. В.'
    prs.save(OUT)
    print('сохранено:', OUT, '| слайдов:', len(prs.slides.__iter__.__self__._sldIdLst))


if __name__ == '__main__':
    build()
