-- Migration: Tạo bảng dùng chung lưu kế hoạch Cân thêm (Outlist) trên SQL Server
-- Phiên bản app: 27.5.0.15+
-- Tương thích: SQL Server 2008 (10.0.1600.22) trở lên.
-- Lưu ý: Không sửa đổi bảng dbo.Weigh_Chemical hay bất kỳ bảng ERP nào.

IF OBJECT_ID('dbo.Weigh_Chemical_ExtraPlan', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Weigh_Chemical_ExtraPlan (
        PlanKey         NVARCHAR(300)  NOT NULL,
        Scope           NVARCHAR(200)  NOT NULL,
        ChemicalID      NVARCHAR(100)  NOT NULL,
        ChemicalName    NVARCHAR(250)  NOT NULL,
        BatchNo         INT            NOT NULL,
        LotStart        INT            NOT NULL,
        TargetKg        DECIMAL(18, 6) NOT NULL,
        RecipeSignature NVARCHAR(MAX)  NOT NULL,
        CreatedBy       NVARCHAR(50)   NULL,
        CreatedMachine  NVARCHAR(50)   NULL,
        CreatedAt       DATETIME       NOT NULL CONSTRAINT DF_Weigh_Chemical_ExtraPlan_CreatedAt DEFAULT (GETDATE()),
        CONSTRAINT PK_Weigh_Chemical_ExtraPlan PRIMARY KEY CLUSTERED (PlanKey)
    );
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID('dbo.Weigh_Chemical_ExtraPlan')
      AND name = 'IX_Weigh_Chemical_ExtraPlan_Scope_BatchNo'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_Weigh_Chemical_ExtraPlan_Scope_BatchNo
        ON dbo.Weigh_Chemical_ExtraPlan (Scope, BatchNo)
        INCLUDE (ChemicalID, ChemicalName, LotStart, TargetKg);
END;
GO
