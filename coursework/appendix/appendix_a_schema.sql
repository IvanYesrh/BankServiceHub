-- Приложение А. Схема базы данных BankServiceHub (SQL Server, T-SQL)
-- Таблиц: 16, столбцов: 156, внешних ключей: 26
-- Скрипт соответствует модели BankDbContext (src/BankHub.Server/Data).

-- Пользователи (Users)
CREATE TABLE dbo.Users
(
    Id                int IDENTITY(1,1)          NOT NULL,
    Login             nvarchar(20)               NOT NULL,
    PasswordHash      nvarchar(200)              NOT NULL,
    Role              int                        NOT NULL,
    Status            int DEFAULT (1)            NOT NULL,
    FullName          nvarchar(100)              NOT NULL,
    FailedAttempts    int DEFAULT (0)            NOT NULL,
    LockedUntil       datetime2                  NULL,
    CreatedAt         datetime2                  NOT NULL,
    LastLoginAt       datetime2                  NULL,
    CONSTRAINT PK_Users PRIMARY KEY (Id),
    CONSTRAINT UQ_Users_Login UNIQUE (Login)
);

-- Клиенты (Clients)
CREATE TABLE dbo.Clients
(
    Id                int IDENTITY(1,1)          NOT NULL,
    UserId            int                        NOT NULL,
    Passport          nvarchar(9)                NOT NULL,
    BirthDate         date                       NOT NULL,
    Phone             nvarchar(13)               NOT NULL,
    Email             nvarchar(100)              NOT NULL,
    Address           nvarchar(200)              NULL,
    CreatedAt         datetime2                  NOT NULL,
    Verification      int DEFAULT (1)            NOT NULL,
    VerifiedAt        datetime2                  NULL,
    VerifiedByUserId  int                        NULL,
    CONSTRAINT PK_Clients PRIMARY KEY (Id),
    CONSTRAINT UQ_Clients_UserId UNIQUE (UserId),
    CONSTRAINT UQ_Clients_Passport UNIQUE (Passport),
    CONSTRAINT UQ_Clients_Phone UNIQUE (Phone)
);

-- Сервисы (Services)
CREATE TABLE dbo.Services
(
    Id                int IDENTITY(1,1)          NOT NULL,
    Name              nvarchar(80)               NOT NULL,
    Description       nvarchar(500)              NOT NULL,
    Category          nvarchar(30)               NOT NULL,
    MonthlyFee        decimal(10,2)              NOT NULL,
    Requirements      nvarchar(300)              NULL,
    IsActive          bit                        NOT NULL,
    CreatedAt         datetime2                  NOT NULL,
    UpdatedAt         datetime2                  NOT NULL,
    CONSTRAINT PK_Services PRIMARY KEY (Id),
    CONSTRAINT UQ_Services_Name UNIQUE (Name),
    CONSTRAINT CK_Services_MonthlyFee CHECK ([MonthlyFee] >= 0)
);

-- Подключения сервисов (ClientServices)
CREATE TABLE dbo.ClientServices
(
    Id                int IDENTITY(1,1)          NOT NULL,
    ClientId          int                        NOT NULL,
    ServiceId         int                        NOT NULL,
    Status            int                        NOT NULL,
    ConnectedAt       datetime2                  NOT NULL,
    DisconnectedAt    datetime2                  NULL,
    LastChargedAt     datetime2                  NULL,
    NextChargeAt      datetime2                  NULL,
    CONSTRAINT PK_ClientServices PRIMARY KEY (Id)
);

-- Счета (Accounts)
CREATE TABLE dbo.Accounts
(
    Id                int IDENTITY(1,1)          NOT NULL,
    ClientId          int                        NOT NULL,
    Number            nvarchar(24)               NOT NULL,
    Currency          nvarchar(3)                NOT NULL,
    Balance           decimal(18,2)              NOT NULL,
    DailyLimit        decimal(18,2)              NOT NULL,
    OpenedAt          datetime2                  NOT NULL,
    RowVersion        rowversion                 NOT NULL,
    CONSTRAINT PK_Accounts PRIMARY KEY (Id),
    CONSTRAINT UQ_Accounts_Number UNIQUE (Number),
    CONSTRAINT CK_Accounts_Balance CHECK ([Balance] >= 0),
    CONSTRAINT CK_Accounts_DailyLimit CHECK ([DailyLimit] > 0)
);

