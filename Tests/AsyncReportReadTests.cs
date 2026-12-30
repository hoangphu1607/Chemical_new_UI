// Read-only SQL checks for asynchronous materialization; no production data changes.
using System;
using System.Data;
using System.Data.SqlClient;
using System.Reflection;
using System.Threading.Tasks;
internal static class AsyncReportReadTests
{
    private static int checks;
    private static void Check(bool value, string label) { if (!value) throw new Exception(label); checks++; }
    private static async Task Run(string app)
    {
        var assembly = Assembly.LoadFrom(app);
        var config = assembly.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect");
        config.GetMethod("string_Connect").Invoke(null, new object[] { "LVL" });
        var method = assembly.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL").GetMethod("ReadTableAsync", BindingFlags.Static | BindingFlags.NonPublic);
        using (var connection = new SqlConnection((string)config.GetProperty("ReadConnection").GetValue(null)))
        {
            await connection.OpenAsync();
            using (var cmd = connection.CreateCommand())
            {
                const string select = "SELECT CAST(0.0004 AS decimal(18,6)) Qty, CAST(NULL AS nvarchar(10)) Missing, CAST('20261125' AS datetime) Stamp UNION ALL SELECT 0.0004,NULL,CAST('20261125' AS datetime)";
                cmd.CommandText = select;
                var expected = new DataTable(); using (var adapter = new SqlDataAdapter(cmd)) adapter.Fill(expected);
                cmd.CommandText = "WAITFOR DELAY '00:00:01';" + select;
                var actual = new DataTable();
                var pending = (Task)method.Invoke(null, new object[] { cmd, actual });
                Check(!pending.IsCompleted, "SQL wait yields to caller instead of blocking");
                await pending;
                Check(actual.Rows.Count == expected.Rows.Count && actual.Rows.Count == 2, "Duplicate rows preserved");
                Check(actual.Columns.Count == expected.Columns.Count, "Column count preserved");
                for (int c = 0; c < actual.Columns.Count; c++)
                {
                    Check(actual.Columns[c].ColumnName == expected.Columns[c].ColumnName && actual.Columns[c].DataType == expected.Columns[c].DataType, "Column name/type preserved");
                    for (int r = 0; r < actual.Rows.Count; r++) Check(object.Equals(actual.Rows[r][c], expected.Rows[r][c]), "NULL/date/decimal precision preserved");
                }
                cmd.CommandText = "SELECT CAST(1 AS int) Empty WHERE 1=0";
                var empty = new DataTable(); await (Task)method.Invoke(null, new object[] { cmd, empty });
                Check(empty.Rows.Count == 0 && empty.Columns.Count == 1 && empty.Columns[0].DataType == typeof(int), "Empty result keeps schema");
                cmd.CommandText = "SELECT 1 First; RAISERROR('Expected read test failure',16,1);";
                try { await (Task)method.Invoke(null, new object[] { cmd, new DataTable() }); throw new Exception("Expected SQL read failure"); }
                catch (SqlException) { checks++; }
            }
        }
    }
    public static int Main(string[] args) { Run(args[0]).GetAwaiter().GetResult(); Console.WriteLine("Async SQL reader: " + checks + " checks passed; no data writes"); return 0; }
}
