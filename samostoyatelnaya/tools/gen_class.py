# -*- coding: utf-8 -*-
"""Рисунок 2.6 — диаграмма классов (19 классов, шаблоны Facade и Observer)."""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__)))
from dlib import Diagram

NH = 40          # высота строки имени
NH_S = 52        # с учётом стереотипа


def cls(d, x, y, name, attrs, methods, stereo=None, w=300):
    """Класс из трёх прямоугольников (имя / атрибуты / операции)."""
    nh = NH_S if stereo else NH
    head = ('«%s»<br/>%s' % (stereo, name)) if stereo else name
    ah = 20 * len(attrs) + 12 if attrs else 32
    mh = 20 * len(methods) + 12 if methods else 32
    d.box(x, y, w, nh, head, preset='clshead', style_extra='fontSize=15;')
    d.box(x, y + nh, w, ah,
          '<br/>'.join(attrs) if attrs else '—', preset='clscomp')
    d.box(x, y + nh + ah, w, mh,
          '<br/>'.join(methods) if methods else '—', preset='clscomp')
    h = nh + ah + mh
    return dict(x=x, y=y, w=w, h=h,
                top=(x + w / 2, y), bot=(x + w / 2, y + h),
                left=(x, y + h / 2), right=(x + w, y + h / 2))


def link(d, a, b, points=None, preset='assoc'):
    d.edge(None, None, '', preset=preset, start=a, end=b, points=points)


def classes():
    d = Diagram('fig-2-6-classes', 1520, 1320)

    # ---- колонка 1: предметная область ------------------------------
    user = cls(d, 40, 60, 'User',
               ['login: String', 'passwordHash: String', 'role: Role'],
               ['authenticate(): User', 'changePassword(): void',
                'hasRole(): boolean'])
    client = cls(d, 40, 280, 'Client',
                 ['fullName: String', 'passportNo: String', 'phone: String'],
                 ['register(): void', 'updateContacts(): void'])
    account = cls(d, 40, 500, 'Account',
                  ['accountNo: String', 'balance: Decimal',
                   'dailyLimit: Decimal'],
                  ['getBalance(): Decimal', 'debit(): void', 'credit(): void'])
    card = cls(d, 40, 780, 'Card',
               ['numberMask: String', 'expiry: String', 'status: String'],
               ['block(): void', 'unblock(): void'])
    application = cls(d, 40, 1020, 'Application',
                      ['type: String', 'status: Status', 'decidedBy: String'],
                      ['takeInReview(): void', 'approve(): void',
                       'reject(): void', 'cancel(): void'])

    # ---- колонка 2: операции и сервисы ------------------------------
    operation = cls(d, 400, 60, 'Operation (abstract)',
                    ['amount: Decimal', 'commission: Decimal',
                     'status: Status'],
                    ['execute(): void *', 'confirm(): void', 'cancel(): void'])
    transfer = cls(d, 400, 300, 'Transfer',
                   ['receiverAccount: String', 'comment: String'],
                   ['execute(): void', 'checkLimits(): boolean'])
    payment = cls(d, 400, 480, 'Payment',
                  ['payeeId: String', 'personalAccount: String'],
                  ['execute(): void'])
    online = cls(d, 400, 640, 'OnlineService',
                 ['name: String', 'monthlyFee: Decimal', 'active: boolean'],
                 ['calculateCharge(): Decimal', 'activate(): void'])
    subs = cls(d, 400, 840, 'ServiceSubscription',
               ['status: Status', 'paidUntil: Date'],
               ['connect(): void', 'suspend(): void', 'charge(): void'])

    # ---- колонка 3: уведомления и доступ ----------------------------
    notif = cls(d, 760, 60, 'Notification',
                ['channel: String', 'text: String', 'read: boolean'],
                ['markRead(): void'])
    audit = cls(d, 760, 240, 'AuditRecord',
                ['action: String', 'ip: String', 'result: String'], [])
    session = cls(d, 760, 440, 'ClientSession',
                  ['socket: Socket', 'user: User'], ['update(): void'],
                  stereo='observer')
    nsvc = cls(d, 760, 600, 'NotificationService',
               ['observers: List<ClientSession>'],
               ['attach(): void', 'detach(): void', 'notify(): void'],
               stereo='subject')
    repo = cls(d, 760, 800, 'Repository', [],
               ['findAccount(): Account', 'saveOperation(): void',
                'saveApplication(): void'])

    # ---- колонка 4: серверная часть (ширина 340) --------------------
    capp = cls(d, 1120, 60, 'ClientApp',
               ['serverHost: String', 'serverPort: int',
                'sessionToken: String'],
               ['connect(): void', 'sendRequest(): Response',
                'handlePush(): void'], w=340)
    disp = cls(d, 1120, 320, 'RequestDispatcher',
               ['facade: BankServiceFacade'], ['dispatch(): Response'], w=340)
    fac = cls(d, 1120, 460, 'BankServiceFacade',
              ['transferService: TransferService',
               'applicationService: ApplicationService'],
              ['login(): User', 'executeTransfer(): Result',
               'createApplication(): Application'],
              stereo='facade', w=340)
    tsvc = cls(d, 1120, 710, 'TransferService',
               ['repository: Repository'],
               ['validate(): boolean', 'execute(): void'], w=340)
    asvc = cls(d, 1120, 870, 'ApplicationService',
               ['repository: Repository'],
               ['create(): Application', 'decide(): void', 'cancel(): void'],
               w=340)

    # ---- наследование ----------------------------------------------
    link(d, transfer['top'], operation['bot'], preset='gen')
    # Payment → Operation в обход Transfer (колодец между колонками, x=352)
    d.edge(None, None, '', preset='gen', start=payment['left'],
           end=(400, 160), points=[(352, 542), (352, 160)])

    # ---- ассоциации -------------------------------------------------
    link(d, client['bot'], account['top'])
    link(d, account['bot'], card['top'])
    link(d, transfer['left'], account['right'],
         points=[(388, 372), (388, 592)])
    link(d, online['bot'], subs['top'])
    link(d, capp['bot'], disp['top'])
    link(d, disp['bot'], fac['top'])
    link(d, fac['bot'], tsvc['top'])
    link(d, fac['left'], asvc['left'], points=[(1075, 548), (1075, 942)])
    d.edge(None, None, '', preset='assoc', start=(1120, 520),
           end=nsvc['right'], points=[(1105, 520), (1105, 678)])
    link(d, tsvc['left'], (1060, 890), points=[(1090, 772), (1090, 890)])
    link(d, asvc['left'], (1060, 850), points=[(1105, 942), (1105, 850)])
    link(d, session['bot'], nsvc['top'])

    # ---- примечания о шаблонах --------------------------------------
    d.box(1120, 1080, 340, 96,
          'Шаблон Facade: BankServiceFacade —<br/>единая точка доступа<br/>'
          'клиентов к сервисам системы', preset='note')
    d.box(760, 1000, 300, 110,
          'Шаблон Observer: NotificationService<br/>(субъект) рассылает уведомления<br/>'
          'подписанным ClientSession (наблюдателям)', preset='note')

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                       '..', 'diagrams', 'fig-2-6-classes.drawio')
    d.save(out)
    print(out)


classes()
