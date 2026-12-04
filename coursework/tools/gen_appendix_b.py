#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Фрагменты программного кода для приложения Б (компактный объём по образцу).

Запуск:  python3 gen_appendix_b.py
Результат: appendix/appendix_b_fragments.txt
"""
import os

from common import APPENDIX, ROOT, write_text

REPO = os.path.dirname(ROOT)

# (заголовок, файл, начальная строка, строка-граница (не включается), сдвиг отступа)
FRAGMENTS = [
    ('Б.1. Кодекс кадров протокола (BankHub.Shared/Protocol/FrameCodec.cs)',
     'src/BankHub.Shared/Protocol/FrameCodec.cs',
     'public static async Task<int> WriteFrameAsync', '// false — поток закрыт', 4),
    ('Б.2. Маршрутизация и проверка ролей на сервере (BankHub.Server/Net/Dispatcher.cs)',
     'src/BankHub.Server/Net/Dispatcher.cs',
     'public async Task<Frame> HandleAsync', 'private sealed record Route', 4),
    ('Б.3. Транзакция перевода средств с повтором при конфликте версий (BankHub.Server/Services/TransferService.cs)',
     'src/BankHub.Server/Services/TransferService.cs',
     'for (var attempt = 1; attempt <= MaxAttempts; attempt++)', '// Повтор запроса с тем же ключом: возвращает', 8),
    ('Б.4. Отправка запроса и сопоставление ответа (BankHub.Client/Network/NetworkClient.cs)',
     'src/BankHub.Client/Network/NetworkClient.cs',
     'private async Task<Frame> SendCoreAsync', 'private static async Task WriteAsync', 4),
]


def clean(path):
    out = []
    with open(path, encoding='utf-8-sig') as f:
        for line in f:
            s = line.rstrip('\n')
            st = s.strip()
            if not st or st.startswith('///') or st.startswith('// '):
                continue
            out.append(s)
    return out


def extract(path, start, end, dedent):
    raw_lines = []
    with open(os.path.join(REPO, path), encoding='utf-8-sig') as f:
        raw_lines = [ln.rstrip('\n') for ln in f]
    i = next(k for k, s in enumerate(raw_lines) if s.strip().startswith(start))
    j = len(raw_lines)
    if end:
        j = next(k for k, s in enumerate(raw_lines) if k > i and s.strip().startswith(end))
    frag = []
    for s in raw_lines[i:j]:
        st = s.strip()
        if not st or st.startswith('///') or st.startswith('// '):
            continue
        frag.append(s)
    if dedent:
        pad = ' ' * dedent
        frag = [s[dedent:] if s.startswith(pad) else s.lstrip() for s in frag]
    return frag


def main():
    out = []
    for title, path, start, end, dedent in FRAGMENTS:
        out.append('== ' + title)
        out.extend(extract(path, start, end, dedent))
        out.append('')
    text = '\n'.join(out).rstrip() + '\n'
    write_text(os.path.join(APPENDIX, 'appendix_b_fragments.txt'), text)
    print('fragments %d, lines %d' % (len(FRAGMENTS), text.count('\n')))


if __name__ == '__main__':
    main()
