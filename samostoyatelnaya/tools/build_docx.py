# -*- coding: utf-8 -*-
"""Сборка итогового docx из текстовых файлов, картинок, таблиц и листингов.

Эталон используется как шаблон: титульный лист, стили, колонтитулы, поле
оглавления. Директивы в text/*.txt:
  # Заголовок1 / ## Заголовок2
  [fig id=xxx] / [fig ids=a,b]  + строка подписи
  [table cols=N] Подпись ... строки ... [/table]
  [code include=путь] ... [/code]
  [sources] ... [/sources]
  строки «N. ...» — нумерованный список; прочие непустые строки — абзацы.
"""
import re, os, glob, math, sys
import docx
from docx.shared import Pt, Twips
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_TAB_ALIGNMENT, WD_TAB_LEADER
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = '/home/user/BankServiceHub/Самостоятельная_СТАРИС_бюджет_НИИ_1.docx'
OUT = os.path.join(ROOT, 'Самостоятельная_СТАРИС_НИИ.docx')

TEXT_W_TW = 9355           # ширина колонки текста (два поля 2/1 см, A4)
LINE_PT = 18.0             # интерлиньяж абзаца
CHAR_TW = 150              # средняя ширина знака 14pt Times, twips
CODE_PT = 9.0              # кегль листингов
CODE_LINE_PT = 11.5
PAGE_LINES = 40            # строк на страницу (728.5pt / ~18pt)

def iter_block_items(doc):
    from docx.document import Document as _Doc
    from docx.table import Table
    from docx.text.paragraph import Paragraph
    if isinstance(doc, _Doc):
        parent = doc.element.body
    else:
        parent = doc._tc
    for child in parent.iterchildren():
        if child.tag == qn('w:p'):
            yield Paragraph(child, doc)
        elif child.tag == qn('w:tbl'):
            yield Table(child, doc)

def parse_text(path):
    """Разбор файла в блоки."""
    blocks = []
    with open(path, encoding='utf-8') as f:
        lines = [l.rstrip('\n') for l in f]
    i = 0
    while i < len(lines):
        line = lines[i]
        if not line.strip():
            i += 1; continue
        if line.startswith('## '):
            blocks.append(('h2', line[3:].strip())); i += 1; continue
        if line.startswith('# '):
            blocks.append(('h1', line[2:].strip())); i += 1; continue
        m = re.match(r'\[fig ids?=([^\]]+)\]\s*$', line)
        if m:
            ids = [s.strip() for s in m.group(1).split(',')]
            cap = lines[i + 1].strip() if i + 1 < len(lines) else ''
            blocks.append(('fig', ids, cap)); i += 2; continue
        m = re.match(r'\[table cols=(\d+)\]\s*(.*)$', line)
        if m:
            cols = int(m.group(1))
            cap = m.group(2).strip()
            j = i + 1
            rows = []
            while j < len(lines) and not lines[j].startswith('[/table]'):
                if lines[j].strip():
                    rows.append([c.strip() for c in lines[j].split('|')])
                j += 1
            blocks.append(('table', cols, cap, rows)); i = j + 1; continue
        if line.startswith('[code'):
            m2 = re.match(r'\[code include=([^\]]+)\]', line)
            if m2:
                body = open(os.path.join(ROOT, m2.group(1)), encoding='utf-8').read().split('\n')
            else:
                body = []
                j = i + 1
                while j < len(lines) and not lines[j].startswith('[/code]'):
                    body.append(lines[j]); j += 1
                i = j
            blocks.append(('code', body)); i += 1; continue
        if line.startswith('[sources]'):
            j = i + 1
            items = []
            while j < len(lines) and not lines[j].startswith('[/sources]'):
                if lines[j].strip():
                    items.append(lines[j].strip())
                j += 1
            blocks.append(('sources', items)); i = j + 1; continue
        if re.match(r'^\d+\.\s', line):
            blocks.append(('li', line)); i += 1; continue
        blocks.append(('p', line)); i += 1
    return blocks