-- Счета банка (BankAccounts)
CREATE TABLE dbo.BankAccounts
(
    Id                int IDENTITY(1,1)          NOT NULL,
    Number            nvarchar(24)               NOT NULL,
    Currency          nvarchar(3)                NOT NULL,
    Balance           decimal(18,2)              NOT NULL,
    OpenedAt          datetime2                  NOT NULL,
    RowVersion        rowversion                 NOT NULL,
    CONSTRAINT PK_BankAccounts PRIMARY KEY (Id),
    CONSTRAINT UQ_BankAccounts_Number UNIQUE (Number),
    CONSTRAINT UQ_BankAccounts_Currency UNIQUE (Currency)
);

-- Заявки (Applications)
CREATE TABLE dbo.Applications
(
    Id                int IDENTITY(1,1)          NOT NULL,
    ClientId          int                        NOT NULL,
    Type              int                        NOT NULL,
    ServiceId         int                        NULL,
    Currency          nvarchar(3)                NULL,
    ClientComment     nvarchar(300)              NULL,
    Status            int                        NOT NULL,
    OperatorId        int                        NULL,
    OperatorComment   nvarchar(300)              NULL,
    CreatedAt         datetime2                  NOT NULL,
    UpdatedAt         datetime2                  NOT NULL,
    DecidedAt         datetime2                  NULL,
    CONSTRAINT PK_Applications PRIMARY KEY (Id)
);

-- Операции (Transactions)
CREATE TABLE dbo.Transactions
(
    Id                int IDENTITY(1,1)          NOT NULL,
    Type              int                        NOT NULL,
    FromAccountId     int                        NULL,
    ToAccountId       int                        NULL,
    FromBankAccountId int                        NULL,
    ToBankAccountId   int                        NULL,
    Amount            decimal(18,2)              NOT NULL,
    Currency          nvarchar(3)                NOT NULL,
    Purpose           nvarchar(140)              NULL,
    Status            int                        NOT NULL,
    RejectReason      nvarchar(100)              NULL,
    FromBalanceAfter  decimal(18,2)              NULL,
    ToBalanceAfter    decimal(18,2)              NULL,
    InitiatedByUserId int                        NOT NULL,
    PayeeId           int                        NULL,
    PayerAccount      nvarchar(30)               NULL,
    CreatedAt         datetime2                  NOT NULL,
    RequestKey        nvarchar(64)               NULL,
    CONSTRAINT PK_Transactions PRIMARY KEY (Id),
    CONSTRAINT CK_Transactions_Amount CHECK ([Amount] > 0)
);

-- Начисления за сервисы (ServiceCharges)
CREATE TABLE dbo.ServiceCharges
(
    Id                int IDENTITY(1,1)          NOT NULL,
    ClientServiceId   int                        NOT NULL,
    Amount            decimal(18,2)              NOT NULL,
    Currency          nvarchar(3)                NOT NULL,
    PeriodStart       datetime2                  NOT NULL,
    PeriodEnd         datetime2                  NOT NULL,
    Status            int                        NOT NULL,
    FailureReason     nvarchar(100)              NULL,
    TransactionId     int                        NULL,
    CreatedAt         datetime2                  NOT NULL,
    CONSTRAINT PK_ServiceCharges PRIMARY KEY (Id),
    CONSTRAINT CK_ServiceCharges_Amount CHECK ([Amount] >= 0)
);

-- Уведомления (Notifications)
CREATE TABLE dbo.Notifications
(
    Id                int IDENTITY(1,1)          NOT NULL,
    UserId            int                        NOT NULL,
    Type              int                        NOT NULL,
    Title             nvarchar(100)              NOT NULL,
    Message           nvarchar(400)              NOT NULL,
    IsRead            bit DEFAULT (0)            NOT NULL,
    Channel           int DEFAULT (1)            NOT NULL,
    CreatedAt         datetime2                  NOT NULL,
    CONSTRAINT PK_Notifications PRIMARY KEY (Id)
);

