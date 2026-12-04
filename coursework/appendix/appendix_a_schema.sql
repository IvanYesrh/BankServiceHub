/* Приложение А. Основные таблицы схемы БД BankServiceHub (T-SQL) */
CREATE TABLE dbo.Users (
  Id                int IDENTITY(1,1) PRIMARY KEY,
  Login             nvarchar(20) NOT NULL UNIQUE,
  PasswordHash      nvarchar(200) NOT NULL,
  Role              int NOT NULL,
  Status            int NOT NULL DEFAULT (1),
  FullName          nvarchar(100) NOT NULL,
  FailedAttempts    int NOT NULL DEFAULT (0),
  LockedUntil       datetime2 NULL,
  CreatedAt         datetime2 NOT NULL,
  LastLoginAt       datetime2 NULL
);
CREATE TABLE dbo.Clients (
  Id                int IDENTITY(1,1) PRIMARY KEY,
  UserId            int NOT NULL UNIQUE REFERENCES dbo.Users(Id),
  Passport          nvarchar(9) NOT NULL UNIQUE,
  BirthDate         date NOT NULL,
  Phone             nvarchar(13) NOT NULL UNIQUE,
  Email             nvarchar(100) NOT NULL,
  Address           nvarchar(200) NULL,
  CreatedAt         datetime2 NOT NULL,
  Verification      int NOT NULL DEFAULT (1),
  VerifiedAt        datetime2 NULL,
  VerifiedByUserId  int NULL REFERENCES dbo.Users(Id)
);
CREATE TABLE dbo.Services (
  Id                int IDENTITY(1,1) PRIMARY KEY,
  Name              nvarchar(80) NOT NULL UNIQUE,
  Description       nvarchar(500) NOT NULL,
  Category          nvarchar(30) NOT NULL,
  MonthlyFee        decimal(10,2) NOT NULL,
  Requirements      nvarchar(300) NULL,
  IsActive          bit NOT NULL,
  CreatedAt         datetime2 NOT NULL,
  UpdatedAt         datetime2 NOT NULL,
  CONSTRAINT CK_Services_MonthlyFee CHECK ([MonthlyFee] >= 0)
);
CREATE TABLE dbo.ClientServices (
  Id                int IDENTITY(1,1) PRIMARY KEY,
  ClientId          int NOT NULL REFERENCES dbo.Clients(Id),
  ServiceId         int NOT NULL REFERENCES dbo.Services(Id),
  Status            int NOT NULL,
  ConnectedAt       datetime2 NOT NULL,
  DisconnectedAt    datetime2 NULL,
  LastChargedAt     datetime2 NULL,
  NextChargeAt      datetime2 NULL
);
CREATE TABLE dbo.Accounts (
  Id                int IDENTITY(1,1) PRIMARY KEY,
  ClientId          int NOT NULL REFERENCES dbo.Clients(Id),
  Number            nvarchar(24) NOT NULL UNIQUE,
  Currency          nvarchar(3) NOT NULL,
  Balance           decimal(18,2) NOT NULL,
  DailyLimit        decimal(18,2) NOT NULL,
  OpenedAt          datetime2 NOT NULL,
  RowVersion        rowversion NOT NULL,
  CONSTRAINT CK_Accounts_Balance CHECK ([Balance] >= 0),
  CONSTRAINT CK_Accounts_DailyLimit CHECK ([DailyLimit] > 0)
);
CREATE TABLE dbo.Applications (
  Id                int IDENTITY(1,1) PRIMARY KEY,
  ClientId          int NOT NULL REFERENCES dbo.Clients(Id),
  Type              int NOT NULL,
  ServiceId         int NULL REFERENCES dbo.Services(Id),
  Currency          nvarchar(3) NULL,
  ClientComment     nvarchar(300) NULL,
  Status            int NOT NULL,
  OperatorId        int NULL REFERENCES dbo.Users(Id),
  OperatorComment   nvarchar(300) NULL,
  CreatedAt         datetime2 NOT NULL,
  UpdatedAt         datetime2 NOT NULL,
  DecidedAt         datetime2 NULL
);
CREATE TABLE dbo.Transactions (
  Id                int IDENTITY(1,1) PRIMARY KEY,
  Type              int NOT NULL,
  FromAccountId     int NULL REFERENCES dbo.Accounts(Id),
  ToAccountId       int NULL REFERENCES dbo.Accounts(Id),
  Amount            decimal(18,2) NOT NULL,
  Currency          nvarchar(3) NOT NULL,
  Purpose           nvarchar(140) NULL,
  Status            int NOT NULL,
  RejectReason      nvarchar(100) NULL,
  FromBalanceAfter  decimal(18,2) NULL,
  ToBalanceAfter    decimal(18,2) NULL,
  InitiatedByUserId int NOT NULL REFERENCES dbo.Users(Id),
  PayeeId           int NULL REFERENCES dbo.Payees(Id),
  PayerAccount      nvarchar(30) NULL,
  CreatedAt         datetime2 NOT NULL,
  RequestKey        nvarchar(64) NULL,
  CONSTRAINT CK_Transactions_Amount CHECK ([Amount] > 0)
);
CREATE TABLE dbo.Cards (
  Id                int IDENTITY(1,1) PRIMARY KEY,
  ClientId          int NOT NULL REFERENCES dbo.Clients(Id),
  AccountId         int NOT NULL REFERENCES dbo.Accounts(Id),
  Number            nvarchar(16) NOT NULL UNIQUE,
  HolderName        nvarchar(100) NOT NULL,
  ExpiresAt         datetime2 NOT NULL,
  Status            int NOT NULL DEFAULT (1),
  BlockReason       nvarchar(100) NULL,
  CvvHash           nvarchar(200) NOT NULL,
  CreatedAt         datetime2 NOT NULL
);

CREATE UNIQUE INDEX UX_ClientServices_Active
  ON dbo.ClientServices (ClientId, ServiceId) WHERE [Status] = 1;
CREATE UNIQUE INDEX UX_Transactions_RequestKey
  ON dbo.Transactions (InitiatedByUserId, RequestKey) WHERE [RequestKey] IS NOT NULL;
