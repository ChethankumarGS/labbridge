-- LabBridge schema for SQL Server.
CREATE TABLE dbo.Specimens (
    Barcode      NVARCHAR(32)  NOT NULL PRIMARY KEY,
    PatientId    NVARCHAR(64)  NOT NULL,
    PatientName  NVARCHAR(128) NOT NULL,
    TestCode     NVARCHAR(32)  NOT NULL,
    TestName     NVARCHAR(128) NOT NULL,
    Status       NVARCHAR(32)  NOT NULL,
    CreatedUtc   DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.Observations (
    Id             INT IDENTITY(1,1) PRIMARY KEY,
    Barcode        NVARCHAR(32)  NOT NULL REFERENCES dbo.Specimens(Barcode),
    Code           NVARCHAR(32)  NOT NULL,
    Name           NVARCHAR(128) NOT NULL,
    Value          NVARCHAR(64)  NOT NULL,
    Units          NVARCHAR(32)  NOT NULL,
    ReferenceRange NVARCHAR(64)  NOT NULL,
    Flag           NVARCHAR(16)  NOT NULL,
    Status         NVARCHAR(8)   NOT NULL,
    PostedUtc      DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_Observations_Barcode ON dbo.Observations (Barcode);

-- Append-only chain-of-custody log. (Barcode, Seq) is unique so two writers cannot fork a chain.
CREATE TABLE dbo.AuditLog (
    Barcode      NVARCHAR(32)  NOT NULL REFERENCES dbo.Specimens(Barcode),
    Seq          INT           NOT NULL,
    Action       NVARCHAR(64)  NOT NULL,
    Actor        NVARCHAR(64)  NOT NULL,
    Detail       NVARCHAR(512) NOT NULL,
    TimestampUtc DATETIME2(0)  NOT NULL,
    PrevHash     CHAR(64)      NOT NULL,
    Hash         CHAR(64)      NOT NULL,
    CONSTRAINT PK_AuditLog PRIMARY KEY (Barcode, Seq)
);
GO

CREATE VIEW dbo.vw_SpecimenSummary AS
SELECT s.Barcode, s.PatientId, s.TestCode, s.Status,
       (SELECT COUNT(*) FROM dbo.Observations o WHERE o.Barcode = s.Barcode) AS ObservationCount,
       (SELECT COUNT(*) FROM dbo.AuditLog a WHERE a.Barcode = s.Barcode)     AS AuditEntries
FROM dbo.Specimens s;
GO