-- Журнал аудита (AuditLogs)
CREATE TABLE dbo.AuditLogs
(
    Id                bigint IDENTITY(1,1)       NOT NULL,
    UserId            int                        NULL,
    Login             nvarchar(20)               NULL,
    Action            nvarchar(40)               NOT NULL,
    Entity            nvarchar(30)               NULL,
    EntityId          nvarchar(30)               NULL,
    Details           nvarchar(500)              NULL,
    Result            int                        NOT NULL,
    IpAddress         nvarchar(45)               NOT NULL,
    CreatedAt         datetime2                  NOT NULL,
    CONSTRAINT PK_AuditLogs PRIMARY KEY (Id)
);

-- Коды подтверждения (OtpCodes)
CREATE TABLE dbo.OtpCodes
(
    Id                int IDENTITY(1,1)          NOT NULL,
    UserId            int                        NOT NULL,
    Code              nvarchar(6)                NOT NULL,
    Purpose           nvarchar(16)               NOT NULL,
    Amount            decimal(18,2)              NOT NULL,
    Target            nvarchar(64)               NOT NULL,
    Attempts          int DEFAULT (0)            NOT NULL,
    IsUsed            bit DEFAULT (0)            NOT NULL,
    CreatedAt         datetime2                  NOT NULL,
    ExpiresAt         datetime2                  NOT NULL,
    CONSTRAINT PK_OtpCodes PRIMARY KEY (Id),
    CONSTRAINT CK_OtpCodes_Attempts CHECK ([Attempts] >= 0)
);

-- Поставщики услуг (Payees)
CREATE TABLE dbo.Payees
(
    Id                int IDENTITY(1,1)          NOT NULL,
    Code              nvarchar(10)               NOT NULL,
    Name              nvarchar(80)               NOT NULL,
    Category          nvarchar(30)               NOT NULL,
    Description       nvarchar(200)              NULL,
    IsActive          bit DEFAULT (1)            NOT NULL,
    CreatedAt         datetime2                  NOT NULL,
    CONSTRAINT PK_Payees PRIMARY KEY (Id),
    CONSTRAINT UQ_Payees_Code UNIQUE (Code),
    CONSTRAINT UQ_Payees_Name UNIQUE (Name)
);

-- Шаблоны платежей (PaymentTemplates)
CREATE TABLE dbo.PaymentTemplates
(
    Id                int IDENTITY(1,1)          NOT NULL,
    ClientId          int                        NOT NULL,
    PayeeId           int                        NOT NULL,
    PayerAccount      nvarchar(30)               NOT NULL,
    Amount            decimal(18,2)              NULL,
    CreatedAt         datetime2                  NOT NULL,
    UpdatedAt         datetime2                  NOT NULL,
    CONSTRAINT PK_PaymentTemplates PRIMARY KEY (Id)
);

-- Автоплатежи (AutoPayments)
CREATE TABLE dbo.AutoPayments
(
    Id                int IDENTITY(1,1)          NOT NULL,
    ClientId          int                        NOT NULL,
    AccountId         int                        NOT NULL,
    PayeeId           int                        NOT NULL,
    PayerAccount      nvarchar(30)               NOT NULL,
    Amount            decimal(18,2)              NOT NULL,
    PeriodDays        int                        NOT NULL,
    NextRunAt         datetime2                  NOT NULL,
    LastRunAt         datetime2                  NULL,
    LastResult        nvarchar(100)              NULL,
    IsActive          bit                        NOT NULL,
    CreatedAt         datetime2                  NOT NULL,
    CONSTRAINT PK_AutoPayments PRIMARY KEY (Id)
);

-- Виртуальные карты (Cards)
CREATE TABLE dbo.Cards
(
    Id                int IDENTITY(1,1)          NOT NULL,
    ClientId          int                        NOT NULL,
    AccountId         int                        NOT NULL,
    Number            nvarchar(16)               NOT NULL,
    HolderName        nvarchar(100)              NOT NULL,
    ExpiresAt         datetime2                  NOT NULL,
    Status            int DEFAULT (1)            NOT NULL,
    BlockReason       nvarchar(100)              NULL,
    CvvHash           nvarchar(200)              NOT NULL,
    CreatedAt         datetime2                  NOT NULL,
    CONSTRAINT PK_Cards PRIMARY KEY (Id),
    CONSTRAINT UQ_Cards_Number UNIQUE (Number)
);

-- Внешние ключи
ALTER TABLE dbo.Clients
    ADD CONSTRAINT FK_Clients_Users_UserId
    FOREIGN KEY (UserId) REFERENCES dbo.Users (Id);
