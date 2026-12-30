// Integration tests write ONLY to a disposable LocalDB database with explicit files in artifacts.
// Usage: SplitBatchInsertTests.exe <new application.exe> <migration.sql> <artifact directory>
using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
internal static class SplitBatchInsertTests
{
    private static int checks;
    private static SqlConnection connection;
    private static Type helper, info;
    private static string migration;
    private static void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks++; }
    private static void Sql(string text) { using (var cmd = new SqlCommand(text, connection) { CommandTimeout = 30 }) cmd.ExecuteNonQuery(); }
    private static object Scalar(string text) { using (var cmd = new SqlCommand(text, connection)) return cmd.ExecuteScalar(); }
    private static void Factory(string name) { info.GetProperty("CurrentFactory").SetValue(null, Enum.Parse(info.GetNestedType("Factory"),name)); }
    private static void Schema(string column, bool idKey = false, bool uniqueBatch = true)
    {
        Sql("IF OBJECT_ID('dbo.BatchReference') IS NOT NULL DROP TABLE dbo.BatchReference; IF OBJECT_ID('dbo.Weigh_Chemical') IS NOT NULL DROP TABLE dbo.Weigh_Chemical;");
        Sql(@"CREATE TABLE dbo.Weigh_Chemical (
            ID bigint IDENTITY(1,1) NOT NULL, ReportDate smalldatetime NOT NULL, ReportTime nvarchar(150) NOT NULL,
            Factory nvarchar(50) NOT NULL, Stage varchar(250), ChemicalID nvarchar(250) NOT NULL,
            Weight decimal(18,4), Unit varchar(20), UserID varchar(10), UserDate smalldatetime, YN varchar(5),
            ChemicalID_S nvarchar(150) NOT NULL, Percentage decimal(18,4), IPLocal_Machine varchar(50),
            QrCode_Box varchar(100), Temp varchar(50), Humidity varchar(50)" +
            (column == null ? "" : ", ["+column+"] int NULL") +
            ", CONSTRAINT PK_Weigh_Chemical PRIMARY KEY CLUSTERED (" + (idKey ? "ID" : "ChemicalID,Factory,ReportTime,ReportDate,ChemicalID_S") + "));");
        if(idKey && uniqueBatch) Sql("CREATE UNIQUE INDEX UX_BusinessBatch ON dbo.Weigh_Chemical(ChemicalID,Factory,ReportTime,ReportDate,ChemicalID_S,["+column+"])");
        helper.GetField("_cachedHasBatchNo", BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,null);
    }
    private static bool Insert(int batch, decimal weight = 0.98m, string date = "2026-11-28", string time = "10h30-11h00", string factory = "B7", string unit = "KG", decimal? minimum = null, decimal? maximum = null)
    {
        var instance = Activator.CreateInstance(helper,true);
        try
        {
            var timing=System.Diagnostics.Stopwatch.StartNew();
            var task = (Task<bool>)helper.GetMethod("_Insert_Can").Invoke(instance,new object[]{
                date,time,factory,"C","WP01000258",weight,unit,"TEST","W216000152","3%","127.0.0.1",
                unit=="G"?weight/1000m:weight,maximum??((unit=="G"?weight/1000m:weight)+0.01m),minimum??((unit=="G"?weight/1000m:weight)-0.01m),"TEST-BATCH","25","60",batch});
            bool result=task.GetAwaiter().GetResult();
            Console.WriteLine("Insert LocalDB batch="+batch+" elapsedMs="+timing.ElapsedMilliseconds+" result="+result);
            return result;
        }
        finally { foreach(var name in new[]{"con","con2","con301"}) ((SqlConnection)helper.GetField(name).GetValue(instance)).Dispose(); }
    }
    private static bool CanWeigh(int batch)
    {
        var instance=Activator.CreateInstance(helper,true);
        try { return ((Task<bool>)helper.GetMethod("_Check_Weight").Invoke(instance,new object[]{"2026-11-28","10h30-11h00","B7","W216000152","WP01000258",batch})).GetAwaiter().GetResult(); }
        finally { foreach(var name in new[]{"con","con2","con301"}) ((SqlConnection)helper.GetField(name).GetValue(instance)).Dispose(); }
    }
    private static void Expect(Action action, string message)
    {
        try { action(); } catch(Exception e) { Check(e.ToString().Contains(message),"Expected: "+message+"; actual: "+e.GetBaseException().Message); return; }
        throw new Exception("Expected failure: "+message);
    }
    private static void Historical(string column, string value, string chemical="HISTORY")
    {
        Sql("INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,Weight,["+column+"]) VALUES('20261128','10h30-11h00','B7','"+chemical+"','W_TEST',0.5,"+value+")");
    }
    public static int Main(string[] args)
    {
        string directory=Path.GetFullPath(args[2]);
        string workspace=Path.GetFullPath(@"E:\Winform\Weigh_LVL\Dev_WeighChemical")+Path.DirectorySeparatorChar;
        if(!directory.StartsWith(workspace,StringComparison.OrdinalIgnoreCase)) throw new Exception("Artifacts must be inside the workspace");
        Directory.CreateDirectory(directory);
        string name="CodexSplitBatch_"+Guid.NewGuid().ToString("N");
        string masterString=@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Connect Timeout=10";
        var assembly=Assembly.LoadFrom(Path.GetFullPath(args[0]));
        helper=assembly.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");info=assembly.GetType("Weigh_Chemical_LVL.Cls.Info");
        var config=assembly.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect");
        migration=File.ReadAllText(args[1]);
        using(var master=new SqlConnection(masterString))
        {
            master.Open();
            try
            {
                string mdf=Path.Combine(directory,name+".mdf").Replace("'","''"),ldf=Path.Combine(directory,name+".ldf").Replace("'","''");
                using(var cmd=new SqlCommand("CREATE DATABASE ["+name+"] ON PRIMARY (NAME=N'"+name+"',FILENAME=N'"+mdf+"') LOG ON (NAME=N'"+name+"_log',FILENAME=N'"+ldf+"');ALTER DATABASE ["+name+"] SET COMPATIBILITY_LEVEL=100;",master))cmd.ExecuteNonQuery();
                var builder=new SqlConnectionStringBuilder(masterString){InitialCatalog=name};
                config.GetProperty("ReadConnection").GetSetMethod(true).Invoke(null,new object[]{builder.ConnectionString});
                using(connection=new SqlConnection(builder.ConnectionString))
                {
                    connection.Open();
                    Factory("LVL");Schema("SplitBatchNo",true,false);
                    Sql("ALTER TABLE dbo.Weigh_Chemical ADD Is_Extra tinyint NULL DEFAULT(0)");
                    Check(Insert(1)&&Insert(2),"LVL retains SplitBatchNo for n-1/n-2 with ID-only primary key");
                    Expect(()=>Insert(2),"Mẻ 2");
                    Check(!CanWeigh(1)&&!CanWeigh(2)&&CanWeigh(3),"LVL read path uses SplitBatchNo");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE SplitBatchNo IN(1,2) AND Is_Extra=0"))==2,"LVL preserves both batches and normal Is_Extra default");
                    Sql("UPDATE dbo.Weigh_Chemical SET SplitBatchNo=NULL WHERE SplitBatchNo=1");
                    Check(!CanWeigh(1),"LVL historical NULL still means batch 1");
                    Factory("LHG");Schema("BatchNo");Check(Insert(1),"n-1 stores normally");
                    try { Sql("INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,Weight,BatchNo) SELECT ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,0.98,2 FROM dbo.Weigh_Chemical"); throw new Exception("Expected legacy key conflict"); }
                    catch(SqlException e){Check(e.Number==2627,"Reproduced original SQL 2627 with n-2 under legacy key");}
                    Expect(()=>Insert(2),"chưa phân biệt số mẻ");Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical"))==1,"Legacy error does not overwrite n-1");
                    Historical("BatchNo","NULL");var id=Scalar("SELECT ID FROM dbo.Weigh_Chemical WHERE ChemicalID='WP01000258'");
                    Sql(migration);Check(Convert.ToInt32(Scalar("SELECT BatchNo FROM dbo.Weigh_Chemical WHERE ChemicalID='HISTORY'"))==1,"Historical NULL becomes batch 1");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM sys.index_columns ic JOIN sys.indexes i ON i.object_id=ic.object_id AND i.index_id=ic.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE i.object_id=OBJECT_ID('dbo.Weigh_Chemical') AND i.is_primary_key=1 AND ic.key_ordinal=1 AND c.name='ID'"))==1,"Primary key is existing identity ID");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM sys.index_columns ic JOIN sys.indexes i ON i.object_id=ic.object_id AND i.index_id=ic.index_id WHERE i.object_id=OBJECT_ID('dbo.Weigh_Chemical') AND i.is_primary_key=1 AND ic.key_ordinal>0"))==1,"Primary key has ID only");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.Weigh_Chemical') AND name='UQ_Weigh_Chemical_Batch' AND is_unique=1 AND ignore_dup_key=0"))==1,"Separate unique batch key rejects duplicates");
                    Check(Convert.ToInt64(Scalar("SELECT ID FROM dbo.Weigh_Chemical WHERE ChemicalID='WP01000258'"))==Convert.ToInt64(id),"Existing ID preserved");
                    Check(Convert.ToDecimal(Scalar("SELECT Weight FROM dbo.Weigh_Chemical WHERE ChemicalID='WP01000258'"))==0.98m,"Existing weighed amount preserved");
                    Check(Insert(2),"n-2 stores independently");Check(Insert(3,0.04m),"n-3 stores independently");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP01000258'"))==3,"All three weighed batches retained");
                    Expect(()=>Insert(2),"Mẻ 2");Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical"))==4,"Duplicate same batch remains rejected without overwrite");
                    Sql(migration);Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical"))==4,"Migration repeatable without data loss");
                    Sql("INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S) VALUES('20261128','10h30-11h00','B7','OLDCLIENT','W_TEST')");
                    Check(Convert.ToInt32(Scalar("SELECT BatchNo FROM dbo.Weigh_Chemical WHERE ChemicalID='OLDCLIENT'"))==1,"Older client omitting batch defaults to 1");
                    Expect(()=>Insert(0),"Số mẻ");
                    Schema(null);Check(Insert(1),"Legacy unsplit schema still stores batch 1");Expect(()=>Insert(2),"chưa có cột BatchNo");
                    Schema("BatchNo",true);Check(Insert(1)&&Insert(2),"Identity primary key with batch-aware unique key remains supported");
                    Factory("LHG");Schema("BatchNo");Check(Insert(1),"LHG uses BatchNo");Expect(()=>Insert(2),"BatchNo");
                    Sql(migration.Replace("DECLARE @BatchColumn sysname = N'BatchNo';","DECLARE @BatchColumn sysname = N'BatchNo';"));Check(Insert(2),"LHG batch 2 works with BatchNo key");
                    // Exact new schema: ID primary key only, BatchNo NOT NULL DEFAULT 1, Is_Extra DEFAULT 0.
                    Factory("LHG");Schema("BatchNo",true,false);
                    Sql("ALTER TABLE dbo.Weigh_Chemical ALTER COLUMN BatchNo int NOT NULL; ALTER TABLE dbo.Weigh_Chemical ADD CONSTRAINT DF_Weigh_Chemical_BatchNo DEFAULT(1) FOR BatchNo; ALTER TABLE dbo.Weigh_Chemical ADD Is_Extra bit NULL CONSTRAINT DF_Weigh_Chemical_Is_Extra DEFAULT(0)");
                    Check(Insert(1)&&Insert(2),"ID-only schema stores n-1 and n-2 with BatchNo");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(DISTINCT ID) FROM dbo.Weigh_Chemical"))==2,"Each batch gets a distinct auto ID");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE Is_Extra=0"))==2,"Normal weighing retains Is_Extra default 0");
                    Check(!CanWeigh(1)&&!CanWeigh(2)&&CanWeigh(3),"Saved batches do not mark the next batch as already weighed");
                    Expect(()=>Insert(2),"Mẻ 2");
                    var parallel=new[]{Task.Run(()=>{try{return Insert(3);}catch(Exception e){if(e.ToString().Contains("Mẻ 3"))return false;throw;}}),Task.Run(()=>{try{return Insert(3);}catch(Exception e){if(e.ToString().Contains("Mẻ 3"))return false;throw;}})};
                    var accepted=Task.WhenAll(parallel).GetAwaiter().GetResult();
                    Check(accepted[0]!=accepted[1],"Concurrent same-batch inserts accept exactly one writer without UNIQUE index");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE BatchNo=3"))==1,"Concurrent retry does not duplicate batch 3");
                    var separateBatches=Task.WhenAll(Task.Run(()=>Insert(4)),Task.Run(()=>Insert(5))).GetAwaiter().GetResult();Check(separateBatches[0]&&separateBatches[1],"Concurrent distinct batches remain allowed");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical"))==5,"All five batches stored exactly once");
                    Check(!CanWeigh(3)&&CanWeigh(6),"Read/check path uses the requested BatchNo");
                    Check(Convert.ToDecimal(Scalar("SELECT SUM(Weight) FROM dbo.Weigh_Chemical"))==4.90m,"Actual batch weights are retained without duplicate totals");
                    Check(Insert(1,0.5m,date:"2026-11-29"),"Same batch number on a different date is independent");
                    Check(Insert(1,0.5m,time:"11h00-11h30"),"Same batch number in another time slot is independent");
                    Check(Insert(1,0.5m,factory:"B1"),"Same batch number in another workshop is independent");
                    Check(Insert(1,0.4m,factory:"GRAM",unit:"G")&&Insert(2,0.4m,factory:"GRAM",unit:"G"),"Sub-gram components store separate batches in grams");
                    Check(Convert.ToDecimal(Scalar("SELECT SUM(Weight/1000.0) FROM dbo.Weigh_Chemical WHERE Factory='GRAM' AND Unit='G'"))==0.0008m,"Two 0.4 g batches retain 0.8 g total without rounding to zero");
                    Check(Insert(1,3.5m,factory:"GRAM_BOUND",unit:"G",minimum:0.0035m,maximum:0.0036m),"3.5 g accepted at rounded min reaches SQL insert");
                    Check(Convert.ToDecimal(Scalar("SELECT Weight FROM dbo.Weigh_Chemical WHERE Factory='GRAM_BOUND'"))==3.5m,"Boundary case stores actual 3.5 g rather than the unrounded target");
                    Expect(()=>Insert(2,3.4m,factory:"GRAM_BOUND",unit:"G",minimum:0.0035m,maximum:0.0036m),"không đúng định mức");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE Factory='GRAM_BOUND'"))==1,"Below-min reading is never inserted");
                    Factory("LHG");Schema("BatchNo");Historical("BatchNo","NULL");Historical("BatchNo","0","INVALID");
                    Expect(()=>Sql(migration),"Invalid batch number");Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE BatchNo IS NULL"))==1,"Invalid-data migration rolls back NULL normalization");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM sys.index_columns WHERE object_id=OBJECT_ID('dbo.Weigh_Chemical') AND index_id=1 AND key_ordinal>0"))==5,"Rollback preserves original key");
                    Schema("BatchNo");Historical("BatchNo","NULL");
                    Sql("CREATE TABLE dbo.BatchReference(ChemicalID nvarchar(250),Factory nvarchar(50),ReportTime nvarchar(150),ReportDate smalldatetime,ChemicalID_S nvarchar(150), CONSTRAINT FK_TestBatch FOREIGN KEY(ChemicalID,Factory,ReportTime,ReportDate,ChemicalID_S) REFERENCES dbo.Weigh_Chemical(ChemicalID,Factory,ReportTime,ReportDate,ChemicalID_S))");
                    Expect(()=>Sql(migration),"Foreign keys reference");Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE BatchNo IS NULL"))==1,"Foreign-key safeguard leaves original records unchanged");
                    Check(Convert.ToInt32(Scalar("SELECT @@TRANCOUNT"))==0,"Failed migrations leave no transaction open");
                    Schema("BatchNo");
                    Sql(@";WITH Numbers AS (SELECT TOP(35000) ROW_NUMBER() OVER(ORDER BY a.object_id,b.object_id) n FROM sys.all_objects a CROSS JOIN sys.all_objects b)
                        INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,Stage,ChemicalID,Weight,Unit,UserID,UserDate,YN,ChemicalID_S,Percentage,IPLocal_Machine,QrCode_Box,Temp,Humidity,BatchNo)
                        SELECT '20261120','10h30-11h00','B7','C','HIST'+CAST(n AS varchar(10)),CAST(n%10000/10000.0 AS decimal(18,4)),
                            'KG','TEST','20261120','1','W_TEST',3,'127.0.0.1','PK_TEST','25','60',NULL FROM Numbers");
                    var before=new DataTable();using(var da=new SqlDataAdapter("SELECT * FROM dbo.Weigh_Chemical ORDER BY ID",connection))da.Fill(before);
                    var seed=Scalar("SELECT IDENT_CURRENT('dbo.Weigh_Chemical')");Sql(migration);
                    var after=new DataTable();using(var da=new SqlDataAdapter("SELECT * FROM dbo.Weigh_Chemical ORDER BY ID",connection))da.Fill(after);
                    Check(before.Rows.Count==35000 && after.Rows.Count==before.Rows.Count,"35,000 existing records retained");
                    bool identical=true;for(int r=0;r<before.Rows.Count;r++)for(int c=0;c<before.Columns.Count;c++)
                    { object expected=before.Columns[c].ColumnName=="BatchNo" && before.Rows[r][c]==DBNull.Value ? (object)1 : before.Rows[r][c];if(!object.Equals(expected,after.Rows[r][c]))identical=false; }
                    Check(identical,"All existing IDs, weights, dates and other values preserved; only NULL batch becomes 1");
                    Check(object.Equals(seed,Scalar("SELECT IDENT_CURRENT('dbo.Weigh_Chemical')")),"Identity seed unchanged");
                    Sql(migration);Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical"))==35000,"Rerun preserves all 35,000 records");
                }
                Console.WriteLine("Split-batch insert/migration: "+checks+" checks passed; disposable LocalDB only");return 0;
            }
            finally
            {
                SqlConnection.ClearAllPools();
                using(var cmd=new SqlCommand("IF DB_ID(N'"+name+"') IS NOT NULL BEGIN ALTER DATABASE ["+name+"] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ["+name+"]; END",master))cmd.ExecuteNonQuery();
            }
        }
    }
}
