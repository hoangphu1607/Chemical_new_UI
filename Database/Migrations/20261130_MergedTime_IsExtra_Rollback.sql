-- Optional schema rollback BEFORE any merged weighing has been recorded.
-- The original application can also run against tinyint; do not convert 2 back to bit (it would become 1).
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 10000;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @Rows bigint;
    SELECT @Rows=COUNT_BIG(*) FROM dbo.Weigh_Chemical WITH(TABLOCKX,HOLDLOCK);
    IF EXISTS(SELECT 1 FROM dbo.Weigh_Chemical WHERE Is_Extra NOT IN (0,1))
        RAISERROR('Merged records exist. Keep tinyint and roll back application code only; never discard merge markers.',16,1);
    DECLARE @DefaultName sysname,@DefaultSql nvarchar(max),@Nullable bit,@Sql nvarchar(max);
    SELECT @DefaultName=d.name,@DefaultSql=d.definition,@Nullable=c.is_nullable
    FROM sys.columns c LEFT JOIN sys.default_constraints d ON d.object_id=c.default_object_id
    WHERE c.object_id=OBJECT_ID('dbo.Weigh_Chemical') AND c.name='Is_Extra';
    IF @DefaultName IS NOT NULL
    BEGIN
        SET @Sql=N'ALTER TABLE dbo.Weigh_Chemical DROP CONSTRAINT '+QUOTENAME(@DefaultName);
        EXEC sys.sp_executesql @Sql;
    END;
    SET @Sql=N'ALTER TABLE dbo.Weigh_Chemical ALTER COLUMN Is_Extra bit '+CASE WHEN @Nullable=1 THEN N'NULL' ELSE N'NOT NULL' END;
    EXEC sys.sp_executesql @Sql;
    IF @DefaultName IS NOT NULL
    BEGIN
        SET @Sql=N'ALTER TABLE dbo.Weigh_Chemical ADD CONSTRAINT '+QUOTENAME(@DefaultName)+N' DEFAULT '+@DefaultSql+N' FOR Is_Extra';
        EXEC sys.sp_executesql @Sql;
    END;
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    DECLARE @Message nvarchar(2048)=ERROR_MESSAGE(); RAISERROR('%s',16,1,@Message);
END CATCH;
SET LOCK_TIMEOUT -1;
