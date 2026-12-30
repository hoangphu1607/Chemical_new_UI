// Isolated regression tests for generalized Bot B alias recipe resolution,
// unknown-target Outlist status/name recovery, and System <-> Outlist reload retention.
// Uses disposable LocalDB and isolated temp SQLite directories only.
using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

internal static class OutlistAliasAndStatusTests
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
        var task = (Task)instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(instance, args);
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
        string root = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(root);

        string sqliteDir = Path.Combine(root, "alias-sqlite-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sqliteDir);
        Environment.CurrentDirectory = sqliteDir;

        var app = Assembly.LoadFrom(appPath);
        Assembly.LoadFrom(Path.Combine(Path.GetDirectoryName(app.Location), "SQLitePCLRaw.batteries_v2.dll"))
            .GetType("SQLitePCL.Batteries_V2").GetMethod("Init").Invoke(null, null);

        var sqlHelperType = app.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");
        var extraType = app.GetType("Weigh_Chemical_LVL.Cls.ExtraWeighing");
        var parseAlias = sqlHelperType.GetMethod("TryParseBotBAlias", BindingFlags.Static | BindingFlags.NonPublic);
        Check(parseAlias != null, "TryParseBotBAlias helper exists");

        // 1. Unit checks for alias parser
        Func<string, string, decimal, bool> matches = (input, expectedBase, expectedRate) =>
        {
            object[] p = { input, null, 0m };
            bool ok = (bool)parseAlias.Invoke(null, p);
            return ok && string.Equals((string)p[1], expectedBase, StringComparison.Ordinal) && (decimal)p[2] == expectedRate;
        };
        Check(matches("PR-505A+2% B", "PR505A", 2m), "Parses PR-505A+2% B");
        Check(matches("PR-505A+2% Bot B (C)", "PR505A", 2m), "Parses PR-505A+2% Bot B (C)");
        Check(matches("PR-505A + 2% B", "PR505A", 2m), "Parses spaced PR-505A + 2% B");
        Check(matches("007V+2% B", "007V", 2m), "Parses 007V+2% B");
        Check(matches("007V+2%Bot B (C)", "007V", 2m), "Parses 007V+2%Bot B (C)");
        Check(matches("007V+1.5% B", "007V", 1.5m), "Parses 007V+1.5% B");
        Check(matches("007V+1,5% Bot B (C)", "007V", 1.5m), "Parses comma decimal 007V+1,5% Bot B (C)");
        foreach (string rejected in new[] { "", "WP01000165", "224-2+5%ARF-2000", "007V+0% B" })
        {
            object[] p = { rejected, null, 0m };
            Check(!(bool)parseAlias.Invoke(null, p), "Rejects non-Bot-B alias: " + rejected);
        }

        string dbName = "CodexOutlistAlias_" + Guid.NewGuid().ToString("N");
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
                info.GetProperty("User").SetValue(null, "TESTER");

                using (var db = new SqlConnection(cs))
                {
                    db.Open();
                    SqlBatches(db, @"
CREATE TABLE dbo.Weigh_Chemical(ID bigint IDENTITY PRIMARY KEY, ReportDate smalldatetime NOT NULL, ReportTime nvarchar(150) NOT NULL, Factory nvarchar(50) NOT NULL, Stage varchar(250), ChemicalID nvarchar(250) NOT NULL, ChemicalID_S nvarchar(150) NOT NULL, Weight decimal(18,4), Unit varchar(20), UserID varchar(10), UserDate smalldatetime, YN varchar(5), Percentage decimal(18,4), IPLocal_Machine varchar(50), QrCode_Box varchar(100), Temp varchar(50), Humidity varchar(50), BatchNo int NOT NULL DEFAULT(1), Is_Extra tinyint NULL DEFAULT(0));
CREATE TABLE dbo.clzl(cldh nvarchar(250), YWPM nvarchar(250), zwpm nvarchar(250));
CREATE TABLE dbo.GLUES(CLBH nvarchar(250), CLBH_S nvarchar(250), ZhPercent decimal(18,4));
CREATE TABLE dbo.Weigh_Chemical_Tru_Bi(CLBH_S nvarchar(250), KhoiLuongTinh decimal(18,6), KhoiLuongCaBaoBi decimal(18,6));

INSERT dbo.clzl VALUES
 ('WP01000165', '007V+2% B', ''),
 ('WP01000258', '007V+2%Bot B (C)', ''),
 ('WP01000164', '007V+1.5% B', ''),
 ('WP01000259', '007V+1.5% Bot B (C)', ''),
 ('WP01000166', 'PR-505A+2% B', ''),
 ('WP01000260', 'PR-505A+2% Bot B (C)', ''),
 ('WP_PREFIX_MISS', '1007V+2% B', ''),
 ('WP_AMB', 'DUPX+2% B', ''),
 ('WP_AMB1', 'DUPX+2% Bot B (C)', ''),
 ('WP_AMB2', 'DUPX+2% Bot B', ''),
 ('WP_MISMATCH', 'UNKNOWN ALIAS', ''),
 ('W216000152', 'Chat xu ly 007V (20KG)', ''),
 ('W216000496', 'Bot B', N'硬化劑'),
 ('W_PR505A', 'Primer PR-505A', ''),
 ('W_OTHER', 'Other Component', '');

INSERT dbo.GLUES VALUES
 ('WP01000258', 'W216000152', 98.04), ('WP01000258', 'W216000496', 1.96),
 ('WP01000259', 'W216000152', 98.52), ('WP01000259', 'W216000496', 1.48),
 ('WP01000260', 'W_PR505A', 98.04),   ('WP01000260', 'W216000496', 1.96),
 ('WP_AMB1',    'W_PR505A', 98.04),   ('WP_AMB1',    'W216000496', 1.96),
 ('WP_AMB2',    'W_PR505A', 98.04),   ('WP_AMB2',    'W216000496', 1.96);

-- Saved actuals WITHOUT any local SQLite plan and WITHOUT Weigh_Chemical_ExtraPlan table
INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,Weight,Unit,UserID,UserDate,Percentage,QrCode_Box,BatchNo,Is_Extra)
VALUES
 ('2026-12-26','15h30-16h30','B5','WP01000165','W216000152',316,'G','76267','2026-12-26 16:09:00',3,'PKB52026080007',1,1),
 ('2026-12-26','15h30-16h30','B5','WP01000165','W216000496',6,'G','76267','2026-12-26 16:09:00',3,'PKB52026080007',1,1),
 ('2026-12-26','15h30-16h30','B5','WP_MISMATCH','W_OTHER',500,'G','76267','2026-12-26 16:10:00',3,'PKB52026080008',1,1);");

                    // 2. Direct ResolveExtraRecipeAsync tests
                    var helper = Activator.CreateInstance(sqlHelperType, true);
                    sqlHelperType.GetProperty("ExtraMode").SetValue(helper, true);
                    try
                    {
                        CallAsync(helper, "EnsureExtraSupportedAsync");
                        var pr505 = (DataTable)CallAsync(helper, "ResolveExtraRecipeAsync", "WP01000166", "PR-505A+2% B");
                        Check(pr505.Rows.Count == 2, "PR-505A+2% B splits into 2 rows (PR-505A + Bot B)");
                        Check(pr505.Rows.Cast<DataRow>().Any(r => Convert.ToString(r["ChemicalIDs"]) == "W_PR505A"), "PR-505A+2% B includes W_PR505A");
                        Check(pr505.Rows.Cast<DataRow>().Any(r => Convert.ToString(r["ChemicalIDs"]) == "W216000496" && Convert.ToInt32(r["IsHardener"]) == 1), "PR-505A+2% B includes Bot B as hardener");

                        var v007_2 = (DataTable)CallAsync(helper, "ResolveExtraRecipeAsync", "WP01000165", "007V+2% B");
                        Check(v007_2.Rows.Count == 2, "007V+2% B splits into 2 rows");

                        var v007_15 = (DataTable)CallAsync(helper, "ResolveExtraRecipeAsync", "WP01000164", "007V+1.5% B");
                        Check(v007_15.Rows.Count == 2, "007V+1.5% B splits into 2 rows");
                        Check(v007_15.Rows.Cast<DataRow>().Any(r => Convert.ToDecimal(r["Per_DM"]) == 1.48m), "007V+1.5% B uses 1.48% from WP01000259");

                        var miss = (DataTable)CallAsync(helper, "ResolveExtraRecipeAsync", "WP_PREFIX_MISS", "1007V+2% B");
                        Check(miss.Rows.Count == 1 && Convert.ToString(miss.Rows[0]["ChemicalIDs"]) == "WP_PREFIX_MISS", "1007V+2% B must not falsely match 007V+2%Bot B");

                        ExpectFail(() => CallAsync(helper, "ResolveExtraRecipeAsync", "WP_AMB", "DUPX+2% B"), "nhiều công thức ERP");
                    }
                    finally { ((SqlConnection)sqlHelperType.GetField("con").GetValue(helper)).Dispose(); }

                    // 3. Unknown-target LoadAsync (no SQLite plan, no shared SQL table)
                    var date = new DateTime(2026, 12, 26);
                    var extraMissing = Activator.CreateInstance(extraType, new object[] { "B5", date, "15h30-16h30" });
                    CallAsync(extraMissing, "LoadAsync");
                    Check(!(bool)extraType.GetProperty("IsSharedPlanStoreActive").GetValue(extraMissing), "IsSharedPlanStoreActive is false when table absent");

                    var sum = (DataTable)extraType.GetProperty("Summary").GetValue(extraMissing);
                    var r165 = sum.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["ChemicalID"]) == "WP01000165");
                    Check(Convert.ToString(r165["Name"]) == "007V+2% B", "Unknown-target row loads real YWPM name from clzl, got: " + r165["Name"]);
                    Check(!Convert.ToBoolean(r165["TargetKnown"]), "WP01000165 remains TargetKnown=false when plan missing");
                    Check(Convert.ToInt32(r165["Da_Can_Du"]) == 1, "Weighed alias WP01000165 shows Da_Can_Du=1 (BLUE), NOT Black");
                    Check(Convert.ToDecimal(r165["Total_Weight"]) == 0.322m, "WP01000165 shows total weight 0.322 kg");

                    var rMis = sum.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["ChemicalID"]) == "WP_MISMATCH");
                    Check(Convert.ToString(rMis["Name"]) == "UNKNOWN ALIAS", "Mismatch row loads real YWPM name");
                    Check(Convert.ToInt32(rMis["Da_Can_Du"]) == 2, "Saved weight with mismatched recipe shows Da_Can_Du=2 (ORANGE), NOT Black");

                    // 4. Create plan for PR-505A+2% B, reload fresh instance (System -> Outlist toggle), verify TargetKnown + BotBPercent + Blue status
                    int batchPr = (int)CallAsync(extraMissing, "CreateAsync", "WP01000166", "PR-505A+2% B", 0.150m);
                    Check(batchPr == 1, "Creates batch 1 for PR-505A+2% B");
                    decimal botB = (decimal)extraType.GetMethod("BotBPercent").Invoke(extraMissing, new object[] { "WP01000166", "PR-505A+2% B" });
                    Check(botB == 1.96m, "BotBPercent works for PR-505A+2% B (1.96%)");

                    // Unweighed plan stays Black (0)
                    var reload1 = Activator.CreateInstance(extraType, new object[] { "B5", date, "15h30-16h30" });
                    CallAsync(reload1, "LoadAsync");
                    var sum1 = (DataTable)extraType.GetProperty("Summary").GetValue(reload1);
                    var r166 = sum1.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["ChemicalID"]) == "WP01000166");
                    Check(Convert.ToBoolean(r166["TargetKnown"]) && Convert.ToDecimal(r166["Total_DinhMuc"]) == 0.150m, "Reload retains TargetKnown=true and 0.150 kg target");
                    Check(Convert.ToInt32(r166["Da_Can_Du"]) == 0, "Unweighed PR-505A+2% B shows Da_Can_Du=0 (Black)");

                    // Weigh both components -> reload -> BLUE (1) with TargetKnown=true
                    SqlBatches(db, @"
INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,Weight,Unit,UserID,UserDate,Percentage,QrCode_Box,BatchNo,Is_Extra)
VALUES
 ('2026-12-26','15h30-16h30','B5','WP01000166','W_PR505A',147.1,'G','76267','2026-12-26 16:15:00',3,'PKB52026080009',1,1),
 ('2026-12-26','15h30-16h30','B5','WP01000166','W216000496',2.9,'G','76267','2026-12-26 16:15:00',3,'PKB52026080009',1,1);");
                    var reload2 = Activator.CreateInstance(extraType, new object[] { "B5", date, "15h30-16h30" });
                    CallAsync(reload2, "LoadAsync");
                    var sum2 = (DataTable)extraType.GetProperty("Summary").GetValue(reload2);
                    var r166Done = sum2.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["ChemicalID"]) == "WP01000166");
                    Check(Convert.ToBoolean(r166Done["TargetKnown"]) && Convert.ToDecimal(r166Done["Total_DinhMuc"]) == 0.150m, "After weighing + toggle reload, TargetKnown=true and 0.150 kg target retained");
                    Check(Convert.ToInt32(r166Done["Da_Can_Du"]) == 1, "Completed PR-505A+2% B shows Da_Can_Du=1 (BLUE)");

                    Console.WriteLine("OutlistAliasAndStatusTests: " + checks + " checks passed; disposable LocalDB + isolated SQLite only");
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
