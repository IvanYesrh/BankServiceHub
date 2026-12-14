# -*- coding: utf-8 -*-
"""DSL для построения диаграмм в формате Draw.io (mxGraph XML).

Источник истины — файлы *.drawio: их можно открыть и отредактировать
в diagrams.net. Рендерер render.py читает те же файлы и строит PNG.
"""
from xml.sax.saxutils import escape


def _esc(v):
    return escape(str(v), {'"': '&quot;'})


# ---------------------------------------------------------------- пресеты стилей
# Стили записаны строками в формате draw.io; более поздние ключи перекрывают ранние.
V = {
    'box':      'rounded=0;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#333333;'
                'fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;',
    'boxgrey':  'rounded=0;whiteSpace=wrap;html=1;fillColor=#f5f5f5;strokeColor=#666666;'
                'fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;',
    'rounded':  'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#ffffff;'
                'strokeColor=#333333;fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;',
    'uc':       'rounded=1;arcSize=50;whiteSpace=wrap;html=1;fillColor=#ffffff;'
                'strokeColor=#333333;fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;',
    'state':    'rounded=1;arcSize=14;whiteSpace=wrap;html=1;fillColor=#e1d5e7;'
                'strokeColor=#9673a6;fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;',
    'action':   'rounded=1;arcSize=28;whiteSpace=wrap;html=1;fillColor=#dae8fc;'
                'strokeColor=#6c8ebf;fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;',
    'decision': 'rhombus;whiteSpace=wrap;html=1;fillColor=#fff2cc;strokeColor=#d6b656;'
                'fontColor=#111111;fontSize=12;align=center;verticalAlign=middle;',
    'initial':  'ellipse;whiteSpace=wrap;html=1;fillColor=#000000;strokeColor=#000000;fontSize=1;',
    'final':    'ellipse;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#000000;'
                'strokeWidth=2;fontSize=1;finalNode=1;',
    'actor':    'shape=umlActor;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#333333;'
                'fontColor=#111111;fontSize=13;verticalAlign=bottom;',
    'note':     'shape=note;whiteSpace=wrap;html=1;fillColor=#fff2cc;strokeColor=#d6b656;'
                'align=left;verticalAlign=top;spacingLeft=6;spacingTop=4;fontSize=12;',
    'frame':    'rounded=0;whiteSpace=wrap;html=1;fillColor=none;strokeColor=#666666;'
                'dashed=1;align=left;verticalAlign=top;spacingLeft=6;spacingTop=3;fontSize=13;',
    'frag':     'rounded=0;whiteSpace=wrap;html=1;fillColor=#f5f5f5;strokeColor=#666666;'
                'dashed=1;align=left;verticalAlign=top;spacingLeft=6;spacingTop=3;fontSize=12;',
    'lane':     'rounded=0;whiteSpace=wrap;html=1;fillColor=#f5f5f5;strokeColor=#666666;'
                'align=left;verticalAlign=top;spacingLeft=8;spacingTop=6;fontSize=13;fontStyle=1;',
    'lifeline': 'rounded=0;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#333333;'
                'fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;fontStyle=1;',
    'activation': 'rounded=0;whiteSpace=wrap;html=1;fillColor=#dae8fc;strokeColor=#6c8ebf;fontSize=1;',
    'hline':    'rounded=0;html=1;fillColor=#666666;strokeColor=#666666;fontSize=1;',
    'vline':    'rounded=0;html=1;fillColor=none;strokeColor=#666666;dashed=1;fontSize=1;',
    'clsframe': 'rounded=0;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#333333;fontSize=1;',
    'clshead':  'rounded=0;whiteSpace=wrap;html=1;fillColor=#dae8fc;strokeColor=#333333;'
                'fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;fontStyle=1;',
    'clscomp':  'rounded=0;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#333333;'
                'fontColor=#111111;fontSize=12;align=left;verticalAlign=top;spacingLeft=6;spacingTop=4;',
    'comp':     'rounded=0;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#333333;'
                'fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;',
    'node':     'rounded=0;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#333333;'
                'fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;fontStyle=1;',
    'artifact': 'rounded=0;whiteSpace=wrap;html=1;fillColor=#f5f5f5;strokeColor=#666666;'
                'fontColor=#111111;fontSize=12;align=center;verticalAlign=middle;',
    'boundary': 'rounded=0;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#333333;'
                'dashed=1;fontColor=#111111;fontSize=13;align=center;verticalAlign=middle;',
}

