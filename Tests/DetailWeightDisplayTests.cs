using System;
using System.Data;
using System.Globalization;
using System.Reflection;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using WeighForm = Weigh_Chemical_LVL.Frm.Weigh_Chemical;

internal static class DetailWeightDisplayTests
{
    private static int checks;
    private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    private static string Format(object weight, object target)
    {
        return (string)typeof(WeighForm).GetMethod("FormatDetailWeight", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { weight, target });
    }
    private static string FormatTarget(object weight, object target)
    {
        return (string)typeof(WeighForm).GetMethod("FormatDetailTargetWeight", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { weight, target });
    }
    private static void Configure(WeighForm form)
    {
        typeof(WeighForm).GetMethod("ConfigureDetailGridColumns", InstancePrivate).Invoke(form, null);
    }
    [STAThread]
    public static int Main()
    {
        WeighForm form = null;
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            var splitGuard = typeof(WeighForm).GetMethod("ShouldPromptSplitWeighStandard", BindingFlags.Static | BindingFlags.NonPublic);
            Check(!(bool)splitGuard.Invoke(null, new object[] { 110m, "g" }), "110 g never opens kg split dialog");
            Check(!(bool)splitGuard.Invoke(null, new object[] { 0.110m, "kg" }), "110 g stored as 0.110 kg stays below threshold");
            Check(!(bool)splitGuard.Invoke(null, new object[] { 15m, "kg" }), "Exactly 15 kg does not prompt");
            Check((bool)splitGuard.Invoke(null, new object[] { 15.001m, "kg" }), "Above 15 kg prompts");
            Check((bool)splitGuard.Invoke(null, new object[] { 110m, " KG " }), "Kg matching ignores case and surrounding whitespace");
            Check(!(bool)splitGuard.Invoke(null, new object[] { 110m, null }), "Missing unit cannot open split dialog");

            Check(FormatTarget(0.03952m, 0.03952m) == "39.5", "Target grams round to one decimal");
            Check(FormatTarget(0.000486m, 0.000486m) == "0.5", "0.486 g target displays 0.5 g");
            Check(FormatTarget(0.0004m, 0.0004m) == "0.4", "0.4 g target stays visible");
            Check(FormatTarget(0.00045m, 0.00045m) == "0.5", "Gram midpoint rounds away from zero");
            Check(FormatTarget(3m, 3m) == "3000.0", "Whole gram targets retain one decimal");
            Check(FormatTarget(3.4567m, 3.4567m) == "3.457", "Kg target retains three decimals");
            Check(FormatTarget(DBNull.Value, 0.04m) == "", "Missing target stays blank");

            Check(Format(0.04m, 0.04m) == "40.0", "40 g instead of 0.040 kg");
            Check(Format(0.00048m, 0.00048m) == "0.5", "Sub-gram weights round to one decimal");
            Check(Format(0.0004m, 0.0004m) == "0.4", "Requested 0.0004 kg displays as 0.4 g");
            Check(Format(0.0004004m, 0.0004004m) == "0.4", "Round displayed grams after conversion");
            Check(Format(0.0004016m, 0.0004016m) == "0.4", "Gram weights use one decimal");
            Check(Format(3.0004m, 3.0004m) == "3.000", "Raw target above 3 kg keeps kg formatting");

            Check(Format(0.999m, 0.999m) == "999.0", "Below one kg uses grams");
            Check(Format(1m, 1m) == "1000.0", "One kg now uses grams");
            Check(Format(1.01m, 0.999m) == "1010.0", "Actual crossing 1 kg retains target unit");
            Check(Format(0.99m, 1m) == "990.0", "Actual uses the same gram unit as the target");
            Check(Format(2.999m, 2.999m) == "2999.0", "Below 3 kg uses grams");
            Check(Format(3m, 3m) == "3000.0", "Exactly 3 kg uses grams");
            Check(Format(3.001m, 3.001m) == "3.001", "Above 3 kg uses kg");
            Check(Format(3.01m, 3m) == "3010.0", "Actual above boundary retains target gram unit");
            Check(Format(2.99m, 3.001m) == "2.990", "Actual below boundary retains target kg unit");
            Check(Format(0m, 0.04m) == "0.0", "Zero remains zero in grams");
            Check(Format(DBNull.Value, 0.04m) == "", "Missing weight is blank");
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("vi-VN");
            Check(Format(0.00048m, 0.00048m) == "0,5", "Formatting follows decimal culture");
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

            // Create a hidden form without showing it: no Load event, SQL or serial connection.
            form = new WeighForm(); var handle = form.Handle;
            var grid = (GridControl)typeof(WeighForm).GetField("gridControl3", InstancePrivate).GetValue(form);
            var view = (GridView)typeof(WeighForm).GetField("gridView3", InstancePrivate).GetValue(form);
            var table = new DataTable();
            table.Columns.Add("Qty_DM", typeof(decimal)); table.Columns.Add("Weight", typeof(decimal));
            table.Rows.Add(0.04m, 0.0395m); table.Rows.Add(4m, 3.999m); table.Rows.Add(0.0004m, 0.0004m);
            table.Columns.Add("do_chech_G", typeof(decimal));
            table.Columns.Add("Humidity", typeof(string));
            table.Columns.Add("Temp", typeof(string));
            table.Rows[0]["do_chech_G"] = -0.5m;
            table.Rows[0]["Humidity"] = "63.8";
            table.Rows[0]["Temp"] = "32.1";
            grid.DataSource = table; grid.ForceInitialize();
            view.Columns["Qty_DM"].Summary.Add(DevExpress.Data.SummaryItemType.Sum, "Qty_DM");
            view.Columns["Weight"].Summary.Add(DevExpress.Data.SummaryItemType.Sum, "Weight");
            view.Columns["Qty_DM"].AppearanceHeader.Font = new System.Drawing.Font("Arial", 16, System.Drawing.FontStyle.Bold);
            view.Columns["Qty_DM"].AppearanceHeader.ForeColor = System.Drawing.Color.DarkCyan;
            view.Columns["Qty_DM"].AppearanceHeader.Options.UseFont = true;
            view.Columns["Qty_DM"].AppearanceCell.Font = new System.Drawing.Font("Arial", 14);
            view.Columns["Qty_DM"].AppearanceCell.Options.UseFont = true;
            view.Columns["Weight"].AppearanceHeader.Assign(view.Columns["Qty_DM"].AppearanceHeader);
            view.Columns["Weight"].AppearanceCell.Assign(view.Columns["Qty_DM"].AppearanceCell);
            view.Columns.AddVisible("DetailActualUnit"); // Simulate a previous two-unit layout.
            Configure(form); int columnCount = view.Columns.Count;
            Configure(form);
            Check(view.Columns.Count == columnCount, "Refresh does not duplicate unit columns");
            // Reproduce legacy fixed-index refreshes and a hidden Weight column.
            foreach (string field in new[] { "No", "ChemicalID", "ChemicalIDs", "ChemicalName", "Per_DM", "do_chech_G", "Humidity", "Temp", "UserID", "UserDate" })
                if (view.Columns[field] == null) view.Columns.AddVisible(field);
            view.Columns["Weight"].Visible = false;
            for (int refresh = 0; refresh < 20; refresh++)
            {
                view.Columns["do_chech_G"].VisibleIndex = 7;
                view.Columns["Humidity"].VisibleIndex = 8;
                view.Columns["Temp"].VisibleIndex = 9;
                view.Columns["UserID"].VisibleIndex = 10;
                view.Columns["UserDate"].VisibleIndex = 11;
                Configure(form);
                Check(view.Columns["Weight"].Visible && view.Columns["Weight"].VisibleIndex == 7, "Total weight stays visible after refresh");
                Check(view.Columns["Weight"].VisibleIndex == view.Columns["Per_DM"].VisibleIndex + 1, "Total weight follows ratio");
                Check(view.Columns["DetailActualUnit"] == null && view.Columns["do_chech_G"].VisibleIndex == 8, "No duplicate unit; deviation follows total weight");
            }
            Check(view.Columns["Weight"].MinWidth >= 100, "Total weight cannot collapse to a zero-width column");
            Check(view.Columns["Weight"].FieldName == "Weight", "Total weight still binds the saved numeric weight");
            Check(view.GetRowCellDisplayText(0, "do_chech_G") == "-0.5", "Existing deviation formula result is displayed unchanged");
            Check(view.GetRowCellDisplayText(0, "Humidity") == "63.8", "Existing humidity data is displayed unchanged");
            Check(view.GetRowCellDisplayText(0, "Temp") == "32.1", "Existing temperature data is displayed unchanged");
            foreach (string field in new[] { "do_chech_G", "Humidity", "Temp" })
            {
                var column = view.Columns[field];
                Check(column.Visible && column.OptionsColumn.ReadOnly, "Detail data columns visible and read-only");
                Check(column.AppearanceHeader.Font.Equals(view.Columns["Qty_DM"].AppearanceHeader.Font), "Detail data headers use shared font");
                Check(column.AppearanceCell.TextOptions.HAlignment == DevExpress.Utils.HorzAlignment.Center, "Detail data cells centered");
            }
            Check(view.Columns["do_chech_G"].Summary.Count == 1, "Repeated setup does not duplicate deviation sum");


            foreach (string unitField in new[] { "DetailTargetUnit" })
            {
                var unit = view.Columns[unitField];
                var weight = view.Columns["Qty_DM"];
                Check(unit.AppearanceHeader.TextOptions.HAlignment == DevExpress.Utils.HorzAlignment.Center &&
                    unit.AppearanceHeader.TextOptions.VAlignment == DevExpress.Utils.VertAlignment.Center, "Unit header is centered");
                Check(unit.AppearanceCell.TextOptions.HAlignment == DevExpress.Utils.HorzAlignment.Center &&
                    unit.AppearanceCell.TextOptions.VAlignment == DevExpress.Utils.VertAlignment.Center, "Unit cell is centered");
                Check(unit.ColumnEdit.Appearance.TextOptions.HAlignment == DevExpress.Utils.HorzAlignment.Center &&
                    unit.ColumnEdit.Appearance.TextOptions.VAlignment == DevExpress.Utils.VertAlignment.Center, "Unit editor is centered");
                Check(unit.AppearanceHeader.Font.Equals(weight.AppearanceHeader.Font), "Unit header matches weight font");
                Check(unit.AppearanceCell.Font.Equals(weight.AppearanceCell.Font), "Unit cells match weight font");
                Check(unit.AppearanceHeader.ForeColor == weight.AppearanceHeader.ForeColor, "Unit header matches weight color");
                Check(unit.AppearanceHeader.Options.UseFont && unit.AppearanceCell.Options.UseFont, "Copied fonts are applied");
                Check(unit.Width >= System.Windows.Forms.TextRenderer.MeasureText(unit.Caption, unit.AppearanceHeader.Font).Width + 16, "Caption fits at matching font size");
            }
            Check(view.Columns["DetailTargetUnit"].VisibleIndex + 1 == view.Columns["Qty_DM"].VisibleIndex, "Shared unit immediately precedes target");
            Check(view.Columns["DetailActualUnit"] == null, "Second unit column removed");
            Check(view.Columns["Qty_DM"].Summary.Count == 0 && view.Columns["Weight"].Summary.Count == 0, "Mixed-unit footer sums removed");
            Check(!view.Columns["Qty_DM"].Caption.Contains("kg") && !view.Columns["Weight"].Caption.Contains("kg"), "Headers do not assume kg");
            Check(view.GetRowCellDisplayText(0, "Qty_DM") == "40.0", "Real grid renders grams");
            Check(view.GetRowCellDisplayText(2, "Qty_DM") == "0.4", "Bound target renders 0.0004 kg as 0.4 g");
            Check((decimal)view.GetRowCellValue(2, "Qty_DM") == 0.0004m, "Formatting does not round away raw target");
            Check(Convert.ToString(view.GetRowCellValue(2, "DetailTargetUnit")) == "g", "Small target retains gram unit");

            Check(view.GetRowCellDisplayText(0, "Weight") == "39.5", "Real grid renders actual grams");
            Check(Convert.ToString(view.GetRowCellValue(0, "DetailTargetUnit")) == "g", "Target unit column renders g");
            Check(view.GetRowCellDisplayText(1, "Weight") == "3.999", "Actual weight uses the shared kg unit on large targets");
            view.SortInfo.ClearAndAddRange(new[] { new DevExpress.XtraGrid.Columns.GridColumnSortInfo(view.Columns["Qty_DM"], DevExpress.Data.ColumnSortOrder.Descending) });
            Check(view.GetRowCellDisplayText(0, "Qty_DM") == "4.000", "Sorting still uses underlying kg values");
            Check(Convert.ToString(view.GetRowCellValue(0, "DetailTargetUnit")) == "kg", "Sorted row unit follows its source row");
            view.ActiveFilterString = "[Qty_DM] < 1";
            Check(view.DataRowCount == 2, "Filtering still uses original kg values");
            Check(Convert.ToString(view.GetRowCellValue(0, "DetailTargetUnit")) == "g", "Filtered row uses shared matching unit");
            Check((decimal)table.Rows[0]["Qty_DM"] == 0.04m && (decimal)table.Rows[0]["Weight"] == 0.0395m, "Underlying values are unchanged");
            Check(table.Columns.Count == 5, "Display units do not add stored columns");
            Console.WriteLine("PASS: " + checks + " detail-weight presentation checks (no SQL/serial).");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            if (form != null)
            {
                typeof(WeighForm).GetMethod("KeepAwake", InstancePrivate).Invoke(form, new object[] { false });
                form.Dispose();
            }
        }
    }
}