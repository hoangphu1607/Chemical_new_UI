// Explicitly invoked read-only integration comparison. Writes snapshots locally, never database rows.
// Usage: ReportReadRegressionTests.exe <application.exe> <snapshot.xml>
using System;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;

internal static class ReportReadRegressionTests
{
    private static Type sql;
    private static DataTable Read(string name, params object[] args)
    {
        var instance = Activator.CreateInstance(sql, true);
        var sw = Stopwatch.StartNew();
        try
        {
            var task = (Task)sql.GetMethod(name).Invoke(instance, args);
            task.GetAwaiter().GetResult();
            var result = (DataTable)task.GetType().GetProperty("Result").GetValue(task);
            Console.WriteLine(name + " ms=" + sw.ElapsedMilliseconds + " rows=" + result.Rows.Count);
            return result;
        }
        finally
        {
            foreach (var nameOfConnection in new[] { "con", "con2", "con301" })
                ((SqlConnection)sql.GetField(nameOfConnection).GetValue(instance)).Dispose();
        }
    }
    private static string RowKey(DataRow row)
    {
        return string.Join("|", row.ItemArray.Select(value => value == DBNull.Value ? "NULL" :
            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(value is DateTime ?
                ((DateTime)value).ToString("O") : Convert.ToString(value, CultureInfo.InvariantCulture)))));
    }
    private static int Compare(string before, string after)
    {
        var old = new DataSet(); old.ReadXml(before, XmlReadMode.ReadSchema);
        var next = new DataSet(); next.ReadXml(after, XmlReadMode.ReadSchema);
        if (old.Tables.Count != next.Tables.Count) throw new Exception("Table count changed");
        int cells = 0;
        foreach (DataTable table in old.Tables)
        {
            var other = next.Tables[table.TableName];
            if (other == null || !table.Columns.Cast<DataColumn>().Select(c => c.ColumnName + ":" + c.DataType).SequenceEqual(
                other.Columns.Cast<DataColumn>().Select(c => c.ColumnName + ":" + c.DataType)))
                throw new Exception("Schema mismatch: " + table.TableName);
            if (!table.Rows.Cast<DataRow>().Select(RowKey).OrderBy(k => k, StringComparer.Ordinal).SequenceEqual(
                other.Rows.Cast<DataRow>().Select(RowKey).OrderBy(k => k, StringComparer.Ordinal)))
                throw new Exception("Value/count/duplicate mismatch: " + table.TableName);
            cells += table.Rows.Count * table.Columns.Count;
        }
        Console.WriteLine("MATCH: " + old.Tables.Count + " tables, " + cells + " cells; schemas, values, counts and duplicates preserved");
        return 0;
    }
    public static int Main(string[] args)
    {
        if (args[0] == "--compare") return Compare(args[1], args[2]);
        var assembly = Assembly.LoadFrom(Path.GetFullPath(args[0]));
        var configuration = assembly.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect");
        configuration.GetMethod("string_Connect").Invoke(null, new object[] { "LVL" });
        var info = assembly.GetType("Weigh_Chemical_LVL.Cls.Info");
        info.GetProperty("CurrentFactory").SetValue(null, Enum.Parse(info.GetNestedType("Factory"), "LVL"));
        sql = assembly.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");
        var data = new DataSet("ReportReads");
        int scenario = 0;
        foreach (var sample in new[] { new[] { "2026-11-25", "B7", "13h00-14h00" }, new[] { "2026-11-21", "B1", "10h30-11h00" }, new[] { "1900-01-01", "B7", "13h00-14h00" } })
        {
            Console.WriteLine("Scenario " + (++scenario) + " " + string.Join("/", sample));
            var times = Read("Ds_Time", DateTime.Parse(sample[0]), sample[1]); times.TableName = "Times" + scenario; data.Tables.Add(times);
            var summary = Read("_Tong_Hoa_Chat", sample[1], DateTime.Parse(sample[0]), sample[2]); summary.TableName = "Summary" + scenario; data.Tables.Add(summary);
            int detail = 0;
            foreach (DataRow row in summary.Rows)
            {
                if (detail > 0 && Convert.ToString(row["ChemicalID"]) != "WP01000258") continue;
                detail++;
                var lines = Read("_ChiTiet", sample[0], sample[2], sample[1], Convert.ToString(row["ChemicalID"])); lines.TableName = "Lines" + scenario + "_" + detail; data.Tables.Add(lines);
                int batch = Convert.ToInt32(row["BatchNo"]);
                var chemicals = Read("_Hop_Chat_Don_Chat", sample[0], sample[2], sample[1], Convert.ToString(row["ChemicalID"]), Convert.ToDecimal(row["Total_DinhMuc"]), batch); chemicals.TableName = "Detail" + scenario + "_" + detail; data.Tables.Add(chemicals);
            }
        }
        var humidity = Read("Ds_Temp_Humidity", "B7"); humidity.TableName = "Humidity"; data.Tables.Add(humidity);
        data.WriteXml(args[1], XmlWriteMode.WriteSchema);
        Console.WriteLine("Read-only snapshots saved; tables=" + data.Tables.Count);
        return 0;
    }
}