def est_lines(block):
    kind = block[0]
    if kind == 'h1': return 4          # заголовок + воздух перед ним
    if kind == 'h2': return 3
    if kind == 'p' or kind == 'li':
        return max(1, math.ceil(len(block[1]) * CHAR_TW / TEXT_W_TW))
    if kind == 'fig':
        n = len(block[1])
        total = 0
        for fid in n * [None]:
            pass
        return None  # считается отдельно с изображениями
    if kind == 'table':
        return len(block[3]) + 3
    if kind == 'code':
        return int(len(block[1]) * CODE_LINE_PT / LINE_PT) + 1
    if kind == 'sources':
        return sum(max(1, math.ceil(len(s) * CHAR_TW / TEXT_W_TW)) for s in block[1])
    return 0

def fig_height_tw(fid):
    p = os.path.join(ROOT, 'figures', fid + '.png')
    with Image.open(p) as im:
        w, h = im.size
    return int(TEXT_W_TW * h / w)

def prescan(all_blocks):
    """Оценка страниц: 1 — титул, 2 — оглавление, дальше главы с новой страницы."""
    pages = [3] * len(all_blocks)
    n_entries = sum(1 for b in all_blocks if b[0] in ('h1', 'h2'))
    cur = 2          # титул = 1, оглавление = 2; первая глава начнётся с 3
    used = 0
    for idx, b in enumerate(all_blocks):
        if b[0] == 'h1':
            cur += 1; used = 0
        if b[0] == 'fig':
            if len(b[1]) > 1:
                w_each = (TEXT_W_TW - 200) // 2
                hmax = 0
                for fid in b[1]:
                    with Image.open(os.path.join(ROOT, 'figures', fid + '.png')) as im:
                        w, h = im.size
                    hmax = max(hmax, int(w_each * h / w))
                lines = 2 + hmax / 360.0 + len(b[2]) * CHAR_TW / TEXT_W_TW + 2
            else:
                lines = 2 + fig_height_tw(b[1][0]) / 360.0 + len(b[2]) * CHAR_TW / TEXT_W_TW + 2
        else:
            lines = est_lines(b)
        if used + lines > PAGE_LINES and b[0] not in ('h1', 'h2'):
            cur += 1; used = 0
        pages[idx] = cur
        used += lines
    return pages

def add_runs(p, text):
    return p.add_run(text)

