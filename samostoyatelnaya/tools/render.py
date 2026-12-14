#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Рендер файлов Draw.io (mxGraph XML) в PNG средствами Pillow.

Поддерживается подмножество стилей, используемое в диаграммах проекта:
прямоугольники, скруглённые, эллипсы, ромбы, акторы, финальные/начальные
состояния, классы (вложенные compartments), дорожки, фрагменты, рёбра
(orthogonal/none, маркеры block/open/none, dashed), подписи с HTML-разметкой.

Запуск:  python3 render.py file.drawio [outfile.png] [--scale 2]
"""
import html as htmlmod
import math
import os
import re
import sys
import xml.etree.ElementTree as ET

from PIL import Image, ImageDraw, ImageFont

FONT_DIR = '/usr/share/fonts/truetype/dejavu/'
SCALE_DEFAULT = 2
MARGIN = 28  # поле вокруг диаграммы, единицы draw.io

_font_cache = {}


def font(bold, px):
    key = (bold, px)
    if key not in _font_cache:
        name = 'DejaVuSans-Bold.ttf' if bold else 'DejaVuSans.ttf'
        _font_cache[key] = ImageFont.truetype(FONT_DIR + name, px)
    return _font_cache[key]


def parse_style(s):
    d = {}
    for part in (s or '').split(';'):
        if not part:
            continue
        k, _, v = part.partition('=')
        d[k.strip()] = v if v else '1'
    return d


def hx(color, default=(0, 0, 0)):
    if not color or color == 'none':
        return None
    color = color.lstrip('#')
    if len(color) == 6:
        return tuple(int(color[i:i + 2], 16) for i in (0, 2, 4))
    return default


# ------------------------------------------------------------------ разбор XML
def load(path):
    tree = ET.parse(path)
    model = tree.getroot().find('.//mxGraphModel')
    cells = []
    by_id = {}
    for mc in model.find('root'):
        cid = mc.get('id')
        if cid in ('0', '1'):
            continue
        geom = mc.find('mxGeometry')
        g = dict(x=0.0, y=0.0, w=0.0, h=0.0, points=[], start=None, end=None)
        if geom is not None:
            g['x'] = float(geom.get('x', 0))
            g['y'] = float(geom.get('y', 0))
            g['w'] = float(geom.get('width', 0))
            g['h'] = float(geom.get('height', 0))
            sp = geom.find("mxPoint[@as='sourcePoint']")
            tp = geom.find("mxPoint[@as='targetPoint']")
            if sp is not None:
                g['start'] = (float(sp.get('x')), float(sp.get('y')))
            if tp is not None:
                g['end'] = (float(tp.get('x')), float(tp.get('y')))
            for p in geom.findall("Array[@as='points']/mxPoint"):
                g['points'].append((float(p.get('x')), float(p.get('y'))))
        cell = dict(
            id=cid,
            value=mc.get('value') or '',
            style=parse_style(mc.get('style')),
            parent=mc.get('parent'),
            is_vertex=mc.get('vertex') == '1',
            is_edge=mc.get('edge') == '1',
            source=mc.get('source'),
            target=mc.get('target'),
            g=g,
            abs=None,
        )
        cells.append(cell)
        by_id[cid] = cell

    def absolute(c):
        if c['abs'] is not None:
            return c['abs']
        if c['parent'] in (None, '1', '0'):
            c['abs'] = (c['g']['x'], c['g']['y'])
        else:
            p = by_id.get(c['parent'])
            px, py = absolute(p) if p else (0, 0)
            c['abs'] = (px + c['g']['x'], py + c['g']['y'])
        return c['abs']

    for c in cells:
        if c['is_vertex']:
            absolute(c)
    return cells, by_id


def vertex_rect(c):
    x, y = c['abs']
    return (x, y, x + c['g']['w'], y + c['g']['h'])


# ------------------------------------------------------------------ текст
BR_RE = re.compile(r'<br\s*/?>', re.I)
TAG_RE = re.compile(r'<(/?)(b|i|strong|em)>', re.I)
SPACE_RE = re.compile(r'\S+|\s+')


def parse_runs(value):
    text = htmlmod.unescape(value or '')
    text = BR_RE.sub('\n', text)
    runs, bold, italic, pos = [], False, False, 0
    for m in TAG_RE.finditer(text):
        seg = text[pos:m.start()]
        if seg:
            runs.append((seg, bold, italic))
        tag = m.group(2).lower()
        if tag in ('b', 'strong'):
            bold = not m.group(1)
        else:
            italic = not m.group(1)
        pos = m.end()
    seg = text[pos:]
    if seg:
        runs.append((seg, bold, italic))
    # перевод строки внутри прогонов
    out = []
    for t, b, i in runs:
        parts = t.split('\n')
        for j, p in enumerate(parts):
            if j:
                out.append(('\n', b, i))
            if p:
                out.append((p, b, i))
    return out


def wrap_runs(runs, maxw, px):
    """Возвращает список строк; строка — список (текест, bold)."""
    lines = [[]]
    cur_w = 0.0
    for text, bold, _it in runs:
        f = font(bold, px)
        for tok in SPACE_RE.findall(text):
            if tok == '\n':
                lines.append([])
                cur_w = 0.0
                continue
            if tok.isspace():
                if lines[-1]:
                    w = f.getlength(' ')
                    lines[-1].append((' ', bold))
                    cur_w += w
                continue
            w = f.getlength(tok)
            if cur_w + w > maxw and lines[-1]:
                lines.append([])
                cur_w = 0.0
                f = font(bold, px)
                w = f.getlength(tok)
            lines[-1].append((tok, bold))
            cur_w += w
    return [l for l in lines if l] or [[]]


def line_width(line, px):
    return sum(font(b, px).getlength(t) for t, b in line)


def draw_lines(d, rect, value, style, T, align=None, valign=None, pad=None):
    """rect — кортеж (x, y, w, h) в пикселях выходного изображения."""
    px = max(8, int(float(style.get('fontSize', 13)) * SCALE))
    color = hx(style.get('fontColor'), (17, 17, 17)) or (17, 17, 17)
    align = align or style.get('align', 'center')
    valign = valign or style.get('verticalAlign', 'middle')
    if pad is None:
        pad = 6 * SCALE
    sp_l = int(style.get('spacingLeft', 0)) * SCALE
    sp_r = int(style.get('spacingRight', 0)) * SCALE
    sp_t = int(style.get('spacingTop', 0)) * SCALE
    sp_b = int(style.get('spacingBottom', 0)) * SCALE
    if not value:
        return 0
    maxw = max(20, rect[2] - sp_l - sp_r - 2 * pad)
    lines = wrap_runs(parse_runs(value), maxw, px)
    lh = px * 1.28
    total_h = lh * len(lines)
    x0 = rect[0] + pad + sp_l
    avail_w = rect[2] - sp_l - sp_r - 2 * pad
    if valign == 'top':
        y = rect[1] + pad + sp_t
    elif valign == 'bottom':
        y = rect[1] + rect[3] - pad - sp_b - total_h
    else:
        y = rect[1] + (rect[3] - total_h) / 2
    for line in lines:
        lw = line_width(line, px)
        if align == 'left':
            x = x0
        elif align == 'right':
            x = rect[0] + rect[2] - pad - sp_r - lw
        else:
            x = rect[0] + sp_l + (rect[2] - sp_l - sp_r - lw) / 2
        for tok, bold in line:
            d.text((x, y), tok, font=font(bold, px), fill=color)
            x += font(bold, px).getlength(tok)
        y += lh
    return total_h


def text_height(value, style, rect_w):
    px = max(8, int(float(style.get('fontSize', 13)) * SCALE))
    if not value:
        return 0
    lines = wrap_runs(parse_runs(value), max(20, rect_w - 16 * SCALE), px)
    return int(px * 1.28 * len(lines))


# ------------------------------------------------------------------ геометрия рёбер
def anchor(rect, toward):
    x0, y0, x1, y1 = rect
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    dx, dy = toward[0] - cx, toward[1] - cy
    if dx == 0 and dy == 0:
        return (cx, y1)
    tx = (x1 - x0) / 2 / abs(dx) if dx else float('inf')
    ty = (y1 - y0) / 2 / abs(dy) if dy else float('inf')
    t = min(tx, ty)
    return (cx + dx * t, cy + dy * t)


def edge_path(cell, by_id):
    g = cell['g']
    pts = []
    src = by_id.get(cell['source']) if cell['source'] else None
    dst = by_id.get(cell['target']) if cell['target'] else None
    if g['start']:
        pts.append(g['start'])
    elif src:
        ref = g['points'][0] if g['points'] else (
            g['end'] or (
                (by_id[cell['target']]['abs'][0] + by_id[cell['target']]['g']['w'] / 2,
                 by_id[cell['target']]['abs'][1] + by_id[cell['target']]['g']['h'] / 2)
                if dst else (0, 0)))
        pts.append(anchor(vertex_rect(src), ref))
    pts.extend(g['points'])
    if g['end']:
        pts.append(g['end'])
    elif dst:
        ref = g['points'][-1] if g['points'] else (
            g['start'] or (
                (by_id[cell['source']]['abs'][0] + by_id[cell['source']]['g']['w'] / 2,
                 by_id[cell['source']]['abs'][1] + by_id[cell['source']]['g']['h'] / 2)
                if src else (0, 0)))
        pts.append(anchor(vertex_rect(dst), ref))
    # ортогональная маршрутизация, если точек мало
    style = cell['style']
    if len(pts) == 2 and style.get('edgeStyle') == 'orthogonalEdgeStyle':
        (ax, ay), (bx, by) = pts
        dx, dy = bx - ax, by - ay
        if abs(dx) >= abs(dy) and dy != 0:
            mx = ax + dx / 2
            pts = [(ax, ay), (mx, ay), (mx, by), (bx, by)]
        elif dx != 0:
            my = ay + dy / 2
            pts = [(ax, ay), (ax, my), (bx, my), (bx, by)]
    # удаление дублей
    out = []
    for p in pts:
        if not out or (abs(p[0] - out[-1][0]) > 0.5 or abs(p[1] - out[-1][1]) > 0.5):
            out.append(p)
    return out


def dash_lines(d, pts, color, width, dash=(7, 5)):
    """Пунктирный полилинья."""
    total = 0.0
    for i in range(len(pts) - 1):
        (ax, ay), (bx, by) = pts[i], pts[i + 1]
        seg = math.hypot(bx - ax, by - ay)
        if seg == 0:
            continue
        ux, uy = (bx - ax) / seg, (by - ay) / seg
        pos = 0.0
        on = True
        pat = 0
        while pos < seg:
            step = dash[pat % len(dash)]
            nxt = min(pos + step, seg)
            if on:
                d.line([(ax + ux * pos, ay + uy * pos),
                        (ax + ux * nxt, ay + uy * nxt)], fill=color, width=width)
            on = not on
            pos = nxt
            pat += 1
        total += seg
    return total


def arrow(d, tip, src, kind, color, width, end_fill):
    if kind in ('none', ''):
        return
    ang = math.atan2(tip[1] - src[1], tip[0] - src[0])
    L = max(9, width * 4.5)
    a1 = ang + math.radians(150)
    a2 = ang - math.radians(150)
    p1 = (tip[0] + L * math.cos(a1), tip[1] + L * math.sin(a1))
    p2 = (tip[0] + L * math.cos(a2), tip[1] + L * math.sin(a2))
    if kind in ('block', 'classic', 'oval'):
        fill = color if end_fill else None
        d.polygon([tip, p1, p2], fill=fill, outline=color)
    else:  # open
        d.line([p1, tip, p2], fill=color, width=width, joint='curve')


def polyline_mid(pts):
    segs = []
    total = 0.0
    for i in range(len(pts) - 1):
        (ax, ay), (bx, by) = pts[i], pts[i + 1]
        L = math.hypot(bx - ax, by - ay)
        segs.append((pts[i], pts[i + 1], L))
        total += L
    if total == 0:
        return pts[0]
    acc = 0.0
    target = total / 2
    for a, b, L in segs:
        if acc + L >= target and L > 0:
            t = (target - acc) / L
            return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
        acc += L
    return pts[-1]


# ------------------------------------------------------------------ вершины
def draw_vertex(d, c, T, Ty):
    st = c['style']
    x, y = c['g']['w'], c['g']['h']
    ax, ay = c['abs']
    rx, ry = T(ax), Ty(ay)
    rw, rh = x * SCALE, y * SCALE
    rect = (rx, ry, rw, rh)
    fill = hx(st.get('fillColor'), (255, 255, 255))
    stroke = hx(st.get('strokeColor'), (51, 51, 51))
    width = max(1, int(float(st.get('strokeWidth', 1)) * SCALE))
    dashed = st.get('dashed') == '1'
    value = c['value']

    def outline(shape_fn, box):
        if dashed:
            # рисуем пунктирный контур
            x0, y0, x1, y1 = box
            pts = [(x0, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y0)]
            dash_lines(d, pts, stroke or (51, 51, 51), width)
        else:
            shape_fn(box)

    box = [rx, ry, rx + rw, ry + rh]

    if 'shape' in st and st['shape'] == 'umlActor':
        if fill:
            pass
        draw_actor(d, rect, st, value)
        return

    if st.get('ellipse') == '1':
        if st.get('finalNode') == '1':
            d.ellipse(box, fill=fill, outline=stroke, width=width)
            cx, cy = rx + rw / 2, ry + rh / 2
            r = min(rw, rh) * 0.28
            d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(0, 0, 0))
            return
        if fill is None:
            d.ellipse(box, outline=stroke, width=width)
        else:
            d.ellipse(box, fill=fill, outline=stroke, width=width)
        draw_lines(d, rect, value, st, T)
        return

    if 'rhombus' in st:
        cx, cy = rx + rw / 2, ry + rh / 2
        poly = [(cx, ry), (rx + rw, cy), (cx, ry + rh), (rx, cy)]
        if fill:
            d.polygon(poly, fill=fill)
        d.line(poly + [poly[0]], fill=stroke, width=width, joint='curve')
        draw_lines(d, rect, value, st, T, pad=10 * SCALE)
        return

    if st.get('finalNode') == '1':
        d.ellipse(box, fill=fill, outline=stroke, width=width)
        return

    rounded = st.get('rounded') == '1'
    if fill is None and not dashed:
        if rounded:
            d.rounded_rectangle(box, radius=min(rw, rh) * 0.18, outline=stroke, width=width)
        else:
            d.rectangle(box, outline=stroke, width=width)
    elif fill is None:
        outline(lambda b: d.rectangle(b, outline=None), box)
    else:
        if dashed:
            if rounded:
                d.rounded_rectangle(box, radius=min(rw, rh) * 0.18, fill=fill, outline=None)
            else:
                d.rectangle(box, fill=fill, outline=None)
            pts = [(rx, ry), (rx + rw, ry), (rx + rw, ry + rh), (rx, ry + rh), (rx, ry)]
            dash_lines(d, pts, stroke or (51, 51, 51), width)
        else:
            if rounded:
                d.rounded_rectangle(box, radius=min(rw, rh) * 0.18, fill=fill,
                                    outline=stroke, width=width)
            else:
                d.rectangle(box, fill=fill, outline=stroke, width=width)

    if value:
        if st.get('align') == 'left' and st.get('verticalAlign') == 'top':
            draw_lines(d, rect, value, st, T)
        else:
            draw_lines(d, rect, value, st, T)


def draw_actor(d, rect, st, value):
    rx, ry, rw, rh = rect
    px = max(8, int(float(st.get('fontSize', 13)) * SCALE))
    color = hx(st.get('strokeColor'), (51, 51, 51)) or (51, 51, 51)
    txt_h = 0
    lines_h = 0
    if value:
        lines_h = text_height(value, st, rw)
        txt_h = lines_h + 6 * SCALE
    fig_h = rh - txt_h
    if fig_h < 20:
        fig_h = rh
        txt_h = 0
    cx = rx + rw / 2
    r = min(rw * 0.22, fig_h * 0.16)
    lw = max(2, int(1.6 * SCALE))
    head_c = (cx, ry + r + 4 * SCALE)
    d.ellipse([head_c[0] - r, head_c[1] - r, head_c[0] + r, head_c[1] + r],
              outline=color, width=lw)
    body_top = head_c[1] + r
    body_bot = ry + fig_h * 0.78
    d.line([(cx, body_top), (cx, body_bot)], fill=color, width=lw)
    arm_y = body_top + (body_bot - body_top) * 0.35
    d.line([(cx - rw * 0.3, arm_y), (cx + rw * 0.3, arm_y)], fill=color, width=lw)
    d.line([(cx, body_bot), (cx - rw * 0.28, ry + fig_h)],
           fill=color, width=lw, joint='curve')
    d.line([(cx, body_bot), (cx + rw * 0.28, ry + fig_h)],
           fill=color, width=lw, joint='curve')
    if value:
        box = (rx, ry + fig_h, rw, txt_h)
        draw_lines(d, box, value, st, T=None, valign='middle')


# ------------------------------------------------------------------ сборка
def render(in_path, out_path, scale=SCALE_DEFAULT):
    global SCALE
    SCALE = scale
    cells, by_id = load(in_path)

    xs, ys, xe, ye = [], [], [], []
    for c in cells:
        if c['is_vertex']:
            x0, y0 = c['abs']
            xs.append(x0); ys.append(y0)
            xe.append(x0 + c['g']['w']); ye.append(y0 + c['g']['h'])
        elif c['is_edge']:
            for p in (c['g']['points'] + [c['g']['start'], c['g']['end']]):
                if p:
                    xs.append(p[0]); ys.append(p[1])
    if not xs:
        xs, ys, xe, ye = [0], [0], [400], [300]
    minx, miny = min(xs) - MARGIN, min(ys) - MARGIN
    maxx = max(max(xe), max(xs)) + MARGIN
    maxy = max(max(ye), max(ys)) + MARGIN

    W = int((maxx - minx) * SCALE)
    H = int((maxy - miny) * SCALE)
    img = Image.new('RGB', (W, H), 'white')
    d = ImageDraw.Draw(img)

    def T(v):
        return (v - minx) * SCALE

    def Ty(v):
        return (v - miny) * SCALE

    # вершины (порядок документа), затем рёбра
    for c in cells:
        if c['is_vertex']:
            draw_vertex(d, c, T, Ty)

    for c in cells:
        if not c['is_edge']:
            continue
        st = c['style']
        pts = edge_path(c, by_id)
        if len(pts) < 2:
            continue
        pts = [(T(px_), Ty(py_)) for px_, py_ in pts]
        color = hx(st.get('strokeColor'), (51, 51, 51)) or (51, 51, 51)
        width = max(1, int(float(st.get('strokeWidth', 1)) * SCALE))
        if st.get('dashed') == '1':
            dash_lines(d, pts, color, width)
        else:
            d.line(pts, fill=color, width=width, joint='curve')
        # маркеры
        start_arrow = st.get('startArrow', 'none')
        end_arrow = st.get('endArrow', 'none')
        end_fill = st.get('endFill') == '1'
        if start_arrow not in ('none', ''):
            arrow(d, pts[0], pts[1], start_arrow, color, width, False)
        if end_arrow not in ('none', ''):
            arrow(d, pts[-1], pts[-2], end_arrow, color, width, end_fill)
        # подпись
        value = c['value']
        if value:
            mid = polyline_mid(pts)
            # ориентация сегмента в точке середины
            horiz = True
            acc = 0.0
            target = sum(math.hypot(pts[i + 1][0] - pts[i][0],
                                    pts[i + 1][1] - pts[i][1])
                         for i in range(len(pts) - 1)) / 2
            for i in range(len(pts) - 1):
                seg = math.hypot(pts[i + 1][0] - pts[i][0],
                                 pts[i + 1][1] - pts[i][1])
                if acc + seg >= target and seg > 0:
                    horiz = abs(pts[i + 1][0] - pts[i][0]) >= abs(pts[i + 1][1] - pts[i][1])
                    break
                acc += seg
            px_ = max(8, int(float(st.get('fontSize', 12)) * SCALE))
            lines = wrap_runs(parse_runs(value), 300 * SCALE, px_)
            lw = max(line_width(l, px_) for l in lines)
            lh = px_ * 1.28
            bw, bh = lw + 8 * SCALE, lh * len(lines) + 4 * SCALE
            if horiz:
                bx, by = mid[0] - bw / 2, mid[1] - bh - 3 * SCALE
            else:
                bx, by = mid[0] + 6 * SCALE, mid[1] - bh / 2
            d.rectangle([bx, by, bx + bw, by + bh], fill=(255, 255, 255))
            fcol = hx(st.get('fontColor'), (17, 17, 17)) or (17, 17, 17)
            y = by + 2 * SCALE
            for line in lines:
                llw = line_width(line, px_)
                x = bx + (bw - llw) / 2
                for tok, bold in line:
                    d.text((x, y), tok, font=font(bold, px_), fill=fcol)
                    x += font(bold, px_).getlength(tok)
                y += lh

    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    img.save(out_path)
    return out_path, img.size


if __name__ == '__main__':
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    sc = SCALE_DEFAULT
    for a in sys.argv[1:]:
        if a.startswith('--scale'):
            sc = float(a.split('=')[1])
    inp = args[0]
    out = args[1] if len(args) > 1 else os.path.splitext(inp)[0] + '.png'
    path, size = render(inp, out, sc)
    print('%s  %dx%d' % (path, size[0], size[1]))