ALTER TABLE dbo.Clients
    ADD CONSTRAINT FK_Clients_Users_VerifiedByUserId
    FOREIGN KEY (VerifiedByUserId) REFERENCES dbo.Users (Id);
ALTER TABLE dbo.ClientServices
    ADD CONSTRAINT FK_ClientServices_Clients_ClientId
    FOREIGN KEY (ClientId) REFERENCES dbo.Clients (Id);
ALTER TABLE dbo.ClientServices
    ADD CONSTRAINT FK_ClientServices_Services_ServiceId
    FOREIGN KEY (ServiceId) REFERENCES dbo.Services (Id);
ALTER TABLE dbo.ServiceCharges
    ADD CONSTRAINT FK_ServiceCharges_ClientServices_ClientServiceId
    FOREIGN KEY (ClientServiceId) REFERENCES dbo.ClientServices (Id);
ALTER TABLE dbo.ServiceCharges
    ADD CONSTRAINT FK_ServiceCharges_Transactions_TransactionId
    FOREIGN KEY (TransactionId) REFERENCES dbo.Transactions (Id) ON DELETE SET NULL;
ALTER TABLE dbo.Accounts
    ADD CONSTRAINT FK_Accounts_Clients_ClientId
    FOREIGN KEY (ClientId) REFERENCES dbo.Clients (Id);
ALTER TABLE dbo.Applications
    ADD CONSTRAINT FK_Applications_Clients_ClientId
    FOREIGN KEY (ClientId) REFERENCES dbo.Clients (Id);
ALTER TABLE dbo.Applications
    ADD CONSTRAINT FK_Applications_Services_ServiceId
    FOREIGN KEY (ServiceId) REFERENCES dbo.Services (Id);
ALTER TABLE dbo.Applications
    ADD CONSTRAINT FK_Applications_Users_OperatorId
    FOREIGN KEY (OperatorId) REFERENCES dbo.Users (Id);
ALTER TABLE dbo.PaymentTemplates
    ADD CONSTRAINT FK_PaymentTemplates_Clients_ClientId
    FOREIGN KEY (ClientId) REFERENCES dbo.Clients (Id);
ALTER TABLE dbo.PaymentTemplates
    ADD CONSTRAINT FK_PaymentTemplates_Payees_PayeeId
    FOREIGN KEY (PayeeId) REFERENCES dbo.Payees (Id);
ALTER TABLE dbo.AutoPayments
    ADD CONSTRAINT FK_AutoPayments_Clients_ClientId
    FOREIGN KEY (ClientId) REFERENCES dbo.Clients (Id);
ALTER TABLE dbo.AutoPayments
    ADD CONSTRAINT FK_AutoPayments_Accounts_AccountId
    FOREIGN KEY (AccountId) REFERENCES dbo.Accounts (Id);
ALTER TABLE dbo.AutoPayments
    ADD CONSTRAINT FK_AutoPayments_Payees_PayeeId
    FOREIGN KEY (PayeeId) REFERENCES dbo.Payees (Id);
ALTER TABLE dbo.Cards
    ADD CONSTRAINT FK_Cards_Clients_ClientId
    FOREIGN KEY (ClientId) REFERENCES dbo.Clients (Id);
ALTER TABLE dbo.Cards
    ADD CONSTRAINT FK_Cards_Accounts_AccountId
    FOREIGN KEY (AccountId) REFERENCES dbo.Accounts (Id);
ALTER TABLE dbo.Transactions
    ADD CONSTRAINT FK_Transactions_Accounts_FromAccountId
    FOREIGN KEY (FromAccountId) REFERENCES dbo.Accounts (Id);
ALTER TABLE dbo.Transactions
    ADD CONSTRAINT FK_Transactions_Accounts_ToAccountId
    FOREIGN KEY (ToAccountId) REFERENCES dbo.Accounts (Id);
ALTER TABLE dbo.Transactions
    ADD CONSTRAINT FK_Transactions_BankAccounts_FromBankAccountId
    FOREIGN KEY (FromBankAccountId) REFERENCES dbo.BankAccounts (Id);
ALTER TABLE dbo.Transactions
    ADD CONSTRAINT FK_Transactions_BankAccounts_ToBankAccountId
    FOREIGN KEY (ToBankAccountId) REFERENCES dbo.BankAccounts (Id);
