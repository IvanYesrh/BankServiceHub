#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Фрагменты программного кода для приложения Б.

Запуск:  python3 gen_appendix_b.py
Результат: appendix/appendix_b_fragments.txt (фрагменты из исходных текстов репозитория).
"""
import os

from common import APPENDIX, ROOT, write_text

REPO = os.path.dirname(ROOT)

# (заголовок, файл, начальная строка, строка-граница (не включается), сдвиг отступа)
FRAGMENTS = [
    ('Б.1. Кодекс кадров протокола (BankHub.Shared/Protocol/FrameCodec.cs)',
     'src/BankHub.Shared/Protocol/FrameCodec.cs',
     'public static class FrameCodec', '// false — поток закрыт', 4),
    ('Б.2. Диспетчер сервера: регистрация действий и обработка запроса (BankHub.Server/Net/Dispatcher.cs)',
     'src/BankHub.Server/Net/Dispatcher.cs',
     'public void Register(string action', '// Токен должен существовать', 4),
    ('Б.3. Перевод средств: комиссия, проверки и транзакция с повтором (BankHub.Server/Services/TransferService.cs)',
     'src/BankHub.Server/Services/TransferService.cs',
     '// Комиссия (расширение S16c)', '// Повтор запроса с тем же ключом: возвращает', 4),
    ('Б.4. Сетевой клиент: отправка запроса и ожидание ответа (BankHub.Client/Network/NetworkClient.cs)',
     'src/BankHub.Client/Network/NetworkClient.cs',
     'private async Task<Frame> SendCoreAsync', 'private static async Task WriteAsync', 4),
    ('Б.5. Базовый класс модели представления (BankHub.Client/Infrastructure/ViewModelBase.cs)',
     'src/BankHub.Client/Infrastructure/ViewModelBase.cs',
     'public abstract class ViewModelBase', None, 0),
]


def clean(path):
    out = []
    with open(path, encoding='utf-8-sig') as f:
        for line in f:
            s = line.rstrip('\n')
            if not s.strip() or s.strip().startswith('///'):
                continue
            out.append(s)
    return out


def extract(path, start, end, dedent):
    lines = clean(os.path.join(REPO, path))
    i = next(k for k, s in enumerate(lines) if s.strip().startswith(start))
    j = len(lines)
    if end:
        j = next(k for k, s in enumerate(lines) if k > i and s.strip().startswith(end))
    frag = lines[i:j]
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
