-- Run manually in the intended application database, after backup and while weighing is stopped.
-- This change preserves all records and the existing 0/1 values. Normal weighing remains default 0.
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 10000;
BEGIN TRY
    IF DB_NAME() IN ('master','model','msdb','tempdb') OR OBJECT_ID('dbo.Weigh_Chemical','U') IS NULL
        RAISERROR('Select the intended Weigh_Chemical database.',16,1);
    IF COL_LENGTH('dbo.Weigh_Chemical','BatchNo') IS NULL AND COL_LENGTH('dbo.Weigh_Chemical','SplitBatchNo') IS NULL
        RAISERROR('BatchNo or LVL SplitBatchNo must exist. No batch column is renamed by this script.',16,1);
    BEGIN TRANSACTION;
    DECLARE @Type sysname;
    SELECT @Type=t.name FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id
      WHERE c.object_id=OBJECT_ID('dbo.Weigh_Chemical') AND c.name='Is_Extra';
    IF @Type IS NULL
        ALTER TABLE dbo.Weigh_Chemical ADD Is_Extra tinyint NULL DEFAULT(0);
    ELSE IF @Type='bit'
    BEGIN
        DECLARE @DefaultName sysname,@DefaultSql nvarchar(max),@Nullable bit,@Sql nvarchar(max);
        SELECT @DefaultName=d.name,@DefaultSql=d.definition,@Nullable=c.is_nullable
        FROM sys.columns c LEFT JOIN sys.default_constraints d ON d.object_id=c.default_object_id
        WHERE c.object_id=OBJECT_ID('dbo.Weigh_Chemical') AND c.name='Is_Extra';
        IF @DefaultName IS NOT NULL
        BEGIN
            SET @Sql=N'ALTER TABLE dbo.Weigh_Chemical DROP CONSTRAINT '+QUOTENAME(@DefaultName);
            EXEC sys.sp_executesql @Sql;
        END;
        SET @Sql=N'ALTER TABLE dbo.Weigh_Chemical ALTER COLUMN Is_Extra tinyint '+CASE WHEN @Nullable=1 THEN N'NULL' ELSE N'NOT NULL' END;
        EXEC sys.sp_executesql @Sql;
        IF @DefaultName IS NOT NULL
        BEGIN
            SET @Sql=N'ALTER TABLE dbo.Weigh_Chemical ADD CONSTRAINT '+QUOTENAME(@DefaultName)+N' DEFAULT '+@DefaultSql+N' FOR Is_Extra';
            EXEC sys.sp_executesql @Sql;
        END;
    END
    ELSE IF @Type NOT IN ('tinyint','smallint','int')
        RAISERROR('Unsupported Is_Extra type; review schema manually.',16,1);
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    DECLARE @Message nvarchar(2048)=ERROR_MESSAGE(); RAISERROR('%s',16,1,@Message);
END CATCH;
SET LOCK_TIMEOUT -1;
