#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Схема базы данных BankServiceHub: SQL-приложение А, таблицы 2.4 и 2.5, схемы БД.

Запуск:  python3 gen_db.py
Результат:
  appendix/appendix_a_schema.sql   — DDL (SQL Server, T-SQL): 15 таблиц, 148 столбцов, 24 внешних ключа;
  text/gen/table_2_4.txt           — таблица «Связи между таблицами» (24 строки);
  text/gen/table_2_5.txt           — таблица «Состав таблиц» (15 строк).
Схемы БД (рисунки 2.21–2.26) строит gen_db_figs.py.
"""
import os

from common import GEN, APPENDIX, write_text

# ----------------------------------------------------------------------------- схема
# Столбец: (имя, тип SQL, признаки). Признаки: PK, FK, UQ, NULL, DEF=<значение>.
TABLES = [
    dict(name='Users', ru='Пользователи',
         desc='Учётные записи клиентов и сотрудников банка',
         cols=[
             ('Id', 'int', ['PK']),
             ('Login', 'nvarchar(20)', ['UQ']),
             ('PasswordHash', 'nvarchar(200)', []),
             ('Role', 'int', []),
             ('Status', 'int', ['DEF=1']),
             ('FullName', 'nvarchar(100)', []),
             ('FailedAttempts', 'int', ['DEF=0']),
             ('LockedUntil', 'datetime2', ['NULL']),
             ('CreatedAt', 'datetime2', []),
             ('LastLoginAt', 'datetime2', ['NULL']),
         ]),
    dict(name='Clients', ru='Клиенты',
         desc='Паспортные и контактные данные клиентов, статус проверки',
         cols=[
             ('Id', 'int', ['PK']),
             ('UserId', 'int', ['FK', 'UQ']),
             ('Passport', 'nvarchar(9)', ['UQ']),
             ('BirthDate', 'date', []),
             ('Phone', 'nvarchar(13)', ['UQ']),
             ('Email', 'nvarchar(100)', []),
             ('Address', 'nvarchar(200)', ['NULL']),
             ('CreatedAt', 'datetime2', []),
             ('Verification', 'int', ['DEF=1']),
             ('VerifiedAt', 'datetime2', ['NULL']),
             ('VerifiedByUserId', 'int', ['FK', 'NULL']),
         ]),
    dict(name='Services', ru='Сервисы',
         desc='Каталог банковских онлайн-сервисов и абонентская плата',
         cols=[
             ('Id', 'int', ['PK']),
             ('Name', 'nvarchar(80)', ['UQ']),
             ('Description', 'nvarchar(500)', []),
             ('Category', 'nvarchar(30)', []),
             ('MonthlyFee', 'decimal(10,2)', []),
             ('Requirements', 'nvarchar(300)', ['NULL']),
             ('IsActive', 'bit', []),
             ('CreatedAt', 'datetime2', []),
             ('UpdatedAt', 'datetime2', []),
         ]),
    dict(name='ClientServices', ru='Подключения сервисов',
         desc='Подключённые клиенту сервисы и даты списания платы',
         cols=[
             ('Id', 'int', ['PK']),
             ('ClientId', 'int', ['FK']),
             ('ServiceId', 'int', ['FK']),
             ('Status', 'int', []),
             ('ConnectedAt', 'datetime2', []),
             ('DisconnectedAt', 'datetime2', ['NULL']),
             ('LastChargedAt', 'datetime2', ['NULL']),
             ('NextChargeAt', 'datetime2', ['NULL']),
         ]),
    dict(name='Accounts', ru='Счета',
         desc='Банковские счета клиентов: валюта, остаток, суточный лимит',
         cols=[
             ('Id', 'int', ['PK']),
             ('ClientId', 'int', ['FK']),
             ('Number', 'nvarchar(24)', ['UQ']),
             ('Currency', 'nvarchar(3)', []),
             ('Balance', 'decimal(18,2)', []),
             ('DailyLimit', 'decimal(18,2)', []),
             ('OpenedAt', 'datetime2', []),
             ('RowVersion', 'rowversion', []),
         ]),
    dict(name='Applications', ru='Заявки',
         desc='Заявки клиентов на подключение сервиса и открытие счёта',
         cols=[
             ('Id', 'int', ['PK']),
             ('ClientId', 'int', ['FK']),
             ('Type', 'int', []),
             ('ServiceId', 'int', ['FK', 'NULL']),
             ('Currency', 'nvarchar(3)', ['NULL']),
             ('ClientComment', 'nvarchar(300)', ['NULL']),
             ('Status', 'int', []),
             ('OperatorId', 'int', ['FK', 'NULL']),
             ('OperatorComment', 'nvarchar(300)', ['NULL']),
             ('CreatedAt', 'datetime2', []),
             ('UpdatedAt', 'datetime2', []),
             ('DecidedAt', 'datetime2', ['NULL']),
         ]),
    dict(name='Transactions', ru='Операции',
         desc='Переводы, пополнения, платежи, комиссии и плата за сервисы',
         cols=[
             ('Id', 'int', ['PK']),
             ('Type', 'int', []),
             ('FromAccountId', 'int', ['FK', 'NULL']),
             ('ToAccountId', 'int', ['FK', 'NULL']),
             ('Amount', 'decimal(18,2)', []),
             ('Currency', 'nvarchar(3)', []),
             ('Purpose', 'nvarchar(140)', ['NULL']),
             ('Status', 'int', []),
             ('RejectReason', 'nvarchar(100)', ['NULL']),
             ('FromBalanceAfter', 'decimal(18,2)', ['NULL']),
             ('ToBalanceAfter', 'decimal(18,2)', ['NULL']),
             ('InitiatedByUserId', 'int', ['FK']),
             ('PayeeId', 'int', ['FK', 'NULL']),
             ('PayerAccount', 'nvarchar(30)', ['NULL']),
             ('CreatedAt', 'datetime2', []),
             ('RequestKey', 'nvarchar(64)', ['NULL']),
         ]),
    dict(name='ServiceCharges', ru='Начисления за сервисы',
         desc='Ежемесячные списания абонентской платы и результат оплаты',
         cols=[
             ('Id', 'int', ['PK']),
             ('ClientServiceId', 'int', ['FK']),
             ('Amount', 'decimal(18,2)', []),
             ('Currency', 'nvarchar(3)', []),
             ('PeriodStart', 'datetime2', []),
             ('PeriodEnd', 'datetime2', []),
             ('Status', 'int', []),
             ('FailureReason', 'nvarchar(100)', ['NULL']),
             ('TransactionId', 'int', ['FK', 'NULL']),
             ('CreatedAt', 'datetime2', []),
         ]),
    dict(name='Notifications', ru='Уведомления',
         desc='Уведомления пользователям в приложении и по SMS',
         cols=[
             ('Id', 'int', ['PK']),
             ('UserId', 'int', ['FK']),
             ('Type', 'int', []),
             ('Title', 'nvarchar(100)', []),
             ('Message', 'nvarchar(400)', []),
             ('IsRead', 'bit', ['DEF=0']),
             ('Channel', 'int', ['DEF=1']),
             ('CreatedAt', 'datetime2', []),
         ]),
    dict(name='AuditLogs', ru='Журнал аудита',
         desc='Записи о действиях пользователей и результатах проверок',
         cols=[
             ('Id', 'bigint', ['PK']),
             ('UserId', 'int', ['FK', 'NULL']),
             ('Login', 'nvarchar(20)', ['NULL']),
             ('Action', 'nvarchar(40)', []),
             ('Entity', 'nvarchar(30)', ['NULL']),
             ('EntityId', 'nvarchar(30)', ['NULL']),
             ('Details', 'nvarchar(500)', ['NULL']),
             ('Result', 'int', []),
             ('IpAddress', 'nvarchar(45)', []),
             ('CreatedAt', 'datetime2', []),
         ]),
    dict(name='OtpCodes', ru='Коды подтверждения',
         desc='Одноразовые коды подтверждения операций и попытки ввода',
         cols=[
             ('Id', 'int', ['PK']),
             ('UserId', 'int', ['FK']),
             ('Code', 'nvarchar(6)', []),
             ('Purpose', 'nvarchar(16)', []),
             ('Amount', 'decimal(18,2)', []),
             ('Target', 'nvarchar(64)', []),
             ('Attempts', 'int', ['DEF=0']),
             ('IsUsed', 'bit', ['DEF=0']),
             ('CreatedAt', 'datetime2', []),
             ('ExpiresAt', 'datetime2', []),
         ]),
    dict(name='Payees', ru='Поставщики услуг',
         desc='Справочник поставщиков для платежей по лицевому счёту',
         cols=[
             ('Id', 'int', ['PK']),
             ('Code', 'nvarchar(10)', ['UQ']),
             ('Name', 'nvarchar(80)', ['UQ']),
             ('Category', 'nvarchar(30)', []),
             ('Description', 'nvarchar(200)', ['NULL']),
             ('IsActive', 'bit', ['DEF=1']),
             ('CreatedAt', 'datetime2', []),
         ]),
    dict(name='PaymentTemplates', ru='Шаблоны платежей',
         desc='Сохранённые клиентом платежи поставщикам',
         cols=[
             ('Id', 'int', ['PK']),
             ('ClientId', 'int', ['FK']),
             ('PayeeId', 'int', ['FK']),
             ('PayerAccount', 'nvarchar(30)', []),
             ('Amount', 'decimal(18,2)', ['NULL']),
             ('CreatedAt', 'datetime2', []),
             ('UpdatedAt', 'datetime2', []),
         ]),
    dict(name='AutoPayments', ru='Автоплатежи',
         desc='Регулярные платежи поставщикам по расписанию',
         cols=[
             ('Id', 'int', ['PK']),
             ('ClientId', 'int', ['FK']),
             ('AccountId', 'int', ['FK']),
             ('PayeeId', 'int', ['FK']),
             ('PayerAccount', 'nvarchar(30)', []),
             ('Amount', 'decimal(18,2)', []),
             ('PeriodDays', 'int', []),
             ('NextRunAt', 'datetime2', []),
             ('LastRunAt', 'datetime2', ['NULL']),
             ('LastResult', 'nvarchar(100)', ['NULL']),
             ('IsActive', 'bit', []),
             ('CreatedAt', 'datetime2', []),
         ]),
    dict(name='Cards', ru='Виртуальные карты',
         desc='Виртуальные карты клиентов, привязанные к счетам',
         cols=[
             ('Id', 'int', ['PK']),
             ('ClientId', 'int', ['FK']),
             ('AccountId', 'int', ['FK']),
             ('Number', 'nvarchar(16)', ['UQ']),
             ('HolderName', 'nvarchar(100)', []),
             ('ExpiresAt', 'datetime2', []),
             ('Status', 'int', ['DEF=1']),
             ('BlockReason', 'nvarchar(100)', ['NULL']),
             ('CvvHash', 'nvarchar(200)', []),
             ('CreatedAt', 'datetime2', []),
         ]),
]

# Связь: (подчинённая таблица, столбец, главная таблица, тип связи, правило удаления)
RELATIONS = [
    ('Clients', 'UserId', 'Users', '1 : 0..1', 'Restrict'),
    ('Clients', 'VerifiedByUserId', 'Users', '1 : 0..M', 'Restrict'),
    ('ClientServices', 'ClientId', 'Clients', '1 : 0..M', 'Restrict'),
    ('ClientServices', 'ServiceId', 'Services', '1 : 0..M', 'Restrict'),
    ('ServiceCharges', 'ClientServiceId', 'ClientServices', '1 : 0..M', 'Restrict'),
    ('ServiceCharges', 'TransactionId', 'Transactions', '0..1 : 0..M', 'SetNull'),
    ('Accounts', 'ClientId', 'Clients', '1 : 0..M', 'Restrict'),
    ('Applications', 'ClientId', 'Clients', '1 : 0..M', 'Restrict'),
    ('Applications', 'ServiceId', 'Services', '0..1 : 0..M', 'Restrict'),
    ('Applications', 'OperatorId', 'Users', '0..1 : 0..M', 'Restrict'),
    ('PaymentTemplates', 'ClientId', 'Clients', '1 : 0..M', 'Restrict'),
    ('PaymentTemplates', 'PayeeId', 'Payees', '1 : 0..M', 'Restrict'),
    ('AutoPayments', 'ClientId', 'Clients', '1 : 0..M', 'Restrict'),
    ('AutoPayments', 'AccountId', 'Accounts', '1 : 0..M', 'Restrict'),
    ('AutoPayments', 'PayeeId', 'Payees', '1 : 0..M', 'Restrict'),
    ('Cards', 'ClientId', 'Clients', '1 : 0..M', 'Restrict'),
    ('Cards', 'AccountId', 'Accounts', '1 : 0..M', 'Restrict'),
    ('Transactions', 'FromAccountId', 'Accounts', '0..1 : 0..M', 'Restrict'),
    ('Transactions', 'ToAccountId', 'Accounts', '0..1 : 0..M', 'Restrict'),
    ('Transactions', 'InitiatedByUserId', 'Users', '1 : 0..M', 'Restrict'),
    ('Transactions', 'PayeeId', 'Payees', '0..1 : 0..M', 'Restrict'),
    ('Notifications', 'UserId', 'Users', '1 : 0..M', 'Restrict'),
    ('OtpCodes', 'UserId', 'Users', '1 : 0..M', 'Restrict'),
    ('AuditLogs', 'UserId', 'Users', '0..1 : 0..M', 'SetNull'),
]

CHECKS = [
    ('Services', 'CK_Services_MonthlyFee', '[MonthlyFee] >= 0'),
    ('ServiceCharges', 'CK_ServiceCharges_Amount', '[Amount] >= 0'),
    ('Accounts', 'CK_Accounts_Balance', '[Balance] >= 0'),
    ('Accounts', 'CK_Accounts_DailyLimit', '[DailyLimit] > 0'),
    ('Transactions', 'CK_Transactions_Amount', '[Amount] > 0'),
    ('OtpCodes', 'CK_OtpCodes_Attempts', '[Attempts] >= 0'),
]

# Индекс: (таблица, имя, столбцы, уникальный, фильтр)
INDEXES = [
    ('Clients', 'IX_Clients_Verification', ['Verification'], False, None),
    ('Clients', 'IX_Clients_VerifiedByUserId', ['VerifiedByUserId'], False, None),
    ('ClientServices', 'UX_ClientServices_ClientId_ServiceId', ['ClientId', 'ServiceId'], True, '[Status] = 1'),
    ('ClientServices', 'IX_ClientServices_Status_NextChargeAt', ['Status', 'NextChargeAt'], False, None),
    ('ServiceCharges', 'IX_ServiceCharges_ClientServiceId_CreatedAt', ['ClientServiceId', 'CreatedAt'], False, None),
    ('ServiceCharges', 'IX_ServiceCharges_CreatedAt', ['CreatedAt'], False, None),
    ('Applications', 'IX_Applications_Status_CreatedAt', ['Status', 'CreatedAt'], False, None),
    ('Payees', 'IX_Payees_Category_IsActive', ['Category', 'IsActive'], False, None),
    ('PaymentTemplates', 'UX_PaymentTemplates_Client_Payee_Account',
     ['ClientId', 'PayeeId', 'PayerAccount'], True, None),
    ('AutoPayments', 'UX_AutoPayments_Client_Payee_Account',
     ['ClientId', 'PayeeId', 'PayerAccount'], True, None),
    ('AutoPayments', 'IX_AutoPayments_IsActive_NextRunAt', ['IsActive', 'NextRunAt'], False, None),
    ('Cards', 'IX_Cards_ClientId_CreatedAt', ['ClientId', 'CreatedAt'], False, None),
    ('Cards', 'IX_Cards_AccountId_Status', ['AccountId', 'Status'], False, None),
    ('Transactions', 'IX_Transactions_FromAccountId_CreatedAt', ['FromAccountId', 'CreatedAt'], False, None),
    ('Transactions', 'IX_Transactions_ToAccountId_CreatedAt', ['ToAccountId', 'CreatedAt'], False, None),
    ('Transactions', 'IX_Transactions_PayeeId_CreatedAt', ['PayeeId', 'CreatedAt'], False, None),
    ('Transactions', 'UX_Transactions_InitiatedByUserId_RequestKey',
     ['InitiatedByUserId', 'RequestKey'], True, '[RequestKey] IS NOT NULL'),
    ('Notifications', 'IX_Notifications_UserId_IsRead', ['UserId', 'IsRead'], False, None),
    ('Notifications', 'IX_Notifications_UserId_Channel_CreatedAt',
     ['UserId', 'Channel', 'CreatedAt'], False, None),
    ('OtpCodes', 'IX_OtpCodes_UserId_IsUsed', ['UserId', 'IsUsed'], False, None),
    ('OtpCodes', 'IX_OtpCodes_UserId_CreatedAt', ['UserId', 'CreatedAt'], False, None),
    ('AuditLogs', 'IX_AuditLogs_CreatedAt', ['CreatedAt'], False, None),
]

BY_NAME = {t['name']: t for t in TABLES}
N_COLUMNS = sum(len(t['cols']) for t in TABLES)


# ----------------------------------------------------------------------------- SQL
def gen_sql():
    out = []
    out.append('-- Приложение А. Схема базы данных BankServiceHub (SQL Server, T-SQL)')
    out.append('-- Таблиц: %d, столбцов: %d, внешних ключей: %d' % (len(TABLES), N_COLUMNS, len(RELATIONS)))
    out.append('-- Скрипт соответствует модели BankDbContext (src/BankHub.Server/Data).')
    out.append('')
    for t in TABLES:
        name = t['name']
        out.append('-- %s (%s)' % (t['ru'], name))
        out.append('CREATE TABLE dbo.%s' % name)
        out.append('(')
        lines = []
        for cname, ctype, flags in t['cols']:
            null = 'NULL' if 'NULL' in flags else 'NOT NULL'
            extra = ''
            if 'PK' in flags:
                extra = ' IDENTITY(1,1)'
            elif ctype == 'rowversion':
                null = 'NOT NULL'
            for f in flags:
                if f.startswith('DEF='):
                    extra += ' DEFAULT (%s)' % f[4:]
            lines.append('    %-18s%-27s%s,' % (cname, ctype + extra, null))
        lines.append('    CONSTRAINT PK_%s PRIMARY KEY (Id),' % name)
        for cname, ctype, flags in t['cols']:
            if 'UQ' in flags and 'PK' not in flags:
                lines.append('    CONSTRAINT UQ_%s_%s UNIQUE (%s),' % (name, cname, cname))
        for tbl, ck, expr in CHECKS:
            if tbl == name:
                lines.append('    CONSTRAINT %s CHECK (%s),' % (ck, expr))
        lines[-1] = lines[-1].rstrip(',')
        out.extend(lines)
        out.append(');')
        out.append('')
    out.append('-- Внешние ключи')
    for child, col, parent, card, ondelete in RELATIONS:
        out.append('ALTER TABLE dbo.%s' % child)
        out.append('    ADD CONSTRAINT FK_%s_%s_%s' % (child, parent, col))
        out.append('    FOREIGN KEY (%s) REFERENCES dbo.%s (Id)%s;'
                   % (col, parent, ' ON DELETE SET NULL' if ondelete == 'SetNull' else ''))
    out.append('')
    out.append('-- Индексы')
    for tbl, ix, cols, uniq, flt in INDEXES:
        out.append('CREATE %sINDEX %s' % ('UNIQUE ' if uniq else '', ix))
        out.append('    ON dbo.%s (%s)%s' % (tbl, ', '.join(cols), '' if flt else ';'))
        if flt:
            out.append('    WHERE %s;' % flt)
    out.append('')
    return '\n'.join(out)


# ----------------------------------------------------------------------------- таблицы текста
def gen_table_relations():
    out = ['[table cols=6%,22%,22%,24%,16%,10% align=l,l] Связи между таблицами базы данных']
    out.append('| № | Главная таблица | Подчинённая таблица | Внешний ключ | Тип связи | Удаление |')
    for i, (child, col, parent, card, ondelete) in enumerate(RELATIONS, 1):
        out.append('| %d | %s | %s | %s | %s | %s |' % (i, parent, child, col, card, ondelete))
    out.append('[/table]')
    return '\n'.join(out) + '\n'


def gen_table_tables():
    out = ['[table cols=6%,19%,41%,10%,12%,12% align=l,l] Состав таблиц базы данных']
    out.append('| № | Таблица | Назначение | Столбцов | Первичный ключ | Внешних ключей |')
    for i, t in enumerate(TABLES, 1):
        fk = sum(1 for r in RELATIONS if r[0] == t['name'])
        out.append('| %d | %s | %s | %d | %s | %d |' % (i, t['name'], t['desc'], len(t['cols']), 'Id', fk))
    out.append('| | Итого | | %d | | %d |' % (N_COLUMNS, len(RELATIONS)))
    out.append('[/table]')
    return '\n'.join(out) + '\n'


def gen_appendix_a():
    """Компактный фрагмент DDL основных таблиц для Приложения А (по образцу)."""
    core_tables = ('Users', 'Clients', 'Accounts', 'Services', 'ClientServices',
                   'Applications', 'Transactions', 'Cards')
    fk_map = {(child, col): (parent, ondelete) for child, col, parent, _, ondelete in RELATIONS}
    ck_map = {tbl: [] for tbl in core_tables}
    for tbl, ck, expr in CHECKS:
        if tbl in ck_map:
            ck_map[tbl].append((ck, expr))
    out = [
        '/* Приложение А. Основные таблицы схемы БД BankServiceHub (T-SQL) */',
    ]
    for t in TABLES:
        name = t['name']
        if name not in core_tables:
            continue
        out.append('CREATE TABLE dbo.%s (' % name)
        lines = []
        for cname, ctype, flags in t['cols']:
            parts = [ctype]
            if 'PK' in flags:
                parts.append('IDENTITY(1,1) PRIMARY KEY')
            else:
                parts.append('NULL' if 'NULL' in flags else 'NOT NULL')
            if 'UQ' in flags and 'PK' not in flags:
                parts.append('UNIQUE')
            for f in flags:
                if f.startswith('DEF='):
                    parts.append('DEFAULT (%s)' % f[4:])
            if (name, cname) in fk_map:
                parent, ondel = fk_map[(name, cname)]
                ref = 'REFERENCES dbo.%s(Id)' % parent
                if ondel == 'SetNull':
                    ref += ' ON DELETE SET NULL'
                parts.append(ref)
            lines.append('  %-17s %s,' % (cname, ' '.join(parts)))
        for ck, expr in ck_map[name]:
            lines.append('  CONSTRAINT %s CHECK (%s),' % (ck, expr))
        lines[-1] = lines[-1].rstrip(',')
        out.extend(lines)
        out.append(');')
    out.append('')
    out.append('CREATE UNIQUE INDEX UX_ClientServices_Active')
    out.append('  ON dbo.ClientServices (ClientId, ServiceId) WHERE [Status] = 1;')
    out.append('CREATE UNIQUE INDEX UX_Transactions_RequestKey')
    out.append('  ON dbo.Transactions (InitiatedByUserId, RequestKey) WHERE [RequestKey] IS NOT NULL;')
    return '\n'.join(out) + '\n'


def main():
    write_text(os.path.join(APPENDIX, 'appendix_a_schema.sql'), gen_appendix_a())
    write_text(os.path.join(GEN, 'table_2_4.txt'), gen_table_relations())
    write_text(os.path.join(GEN, 'table_2_5.txt'), gen_table_tables())
    print('tables %d columns %d relations %d' % (len(TABLES), N_COLUMNS, len(RELATIONS)))
    sql = gen_appendix_a()
    print('appendix_a lines %d, max line %d' % (sql.count('\n'), max(len(l) for l in sql.split('\n'))))


if __name__ == '__main__':
    main()
