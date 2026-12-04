#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Сборка пояснительной записки BankServiceHub в формате .docx по образцу.

Запуск:  PYTHONPATH=<pkgs> python3 build_docx.py
Результат: coursework/Пояснительная записка.docx

За основу берётся образец (стили, поля, колонтитулы, титульный лист и бланк задания),
текст глав и приложений берётся из coursework/text/*.txt, рисунки — из coursework/figures.
"""
import copy
import math
import os
import re
import sys

from docx import Document
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Emu, Pt, Twips

from common import FIG, ROOT, TEXT, read_manifest
from shots import SHOTS

SAMPLE = os.path.join(ROOT, '_cache', 'metodichki', 'Курсовая готовый вариант.docx')
OUT = os.path.join(ROOT, 'Пояснительная записка.docx')

PAGE_W = 467.75          # ширина текста, пт
PAGE_H = 714.35          # высота текста, пт
TEXT_W_TWIPS = 9355
CHARS_PER_LINE = 66      # оценка для Times New Roman 14 пт
LINE_H = 20.0            # межстрочный интервал 400 twips точно
CODE_LINE_H = 10.5       # Courier New 9 пт, одинарный интервал
CODE_WIDTH = 86          # символов в строке листинга

CONTENT_FILES = ['01_intro.txt', '02_ch1.txt', '03_ch2a.txt', '04_ch2b.txt',
                 '05_ch3a.txt', '06_ch3b.txt', '07_back.txt']
SHOT_BY_ID = {s[0]: s for s in SHOTS}

PPR_ORDER = ['pStyle', 'keepNext', 'keepLines', 'pageBreakBefore', 'framePr', 'widowControl',
             'numPr', 'suppressLineNumbers', 'pBdr', 'shd', 'tabs', 'suppressAutoHyphens',
             'kinsoku', 'wordWrap', 'overflowPunct', 'topLinePunct', 'autoSpaceDE',
             'autoSpaceDN', 'bidi', 'adjustRightInd', 'snapToGrid', 'spacing', 'ind',
             'contextualSpacing', 'mirrorIndents', 'suppressOverlap', 'jc', 'textDirection',
             'textAlignment', 'textboxTightWrap', 'outlineLvl', 'divId', 'cnfStyle', 'rPr',
             'sectPr', 'pPrChange']


# ----------------------------------------------------------------------------- утилиты XML
def ppr_set(p, tag, **attrs):
    """Добавить или изменить элемент свойств абзаца с соблюдением порядка схемы."""
    pPr = p._p.get_or_add_pPr()
    el = pPr.find(qn('w:' + tag))
    if el is None:
        el = OxmlElement('w:' + tag)
        idx = PPR_ORDER.index(tag)
        for child in pPr:
            name = child.tag.split('}')[1]
            if name in PPR_ORDER and PPR_ORDER.index(name) > idx:
                child.addprevious(el)
                break
        else:
            pPr.append(el)
    for k, v in attrs.items():
        el.set(qn('w:' + k), str(v))
    return el


def set_run_font(run, name=None, size=None, bold=None, italic=None):
    if name:
        run.font.name = name
        rPr = run._element.get_or_add_rPr()
        rFonts = rPr.find(qn('w:rFonts'))
        if rFonts is None:
            rFonts = OxmlElement('w:rFonts')
            rPr.insert(0, rFonts)
        for attr in ('ascii', 'hAnsi', 'cs', 'eastAsia'):
            rFonts.set(qn('w:' + attr), name)
    if size is not None:
        run.font.size = Pt(size)
        rPr = run._element.get_or_add_rPr()
        szCs = rPr.find(qn('w:szCs'))
        if szCs is None:
            szCs = OxmlElement('w:szCs')
            rPr.append(szCs)
        szCs.set(qn('w:val'), str(int(size * 2)))
    if bold is not None:
        run.bold = bold
    if italic is not None:
        run.italic = italic


TOKEN_RE = re.compile(r'(\*\*.+?\*\*|\*[^*]+?\*|`[^`]+?`)')


def add_runs(p, text, size=None, bold=False, italic=False, font=None):
    """Добавить текст с разметкой **жирный**, *курсив* и `код` (курсив)."""
    def emit(s, b, i):
        if not s:
            return
        r = p.add_run(s)
        set_run_font(r, name=font, size=size, bold=(bold or b) or None, italic=(italic or i) or None)

    pos = 0
    for m in TOKEN_RE.finditer(text):
        emit(text[pos:m.start()], False, False)
        tok = m.group(0)
        if tok.startswith('**'):
            emit(tok[2:-2], True, False)
        else:
            emit(tok[1:-1], False, True)
        pos = m.end()
    emit(text[pos:], False, False)


def add_field(p, instr, cached, size=None):
    """Вставить поле Word (например, NUMPAGES) с кэшированным значением."""
    r = p.add_run()
    fc = OxmlElement('w:fldChar')
    fc.set(qn('w:fldCharType'), 'begin')
    r._element.append(fc)
    r = p.add_run()
    it = OxmlElement('w:instrText')
    it.set(qn('xml:space'), 'preserve')
    it.text = ' %s ' % instr
    r._element.append(it)
    r = p.add_run()
    fc = OxmlElement('w:fldChar')
    fc.set(qn('w:fldCharType'), 'separate')
    r._element.append(fc)
    cached_run = p.add_run(cached)
    set_run_font(cached_run, size=size)
    r = p.add_run()
    fc = OxmlElement('w:fldChar')
    fc.set(qn('w:fldCharType'), 'end')
    r._element.append(fc)
    return cached_run


def set_para_tokens(p, tokens):
    """Заменить содержимое абзаца, сохранив свойства первого прогона."""
    runs = p.findall(qn('w:r'))
    rPr = None
    if runs:
        src = runs[0].find(qn('w:rPr'))
        if src is not None:
            rPr = copy.deepcopy(src)
    for r in runs:
        p.remove(r)
    for tok in tokens:
        r = OxmlElement('w:r')
        if rPr is not None:
            r.append(copy.deepcopy(rPr))
        if tok == 'TAB':
            r.append(OxmlElement('w:tab'))
        elif tok == 'BR':
            r.append(OxmlElement('w:br'))
        else:
            t = OxmlElement('w:t')
            t.set(qn('xml:space'), 'preserve')
            t.text = tok
            r.append(t)
        p.append(r)


# ----------------------------------------------------------------------------- сборщик
class Builder:
    def __init__(self, doc):
        self.doc = doc
        self.body = doc.element.body
        self.sect = self.body.find(qn('w:sectPr'))
        self.manifest = read_manifest()
        self.chapter = 0
        self.fig_n = 0
        self.tab_n = 0
        self.page = 1
        self.y = 0.0
        self.headings = []          # (уровень, текст, страница)
        self.numpages_runs = []
        self.counts = {'figs': 0, 'tables': 0, 'sources': 0}

    # ---------------------------------------------------------------- оценка страниц
    def new_page(self):
        self.page += 1
        self.y = 0.0

    def advance_lines(self, n, line_h=LINE_H):
        for _ in range(n):
            if self.y + line_h > PAGE_H:
                self.new_page()
            self.y += line_h

    def advance_block(self, h):
        if self.y + h > PAGE_H:
            self.new_page()
        self.y += h

    # ---------------------------------------------------------------- абзацы
    def para(self, text, align=None, first_line=None, line=None, before=None, after=None,
             size=None, bold=False, keep_next=False, page_break=False, style=None, estimate=True,
             line_rule='exact'):
        p = self.doc.add_paragraph()
        if style:
            ppr_set(p, 'pStyle', val=style)
        if keep_next:
            ppr_set(p, 'keepNext')
        if page_break:
            ppr_set(p, 'pageBreakBefore')
        if line or before is not None or after is not None:
            attrs = {}
            if line:
                attrs.update(line=str(line), lineRule=line_rule)
            if before is not None:
                attrs['before'] = str(before)
            if after is not None:
                attrs['after'] = str(after)
            ppr_set(p, 'spacing', **attrs)
        if first_line is not None:
            ppr_set(p, 'ind', firstLine=str(first_line))
        if align:
            p.alignment = {'center': WD_ALIGN_PARAGRAPH.CENTER, 'left': WD_ALIGN_PARAGRAPH.LEFT,
                           'right': WD_ALIGN_PARAGRAPH.RIGHT, 'both': WD_ALIGN_PARAGRAPH.JUSTIFY}[align]
        parts = text.split('{pages}')
        for i, part in enumerate(parts):
            if i:
                self.numpages_runs.append(add_field(p, 'NUMPAGES', '0', size=size))
            add_runs(p, part, size=size, bold=bold)
        if estimate:
            self.advance_lines(max(1, math.ceil(len(text) / CHARS_PER_LINE)))
        return p

    def heading(self, level, text):
        m = re.match(r'ГЛАВА (\d+)', text)
        if m:
            self.chapter = int(m.group(1))
            self.fig_n = 0
            self.tab_n = 0
        if level == 1:
            self.new_page()
        style = {1: '1', 2: '21', 3: '31'}[level]
        p = self.para(text, style=style, estimate=False)
        if text.startswith('ПРИЛОЖЕНИЕ'):
            p.alignment = WD_ALIGN_PARAGRAPH.RIGHT
        self.headings.append((level, text, self.page))
        self.advance_block(34 if level == 1 else 32)
        return p

    # ---------------------------------------------------------------- рисунки
    def figure(self, fig_id, caption, extra=None):
        path = os.path.join(FIG, fig_id + '.png')
        if not os.path.exists(path):
            raise FileNotFoundError(path)
        w, h = self.manifest.get(fig_id, [PAGE_W, 300.0])
        # вписать рисунок в текстовое поле листа (подпись и отбивки остаются на той же странице)
        k = min(1.0, PAGE_W / w, (PAGE_H - 54.0) / h)
        w, h = w * k, h * k
        extra_h = 0.0
        if extra:
            extra_h = max(1, math.ceil(len(extra) / 78)) * 14.4 + 10
        total = h + 14 + 30 + extra_h
        if self.y + total > PAGE_H:
            self.new_page()
        self.fig_n += 1
        number = '%d.%d' % (self.chapter, self.fig_n)
        p = self.doc.add_paragraph()
        ppr_set(p, 'keepNext')
        ppr_set(p, 'spacing', before='200', after='80', line='240', lineRule='auto')
        ppr_set(p, 'ind', firstLine='0')
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        run = p.add_run()
        run.add_picture(path, width=Emu(int(round(w * 12700))))
        self.para('Рисунок %s – %s' % (number, caption), align='center', first_line=0, line=240,
                  before=120, after=200, estimate=False, line_rule='auto')
        if extra:
            self.para(extra, align='left', first_line=0, line=240, before=0, after=200, size=12,
                      estimate=False, line_rule='auto')
        self.y += total
        return number

    def shot(self, shot_id):
        shot = SHOT_BY_ID[shot_id]
        items = '; '.join(shot[5])
        extra = 'На кадре должны быть видны: %s.' % (items[0][:1].upper() + items[1:])
        return self.figure('shot-%s' % shot_id, shot[4], extra)

    # ---------------------------------------------------------------- таблицы
    def table(self, cols, aligns, caption, rows):
        self.tab_n += 1
        number = '%d.%d' % (self.chapter, self.tab_n)
        self.para('Таблица %s – %s' % (number, caption), align='left', first_line=0, line=400,
                  before=120, after=60, keep_next=True, estimate=False)
        n = len(cols)
        size = 12 if n <= 5 else (11 if n == 6 else 10)
        widths = [int(round(TEXT_W_TWIPS * float(c.strip('%')) / 100.0)) for c in cols]
        widths[-1] += TEXT_W_TWIPS - sum(widths)
        aligns = [{'l': 'left', 'c': 'center', 'r': 'right'}.get(x, 'left')
                  for x in (aligns + ['l'] * n)[:n]]
        tbl = self.doc.add_table(rows=len(rows), cols=n)
        tblPr = tbl._tbl.tblPr
        for ch in list(tblPr):
            tblPr.remove(ch)
        for tag, attrs in (('tblW', {'w': '0', 'type': 'auto'}), ('jc', {'val': 'center'})):
            el = OxmlElement('w:' + tag)
            for k, v in attrs.items():
                el.set(qn('w:' + k), v)
            tblPr.append(el)
        borders = OxmlElement('w:tblBorders')
        for edge in ('top', 'left', 'bottom', 'right', 'insideH', 'insideV'):
            el = OxmlElement('w:' + edge)
            el.set(qn('w:val'), 'single')
            el.set(qn('w:sz'), '6')
            el.set(qn('w:space'), '0')
            el.set(qn('w:color'), '000000')
            borders.append(el)
        tblPr.append(borders)
        layout = OxmlElement('w:tblLayout')
        layout.set(qn('w:type'), 'fixed')
        tblPr.append(layout)
        look = OxmlElement('w:tblLook')
        for k, v in (('val', '04A0'), ('firstRow', '1'), ('lastRow', '0'), ('firstColumn', '1'),
                     ('lastColumn', '0'), ('noHBand', '0'), ('noVBand', '1')):
            look.set(qn('w:' + k), v)
        tblPr.append(look)
        grid = tbl._tbl.find(qn('w:tblGrid'))
        for gc, w in zip(grid.findall(qn('w:gridCol')), widths):
            gc.set(qn('w:w'), str(w))
        char_w = size * 0.49
        for ri, row in enumerate(rows):
            tr = tbl.rows[ri]._tr
            trPr = tr.get_or_add_trPr()
            for tag in (['cantSplit', 'tblHeader'] if ri == 0 else ['cantSplit']):
                trPr.append(OxmlElement('w:' + tag))
            row_h = 0.0
            for ci, cell in enumerate(tbl.rows[ri].cells):
                cell.width = Twips(widths[ci])
                text = row[ci] if ci < len(row) else ''
                p = cell.paragraphs[0]
                ppr_set(p, 'spacing', before='40', after='40', line='240', lineRule='auto')
                ppr_set(p, 'ind', firstLine='0')
                p.alignment = {'left': WD_ALIGN_PARAGRAPH.LEFT,
                               'center': WD_ALIGN_PARAGRAPH.CENTER,
                               'right': WD_ALIGN_PARAGRAPH.RIGHT}[aligns[ci]]
                add_runs(p, text, size=size, bold=(ri == 0))
                cpl = max(4, (widths[ci] / 20.0 - 8) / char_w)
                lines = max(1, math.ceil(len(text) / cpl))
                row_h = max(row_h, lines * (size * 1.2) + 4)
            if self.y + row_h > PAGE_H:
                self.new_page()
                if ri > 0:
                    self.y += (size * 1.2 + 4)
            self.y += row_h
        return number

    # ---------------------------------------------------------------- листинг
    def code(self, lines):
        chunk = []
        for raw in lines:
            if raw.startswith('== '):
                self.flush_code(chunk)
                chunk = []
                self.para(raw[3:], align='left', first_line=0, line=240, before=120, after=60,
                          keep_next=True, estimate=False, line_rule='auto')
                self.y += 26
                continue
            for ln in wrap_code(raw):
                chunk.append(ln)
                if len(chunk) >= 24:
                    self.flush_code(chunk)
                    chunk = []
        self.flush_code(chunk)

    def flush_code(self, chunk):
        if not chunk:
            return
        p = self.doc.add_paragraph()
        ppr_set(p, 'spacing', line='240', lineRule='auto')
        ppr_set(p, 'ind', firstLine='0')
        p.alignment = WD_ALIGN_PARAGRAPH.LEFT
        for i, ln in enumerate(chunk):
            if i:
                r = p.add_run()
                r._element.append(OxmlElement('w:br'))
            r = p.add_run(ln)
            set_run_font(r, name='Courier New', size=9)
            self.advance_lines(1, CODE_LINE_H)

    # ---------------------------------------------------------------- источники
    def sources(self, items):
        self.counts['sources'] = len(items)
        for text in items:
            p = self.doc.add_paragraph()
            numPr = ppr_set(p, 'numPr')
            ilvl = OxmlElement('w:ilvl')
            ilvl.set(qn('w:val'), '0')
            numId = OxmlElement('w:numId')
            numId.set(qn('w:val'), '10')
            numPr.append(ilvl)
            numPr.append(numId)
            ppr_set(p, 'spacing', line='400', lineRule='exact')
            ppr_set(p, 'ind', left='0', firstLine='709')
            add_runs(p, text)
            self.advance_lines(max(1, math.ceil(len(text) / 60)))

    # ---------------------------------------------------------------- оглавление
    def toc_paragraphs(self, entries):
        """Создать абзацы оглавления (поле TOC с кэшированными записями)."""
        out = []
        for i, (level, text, page) in enumerate(entries):
            p = self.doc.add_paragraph()
            ppr_set(p, 'pStyle', val={1: '14', 2: '2c', 3: '38'}[level])
            if level > 1:
                tabs = ppr_set(p, 'tabs')
                tab = OxmlElement('w:tab')
                tab.set(qn('w:val'), 'right')
                tab.set(qn('w:leader'), 'dot')
                tab.set(qn('w:pos'), str(TEXT_W_TWIPS))
                tabs.append(tab)
            if i == 0:
                r = p.add_run()
                fc = OxmlElement('w:fldChar')
                fc.set(qn('w:fldCharType'), 'begin')
                r._element.append(fc)
                r = p.add_run()
                it = OxmlElement('w:instrText')
                it.set(qn('xml:space'), 'preserve')
                it.text = ' TOC \\o "1-3" \\h \\z \\u '
                r._element.append(it)
                r = p.add_run()
                fc = OxmlElement('w:fldChar')
                fc.set(qn('w:fldCharType'), 'separate')
                r._element.append(fc)
            p.add_run(text)
            r = p.add_run()
            r._element.append(OxmlElement('w:tab'))
            p.add_run(str(page))
            if i == len(entries) - 1:
                r = p.add_run()
                fc = OxmlElement('w:fldChar')
                fc.set(qn('w:fldCharType'), 'end')
                r._element.append(fc)
            out.append(p)
        return out


def wrap_code(line, width=CODE_WIDTH):
    """Перенос длинных строк листинга с отступом продолжения."""
    if len(line) <= width:
        return [line]
    indent = len(line) - len(line.lstrip(' '))
    cont = ' ' * (indent + 4)
    out = []
    rest = line
    first = True
    while len(rest) > width:
        limit = width if first else width
        cut = rest.rfind(' ', 0, limit + 1)
        if cut <= (indent if first else indent + 4) + 4:
            cut = limit
        out.append(rest[:cut].rstrip())
        rest = cont + rest[cut:].lstrip()
        first = False
    out.append(rest)
    return out


# ----------------------------------------------------------------------------- разбор текста
def load_lines(path):
    with open(path, encoding='utf-8') as f:
        return [ln.rstrip('\n') for ln in f]


def resolve(rel):
    """Путь включаемого файла: от корня coursework или из text/gen."""
    for base in (ROOT, os.path.join(TEXT, 'gen')):
        p = os.path.join(base, rel)
        if os.path.exists(p):
            return p
    raise FileNotFoundError(rel)


def expand(lines):
    """Развернуть директивы [include ...] вне блоков кода."""
    out = []
    in_code = False
    for ln in lines:
        s = ln.strip()
        if s == '[code]':
            in_code = True
        elif s == '[/code]':
            in_code = False
        m = re.match(r'\[include (.+)\]$', s)
        if m and not in_code:
            out.extend(expand(load_lines(resolve(m.group(1)))))
        else:
            out.append(ln)
    return out


def parse_table(lines, i):
    m = re.match(r'\[table cols=([\d.,%\s]+?)(?:\s+align=([lcr,]+))?\]\s*(.*)$', lines[i].strip())
    cols = [c for c in re.split(r'[,\s]+', m.group(1)) if c]
    aligns = (m.group(2) or 'l' * len(cols)).split(',')
    caption = m.group(3).strip()
    rows = []
    i += 1
    while i < len(lines) and lines[i].strip() != '[/table]':
        s = lines[i].strip()
        if s.startswith('|'):
            cells = [c.strip() for c in s.strip('|').split('|')]
            rows.append(cells)
        i += 1
    return cols, aligns, caption, rows, i + 1


def prescan():
    """Предварительный подсчёт рисунков, таблиц, источников и заголовков."""
    counts = {'figs': 0, 'tables': 0, 'sources': 0}
    headings = []
    for name in CONTENT_FILES:
        lines = expand(load_lines(os.path.join(TEXT, name)))
        in_src = False
        for ln in lines:
            s = ln.strip()
            if s.startswith('# '):
                headings.append((1, s[2:].strip()))
            elif s.startswith('## '):
                headings.append((2, s[3:].strip()))
            elif s.startswith('### '):
                headings.append((3, s[4:].strip()))
            elif s.startswith('[fig '):
                counts['figs'] += 1
            elif s.startswith('[shots '):
                counts['figs'] += len(s[7:-1].split(','))
            elif s.startswith('[table '):
                counts['tables'] += 1
            elif s == '[sources]':
                in_src = True
            elif s == '[/sources]':
                in_src = False
            elif in_src and s:
                counts['sources'] += 1
    return counts, headings


def build(title_topic=None):
    if not os.path.exists(SAMPLE):
        sys.exit('Не найден образец: %s\nВыполните: bash coursework/tools/setup.sh' % SAMPLE)
    counts, headings = prescan()
    doc = Document(SAMPLE)
    b = Builder(doc)
    b.counts.update(counts)
    els = list(b.body)

    # 1) титульный лист (элементы 0–29) остаётся без изменений
    front = [copy.deepcopy(el) for el in els[30:52]]
    sect_end = copy.deepcopy(els[63])
    if title_topic:
        # тема на титульном листе меняется только по явному запросу
        for r in els[19].findall(qn('w:r')):
            for t in r.findall(qn('w:t')):
                if t.text and t.text.startswith('На тему'):
                    t.text = 'На тему «%s»' % title_topic
    for el in els[30:-1]:
        b.body.remove(el)

    # 2) лист задания: тема, исходные данные и графический материал — под BankServiceHub
    topic = 'Сетевая программная система управления онлайн-сервисами банка'
    set_para_tokens(front[8], ['Тема проекта: «%s»' % topic, 'TAB', 'TAB', 'TAB', 'TAB'])
    set_para_tokens(front[10], [
        'Исходные данные к проекту (работе) общие положения о дистанционном банковском '
        'обслуживании физических лиц, анализ существующих систем интернет-банкинга и '
        'мобильного банкинга, требования к базе данных и пользовательским интерфейсам',
        'TAB', 'BR',
        'Перечень подлежащих обработке вопросов: анализ предметной области, обзор аналогов, '
        'проектирование архитектуры и базы данных, разработка и отладка программного кода, '
        'тестирование, разработка руководства пользователя',
        'TAB', 'TAB', 'TAB', 'TAB', 'TAB', 'TAB'])
    set_para_tokens(front[11], [
        'Перечень графического материала (с указанием обязательных чертежей и др.) '
        'структурная схема бизнес-процесса, диаграммы вариантов использования, деятельности, '
        'классов, последовательности и состояний, ER-диаграмма базы данных, логическая и '
        'физическая схемы базы данных, диаграмма развёртывания, схема навигации, блок-схемы '
        'алгоритмов, снимки экранов пользовательских интерфейсов', 'TAB'])
    for el in front:
        b.sect.addprevious(el)

    # 3) реферат
    b.page = 3
    b.y = 0.0
    for ln in expand(load_lines(os.path.join(TEXT, '00_front.txt'))):
        s = ln.strip()
        if not s:
            continue
        if s.startswith('[center] '):
            b.para(s[8:].strip(), align='center', first_line=0, line=240, before=0, after=180,
                   size=16, bold=True, page_break=True, estimate=False, line_rule='auto')
            b.y += 40
        else:
            b.para(s.replace('{figs}', str(counts['figs'])).replace('{tables}', str(counts['tables']))
                   .replace('{sources}', str(counts['sources'])), line=400)
    for tok in ('{figs}', '{tables}', '{sources}'):
        pass

    # 4) содержание: заголовок и поле TOC (записи с оценкой страниц)
    p = b.para('СОДЕРЖАНИЕ', style='1', estimate=False)
    b.new_page()
    b.y = 34
    toc_anchor = p._p
    toc_page = b.page
    for lv, _ in headings:
        b.advance_block(28 if lv == 1 else 22)
    toc_pages = b.page - toc_page + 1

    # 5) основной текст
    for name in CONTENT_FILES:
        lines = expand(load_lines(os.path.join(TEXT, name)))
        i = 0
        code_lines = None
        src_lines = None
        while i < len(lines):
            raw = lines[i]
            s = raw.strip()
            if code_lines is not None:
                if s == '[/code]':
                    b.code(code_lines)
                    code_lines = None
                elif s.startswith('[include '):
                    code_lines.extend(load_lines(resolve(s[9:-1])))
                else:
                    code_lines.append(raw)
                i += 1
                continue
            if src_lines is not None:
                if s == '[/sources]':
                    b.sources(src_lines)
                    src_lines = None
                elif s:
                    src_lines.append(s)
                i += 1
                continue
            if not s:
                i += 1
                continue
            if s == '[code]':
                code_lines = []
            elif s == '[sources]':
                src_lines = []
            elif s == '[pagebreak]':
                b.new_page()
            elif s.startswith('# '):
                b.heading(1, s[2:].strip())
            elif s.startswith('## '):
                b.heading(2, s[3:].strip())
            elif s.startswith('### '):
                b.heading(3, s[4:].strip())
            elif s.startswith('[fig '):
                m = re.match(r'\[fig id=([^\]]+)\]\s*(.*)$', s)
                b.figure(m.group(1), m.group(2))
            elif s.startswith('[shots '):
                for sid in s[7:-1].split(','):
                    b.shot(sid.strip())
            elif s.startswith('[table '):
                cols, aligns, caption, rows, i = parse_table(lines, i)
                b.table(cols, aligns, caption, rows)
                continue
            else:
                b.para(s, line=400)
            i += 1

    # 6) оглавление: вставить записи после заголовка «СОДЕРЖАНИЕ»
    entries = list(b.headings)
    toc_paras = b.toc_paragraphs(entries)
    anchor = toc_anchor
    for tp in toc_paras:
        anchor.addnext(tp._p)
        anchor = tp._p
    # конец вводной части: раздел без колонтитула с номерами страниц
    anchor.addnext(sect_end)
    for r in b.numpages_runs:
        r.text = str(b.page)
    settings = doc.settings.element
    if settings.find(qn('w:updateFields')) is None:
        el = OxmlElement('w:updateFields')
        el.set(qn('w:val'), 'true')
        after = None
        for tag in ('hdrShapeDefaults', 'footnotePr', 'endnotePr', 'compat', 'docVars', 'rsids',
                    'mathPr', 'themeFontLang', 'clrSchemeMapping', 'shapeDefaults',
                    'decimalSymbol', 'listSeparator'):
            after = settings.find(qn('w:' + tag))
            if after is not None:
                break
        if after is not None:
            after.addprevious(el)
        else:
            settings.append(el)

    # 8) удалить неиспользуемые изображения образца
    used = set()
    for el in b.body.iter():
        for attr in ('{http://schemas.openxmlformats.org/officeDocument/2006/relationships}embed',
                     '{http://schemas.openxmlformats.org/officeDocument/2006/relationships}id'):
            v = el.get(attr)
            if v:
                used.add(v)
    part = doc.part
    for rId, rel in list(part.rels.items()):
        if rel.reltype.endswith('/image') and rId not in used:
            part.drop_rel(rId)

    doc.save(OUT)
    print('сохранено: %s' % OUT)
    print('рисунков %d, таблиц %d, источников %d, заголовков %d'
          % (b.counts['figs'], b.counts['tables'], b.counts['sources'], len(entries)))
    print('оценка объёма: %d страниц (содержание ~%d стр.)' % (b.page, toc_pages))
    for lv, text, page in entries:
        print('  %s %3d  %s' % ('  ' * (lv - 1), page, text))


if __name__ == '__main__':
    import argparse
    ap = argparse.ArgumentParser(description='Сборка пояснительной записки BankServiceHub')
    ap.add_argument('--title-topic', help='заменить тему на титульном листе (по умолчанию не меняется)')
    args = ap.parse_args()
    build(args.title_topic)
