// Isolated disposable LocalDB + hidden UI test for SystemWeighReport ("Report Function").
// Never connects to production SQL Server or touches weighing hardware.
using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class SystemWeighReportTests
{
    private static int checks;
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception("FAIL: " + label);
        checks++;
    }

    private static void Sql(SqlConnection db, string sql)
    {
        using (var cmd = new SqlCommand(sql, db) { CommandTimeout = 30 })
            cmd.ExecuteNonQuery();
    }

    [STAThread]
    public static int Main(string[] args)
    {
        string appPath = Path.GetFullPath(args[0]);
        string root = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(root);

        var app = Assembly.LoadFrom(appPath);
        string dbName = "CodexSysReport_" + Guid.NewGuid().ToString("N");
        string masterCs = @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Connect Timeout=10";

        using (var master = new SqlConnection(masterCs))
        {
            master.Open();
            Sql(master, "CREATE DATABASE [" + dbName + "] ON PRIMARY(NAME=N'" + dbName + "',FILENAME=N'" + Path.Combine(root, dbName + ".mdf").Replace("'", "''") + "') LOG ON(NAME=N'" + dbName + "_log',FILENAME=N'" + Path.Combine(root, dbName + ".ldf").Replace("'", "''") + "')");
            try
            {
                string cs = new SqlConnectionStringBuilder(masterCs) { InitialCatalog = dbName }.ConnectionString;
                app.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect").GetProperty("ReadConnection").GetSetMethod(true).Invoke(null, new object[] { cs });
                var info = app.GetType("Weigh_Chemical_LVL.Cls.Info");
                info.GetProperty("CurrentFactory").SetValue(null, Enum.Parse(info.GetNestedType("Factory"), "LHG"));

                using (var db = new SqlConnection(cs))
                {
                    db.Open();
                    Sql(db, @"
CREATE TABLE dbo.QIP_Chemical_report(ReportID int PRIMARY KEY, Stage nvarchar(50), ReportTime nvarchar(150), ReportDate smalldatetime, Factory nvarchar(50), Line nvarchar(50), Article nvarchar(50), RY nvarchar(50), Qty decimal(18,4));
CREATE TABLE dbo.QIP_Chemical_report_detail(DetailID int IDENTITY, ReportID int, ChemicalID nvarchar(250), ChemicalQty decimal(18,6), DestroyQty decimal(18,6), XFL nvarchar(50), NormQty decimal(18,6));
CREATE TABLE dbo.QIP_Chemical_List(ChemicalID nvarchar(250), ChemicalName nvarchar(250));
CREATE TABLE dbo.We_Chemical_Not_Weigh(ChemicalID nvarchar(250));
CREATE TABLE dbo.clzl(cldh nvarchar(250), YWPM nvarchar(250), zwpm nvarchar(250));
CREATE TABLE dbo.GLUES(CLBH nvarchar(250), CLBH_S nvarchar(250), ZhPercent decimal(18,4));
CREATE TABLE dbo.Weigh_Chemical(ID bigint IDENTITY PRIMARY KEY, ReportDate smalldatetime, ReportTime nvarchar(150), Factory nvarchar(50), Stage varchar(250), ChemicalID nvarchar(250), ChemicalID_S nvarchar(150), Weight decimal(18,4), Unit varchar(20), Is_Extra int NULL);

-- Plans for 2026-12-25:
-- B1: 2 slots (WP_A completed 2/2, WP_B partial 1/2) => 1/2 = 50.00%
-- B5: 1 slot  (WP_SOLO completed via merged Is_Extra=2) => 1/1 = 100.00%
-- B7: 2 slots (WP_A completed, WP_C unweighed 0/1; plus WP_SKIP in Not_Weigh; plus WP_ZERO with NormQty=0) => 1/2 = 50.00%
-- Extra Is_Extra=1 for WP_C must NOT count as weighed!
-- Another date 2026-12-24 must NOT leak into 2026-12-25!
INSERT dbo.QIP_Chemical_report VALUES
    (1, 'C', '8h30-9h30', '20261225', 'B1', 'L1', 'A1', 'RY1', 100),
    (2, 'C', '9h30-10h30', '20261225', 'B1', 'L1', 'A1', 'RY2', 100),
    (3, 'C', '8h30-9h30', '20261225', 'B5', 'L1', 'A1', 'RY3', 100),
    (4, 'C', '8h30-9h30', '20261225', 'B7', 'L1', 'A1', 'RY4', 100),
    (5, 'C', '8h30-9h30', '20261224', 'B9', 'L1', 'A1', 'RY5', 100);

INSERT dbo.QIP_Chemical_report_detail(ReportID, ChemicalID, NormQty) VALUES
    (1, 'WP_A', 5.0),
    (2, 'WP_B', 4.0),
    (3, 'WP_SOLO', 2.0),
    (4, 'WP_A', 3.0),
    (4, 'WP_C', 1.5),
    (4, 'WP_SKIP', 2.0),
    (4, 'WP_ZERO', 0.0),
    (5, 'WP_A', 1.0);

INSERT dbo.We_Chemical_Not_Weigh VALUES ('WP_SKIP');
INSERT dbo.clzl VALUES ('WP_A', 'Compound A', ''), ('WP_B', 'Compound B', ''), ('WP_C', 'Compound C', ''), ('WP_SOLO', 'Solo Compound', '');
INSERT dbo.GLUES VALUES ('WP_A', 'W_M1', 95), ('WP_A', 'W_H1', 5), ('WP_B', 'W_M1', 90), ('WP_B', 'W_H1', 10), ('WP_C', 'W_M2', 100);

INSERT dbo.Weigh_Chemical(ReportDate, ReportTime, Factory, ChemicalID, ChemicalID_S, Weight, Unit, Is_Extra) VALUES
    ('20261225', '8h30-9h30', 'B1', 'WP_A', 'W_M1', 4.75, 'KG', 0),
    ('20261225', '8h30-9h30', 'B1', 'WP_A', 'W_H1', 250, 'G', 0),
    ('20261225', '9h30-10h30', 'B1', 'WP_B', 'W_M1', 3.6, 'KG', 0),
    ('20261225', '8h30-9h30', 'B5', 'WP_SOLO', 'WP_SOLO', 2.0, 'KG', 2),
    ('20261225', '8h30-9h30', 'B7', 'WP_A', 'W_M1', 2.85, 'KG', NULL),
    ('20261225', '8h30-9h30', 'B7', 'WP_A', 'W_H1', 150, 'G', NULL),
    ('20261225', '8h30-9h30', 'B7', 'WP_C', 'W_M2', 1.5, 'KG', 1);");

                    var reportType = app.GetType("Weigh_Chemical_LVL.Cls.SystemWeighReport");
                    var loadMethod = reportType.GetMethod("LoadDailyReportAsync", BindingFlags.Public | BindingFlags.Static);
                    var task = (Task)loadMethod.Invoke(null, new object[] { new DateTime(2026, 12, 25), "All" });
                    task.GetAwaiter().GetResult();
                    object result = task.GetType().GetProperty("Result").GetValue(task);

                    var summary = (DataTable)result.GetType().GetProperty("Summary").GetValue(result);
                    var unweighed = (DataTable)result.GetType().GetProperty("UnweighedAll").GetValue(result);

                    Check(summary.Rows.Count == 4, "3 factories (B1, B5, B7) + 1 total row = 4 rows");
                    Check(!summary.Rows.Cast<DataRow>().Any(r => Convert.ToString(r["Factory"]) == "B9"), "Other dates are excluded");

                    var b1 = summary.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["Factory"]) == "B1");
                    Check(Convert.ToInt32(b1["TotalCount"]) == 2 && Convert.ToInt32(b1["WeighedCount"]) == 1 && Convert.ToDecimal(b1["RatePercent"]) == 50.00m, "B1 counts 1/2 (partial WP_B is not counted as completed)");

                    var b5 = summary.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["Factory"]) == "B5");
                    Check(Convert.ToInt32(b5["TotalCount"]) == 1 && Convert.ToInt32(b5["WeighedCount"]) == 1 && Convert.ToDecimal(b5["RatePercent"]) == 100.00m, "B5 counts solo compound weighed via merged Is_Extra=2 as 100%");

                    var b7 = summary.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["Factory"]) == "B7");
                    Check(Convert.ToInt32(b7["TotalCount"]) == 2 && Convert.ToInt32(b7["WeighedCount"]) == 1 && Convert.ToDecimal(b7["RatePercent"]) == 50.00m, "B7 excludes We_Chemical_Not_Weigh, NormQty=0, and Outlist Is_Extra=1");

                    var total = summary.Rows[summary.Rows.Count - 1];
                    Check(Convert.ToBoolean(total["IsTotalRow"]) && Convert.ToInt32(total["TotalCount"]) == 5 && Convert.ToInt32(total["WeighedCount"]) == 3 && Convert.ToDecimal(total["RatePercent"]) == 60.00m, "Grand total is 3/5 = 60.00%");

                    Check(unweighed.Rows.Count == 2, "Exactly 2 unweighed/partial compounds (B1 WP_B and B7 WP_C)");
                    var uB1 = unweighed.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["Factory"]) == "B1");
                    Check(Convert.ToString(uB1["ChemicalID"]) == "WP_B" && Convert.ToString(uB1["StatusText"]).StartsWith("Cân dở (1/2)"), "B1 drill-down shows partial status 1/2");
                    var uB7 = unweighed.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["Factory"]) == "B7");
                    Check(Convert.ToString(uB7["ChemicalID"]) == "WP_C" && Convert.ToString(uB7["StatusText"]) == "Chưa cân", "B7 drill-down shows unweighed status");

                    // Time-slot filter checks ("All" vs single time slot)
                    var availableTimes = (string[])result.GetType().GetProperty("AvailableTimes").GetValue(result);
                    Check(availableTimes.Length == 2 && availableTimes[0] == "8h30-9h30" && availableTimes[1] == "9h30-10h30", "AvailableTimes are sorted chronologically");

                    var filterMethod = result.GetType().GetMethod("FilterByTime");
                    object slot1 = filterMethod.Invoke(result, new object[] { "8h30-9h30" });
                    var slot1Summary = (DataTable)slot1.GetType().GetProperty("Summary").GetValue(slot1);
                    var slot1B1 = slot1Summary.Rows.Cast<DataRow>().Single(r => Convert.ToString(r["Factory"]) == "B1");
                    Check(Convert.ToInt32(slot1B1["TotalCount"]) == 1 && Convert.ToInt32(slot1B1["WeighedCount"]) == 1 && Convert.ToDecimal(slot1B1["RatePercent"]) == 100.00m, "8h30-9h30 filter: B1 is 1/1 = 100%");
                    var slot1Total = slot1Summary.Rows[slot1Summary.Rows.Count - 1];
                    Check(Convert.ToInt32(slot1Total["TotalCount"]) == 4 && Convert.ToInt32(slot1Total["WeighedCount"]) == 3 && Convert.ToDecimal(slot1Total["RatePercent"]) == 75.00m, "8h30-9h30 filter: total is 3/4 = 75%");
                    var slot1Unweighed = (DataTable)slot1.GetType().GetProperty("UnweighedAll").GetValue(slot1);
                    Check(slot1Unweighed.Rows.Count == 1 && Convert.ToString(slot1Unweighed.Rows[0]["ChemicalID"]) == "WP_C", "8h30-9h30 filter: only B7 WP_C is unweighed");

                    object slot2 = filterMethod.Invoke(result, new object[] { "9h30-10h30" });
                    var slot2Summary = (DataTable)slot2.GetType().GetProperty("Summary").GetValue(slot2);
                    Check(slot2Summary.Rows.Count == 2, "9h30-10h30 filter: only B1 + total row");
                    var slot2Total = slot2Summary.Rows[slot2Summary.Rows.Count - 1];
                    Check(Convert.ToInt32(slot2Total["TotalCount"]) == 1 && Convert.ToInt32(slot2Total["WeighedCount"]) == 0 && Convert.ToDecimal(slot2Total["RatePercent"]) == 0.00m, "9h30-10h30 filter: total is 0/1 = 0%");

                    object backToAll = filterMethod.Invoke(slot2, new object[] { "All" });
                    var backTotal = ((DataTable)backToAll.GetType().GetProperty("Summary").GetValue(backToAll)).Rows;
                    Check(Convert.ToInt32(backTotal[backTotal.Count - 1]["TotalCount"]) == 5, "Switching back to All restores full day 5 compounds");

                    // Legacy schema without Is_Extra column must also work without error
                    Sql(db, "ALTER TABLE dbo.Weigh_Chemical DROP COLUMN Is_Extra");
                    var legacyTask = (Task)loadMethod.Invoke(null, new object[] { new DateTime(2026, 12, 25), "All" });
                    legacyTask.GetAwaiter().GetResult();
                    object legacyResult = legacyTask.GetType().GetProperty("Result").GetValue(legacyTask);
                    var legacySummary = (DataTable)legacyResult.GetType().GetProperty("Summary").GetValue(legacyResult);
                    Check(legacySummary.Rows.Count == 4, "Legacy schema without Is_Extra loads cleanly");

                    Console.WriteLine("SystemWeighReportTests: " + checks + " checks passed; disposable LocalDB only");
                    return 0;
                }
            }
            finally
            {
                SqlConnection.ClearAllPools();
                Sql(master, "IF DB_ID(N'" + dbName + "') IS NOT NULL BEGIN ALTER DATABASE [" + dbName + "] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [" + dbName + "]; END");
            }
        }
    }
}
