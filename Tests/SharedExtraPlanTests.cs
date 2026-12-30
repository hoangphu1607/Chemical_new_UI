// Isolated multi-machine Outlist test using disposable LocalDB + 2 separate SQLite directories.
// Verifies dbo.Weigh_Chemical_ExtraPlan migration, cross-PC visibility/weighing (same box),
// cross-box rejection, cross-PC delete when unweighed, and SQLite fallback after rollback.
using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

internal static class SharedExtraPlanTests
{
    private static int checks;
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception("FAIL: " + label);
        checks++;
    }

    private static void SqlBatches(SqlConnection db, string script)
    {
        foreach (string part in Regex.Split(script, @"^\s*GO\s*;?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
        {
            string trimmed = part.Trim();
            if (trimmed.Length == 0) continue;
            using (var cmd = new SqlCommand(trimmed, db) { CommandTimeout = 30 })
                cmd.ExecuteNonQuery();
        }
    }

    private static object CallAsync(object instance, string method, params object[] args)
    {
        var task = (Task)instance.GetType().GetMethod(method).Invoke(instance, args);
        task.GetAwaiter().GetResult();
        return task.GetType().GetProperty("Result")?.GetValue(task);
    }

    private static void ExpectFail(Action action, string expectedSubstring)
    {
        try { action(); }
        catch (Exception ex)
        {
            Check(ex.ToString().Contains(expectedSubstring), "Expected error containing '" + expectedSubstring + "', got: " + ex.Message);
            return;
        }
        throw new Exception("Expected failure containing: " + expectedSubstring);
    }

    public static int Main(string[] args)
    {
        string appPath = Path.GetFullPath(args[0]);
        string migrationPath = Path.GetFullPath(args[1]);
        string rollbackPath = Path.GetFullPath(args[2]);
        string root = Path.GetFullPath(args[3]);
        Directory.CreateDirectory(root);

        string pc1Dir = Path.Combine(root, "pc1-sqlite-" + Guid.NewGuid().ToString("N"));
        string pc2Dir = Path.Combine(root, "pc2-sqlite-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pc1Dir);
        Directory.CreateDirectory(pc2Dir);

        var app = Assembly.LoadFrom(appPath);
        Assembly.LoadFrom(Path.Combine(Path.GetDirectoryName(app.Location), "SQLitePCLRaw.batteries_v2.dll"))
            .GetType("SQLitePCL.Batteries_V2").GetMethod("Init").Invoke(null, null);

        string dbName = "CodexSharedExtra_" + Guid.NewGuid().ToString("N");
        string masterCs = @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Connect Timeout=10";

        using (var master = new SqlConnection(masterCs))
        {
            master.Open();
            SqlBatches(master, "CREATE DATABASE [" + dbName + "] ON PRIMARY(NAME=N'" + dbName + "',FILENAME=N'" + Path.Combine(root, dbName + ".mdf").Replace("'", "''") + "') LOG ON(NAME=N'" + dbName + "_log',FILENAME=N'" + Path.Combine(root, dbName + ".ldf").Replace("'", "''") + "')");
            try
            {
                string cs = new SqlConnectionStringBuilder(masterCs) { InitialCatalog = dbName }.ConnectionString;
                app.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect").GetProperty("ReadConnection").GetSetMethod(true).Invoke(null, new object[] { cs });
                var info = app.GetType("Weigh_Chemical_LVL.Cls.Info");
                info.GetProperty("CurrentFactory").SetValue(null, Enum.Parse(info.GetNestedType("Factory"), "LHG"));
                info.GetProperty("User").SetValue(null, "TESTER1");

                var extraType = app.GetType("Weigh_Chemical_LVL.Cls.ExtraWeighing");
                var sqlHelperType = app.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");
                var date = new DateTime(2026, 12, 25);
                const string time = "12h30-13h30";
                const string workshop = "B5";

                using (var db = new SqlConnection(cs))
                {
                    db.Open();
                    SqlBatches(db, @"
CREATE TABLE dbo.Weigh_Chemical(ID bigint IDENTITY PRIMARY KEY, ReportDate smalldatetime NOT NULL, ReportTime nvarchar(150) NOT NULL, Factory nvarchar(50) NOT NULL, Stage varchar(250), ChemicalID nvarchar(250) NOT NULL, ChemicalID_S nvarchar(150) NOT NULL, Weight decimal(18,4), Unit varchar(20), UserID varchar(10), UserDate smalldatetime, YN varchar(5), Percentage decimal(18,4), IPLocal_Machine varchar(50), QrCode_Box varchar(100), Temp varchar(50), Humidity varchar(50), BatchNo int NOT NULL DEFAULT(1), Is_Extra tinyint NULL DEFAULT(0));
CREATE TABLE dbo.clzl(cldh nvarchar(250), YWPM nvarchar(250), zwpm nvarchar(250));
CREATE TABLE dbo.GLUES(CLBH nvarchar(250), CLBH_S nvarchar(250), ZhPercent decimal(18,4));
CREATE TABLE dbo.Weigh_Chemical_Tru_Bi(CLBH_S nvarchar(250), KhoiLuongTinh decimal(18,6), KhoiLuongCaBaoBi decimal(18,6));
INSERT dbo.clzl VALUES ('WP_SHARED','Shared Compound 007V',''), ('W_M1','Main 007V',''), ('W_H1','Bot B',N'硬化劑');
INSERT dbo.GLUES VALUES ('WP_SHARED','W_M1',98.04), ('WP_SHARED','W_H1',1.96);");

                    // Apply exact migration script
                    SqlBatches(db, File.ReadAllText(migrationPath));

                    Func<int, string, decimal, string, string, bool> insertWeight = (batch, comp, kg, ip, box) =>
                    {
                        var helper = Activator.CreateInstance(sqlHelperType, true);
                        sqlHelperType.GetProperty("ExtraMode").SetValue(helper, true);
                        try
                        {
                            return ((Task<bool>)sqlHelperType.GetMethod("_Insert_Can").Invoke(helper, new object[]
                            {
                                "2026-12-25", time, workshop, null, "WP_SHARED", kg, "KG", "TESTER", comp, "5%", ip, kg, kg + 0.1m, Math.Max(0m, kg - 0.1m), box, "28", "60", batch
                            })).GetAwaiter().GetResult();
                        }
                        finally { ((SqlConnection)sqlHelperType.GetField("con").GetValue(helper)).Dispose(); }
                    };

                    // 1. Machine 1 creates Extra plan in SQL
                    Environment.CurrentDirectory = pc1Dir;
                    var pc1 = Activator.CreateInstance(extraType, new object[] { workshop, date, time });
                    CallAsync(pc1, "LoadAsync");
                    int batch1 = (int)CallAsync(pc1, "CreateAsync", "WP_SHARED", "Shared Compound 007V", 2.5m);
                    Check(batch1 == 1, "PC1 creates shared batch 1");

                    // 2. Machine 2 (separate empty SQLite dir!) loads and sees full name + target
                    Environment.CurrentDirectory = pc2Dir;
                    var pc2 = Activator.CreateInstance(extraType, new object[] { workshop, date, time });
                    CallAsync(pc2, "LoadAsync");
                    var pc2Summary = (DataTable)extraType.GetProperty("Summary").GetValue(pc2);
                    Check(pc2Summary.Rows.Count == 1, "PC2 loads plan created by PC1");
                    Check(Convert.ToBoolean(pc2Summary.Rows[0]["TargetKnown"]), "PC2 has TargetKnown=true (no dash '—')");
                    Check(Convert.ToDecimal(pc2Summary.Rows[0]["Total_DinhMuc"]) == 2.5m, "PC2 shows exact target 2.5 kg");
                    Check(Convert.ToString(pc2Summary.Rows[0]["ChemicalName"]) == "Shared Compound 007V", "PC2 shows real ChemicalName");
                    Check((int)extraType.GetMethod("PendingBatch").Invoke(pc2, new object[] { "WP_SHARED" }) == 1, "PC2 can resume pending batch 1");

                    // 3. Machine 1 weighs Component 1 with Box PK_BOX_1
                    Check(insertWeight(batch1, "W_M1", 2.451m, "192.168.62.101", "PK_BOX_1"), "PC1 saves component 1 in PK_BOX_1");

                    // 4. Machine 2 tries Component 2 with DIFFERENT Box PK_BOX_2 -> MUST BE BLOCKED
                    ExpectFail(() => insertWeight(batch1, "W_H1", 0.049m, "192.168.62.102", "PK_BOX_2"), "thùng khác");

                    // 5. Machine 2 weighs Component 2 with SAME Box PK_BOX_1 -> SUCCEEDS (Mức B!)
                    Check(insertWeight(batch1, "W_H1", 0.049m, "192.168.62.102", "PK_BOX_1"), "PC2 finishes component 2 with same box PK_BOX_1");

                    // 6. Reload on PC2: completed (Da_Can_Du = 1), PendingBatch = 0
                    CallAsync(pc2, "LoadAsync");
                    pc2Summary = (DataTable)extraType.GetProperty("Summary").GetValue(pc2);
                    Check(Convert.ToInt32(pc2Summary.Rows[0]["Da_Can_Du"]) == 1, "Completed across PC1+PC2 shows Da_Can_Du=1");
                    Check((int)extraType.GetMethod("PendingBatch").Invoke(pc2, new object[] { "WP_SHARED" }) == 0, "Completed shared lot permits creating next lot");

                    // 7. PC1 creates batch 2 (unweighed); PC2 cancels it -> removed on both PCs
                    Environment.CurrentDirectory = pc1Dir;
                    int batch2 = (int)CallAsync(pc1, "CreateAsync", "WP_SHARED", "Shared Compound 007V", 1.0m);
                    Check(batch2 == 2, "PC1 creates batch 2");
                    Environment.CurrentDirectory = pc2Dir;
                    CallAsync(pc2, "CancelUnweighedAsync", "WP_SHARED", batch2);
                    Environment.CurrentDirectory = pc1Dir;
                    CallAsync(pc1, "LoadAsync");
                    var pc1Summary = (DataTable)extraType.GetProperty("Summary").GetValue(pc1);
                    Check(pc1Summary.Rows.Count == 1, "PC2 cancel removes unweighed batch 2 for PC1 too");

                    // 8. PC1 creates batch 3 and saves Component 1 -> PC2 cancel MUST BE BLOCKED
                    int batch3 = (int)CallAsync(pc1, "CreateAsync", "WP_SHARED", "Shared Compound 007V", 1.0m);
                    Check(insertWeight(batch3, "W_M1", 0.98m, "192.168.62.101", "PK_BOX_3"), "PC1 saves component 1 of batch 3");
                    Environment.CurrentDirectory = pc2Dir;
                    ExpectFail(() => CallAsync(pc2, "CancelUnweighedAsync", "WP_SHARED", batch3), "đã có dữ liệu đơn chất được lưu");

                    // 9. Rollback migration -> falls back cleanly to SQLite without crashing
                    SqlBatches(db, File.ReadAllText(rollbackPath));
                    Environment.CurrentDirectory = pc1Dir;
                    var fallback = Activator.CreateInstance(extraType, new object[] { workshop, date, time });
                    CallAsync(fallback, "LoadAsync");
                    var fbSummary = (DataTable)extraType.GetProperty("Summary").GetValue(fallback);
                    Check(fbSummary.Rows.Count == 2, "After rollback script, SQLite fallback loads without error");

                    Console.WriteLine("SharedExtraPlanTests: " + checks + " checks passed; multi-PC LocalDB + isolated SQLite only");
                    return 0;
                }
            }
            finally
            {
                SqlConnection.ClearAllPools();
                SqlBatches(master, "IF DB_ID(N'" + dbName + "') IS NOT NULL BEGIN ALTER DATABASE [" + dbName + "] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [" + dbName + "]; END");
            }
        }
    }
}
