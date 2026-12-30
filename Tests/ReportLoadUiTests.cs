// Hidden-form integration test; reads SQL only, does not run Form.Load or open serial ports.
using System;
using System.Data;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Weigh_Chemical_LVL.Cls;
using WeighForm = Weigh_Chemical_LVL.Frm.Weigh_Chemical;
internal static class ReportLoadUiTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;
    private static void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; }
    private static object Field(WeighForm form, string name) { return typeof(WeighForm).GetField(name, Private).GetValue(form); }
    private static EventHandler Event(WeighForm form, string name) { return (EventHandler)Delegate.CreateDelegate(typeof(EventHandler), form, typeof(WeighForm).GetMethod(name, Private)); }
    private static Task<bool> Load(WeighForm form) { return (Task<bool>)typeof(WeighForm).GetMethod("TimKiemAsync", Private).Invoke(form, null); }
    [STAThread]
    public static int Main()
    {
        WeighForm form = null;
        try
        {
            Cls_String_Connect.string_Connect("LVL"); Info.CurrentFactory = Info.Factory.LVL;
            form = new WeighForm(); var handle = form.Handle;
            var building = (System.Windows.Forms.ComboBox)Field(form, "cbb_Xuong");
            var time = (System.Windows.Forms.ComboBox)Field(form, "cbb_thoigian");
            var date = (DateEdit)Field(form, "dt_tungay");
            building.SelectedIndexChanged -= Event(form, "cbb_Xuong_SelectedIndexChanged");
            time.SelectedIndexChanged -= Event(form, "cbb_thoigian_SelectedIndexChanged");
            date.EditValueChanged -= Event(form, "dt_tungay_EditValueChanged");
            foreach (var name in new[] { "gridControl1", "gridControl2", "gridControl3" }) { var grid = (GridControl)Field(form, name); var gridHandle = grid.Handle; grid.ForceInitialize(); }
            building.Items.Add("B7"); building.Items.Add("B1");
            time.Items.Add("13h00-14h00"); time.Items.Add("10h30-11h00");
            building.Text = "B7"; date.DateTime = new DateTime(2026,11,25); time.Text = "13h00-14h00";
            var first = Load(form);
            Check(!first.IsCompleted, "Reload yields to UI thread");
            Check(!(bool)Field(form, "_reportDataReady"), "Scanner blocked while report is loading");
            var middle = Load(form);
            building.Text = "B1"; date.DateTime = new DateTime(2026,11,21); time.Text = "10h30-11h00";
            var latest = Load(form);
            int ticks = 0;
            using (var timer = new System.Windows.Forms.Timer { Interval = 20 })
            {
                timer.Tick += (s,e) => ticks++; timer.Start();
                var all = Task.WhenAll(first, middle, latest); var timeout = Stopwatch.StartNew();
                while (!all.IsCompleted && timeout.ElapsedMilliseconds < 30000) { Application.DoEvents(); Thread.Sleep(1); }
                Check(all.IsCompleted, "Reloads complete within 30 seconds");
                var results = all.GetAwaiter().GetResult();
                Check(!results[0] && !results[1] && results[2], "Only latest report applied");
            }
            Check(ticks > 0, "UI timer continues during SQL reads");
            var table = (DataTable)((GridControl)Field(form,"gridControl1")).DataSource;
            Check(table != null && table.Rows.Count > 0, "Summary bound");
            foreach (DataRow row in table.Rows) Check(Convert.ToDateTime(row["ReportDate"]).Date == new DateTime(2026,11,21) && Convert.ToString(row["Factory"]) == "B1" && Convert.ToString(row["ReportTime"]) == "10h30-11h00", "No stale date/building/time in grid");
            Check((bool)Field(form,"_reportDataReady") && (bool)Field(form,"_detailDataReady"), "Report and detail ready after successful load");
            var grid1 = (GridView)Field(form,"gridView1");
            string chemical = Convert.ToString(grid1.GetFocusedRowCellValue("ChemicalID"));
            var detail = (DataTable)((GridControl)Field(form,"gridControl3")).DataSource;
            Check(detail != null && detail.Rows.Count > 0, "Detail grid bound");
            foreach(DataRow row in detail.Rows) Check(Convert.ToString(row["ChemicalID"]) == chemical, "Detail belongs to current chemical");
            building.Text = "B7"; date.DateTime = new DateTime(2026,11,25);
            var oldTimes = (Task)typeof(WeighForm).GetMethod("Add_cbb_Time",Private).Invoke(form,null);
            building.Text = "B1"; date.DateTime = new DateTime(2026,11,21);
            var newTimes = (Task)typeof(WeighForm).GetMethod("Add_cbb_Time",Private).Invoke(form,null);
            var timeLoads = Task.WhenAll(oldTimes,newTimes); var clock = Stopwatch.StartNew();
            while (!timeLoads.IsCompleted && clock.ElapsedMilliseconds < 30000) { Application.DoEvents(); Thread.Sleep(1); }
            Check(timeLoads.IsCompleted, "Rapid date/building changes finish"); timeLoads.GetAwaiter().GetResult();
            Check(!(bool)Field(form,"_loadingTimes") && (bool)Field(form,"_reportDataReady"), "Latest time-list load releases scanner only when ready");
            table = (DataTable)((GridControl)Field(form,"gridControl1")).DataSource;
            Check(table != null, "Date/time event path binds a result table");
            foreach (DataRow row in table.Rows) Check(Convert.ToDateTime(row["ReportDate"]).Date == new DateTime(2026,11,21) && Convert.ToString(row["Factory"]) == "B1" && Convert.ToString(row["ReportTime"]) == time.Text, "Time list and report belong to latest day/building");
            Console.WriteLine("Report UI: " + checks + " checks passed; responsive UI, latest selection, matching detail; no writes/serial"); return 0;
        }
        finally { if(form != null) { typeof(WeighForm).GetMethod("KeepAwake",Private).Invoke(form,new object[]{false}); form.Dispose(); } }
    }
}
