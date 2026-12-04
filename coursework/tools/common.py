#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Общие пути и вспомогательные функции генераторов пояснительной записки."""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..'))
FIG = os.path.join(ROOT, 'figures')
DIAG = os.path.join(ROOT, 'diagrams')
TEXT = os.path.join(ROOT, 'text')
GEN = os.path.join(TEXT, 'gen')
APPENDIX = os.path.join(ROOT, 'appendix')

PAGE_W = 467.7   # ширина текста на листе A4, пт (16,5 см)
PAGE_H = 660.0   # доступная высота рисунка, пт

for _d in (FIG, DIAG, TEXT, GEN, APPENDIX):
    os.makedirs(_d, exist_ok=True)


def read_manifest():
    mp = os.path.join(FIG, 'manifest.json')
    if os.path.exists(mp):
        with open(mp, encoding='utf-8') as f:
            return json.load(f)
    return {}


def update_manifest(name, w_pt, h_pt):
    """Записать размер рисунка (в пунктах на листе) в figures/manifest.json."""
    data = read_manifest()
    data[name] = [round(float(w_pt), 1), round(float(h_pt), 1)]
    with open(os.path.join(FIG, 'manifest.json'), 'w', encoding='utf-8') as f:
        json.dump(data, f, ensure_ascii=False, indent=1, sort_keys=True)


def fit_scale(w_pt, h_pt):
    """Коэффициент уменьшения рисунка при размещении на листе."""
    return min(1.0, PAGE_W / w_pt, PAGE_H / h_pt)


def write_text(path, text):
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write(text)
    return path
