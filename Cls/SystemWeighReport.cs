using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.Cls
{
    /// <summary>
    /// Báo cáo tỷ lệ cân hệ thống theo xưởng cho cả ngày hoặc từng khung giờ (chỉ đọc, không ảnh hưởng luồng cân).
    /// Tương thích SQL Server 2008 (LVL 10.0.1600.22 + linked server LIY_ERP) và các nhà máy khác.
    /// </summary>
    internal sealed class SystemWeighReport
    {
        public const string AllTimesLabel = "All";

        public sealed class SlotItem
        {
            public string Factory;
            public string ReportTime;
            public string ChemicalID;
            public string ChemicalName;
            public string Stage;
            public decimal TotalDinhMuc;
            public int WeighedComponents;
            public int RequiredComponents;
            public bool IsCompleted;
        }

        public sealed class ReportResult
        {
            public DateTime ReportDate { get; set; }
            public string SelectedTime { get; set; }
            public string[] AvailableTimes { get; set; }
            public List<SlotItem> AllSlots { get; set; }
            public DataTable Summary { get; set; }
            public DataTable UnweighedAll { get; set; }
            public int TotalCompounds { get; set; }
            public int WeighedCompounds { get; set; }
            public decimal OverallPercent { get; set; }

            public ReportResult FilterByTime(string reportTime)
            {
                return BuildFilteredResult(ReportDate, AllSlots, AvailableTimes, reportTime);
            }
        }

        private static string Text(DataRow row, string col)
        {
            return row.Table.Columns.Contains(col) && row[col] != DBNull.Value
                ? Convert.ToString(row[col]).Trim()
                : string.Empty;
        }

        private static decimal Number(DataRow row, string col)
        {
            return row.Table.Columns.Contains(col) && row[col] != DBNull.Value
                ? Convert.ToDecimal(row[col])
                : 0m;
        }

        private static int Integer(DataRow row, string col)
        {
            return row.Table.Columns.Contains(col) && row[col] != DBNull.Value
                ? Convert.ToInt32(row[col])
                : 0;
        }

        public static DataTable CreateEmptySummaryTable()
        {
            var dt = new DataTable();
            dt.Columns.Add("Factory", typeof(string));
            dt.Columns.Add("TotalCount", typeof(int));
            dt.Columns.Add("WeighedCount", typeof(int));
            dt.Columns.Add("RatePercent", typeof(decimal));
            dt.Columns.Add("ProgressValue", typeof(decimal));
            dt.Columns.Add("IsTotalRow", typeof(bool));
            return dt;
        }

        public static DataTable CreateEmptyUnweighedTable()
        {
            var dt = new DataTable();
            dt.Columns.Add("Factory", typeof(string));
            dt.Columns.Add("ReportTime", typeof(string));
            dt.Columns.Add("ChemicalID", typeof(string));
            dt.Columns.Add("ChemicalName", typeof(string));
            dt.Columns.Add("Stage", typeof(string));
            dt.Columns.Add("Total_DinhMuc", typeof(decimal));
            dt.Columns.Add("WeighedComponents", typeof(int));
            dt.Columns.Add("RequiredComponents", typeof(int));
            dt.Columns.Add("StatusText", typeof(string));
            return dt;
        }

        private static async Task<DataTable> QueryAsync(SqlConnection con, string sql, params object[] parameters)
        {
            using (var cmd = new SqlCommand(ClsExecuteSQL.RouteFormulaSources(sql), con) { CommandTimeout = 60 })
            {
                for (int i = 0; i < parameters.Length; i += 2)
                    cmd.Parameters.AddWithValue((string)parameters[i], parameters[i + 1] ?? DBNull.Value);
                var dt = new DataTable();
                await ClsExecuteSQL.ReadTableAsync(cmd, dt).ConfigureAwait(false);
                return dt;
            }
        }

        private static async Task<bool> HasIsExtraColumnAsync(SqlConnection con)
        {
            using (var cmd = new SqlCommand("SELECT CASE WHEN COL_LENGTH('dbo.Weigh_Chemical','Is_Extra') IS NOT NULL THEN 1 ELSE 0 END", con))
            {
                object val = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
                return val != null && val != DBNull.Value && Convert.ToInt32(val) == 1;
            }
        }

        public static async Task<ReportResult> LoadDailyReportAsync(DateTime reportDate, string reportTime = AllTimesLabel)
        {
            DateTime dateStart = reportDate.Date;
            DateTime dateEnd = dateStart.AddDays(1);

            DataTable planTable;
            DataTable actualTable;
            DataTable gluesTable;
            DataTable clzlTable;

            using (var con = new SqlConnection(Cls_String_Connect.ReadConnection))
            {
                await con.OpenAsync().ConfigureAwait(false);
                // Luôn reset về READ COMMITTED cho kết nối đọc từ pool (bắt buộc với SQL Server 2008 LVL).
                using (var iso = new SqlCommand("SET TRANSACTION ISOLATION LEVEL READ COMMITTED", con))
                    await iso.ExecuteNonQueryAsync().ConfigureAwait(false);

                bool hasIsExtra = await HasIsExtraColumnAsync(con).ConfigureAwait(false);

                // 1. Kế hoạch hệ thống cả ngày cho tất cả các xưởng (loại We_Chemical_Not_Weigh)
                string planSql = @"
SELECT
    LTRIM(RTRIM(r.Factory)) AS Factory,
    LTRIM(RTRIM(r.ReportTime)) AS ReportTime,
    LTRIM(RTRIM(d.ChemicalID)) AS ChemicalID,
    MAX(LTRIM(RTRIM(ISNULL(r.Stage, '')))) AS Stage,
    MAX(LTRIM(RTRIM(ISNULL(l.ChemicalName, '')))) AS ListName,
    SUM(ISNULL(d.NormQty, 0)) AS Total_DinhMuc
FROM dbo.QIP_Chemical_report r WITH (NOLOCK)
INNER JOIN dbo.QIP_Chemical_report_detail d WITH (NOLOCK)
    ON d.ReportID = r.ReportID
LEFT JOIN dbo.QIP_Chemical_List l WITH (NOLOCK)
    ON l.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
WHERE r.ReportDate >= @DateStart
  AND r.ReportDate < @DateEnd
  AND ISNULL(LTRIM(RTRIM(r.Factory)), '') <> ''
  AND LEFT(LTRIM(RTRIM(ISNULL(d.ChemicalID, ''))), 2) = 'WP'
  AND NOT EXISTS (
      SELECT 1 FROM dbo.We_Chemical_Not_Weigh nw WITH (NOLOCK)
      WHERE nw.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
  )
GROUP BY
    LTRIM(RTRIM(r.Factory)),
    LTRIM(RTRIM(r.ReportTime)),
    LTRIM(RTRIM(d.ChemicalID))
HAVING SUM(ISNULL(d.NormQty, 0)) > 0;";

                planTable = await QueryAsync(con, planSql, "@DateStart", dateStart, "@DateEnd", dateEnd).ConfigureAwait(false);

                // 2. Dữ liệu thực cân hệ thống cả ngày (loại Is_Extra = 1 là Cân thêm; giữ 0/NULL và 2 là Gộp giờ)
                string extraFilter = hasIsExtra ? " AND ISNULL(Is_Extra, 0) <> 1" : string.Empty;
                string actualSql = @"
SELECT
    LTRIM(RTRIM(Factory)) AS Factory,
    LTRIM(RTRIM(ReportTime)) AS ReportTime,
    LTRIM(RTRIM(ChemicalID)) AS ChemicalID,
    LTRIM(RTRIM(ChemicalID_S)) AS ChemicalID_S
FROM dbo.Weigh_Chemical WITH (NOLOCK)
WHERE ReportDate >= @DateStart
  AND ReportDate < @DateEnd
  AND ISNULL(Weight, 0) > 0" + extraFilter + @"
GROUP BY
    LTRIM(RTRIM(Factory)),
    LTRIM(RTRIM(ReportTime)),
    LTRIM(RTRIM(ChemicalID)),
    LTRIM(RTRIM(ChemicalID_S));";

                actualTable = await QueryAsync(con, actualSql, "@DateStart", dateStart, "@DateEnd", dateEnd).ConfigureAwait(false);

                // 3. Công thức GLUES (định tuyến 1 lần qua RouteFormulaSources để tối ưu hiệu năng LVL)
                gluesTable = await QueryAsync(con, @"
SELECT
    LTRIM(RTRIM(g.CLBH)) AS CLBH,
    LTRIM(RTRIM(g.CLBH_S)) AS CLBH_S
FROM dbo.GLUES g
WHERE ISNULL(LTRIM(RTRIM(g.CLBH)), '') <> ''
  AND ISNULL(LTRIM(RTRIM(g.CLBH_S)), '') <> ''").ConfigureAwait(false);

                // 4. Tên hóa chất từ CLZL cho hiển thị drill-down
                clzlTable = await QueryAsync(con, @"
SELECT
    LTRIM(RTRIM(c.cldh)) AS cldh,
    LTRIM(RTRIM(ISNULL(c.ywpm, ''))) AS ywpm
FROM dbo.clzl c
WHERE LEFT(LTRIM(RTRIM(ISNULL(c.cldh, ''))), 2) = 'WP'").ConfigureAwait(false);
            }

            return BuildReportResult(dateStart, planTable, actualTable, gluesTable, clzlTable, reportTime);
        }

        private static int TimeSortOrder(string value)
        {
            var m = Regex.Match(value ?? "", @"^\s*(\d{1,2})\s*[hH:]\s*(\d{1,2})");
            if (!m.Success) return int.MaxValue;
            return int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value);
        }

        internal static ReportResult BuildReportResult(
            DateTime reportDate,
            DataTable planTable,
            DataTable actualTable,
            DataTable gluesTable,
            DataTable clzlTable,
            string reportTime = AllTimesLabel)
        {
            // Map công thức: ChemicalID -> tập đơn chất yêu cầu
            var requiredMap = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            if (gluesTable != null)
            {
                foreach (DataRow row in gluesTable.Rows)
                {
                    string parent = Text(row, "CLBH");
                    string child = Text(row, "CLBH_S");
                    if (parent.Length == 0 || child.Length == 0) continue;
                    HashSet<string> set;
                    if (!requiredMap.TryGetValue(parent, out set))
                    {
                        set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        requiredMap[parent] = set;
                    }
                    set.Add(child);
                }
            }

            // Map tên từ CLZL
            var nameMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (clzlTable != null)
            {
                foreach (DataRow row in clzlTable.Rows)
                {
                    string id = Text(row, "cldh");
                    string name = Text(row, "ywpm");
                    if (id.Length > 0 && name.Length > 0 && !nameMap.ContainsKey(id))
                        nameMap[id] = name;
                }
            }

            // Map thực cân: (Factory|ReportTime|ChemicalID) -> tập ChemicalID_S đã cân > 0
            var weighedMap = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            if (actualTable != null)
            {
                foreach (DataRow row in actualTable.Rows)
                {
                    string key = BuildSlotKey(Text(row, "Factory"), Text(row, "ReportTime"), Text(row, "ChemicalID"));
                    string comp = Text(row, "ChemicalID_S");
                    if (comp.Length == 0) continue;
                    HashSet<string> set;
                    if (!weighedMap.TryGetValue(key, out set))
                    {
                        set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        weighedMap[key] = set;
                    }
                    set.Add(comp);
                }
            }

            var allSlots = new List<SlotItem>();
            if (planTable != null)
            {
                foreach (DataRow row in planTable.Rows)
                {
                    string factory = Text(row, "Factory");
                    string time = Text(row, "ReportTime");
                    string chemId = Text(row, "ChemicalID");
                    if (factory.Length == 0 || chemId.Length == 0) continue;

                    HashSet<string> reqComponents;
                    int requiredCount = requiredMap.TryGetValue(chemId, out reqComponents) && reqComponents.Count > 0
                        ? reqComponents.Count
                        : 1;

                    string slotKey = BuildSlotKey(factory, time, chemId);
                    HashSet<string> weighedComponents;
                    int weighedCount = 0;
                    if (weighedMap.TryGetValue(slotKey, out weighedComponents))
                    {
                        if (reqComponents != null && reqComponents.Count > 0)
                            weighedCount = weighedComponents.Count(c => reqComponents.Contains(c));
                        else
                            weighedCount = weighedComponents.Count > 0 ? 1 : 0;
                    }

                    string displayName;
                    if (!nameMap.TryGetValue(chemId, out displayName) || string.IsNullOrWhiteSpace(displayName))
                        displayName = Text(row, "ListName");
                    if (string.IsNullOrWhiteSpace(displayName))
                        displayName = chemId;

                    allSlots.Add(new SlotItem
                    {
                        Factory = factory,
                        ReportTime = time,
                        ChemicalID = chemId,
                        ChemicalName = displayName,
                        Stage = Text(row, "Stage"),
                        TotalDinhMuc = Math.Round(Number(row, "Total_DinhMuc"), 3, MidpointRounding.AwayFromZero),
                        WeighedComponents = weighedCount,
                        RequiredComponents = requiredCount,
                        IsCompleted = weighedCount >= requiredCount
                    });
                }
            }

            string[] availableTimes = allSlots
                .Select(s => s.ReportTime)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(TimeSortOrder)
                .ThenBy(t => t, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return BuildFilteredResult(reportDate.Date, allSlots, availableTimes, reportTime);
        }

        internal static ReportResult BuildFilteredResult(
            DateTime reportDate,
            List<SlotItem> allSlots,
            string[] availableTimes,
            string reportTime)
        {
            string normalizedTime = string.IsNullOrWhiteSpace(reportTime) ||
                string.Equals(reportTime.Trim(), AllTimesLabel, StringComparison.OrdinalIgnoreCase)
                ? AllTimesLabel
                : reportTime.Trim();
            bool filterSingle = !string.Equals(normalizedTime, AllTimesLabel, StringComparison.OrdinalIgnoreCase);

            var factoryStats = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
            var unweighed = CreateEmptyUnweighedTable();

            if (allSlots != null)
            {
                foreach (var slot in allSlots)
                {
                    if (filterSingle && !string.Equals(slot.ReportTime, normalizedTime, StringComparison.OrdinalIgnoreCase))
                        continue;

                    int[] counts;
                    if (!factoryStats.TryGetValue(slot.Factory, out counts))
                    {
                        counts = new int[2];
                        factoryStats[slot.Factory] = counts;
                    }
                    counts[0]++;
                    if (slot.IsCompleted)
                    {
                        counts[1]++;
                    }
                    else
                    {
                        var uRow = unweighed.NewRow();
                        uRow["Factory"] = slot.Factory;
                        uRow["ReportTime"] = slot.ReportTime;
                        uRow["ChemicalID"] = slot.ChemicalID;
                        uRow["ChemicalName"] = slot.ChemicalName;
                        uRow["Stage"] = slot.Stage;
                        uRow["Total_DinhMuc"] = slot.TotalDinhMuc;
                        uRow["WeighedComponents"] = slot.WeighedComponents;
                        uRow["RequiredComponents"] = slot.RequiredComponents;
                        uRow["StatusText"] = slot.WeighedComponents <= 0
                            ? "Chưa cân"
                            : $"Cân dở ({slot.WeighedComponents}/{slot.RequiredComponents})";
                        unweighed.Rows.Add(uRow);
                    }
                }
            }

            var summary = CreateEmptySummaryTable();
            int grandTotal = 0;
            int grandWeighed = 0;

            foreach (var kv in factoryStats.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                int total = kv.Value[0];
                int done = kv.Value[1];
                decimal rate = total > 0 ? Math.Round(done * 100m / total, 2, MidpointRounding.AwayFromZero) : 0m;
                grandTotal += total;
                grandWeighed += done;

                var r = summary.NewRow();
                r["Factory"] = kv.Key;
                r["TotalCount"] = total;
                r["WeighedCount"] = done;
                r["RatePercent"] = rate;
                r["ProgressValue"] = rate;
                r["IsTotalRow"] = false;
                summary.Rows.Add(r);
            }

            decimal grandRate = grandTotal > 0 ? Math.Round(grandWeighed * 100m / grandTotal, 2, MidpointRounding.AwayFromZero) : 0m;
            if (summary.Rows.Count > 0)
            {
                var totalRow = summary.NewRow();
                totalRow["Factory"] = "总计/TỔNG";
                totalRow["TotalCount"] = grandTotal;
                totalRow["WeighedCount"] = grandWeighed;
                totalRow["RatePercent"] = grandRate;
                totalRow["ProgressValue"] = grandRate;
                totalRow["IsTotalRow"] = true;
                summary.Rows.Add(totalRow);
            }

            if (unweighed.Rows.Count > 0)
            {
                var view = unweighed.DefaultView;
                view.Sort = "Factory ASC, ReportTime ASC, ChemicalID ASC";
                unweighed = view.ToTable();
            }

            return new ReportResult
            {
                ReportDate = reportDate.Date,
                SelectedTime = normalizedTime,
                AvailableTimes = availableTimes ?? new string[0],
                AllSlots = allSlots ?? new List<SlotItem>(),
                Summary = summary,
                UnweighedAll = unweighed,
                TotalCompounds = grandTotal,
                WeighedCompounds = grandWeighed,
                OverallPercent = grandRate
            };
        }

        private static string BuildSlotKey(string factory, string time, string chemId)
        {
            return (factory ?? "") + "|" + (time ?? "") + "|" + (chemId ?? "");
        }
    }
}