def build():
    doc = docx.Document(SRC)
    body = doc.element.body

    # --- титульный лист: оставляем до и включая «ОГЛАВЛЕНИЕ» ---
    paras = doc.paragraphs
    toc_idx = None
    for i, p in enumerate(paras):
        if p.text.strip() == 'ОГЛАВЛЕНИЕ':
            toc_idx = i; break
    assert toc_idx is not None, 'ОГЛАВЛЕНИЕ не найдено'
    # замена темы на нашем листе
    topic_old = 'на тему: «Сетевая программная система управления»'
    topic_old2 = 'инвестициями и ценными бумагами банка»'
    topic_new2 = 'онлайн-сервисами банка»'
    for p in paras[:toc_idx]:
        if topic_old in p.text:
            for r in p.runs[1:]:
                r._element.getparent().remove(r._element)
            p.runs[0].text = topic_old
        elif topic_old2 in p.text:
            for r in p.runs[1:]:
                r._element.getparent().remove(r._element)
            p.runs[0].text = topic_new2
    # удалить всё после «ОГЛАВЛЕНИЕ» (титул и сам заголовок сохраняем)
    seen_toc = False
    removed = 0
    for el in list(body):
        if not seen_toc:
            if el.tag == qn('w:p'):
                from docx.text.paragraph import Paragraph
                if Paragraph(el, doc).text.strip() == 'ОГЛАВЛЕНИЕ':
                    seen_toc = True
            continue
        if el.tag == qn('w:sectPr'):
            continue  # настройки страницы и колонтитул сохраняем
        body.remove(el); removed += 1
    assert seen_toc, 'ОГЛАВЛЕНИЕ не найдено'
    print('удалено элементов после оглавления:', removed)

    # --- контент ---
    files = sorted(glob.glob(os.path.join(ROOT, 'text', '*.txt')))
    all_blocks = []
    for f in files:
        all_blocks.extend(parse_text(f))
    pages = prescan(all_blocks)

    # --- TOC: поле + кэш ---
    p = doc.add_paragraph()
    r = p.add_run()
    fld = OxmlElement('w:fldChar'); fld.set(qn('w:fldCharType'), 'begin')
    r._r.append(fld)
    r = p.add_run()
    it = OxmlElement('w:instrText'); it.set(qn('xml:space'), 'preserve')
    it.text = ' TOC \\o "1-2" \\h \\z \\u '
    r._r.append(it)
    r = p.add_run()
    fld = OxmlElement('w:fldChar'); fld.set(qn('w:fldCharType'), 'separate')
    r._r.append(fld)

    entries = [(b[1], 1 if b[0] == 'h1' else 2, pages[i])
               for i, b in enumerate(all_blocks) if b[0] in ('h1', 'h2')]
    toc_paras = []
    for text, lvl, pg in entries:
        tp = doc.add_paragraph(style='toc %d' % lvl)
        tp.paragraph_format.tab_stops.add_tab_stop(
            Twips(TEXT_W_TW), WD_TAB_ALIGNMENT.RIGHT, WD_TAB_LEADER.DOTS)
        tp.add_run(text + '\t' + str(pg))
        toc_paras.append(tp)
    last = toc_paras[-1]
    r = last.add_run()
    fld = OxmlElement('w:fldChar'); fld.set(qn('w:fldCharType'), 'end')
    r._r.append(fld)

    # --- содержимое ---
    for b in all_blocks:
        kind = b[0]
        if kind == 'h1':
            p = doc.add_paragraph(style='Heading 1')
            p.paragraph_format.page_break_before = True
            add_runs(p, b[1])
        elif kind == 'h2':
            p = doc.add_paragraph(style='Heading 2'); add_runs(p, b[1])
        elif kind == 'p':
            p = doc.add_paragraph()
            p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
            add_runs(p, b[1])
        elif kind == 'li':
            p = doc.add_paragraph(style='List Paragraph')
            p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
            add_runs(p, b[1])
        elif kind == 'fig':
            p = doc.add_paragraph(); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            if len(b[1]) > 1:
                w_each = Twips((TEXT_W_TW - 200) // 2)
                for n, fid in enumerate(b[1]):
                    run = p.add_run()
                    run.add_picture(os.path.join(ROOT, 'figures', fid + '.png'),
                                    width=w_each)
                    if n < len(b[1]) - 1:
                        p.add_run(' ')
            else:
                run = p.add_run()
                run.add_picture(os.path.join(ROOT, 'figures', b[1][0] + '.png'),
                                width=Twips(TEXT_W_TW))
            p = doc.add_paragraph(); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            add_runs(p, b[2])
        elif kind == 'table':
            p = doc.add_paragraph(); add_runs(p, b[2])
            cols = b[1]
            rows = b[3]
            t = doc.add_table(rows=len(rows), cols=cols)
            t.style = 'Table Grid'
            t.alignment = 1
            for ri, row in enumerate(rows):
                for ci in range(cols):
                    cell = t.cell(ri, ci)
                    cell.text = ''
                    cp = cell.paragraphs[0]
                    if ci < len(row):
                        add_runs(cp, row[ci])
                    if ri == 0:
                        for rr in cp.runs:
                            rr.bold = True
            doc.add_paragraph()
        elif kind == 'code':
            for line in b[1]:
                p = doc.add_paragraph()
                pf = p.paragraph_format
                pf.space_before = Pt(0); pf.space_after = Pt(0)
                pf.line_spacing = Pt(CODE_LINE_PT)
                run = p.add_run(line if line.strip() else ' ')
                run.font.name = 'Courier New'
                run.font.size = Pt(CODE_PT)
            doc.add_paragraph()
        elif kind == 'sources':
            for n, s in enumerate(b[1], 1):
                p = doc.add_paragraph()
                p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
                add_runs(p, '%d. %s' % (n, s))

    # --- поле обновления страниц при открытии ---
    settings = doc.settings.element
    uf = settings.find(qn('w:updateFields'))
    if uf is None:
        uf = OxmlElement('w:updateFields')
        settings.append(uf)
    uf.set(qn('w:val'), 'true')

    doc.save(OUT)
    print('сохранён:', OUT)

if __name__ == '__main__':
    build()
