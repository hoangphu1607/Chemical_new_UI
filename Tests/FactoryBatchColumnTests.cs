using System;
using System.Data;
using System.Data.SqlClient;
using System.Reflection;
using System.Threading.Tasks;
using Weigh_Chemical_LVL.Cls;

internal static class FactoryBatchColumnTests
{
    private static int checks;
    private static Type helperType = typeof(Info).Assembly.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL", true);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    private static object Static(string name, params object[] args)
    {
        return helperType.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);
    }
    private static bool HasColumn(object instance)
    {
        return ((Task<bool>)helperType.GetMethod("HasBatchNoColumnAsync", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(instance, null)).GetAwaiter().GetResult();
    }
    public static int Main(string[] args)
    {
        Info.Factory original = Info.CurrentFactory;
        object helper = null;
        try
        {
            string join = "SELECT wl.ID FROM GLUES g LEFT JOIN dbo.Weigh_Chemical wl ON wl.ChemicalID=g.CLBH AND wl.Factory=@Factory WHERE g.CLBH=@ChemicalID";
            foreach (Info.Factory factory in Enum.GetValues(typeof(Info.Factory)))
            {
                Info.CurrentFactory = factory;
                string expected = factory == Info.Factory.LVL ? "SplitBatchNo" : "BatchNo";
                Check((string)Static("GetBatchColumnName") == expected, "Correct physical column for " + factory);
                string filtered = (string)Static("AppendBatchNoFilterToWl", join, true);
                Check(filtered.Contains("ISNULL(wl.[" + expected + "], 1) = @BatchNo"), "Detail query targets correct column for " + factory);
                Check((string)Static("AppendBatchNoFilterToWl", join, false) == join, "No-column path remains compatible for " + factory);
                string lower = "select wl.ID from GLUES g left join Weigh_Chemical wl on wl.Factory = @Factory and wl.ChemicalID = @ChemicalID";
                Check(((string)Static("AppendBatchNoFilterToWl", lower, true)).Contains("wl.[" + expected + "]"), "Case-insensitive join handling for " + factory);
            }
            Check((string)Static("AppendBatchNoFilterToWl", "", true) == "", "Empty SQL preserved");
            if (args.Length > 0 && args[0] == "--live-read")
            {
                // Explicit opt-in: SELECT only against the configured LVL database; never call _Insert_Can.
                var connectType = typeof(Info).Assembly.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect", true);
                Check((bool)connectType.GetMethod("string_Connect").Invoke(null, new object[] { "LVL" }), "LVL connection routing initialized");
                helper = Activator.CreateInstance(helperType, true);
                Info.CurrentFactory = Info.Factory.LVL;
                Check(HasColumn(helper), "Current BatchNo column exists and is detected");
                Info.CurrentFactory = Info.Factory.LHG;
                Check(HasColumn(helper), "LHG BatchNo column is detected on the selected connection");
                Info.CurrentFactory = Info.Factory.LVL;
                Check(HasColumn(helper), "Switching back retains SplitBatchNo");
                var table = new DataTable();
                table.Columns.Add("No", typeof(string)); table.Columns.Add("ChemicalID", typeof(string));
                foreach (string field in new[] { "Total_DinhMuc", "Total_Weight", "Total_Percentage" }) table.Columns.Add(field, typeof(decimal));
                table.Columns.Add("Da_Can_Du", typeof(int)); table.Columns.Add("UserDate", typeof(DateTime));
                foreach (string field in new[] { "QrCode_Box", "Temp", "Humidity" }) table.Columns.Add(field, typeof(string));
                var row = table.NewRow(); row["No"]="13"; row["ChemicalID"]="WP01000258";
                row["Total_DinhMuc"]=2.040m; row["Total_Weight"]=0m; row["Total_Percentage"]=0m; row["Da_Can_Du"]=0;
                table.Rows.Add(row);
                var task = (Task)helperType.GetMethod("ExpandTareBatchesInSummaryAsync", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(helper, new object[] { table, "B7", new DateTime(2026,11,25), "13h00-14h00", 0 });
                task.GetAwaiter().GetResult();
                Check(table.Rows.Count == 3, "Example compound expands into three batches");
                decimal[] expectedTargets = { 1m, 1m, 0.040m };
                for (int i=0; i<3; i++)
                {
                    Check(Convert.ToInt32(table.Rows[i]["BatchNo"]) == i+1, "Internal BatchNo alias preserved");
                    Check(Convert.ToDecimal(table.Rows[i]["Total_DinhMuc"]) == expectedTargets[i], "Correct example batch target");
                    Console.WriteLine("Read-only example: batch " + (i+1) + ", target " + expectedTargets[i] + " kg");
                }
            }
            Console.WriteLine("PASS: " + checks + " factory batch-column checks."); return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally
        {
            Info.CurrentFactory = original;
            if (helper != null) ((SqlConnection)helperType.GetField("con").GetValue(helper)).Dispose();
        }
    }
}