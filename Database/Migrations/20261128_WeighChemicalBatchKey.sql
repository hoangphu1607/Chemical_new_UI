/* Run in the intended application database after backup, while weighing is stopped.
   Current schema uses BatchNo. Legacy SplitBatchNo can be selected explicitly.
   Target: existing identity ID is the clustered PK, with a UNIQUE key per batch.
   No DROP TABLE, reseeding, deletion, weight update or automatic application execution.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 10000;
DECLARE @BatchColumn sysname = N'BatchNo';
DECLARE @ObjectId int = OBJECT_ID(N'dbo.Weigh_Chemical', N'U');
DECLARE @PkName sysname, @PkIndex int, @Filegroup sysname, @PkOnId bit;
DECLARE @Rows bigint, @Sql nvarchar(max);
BEGIN TRY
    IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb') OR @ObjectId IS NULL
        RAISERROR(N'Select the intended application database containing dbo.Weigh_Chemical.',16,1);
    IF @BatchColumn NOT IN (N'SplitBatchNo',N'BatchNo') OR NOT EXISTS (
        SELECT 1 FROM sys.columns WHERE object_id=@ObjectId AND name=@BatchColumn AND system_type_id=56)
        RAISERROR(N'The batch column must already exist and have SQL type int.',16,1);
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id=@ObjectId AND name=N'ID'
        AND system_type_id=127 AND is_identity=1 AND is_nullable=0)
        RAISERROR(N'Expected the existing ID bigint IDENTITY NOT NULL column.',16,1);
    BEGIN TRANSACTION;
    SELECT @Rows=COUNT_BIG(*) FROM dbo.Weigh_Chemical WITH (TABLOCKX,HOLDLOCK);
    IF EXISTS (SELECT 1 FROM sys.triggers WHERE parent_id=@ObjectId AND is_disabled=0)
        RAISERROR(N'Enabled table triggers require review before changing historical batch values.',16,1);
    SELECT @PkName=i.name,@PkIndex=i.index_id,@Filegroup=ds.name
    FROM sys.indexes i JOIN sys.data_spaces ds ON ds.data_space_id=i.data_space_id AND ds.type='FG'
    WHERE i.object_id=@ObjectId AND i.is_primary_key=1 AND i.type=1;
    IF @PkName IS NULL
        RAISERROR(N'Expected a clustered primary key on a regular filegroup. Review schema manually.',16,1);
    SET @PkOnId=0;
    IF (SELECT COUNT(*) FROM sys.index_columns WHERE object_id=@ObjectId AND index_id=@PkIndex AND key_ordinal>0)=1
       AND EXISTS (SELECT 1 FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
                   WHERE ic.object_id=@ObjectId AND ic.index_id=@PkIndex AND ic.key_ordinal=1 AND c.name=N'ID')
        SET @PkOnId=1;
    IF @PkOnId=0
    BEGIN
        IF (SELECT COUNT(*) FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
            WHERE ic.object_id=@ObjectId AND ic.index_id=@PkIndex AND ic.key_ordinal>0
              AND c.name IN (N'ChemicalID',N'Factory',N'ReportTime',N'ReportDate',N'ChemicalID_S'))<>5
           OR EXISTS (SELECT 1 FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
            WHERE ic.object_id=@ObjectId AND ic.index_id=@PkIndex AND ic.key_ordinal>0
              AND c.name NOT IN (N'ChemicalID',N'Factory',N'ReportTime',N'ReportDate',N'ChemicalID_S',@BatchColumn))
            RAISERROR(N'Unexpected legacy primary key. No schema changes made.',16,1);
        IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE referenced_object_id=@ObjectId AND key_index_id=@PkIndex)
            RAISERROR(N'Foreign keys reference the legacy key. Review those references first.',16,1);
    END;
    IF EXISTS (SELECT 1 FROM sys.indexes i WHERE i.object_id=@ObjectId AND i.is_unique=1 AND i.index_id<>@PkIndex
        AND i.is_disabled=0 AND i.is_hypothetical=0 AND NOT EXISTS (
            SELECT 1 FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
            WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0
              AND c.name NOT IN (N'ChemicalID',N'Factory',N'ReportTime',N'ReportDate',N'ChemicalID_S',N'Stage')))
        RAISERROR(N'Another unique business index would block split batches. Review it first.',16,1);
    IF EXISTS (SELECT ID FROM dbo.Weigh_Chemical GROUP BY ID HAVING COUNT_BIG(*)>1)
        RAISERROR(N'Duplicate IDs found. No IDs will be regenerated automatically.',16,1);
    SET @Sql=N'IF EXISTS (SELECT 1 FROM dbo.Weigh_Chemical WHERE '+QUOTENAME(@BatchColumn)+N'<1)
        RAISERROR(N''Invalid batch number below 1. No changes made.'',16,1);
        IF EXISTS (SELECT 1 FROM dbo.Weigh_Chemical GROUP BY ChemicalID,Factory,ReportTime,ReportDate,ChemicalID_S,
            ISNULL('+QUOTENAME(@BatchColumn)+N',1) HAVING COUNT_BIG(*)>1)
        RAISERROR(N''Duplicate business batches found. Review records without deleting them.'',16,1);
        UPDATE dbo.Weigh_Chemical SET '+QUOTENAME(@BatchColumn)+N'=1 WHERE '+QUOTENAME(@BatchColumn)+N' IS NULL;
        ALTER TABLE dbo.Weigh_Chemical ALTER COLUMN '+QUOTENAME(@BatchColumn)+N' int NOT NULL;';
    EXEC sys.sp_executesql @Sql;
    IF @PkOnId=0
    BEGIN
        SET @Sql=N'ALTER TABLE dbo.Weigh_Chemical DROP CONSTRAINT '+QUOTENAME(@PkName)+N';
            ALTER TABLE dbo.Weigh_Chemical ADD CONSTRAINT '+QUOTENAME(@PkName)+N'
            PRIMARY KEY CLUSTERED (ID) WITH (IGNORE_DUP_KEY=OFF) ON '+QUOTENAME(@Filegroup)+N';';
        EXEC sys.sp_executesql @Sql;
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes i WHERE i.object_id=@ObjectId AND i.is_unique=1
        AND i.is_disabled=0 AND i.is_hypothetical=0 AND i.has_filter=0
        AND (SELECT COUNT(*) FROM sys.index_columns WHERE object_id=i.object_id AND index_id=i.index_id AND key_ordinal>0)=6
        AND NOT EXISTS (SELECT 1 FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
            WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0
              AND c.name NOT IN (N'ChemicalID',N'Factory',N'ReportTime',N'ReportDate',N'ChemicalID_S',@BatchColumn)))
    BEGIN
        SET @Sql=N'ALTER TABLE dbo.Weigh_Chemical ADD CONSTRAINT UQ_Weigh_Chemical_Batch UNIQUE NONCLUSTERED
            (ChemicalID,Factory,ReportTime,ReportDate,ChemicalID_S,'+QUOTENAME(@BatchColumn)+N')
            WITH (IGNORE_DUP_KEY=OFF) ON '+QUOTENAME(@Filegroup)+N';';
        EXEC sys.sp_executesql @Sql;
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id=@ObjectId AND name=@BatchColumn AND default_object_id<>0)
    BEGIN
        SET @Sql=N'ALTER TABLE dbo.Weigh_Chemical ADD DEFAULT (1) FOR '+QUOTENAME(@BatchColumn)+N';';
        EXEC sys.sp_executesql @Sql;
    END;
    IF (SELECT COUNT_BIG(*) FROM dbo.Weigh_Chemical)<>@Rows
        RAISERROR(N'Row count changed unexpectedly. Rolling back.',16,1);
    COMMIT TRANSACTION;
    PRINT N'Complete: ID primary key, unique business batch, historical NULL batches set to 1.';
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    DECLARE @Error nvarchar(2048)=ERROR_MESSAGE();
    RAISERROR(N'%s',16,1,@Error);
END CATCH;
SET LOCK_TIMEOUT -1;