ALTER TABLE dbo.Transactions
    ADD CONSTRAINT FK_Transactions_Users_InitiatedByUserId
    FOREIGN KEY (InitiatedByUserId) REFERENCES dbo.Users (Id);
ALTER TABLE dbo.Transactions
    ADD CONSTRAINT FK_Transactions_Payees_PayeeId
    FOREIGN KEY (PayeeId) REFERENCES dbo.Payees (Id);
ALTER TABLE dbo.Notifications
    ADD CONSTRAINT FK_Notifications_Users_UserId
    FOREIGN KEY (UserId) REFERENCES dbo.Users (Id);
ALTER TABLE dbo.OtpCodes
    ADD CONSTRAINT FK_OtpCodes_Users_UserId
    FOREIGN KEY (UserId) REFERENCES dbo.Users (Id);
ALTER TABLE dbo.AuditLogs
    ADD CONSTRAINT FK_AuditLogs_Users_UserId
    FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE SET NULL;

-- Индексы
CREATE INDEX IX_Clients_Verification
    ON dbo.Clients (Verification);
CREATE INDEX IX_Clients_VerifiedByUserId
    ON dbo.Clients (VerifiedByUserId);
CREATE UNIQUE INDEX UX_ClientServices_ClientId_ServiceId
    ON dbo.ClientServices (ClientId, ServiceId)
    WHERE [Status] = 1;
CREATE INDEX IX_ClientServices_Status_NextChargeAt
    ON dbo.ClientServices (Status, NextChargeAt);
CREATE INDEX IX_ServiceCharges_ClientServiceId_CreatedAt
    ON dbo.ServiceCharges (ClientServiceId, CreatedAt);
CREATE INDEX IX_ServiceCharges_CreatedAt
    ON dbo.ServiceCharges (CreatedAt);
CREATE INDEX IX_Applications_Status_CreatedAt
    ON dbo.Applications (Status, CreatedAt);
CREATE INDEX IX_Payees_Category_IsActive
    ON dbo.Payees (Category, IsActive);
CREATE UNIQUE INDEX UX_PaymentTemplates_Client_Payee_Account
    ON dbo.PaymentTemplates (ClientId, PayeeId, PayerAccount);
CREATE UNIQUE INDEX UX_AutoPayments_Client_Payee_Account
    ON dbo.AutoPayments (ClientId, PayeeId, PayerAccount);
CREATE INDEX IX_AutoPayments_IsActive_NextRunAt
    ON dbo.AutoPayments (IsActive, NextRunAt);
CREATE INDEX IX_Cards_ClientId_CreatedAt
    ON dbo.Cards (ClientId, CreatedAt);
CREATE INDEX IX_Cards_AccountId_Status
    ON dbo.Cards (AccountId, Status);
CREATE INDEX IX_Transactions_FromAccountId_CreatedAt
    ON dbo.Transactions (FromAccountId, CreatedAt);
CREATE INDEX IX_Transactions_ToAccountId_CreatedAt
    ON dbo.Transactions (ToAccountId, CreatedAt);
CREATE INDEX IX_Transactions_FromBankAccountId_CreatedAt
    ON dbo.Transactions (FromBankAccountId, CreatedAt);
CREATE INDEX IX_Transactions_ToBankAccountId_CreatedAt
    ON dbo.Transactions (ToBankAccountId, CreatedAt);
CREATE INDEX IX_Transactions_PayeeId_CreatedAt
    ON dbo.Transactions (PayeeId, CreatedAt);
CREATE UNIQUE INDEX UX_Transactions_InitiatedByUserId_RequestKey
    ON dbo.Transactions (InitiatedByUserId, RequestKey)
    WHERE [RequestKey] IS NOT NULL;
CREATE INDEX IX_Notifications_UserId_IsRead
    ON dbo.Notifications (UserId, IsRead);
CREATE INDEX IX_Notifications_UserId_Channel_CreatedAt
    ON dbo.Notifications (UserId, Channel, CreatedAt);
CREATE INDEX IX_OtpCodes_UserId_IsUsed
    ON dbo.OtpCodes (UserId, IsUsed);
CREATE INDEX IX_OtpCodes_UserId_CreatedAt
    ON dbo.OtpCodes (UserId, CreatedAt);
CREATE INDEX IX_AuditLogs_CreatedAt
    ON dbo.AuditLogs (CreatedAt);