E = {
    'solid':      'edgeStyle=orthogonalEdgeStyle;rounded=0;html=1;strokeColor=#333333;'
                  'strokeWidth=1;endArrow=block;endFill=1;fontSize=12;fontColor=#111111;',
    'assoc':      'edgeStyle=none;html=1;strokeColor=#333333;strokeWidth=1;endArrow=none;'
                  'fontSize=12;fontColor=#111111;',
    'include':    'edgeStyle=none;html=1;strokeColor=#333333;strokeWidth=1;dashed=1;'
                  'endArrow=open;endFill=0;fontSize=12;fontColor=#111111;',
    'extend':     'edgeStyle=none;html=1;strokeColor=#333333;strokeWidth=1;dashed=1;'
                  'endArrow=open;endFill=0;fontSize=12;fontColor=#111111;',
    'gen':        'edgeStyle=none;html=1;strokeColor=#333333;strokeWidth=1;endArrow=block;'
                  'endFill=0;fontSize=12;fontColor=#111111;',
    'dep':        'edgeStyle=orthogonalEdgeStyle;rounded=0;html=1;strokeColor=#333333;'
                  'strokeWidth=1;dashed=1;endArrow=open;endFill=0;fontSize=12;fontColor=#111111;',
    'msg':        'edgeStyle=none;html=1;strokeColor=#333333;strokeWidth=1;endArrow=block;'
                  'endFill=1;fontSize=12;fontColor=#111111;',
    'ret':        'edgeStyle=none;html=1;strokeColor=#333333;strokeWidth=1;dashed=1;'
                  'endArrow=open;endFill=0;fontSize=12;fontColor=#111111;',
    'trans':      'edgeStyle=orthogonalEdgeStyle;rounded=0;html=1;strokeColor=#333333;'
                  'strokeWidth=1;endArrow=block;endFill=1;fontSize=12;fontColor=#111111;',
    'flow':       'edgeStyle=orthogonalEdgeStyle;rounded=0;html=1;strokeColor=#333333;'
                  'strokeWidth=1;endArrow=block;endFill=1;fontSize=12;fontColor=#111111;',
    'link':       'edgeStyle=none;html=1;strokeColor=#333333;strokeWidth=1;endArrow=none;'
                  'fontSize=12;fontColor=#111111;',
    'line':       'edgeStyle=none;html=1;strokeColor=#666666;strokeWidth=1;endArrow=none;',
}


class Diagram:
    """Одна страница draw.io (diagram → mxGraphModel)."""

    def __init__(self, name, width=1600, height=1100):
        self.name = name
        self.width = width
        self.height = height
        self.cells = []
        self._n = 0

    def _id(self, prefix='c'):
        self._n += 1
        return '%s%d' % (prefix, self._n)

    # ------------------------------------------------------------ вершины
    def box(self, x, y, w, h, text='', preset='box', parent=None, style_extra=''):
        """Прямоугольный узел. parent — id ячейки-родителя (для вложенных)."""
        cid = self._id('n')
        style = V[preset] + style_extra
        self.cells.append(dict(
            id=cid, kind='vertex', value=text, style=style,
            x=x, y=y, w=w, h=h, parent=parent or '1'))
        return cid

    def edge(self, src=None, dst=None, label='', preset='solid', points=None,
             start=None, end=None, style_extra=''):
        """Ребро. Либо src/dst (ячейки), либо start/end (плавающая линия)."""
        cid = self._id('e')
        style = E[preset] + style_extra
        self.cells.append(dict(
            id=cid, kind='edge', value=label, style=style,
            src=src, dst=dst, points=points or [], start=start, end=end,
            parent='1'))
        return cid

    # ------------------------------------------------------------ XML
    def to_xml(self):
        out = []
        out.append('<?xml version="1.0" encoding="UTF-8"?>')
        out.append('<mxfile host="https://app.diagrams.net" modified="2026-12-14T00:00:00.000Z" '
                   'agent="samostoyatelnaya" version="24.7.7" type="device">')
        out.append('  <diagram id="%s" name="%s">' % (_esc(self.name), _esc(self.name)))
        out.append('    <mxGraphModel dx="1200" dy="800" grid="0" gridSize="10" guides="1" '
                   'tooltips="1" connect="1" arrows="1" fold="1" page="1" pageScale="1" '
                   'pageWidth="%d" pageHeight="%d" math="0" shadow="0">'
                   % (self.width, self.height))
        out.append('      <root>')
        out.append('        <mxCell id="0"/>')
        out.append('        <mxCell id="1" parent="0"/>')
        for c in self.cells:
            if c['kind'] == 'vertex':
                out.append('        <mxCell id="%s" value="%s" style="%s" vertex="1" parent="%s">'
                           % (c['id'], _esc(c['value']), _esc(c['style']), c['parent']))
                out.append('          <mxGeometry x="%g" y="%g" width="%g" height="%g" as="geometry"/>'
                           % (c['x'], c['y'], c['w'], c['h']))
                out.append('        </mxCell>')
            else:
                attrs = ''
                if c['src']:
                    attrs += ' source="%s"' % c['src']
                if c['dst']:
                    attrs += ' target="%s"' % c['dst']
                out.append('        <mxCell id="%s" value="%s" style="%s" edge="1" parent="%s"%s>'
                           % (c['id'], _esc(c['value']), _esc(c['style']), c['parent'], attrs))
                out.append('          <mxGeometry relative="1" as="geometry">')
                if c['start']:
                    out.append('            <mxPoint x="%g" y="%g" as="sourcePoint"/>'
                               % (c['start'][0], c['start'][1]))
                if c['end']:
                    out.append('            <mxPoint x="%g" y="%g" as="targetPoint"/>'
                               % (c['end'][0], c['end'][1]))
                if c['points']:
                    out.append('            <Array as="points">')
                    for (px, py) in c['points']:
                        out.append('              <mxPoint x="%g" y="%g"/>' % (px, py))
                    out.append('            </Array>')
                out.append('          </mxGeometry>')
                out.append('        </mxCell>')
        out.append('      </root>')
        out.append('    </mxGraphModel>')
        out.append('  </diagram>')
        out.append('</mxfile>')
        return '\n'.join(out) + '\n'

    def save(self, path):
        with open(path, 'w', encoding='utf-8') as f:
            f.write(self.to_xml())
        return path
