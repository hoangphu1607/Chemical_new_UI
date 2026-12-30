// Hidden UI & component regression suite for Modern UI (27.5.1.0) + Dual-Shell Parity.
// Never connects to production SQL Server, COM scales, camera, or network; restores ui_mode.cfg in finally.
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using Weigh_Chemical_LVL.Cls;
using Weigh_Chemical_LVL.Database;
using Weigh_Chemical_LVL.DataModels;
using Weigh_Chemical_LVL.Frm;
using WeighForm = Weigh_Chemical_LVL.Frm.Weigh_Chemical;

internal static class ModernUiTests
{
    private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int _checks;

    private static void Check(bool condition, string label)
    {
        if (!condition)
            throw new Exception("FAIL: " + label);
        _checks++;
    }

    private static object GetField(object target, string name)
    {
        FieldInfo f = target.GetType().GetField(name, InstancePrivate);
        if (f == null)
            throw new MissingFieldException(target.GetType().FullName, name);
        return f.GetValue(target);
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo f = target.GetType().GetField(name, InstancePrivate);
        if (f == null)
            throw new MissingFieldException(target.GetType().FullName, name);
        f.SetValue(target, value);
    }

    private static object GetProp(object target, string name)
    {
        PropertyInfo p = target.GetType().GetProperty(name, InstancePrivate | BindingFlags.Public);
        if (p == null)
            throw new MissingMemberException(target.GetType().FullName, name);
        return p.GetValue(target);
    }

    private static object CallMethod(object target, string name, params object[] args)
    {
        MethodInfo m = target.GetType().GetMethod(name, InstancePrivate | BindingFlags.Public);
        if (m == null)
            throw new MissingMethodException(target.GetType().FullName, name);
        return m.Invoke(target, args);
    }

    private static bool IsOwnVisible(Control control)
    {
        MethodInfo getState = typeof(Control).GetMethod("GetState", InstancePrivate);
        return (bool)getState.Invoke(control, new object[] { 2 }); // STATE_VISIBLE = 0x02
    }

    private static Rectangle GetBoundsInForm(Control control, Form root)
    {
        Rectangle rect = new Rectangle(Point.Empty, control.Size);
        Control current = control;
        while (current != null && current != root)
        {
            rect.Offset(current.Location);
            current = current.Parent;
        }
        if (current != root)
            throw new Exception("Control '" + control.Name + "' is not parented under form");
        return rect;
    }

    private static HashSet<string> GetVisibleColumnFields(GridView view)
    {
        return new HashSet<string>(
            view.Columns.Cast<GridColumn>()
                .Where(c => c.Visible)
                .Select(c => c.FieldName),
            StringComparer.Ordinal);
    }

    private static void KeepAwakeOff(WeighForm form)
    {
        if (form == null || form.IsDisposed)
            return;
        MethodInfo keepAwake = typeof(WeighForm).GetMethod("KeepAwake", InstancePrivate);
        if (keepAwake != null)
            keepAwake.Invoke(form, new object[] { false });
    }

    [STAThread]
    public static int Main()
    {
        string originalCwd = Environment.CurrentDirectory;
        string tempRoot = Path.Combine(Path.GetTempPath(), "modern-ui-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        string primaryCfg = UiPreferenceStore.PrimaryConfigPath;
        string fallbackCfg = UiPreferenceStore.FallbackConfigPath;
        bool hadPrimary = File.Exists(primaryCfg);
        bool hadFallback = File.Exists(fallbackCfg);
        byte[] primaryBytes = hadPrimary ? File.ReadAllBytes(primaryCfg) : null;
        byte[] fallbackBytes = hadFallback ? File.ReadAllBytes(fallbackCfg) : null;
        Info.Factory originalFactory = Info.CurrentFactory;

        try
        {
            Info.CurrentFactory = Info.Factory.LVL;

            TestUiPreferenceStore(tempRoot);
            TestUiTheme();
            TestScaleGaugeControl();
            TestWeighDiagnostics();
            TestFrmUserIdDualShell();
            TestAuxiliaryForms();
            TestWeighChemicalDualShellAndParity(tempRoot);
            TestFindNextUnweighedSummaryRow();

            Console.WriteLine("ModernUiTests: " + _checks + " checks passed; hidden UI & isolated storage only");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
        finally
        {
            Info.CurrentFactory = originalFactory;
            Environment.CurrentDirectory = originalCwd;
            RestoreFile(primaryCfg, hadPrimary, primaryBytes);
            RestoreFile(fallbackCfg, hadFallback, fallbackBytes);
            try
            {
                foreach (string f in Directory.GetFiles(tempRoot, "*", SearchOption.AllDirectories))
                    File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(tempRoot, true);
            }
            catch { }
        }
    }

    private static void RestoreFile(string path, bool existed, byte[] bytes)
    {
        try
        {
            if (existed)
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, bytes);
            }
            else if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch { }
    }

    private static void TestUiPreferenceStore(string root)
    {
        string dir = Path.Combine(root, "prefs");
        Directory.CreateDirectory(dir);

        string missingPrimary = Path.Combine(dir, "missing1.cfg");
        string missingFallback = Path.Combine(dir, "missing2.cfg");
        Check(UiPreferenceStore.Load(missingPrimary, missingFallback) == UiMode.Modern, "Missing config defaults to Modern");

        string corruptPrimary = Path.Combine(dir, "corrupt.cfg");
        File.WriteAllText(corruptPrimary, "invalid-mode-value", Encoding.UTF8);
        Check(UiPreferenceStore.Load(corruptPrimary, missingFallback) == UiMode.Modern, "Corrupt config defaults to Modern");

        // Round-trip Classic & Modern
        string rtPrimary = Path.Combine(dir, "rt.cfg");
        UiPreferenceStore.Save(UiMode.Classic, rtPrimary, missingFallback);
        Check(UiPreferenceStore.Load(rtPrimary, missingFallback) == UiMode.Classic, "Round-trip Classic save/load");
        UiPreferenceStore.Save(UiMode.Modern, rtPrimary, missingFallback);
        Check(UiPreferenceStore.Load(rtPrimary, missingFallback) == UiMode.Modern, "Round-trip Modern save/load");

        // Fallback read when primary is missing or corrupt
        string validFallback = Path.Combine(dir, "fallback.cfg");
        File.WriteAllText(validFallback, "Classic", Encoding.UTF8);
        Check(UiPreferenceStore.Load(corruptPrimary, validFallback) == UiMode.Classic, "Fallback used when primary is corrupt");
        Check(UiPreferenceStore.Load(missingPrimary, validFallback) == UiMode.Classic, "Fallback used when primary is missing");

        // Fallback write when primary fails (existing file used as parent directory -> IOException)
        string blockingFile = Path.Combine(dir, "blocking-file");
        File.WriteAllText(blockingFile, "lock", Encoding.UTF8);
        string unwritablePrimary = Path.Combine(blockingFile, "ui_mode.cfg");
        string fbWrite = Path.Combine(dir, "fb_write.cfg");
        UiPreferenceStore.Save(UiMode.Classic, unwritablePrimary, fbWrite);
        Check(File.Exists(fbWrite) && UiPreferenceStore.Load(unwritablePrimary, fbWrite) == UiMode.Classic, "Save falls back when primary write fails");

        // Read-only primary pre-populated with "Modern" + Save(Classic) -> Load honors fallback Classic override
        string roPrimary = Path.Combine(dir, "readonly-primary.cfg");
        string roFallback = Path.Combine(dir, "readonly-fallback.cfg");
        File.WriteAllText(roPrimary, "Modern", Encoding.UTF8);
        File.SetAttributes(roPrimary, FileAttributes.ReadOnly);
        try
        {
            UiPreferenceStore.Save(UiMode.Classic, roPrimary, roFallback);
            Check(UiPreferenceStore.Load(roPrimary, roFallback) == UiMode.Classic,
                "Read-only primary falls back and Load honors fallback Classic override");
        }
        finally
        {
            try { if (File.Exists(roPrimary)) File.SetAttributes(roPrimary, FileAttributes.Normal); } catch { }
        }

        // Saving Modern to writable primary clears/overrides stale Classic fallback
        string rwPrimary = Path.Combine(dir, "rw-primary.cfg");
        string staleFallback = Path.Combine(dir, "stale-fallback.cfg");
        File.WriteAllText(staleFallback, "Classic", Encoding.UTF8);
        UiPreferenceStore.Save(UiMode.Modern, rwPrimary, staleFallback);
        Check(UiPreferenceStore.Load(rwPrimary, staleFallback) == UiMode.Modern,
            "Saving Modern to writable primary clears/overrides stale fallback");
    }

    private static void TestUiTheme()
    {
        // Semantic color tokens (Yellow Min, Green DM, Red Max)
        Check(UiTheme.MinBoxBg == Color.FromArgb(254, 249, 195)
            && UiTheme.MinBoxBorder == Color.FromArgb(202, 138, 4)
            && UiTheme.MinBoxFg == Color.FromArgb(133, 77, 14), "MinBox tokens match yellow semantic palette");
        Check(UiTheme.MinBoxBg.R > UiTheme.MinBoxBg.B && UiTheme.MinBoxBg.G > UiTheme.MinBoxBg.B, "MinBox background is yellow-toned");

        Check(UiTheme.DmBoxBg == Color.FromArgb(220, 252, 231)
            && UiTheme.DmBoxBorder == Color.FromArgb(22, 163, 74)
            && UiTheme.DmBoxFg == Color.FromArgb(22, 101, 52), "DmBox tokens match green semantic palette");
        Check(UiTheme.DmBoxBorder.G > UiTheme.DmBoxBorder.R && UiTheme.DmBoxBorder.G > UiTheme.DmBoxBorder.B, "DmBox border is green-toned");

        Check(UiTheme.MaxBoxBg == Color.FromArgb(254, 226, 226)
            && UiTheme.MaxBoxBorder == Color.FromArgb(220, 38, 38)
            && UiTheme.MaxBoxFg == Color.FromArgb(153, 27, 27), "MaxBox tokens match red semantic palette");
        Check(UiTheme.MaxBoxBorder.R > UiTheme.MaxBoxBorder.G && UiTheme.MaxBoxBorder.R > UiTheme.MaxBoxBorder.B, "MaxBox border is red-toned");

        // Scale factors for 1600x900 vs 1920x1080
        float s1080 = UiTheme.GetScaleFactor(1920, 1080);
        float s900 = UiTheme.GetScaleFactor(1600, 900);
        Check(Math.Abs(s1080 - 1.0f) < 0.001f, "GetScaleFactor(1920, 1080) == 1.0");
        Check(s900 >= 0.85f && s900 <= 0.92f && s900 < s1080, "GetScaleFactor(1600, 900) scales down proportionally (~0.88)");
        Check(UiTheme.ScalePx(100, s900) < 100 && UiTheme.ScalePx(100, s1080) == 100, "ScalePx scales cleanly");

        // StyleModernGrid preserves DetailTargetUnit, Weight.MinWidth >= 100, and uniform header font/color on gridView3
        using (var grid = new GridControl())
        using (var view = new GridView(grid))
        {
            grid.MainView = view;
            view.Name = "gridView3";
            foreach (string colName in new[] { "DetailTargetUnit", "Qty_DM", "Weight", "do_chech_G", "Humidity", "Temp" })
            {
                GridColumn c = view.Columns.AddVisible(colName);
                c.Caption = colName == "DetailTargetUnit" ? "ĐVT" : colName;
            }
            GridColumn unitCol = view.Columns["DetailTargetUnit"];
            unitCol.OptionsColumn.ReadOnly = true;
            grid.ForceInitialize();

            UiTheme.StyleModernGrid(view, grid, amberHeader: false);
            Check(unitCol.Visible && unitCol.Width >= 60 && unitCol.MinWidth >= 60, "StyleModernGrid preserves DetailTargetUnit visibility and width");
            Check(view.Columns["Weight"].MinWidth >= 100, "StyleModernGrid enforces Weight.MinWidth >= 100 on gridView3");
            Check(!view.OptionsView.EnableAppearanceEvenRow && !view.OptionsView.EnableAppearanceOddRow,
                "StyleModernGrid uses clean solid white background without alternating stripes");
            Check(view.Appearance.Row.BackColor.ToArgb() == Color.White.ToArgb(),
                "StyleModernGrid sets white row background");
            Check(view.Appearance.Row.Font.Size >= 12f && view.Appearance.HeaderPanel.Font.Size >= 11.5f,
                "StyleModernGrid uses enlarged readable header/cell font size");

            Font hFont = unitCol.AppearanceHeader.Font;
            Color hColor = unitCol.AppearanceHeader.ForeColor;
            foreach (string colName in new[] { "Qty_DM", "do_chech_G", "Humidity", "Temp" })
            {
                Check(view.Columns[colName].AppearanceHeader.Font.Equals(hFont), "Uniform header Font on gridView3: " + colName);
                Check(view.Columns[colName].AppearanceHeader.ForeColor == hColor, "Uniform header ForeColor on gridView3: " + colName);
            }

            UiTheme.StyleModernGrid(view, grid, amberHeader: true);
            Check(unitCol.AppearanceHeader.BackColor == UiTheme.AmberBg, "Amber header mode applies AmberBg");
            Check(!view.OptionsView.EnableAppearanceOddRow && view.Appearance.Row.BackColor.ToArgb() == Color.White.ToArgb(),
                "Amber header mode keeps clean white row background");
        }
    }

    private static void TestScaleGaugeControl()
    {
        using (var gauge = new ScaleGaugeControl { Size = new Size(760, 148) })
        {
            IntPtr h = gauge.Handle;
            int invalidations = 0;
            gauge.Invalidated += (s, e) => invalidations++;

            // "Nothing" / null normalization to "—"
            gauge.MinDisplayText = "Nothing";
            gauge.TargetDisplayText = null;
            gauge.MaxDisplayText = "   ";
            Check(gauge.MinDisplayText == "—" && gauge.TargetDisplayText == "—" && gauge.MaxDisplayText == "—",
                "Min/Target/Max Nothing/null/empty normalize to em-dash");

            // Stability progress clamping [0..1]
            gauge.StabilityProgress = -0.5;
            Check(gauge.StabilityProgress == 0.0, "Negative stability progress clamped to 0.0");
            gauge.StabilityProgress = 1.75;
            Check(gauge.StabilityProgress == 1.0, "Over-unity stability progress clamped to 1.0");
            gauge.StabilityProgress = 0.42;
            Check(Math.Abs(gauge.StabilityProgress - 0.42) < 0.0001, "Valid stability progress preserved");

            // Realtime linear needle movement across [0..min..target..max..over]
            MethodInfo needleFn = typeof(ScaleGaugeControl).GetMethod("ComputeNeedleRatio", BindingFlags.Instance | BindingFlags.NonPublic);
            gauge.SetScaleState(ScaleStatus.OutOfRange, "0.0", "g", 0m, 0.1431m, 0.1475m, 0.1519m, "143.1", "147.5", "151.9", 0.0, "");
            float r0 = (float)needleFn.Invoke(gauge, null);
            gauge.SetScaleState(ScaleStatus.OutOfRange, "71.5", "g", 0.07155m, 0.1431m, 0.1475m, 0.1519m, "143.1", "147.5", "151.9", 0.0, "");
            float rHalf = (float)needleFn.Invoke(gauge, null);
            gauge.SetScaleState(ScaleStatus.InRange, "143.1", "g", 0.1431m, 0.1431m, 0.1475m, 0.1519m, "143.1", "147.5", "151.9", 0.0, "");
            float rMin = (float)needleFn.Invoke(gauge, null);
            gauge.SetScaleState(ScaleStatus.InRange, "147.5", "g", 0.1475m, 0.1431m, 0.1475m, 0.1519m, "143.1", "147.5", "151.9", 0.0, "");
            float rTarget = (float)needleFn.Invoke(gauge, null);
            gauge.SetScaleState(ScaleStatus.InRange, "151.9", "g", 0.1519m, 0.1431m, 0.1475m, 0.1519m, "143.1", "147.5", "151.9", 0.0, "");
            float rMax = (float)needleFn.Invoke(gauge, null);
            gauge.SetScaleState(ScaleStatus.OutOfRange, "165.0", "g", 0.1650m, 0.1431m, 0.1475m, 0.1519m, "143.1", "147.5", "151.9", 0.0, "");
            float rOver = (float)needleFn.Invoke(gauge, null);
            Check(r0 < rHalf && rHalf < rMin && Math.Abs(rHalf - 0.165f) < 0.01f,
                "Needle moves linearly in real time from 0 through half-Min to Min");
            Check(Math.Abs(rMin - 0.30f) < 0.005f && Math.Abs(rTarget - 0.50f) < 0.005f && Math.Abs(rMax - 0.70f) < 0.005f,
                "Needle aligns accurately with Min (30%), Target (50%), and Max (70%) ticks");
            Check(rOver > 0.70f && rOver <= 0.97f,
                "Needle advances smoothly past Max tick on overshoot");

            // Duplicate SetScaleState invalidation suppression
            invalidations = 0;
            gauge.SetScaleState(ScaleStatus.InRange, "150.2", "g", 0.1502m, 0.145m, 0.150m, 0.155m,
                "145.0 g", "150.0 g", "155.0 g", 0.65, "ĐẠT · ĐANG GIỮ ỔN ĐỊNH", "1.9 / 3.0s");
            Check(invalidations == 1, "First SetScaleState triggers exactly one invalidation");

            gauge.SetScaleState(ScaleStatus.InRange, "150.2", "g", 0.1502m, 0.145m, 0.150m, 0.155m,
                "145.0 g", "150.0 g", "155.0 g", 0.65, "ĐẠT · ĐANG GIỮ ỔN ĐỊNH", "1.9 / 3.0s");
            Check(invalidations == 1, "Duplicate SetScaleState suppresses redundant invalidation");

            // All 4 ScaleStatus states render cleanly to Bitmap without throwing and produce distinct LCD visuals
            var hashes = new List<int>();
            foreach (ScaleStatus st in new[] { ScaleStatus.Idle, ScaleStatus.OutOfRange, ScaleStatus.InRange, ScaleStatus.WaitingUnload })
            {
                gauge.SetScaleState(
                    st,
                    st == ScaleStatus.Idle ? "0.000" : "14.820",
                    "kg",
                    st == ScaleStatus.Idle ? 0m : 14.820m,
                    14.5m, 15.0m, 15.5m,
                    st == ScaleStatus.Idle ? "Nothing" : "14.500 kg",
                    st == ScaleStatus.Idle ? null : "15.000 kg",
                    st == ScaleStatus.Idle ? "" : "15.500 kg",
                    st == ScaleStatus.InRange ? 2.5 : -1.0,
                    st.ToString(),
                    st == ScaleStatus.InRange ? "2.0 / 3.0s" : null);

                Check(gauge.Status == st, "Status reflects " + st);
                Check(gauge.StabilityProgress == (st == ScaleStatus.InRange ? 1.0 : 0.0), "SetScaleState clamps StabilityProgress for " + st);
                if (st == ScaleStatus.Idle)
                    Check(gauge.MinDisplayText == "—" && gauge.TargetDisplayText == "—" && gauge.MaxDisplayText == "—", "SetScaleState normalizes Nothing/null/empty");

                using (var bmp = new Bitmap(gauge.Width, gauge.Height))
                {
                    gauge.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    int sig = 0;
                    for (int x = 0; x < bmp.Width; x += 12)
                        for (int y = 0; y < bmp.Height; y += 8)
                            sig = unchecked(sig * 31 + bmp.GetPixel(x, y).ToArgb());
                    hashes.Add(sig);
                }
            }
            Check(hashes.Distinct().Count() == 4, "All 4 ScaleStatus states produce distinct painted bitmaps");
        }

        // DrawSevenSegmentText pixel rendering check on a Bitmap
        using (var segBmp = new Bitmap(260, 80))
        using (Graphics g = Graphics.FromImage(segBmp))
        {
            g.Clear(Color.Black);
            ScaleGaugeControl.DrawSevenSegmentText(g, "-123.45", new RectangleF(10, 10, 240, 60), Color.Lime, rightAlign: true);
            int litPixels = 0;
            for (int x = 0; x < segBmp.Width; x++)
                for (int y = 0; y < segBmp.Height; y++)
                    if (segBmp.GetPixel(x, y).G > 200)
                        litPixels++;
            Check(litPixels > 100, "DrawSevenSegmentText draws crisp vector segment pixels (" + litPixels + " px)");
        }
    }

    private static void TestWeighDiagnostics()
    {
        Assembly asm = typeof(WeighForm).Assembly;
        Type diagType = asm.GetType("Weigh_Chemical_LVL.Cls.WeighDiagnostics");
        Type attemptType = asm.GetType("Weigh_Chemical_LVL.Cls.SaveAttempt");
        Check(diagType != null && attemptType != null, "WeighDiagnostics and SaveAttempt exist");

        string build = (string)diagType.GetProperty("Build", StaticAny).GetValue(null);
        Check(!string.IsNullOrWhiteSpace(build) && build.Contains("/"), "WeighDiagnostics.Build contains FileVersion/MVID");

        string tagged = (string)diagType.GetMethod("Tag", StaticAny).Invoke(null, new object[] { "Busy", "WC-UI-SWITCH-BUSY", "SwitchUi", "Weigh_Chemical", 42 });
        Check(tagged == "[WC-UI-SWITCH-BUSY #SwitchUi] Busy", "Tag formats WC-* code and operation");
        string notDup = (string)diagType.GetMethod("Tag", StaticAny).Invoke(null, new object[] { tagged, "WC-OTHER", "Op2", "X", 1 });
        Check(notDup == tagged, "Existing [WC-*] remark is not duplicated");

        object attempt = Activator.CreateInstance(attemptType, true);
        Check((string)attemptType.GetProperty("FailureCode").GetValue(attempt) == "WC-SAVE-NOT-SAVED", "Initial SaveAttempt is WC-SAVE-NOT-SAVED");
        attemptType.GetField("WriteStarted").SetValue(attempt, true);
        Check((string)attemptType.GetProperty("FailureCode").GetValue(attempt) == "WC-SAVE-UNKNOWN", "WriteStarted SaveAttempt is WC-SAVE-UNKNOWN");
        attemptType.GetField("Committed").SetValue(attempt, true);
        Check((string)attemptType.GetProperty("FailureCode").GetValue(attempt) == "WC-SAVE-REFRESH", "Committed SaveAttempt is WC-SAVE-REFRESH");
    }

    private static void TestFrmUserIdDualShell()
    {
        // Modern mode instantiation (no ShowDialog, no SQL/camera/network)
        UiPreferenceStore.Save(UiMode.Modern);
        using (var loginModern = new Frm_UserID())
        {
            IntPtr h = loginModern.Handle;
            var left = (Panel)GetField(loginModern, "_modernLeftPanel");
            var right = (Panel)GetField(loginModern, "_modernRightPanel");
            var table = (TableLayoutPanel)GetField(loginModern, "tableLayoutPanel1");
            var modernToggle = (Control)GetField(loginModern, "_modernUiToggle");
            var classicToggle = (Control)GetField(loginModern, "_classicUiToggle");

            Check(loginModern.ClientSize == new Size(660, 386), "Modern Frm_UserID uses 660x386 2-column card");
            Check(IsOwnVisible(left) && IsOwnVisible(right) && !IsOwnVisible(table), "Modern Frm_UserID shows 2-column panels and hides Classic table");
            var txtUserHost = (Panel)GetField(loginModern, "_txtUserHost");
            var inlineLoginBtn = (Control)GetField(loginModern, "_btnModernLogin");
            var loginTxtUser = (Control)GetField(loginModern, "txt_user");
            Check(txtUserHost != null && inlineLoginBtn != null && inlineLoginBtn.Parent == txtUserHost && loginTxtUser.Parent == txtUserHost,
                "Modern Frm_UserID embeds inline login arrow button inside Số thẻ textbox host");
            string copyrightText = Convert.ToString(GetField(loginModern, "_modernCopyrightText"));
            Check(copyrightText.Contains("LHG-") && copyrightText.Contains(DateTime.Now.Year.ToString()),
                "Modern Frm_UserID displays LHG factory copyright with current year at bottom");
            using (var bmp = new Bitmap(left.Width, left.Height))
            {
                left.DrawToBitmap(bmp, new Rectangle(0, 0, left.Width, left.Height));
            }
            Check(modernToggle != null && classicToggle != null, "Dual-shell UI toggles exist on Frm_UserID");
            Check((UiMode)modernToggle.GetType().GetProperty("Mode").GetValue(modernToggle) == UiMode.Modern, "Modern toggle reflects Modern");

            // Switch to Classic via handler and verify persistence
            CallMethod(loginModern, "OnLoginUiModeSelected", modernToggle, UiMode.Classic);
            Check(UiPreferenceStore.Load() == UiMode.Classic, "Switching on Frm_UserID persists Classic");
            Check(IsOwnVisible(table) && !IsOwnVisible(left), "Live Frm_UserID switches back to Classic layout");
            Check((UiMode)classicToggle.GetType().GetProperty("Mode").GetValue(classicToggle) == UiMode.Classic, "Classic toggle reflects Classic");

            // Switch back to Modern
            CallMethod(loginModern, "OnLoginUiModeSelected", classicToggle, UiMode.Modern);
            Check(UiPreferenceStore.Load() == UiMode.Modern, "Switching back on Frm_UserID persists Modern");
            Check(IsOwnVisible(left) && !IsOwnVisible(table), "Live Frm_UserID switches back to Modern layout");
        }

        // Direct Classic mode startup instantiation
        UiPreferenceStore.Save(UiMode.Classic);
        using (var loginClassic = new Frm_UserID())
        {
            IntPtr h = loginClassic.Handle;
            var table = (TableLayoutPanel)GetField(loginClassic, "tableLayoutPanel1");
            var classicToggle = (Control)GetField(loginClassic, "_classicUiToggle");
            var txtUser = (Control)GetField(loginClassic, "txt_user");
            var cbbFac = (Control)GetField(loginClassic, "cbb_fac");
            var btnFace = (Control)GetField(loginClassic, "btn_Face");

            Check(IsOwnVisible(table), "Classic Frm_UserID keeps tableLayoutPanel1 visible");
            Check(classicToggle != null && classicToggle.Parent == table, "Classic Frm_UserID hosts compact toggle inside tableLayoutPanel1");
            Check((UiMode)classicToggle.GetType().GetProperty("Mode").GetValue(classicToggle) == UiMode.Classic, "Classic Frm_UserID toggle reflects Classic");
            Check(IsOwnVisible(txtUser) && IsOwnVisible(cbbFac) && IsOwnVisible(btnFace), "Classic Frm_UserID keeps user/factory/FaceID controls visible");
        }
    }

    private static void TestAuxiliaryForms()
    {
        foreach (UiMode mode in new[] { UiMode.Modern, UiMode.Classic })
        {
            UiPreferenceStore.Save(mode);
            bool modern = mode == UiMode.Modern;

            using (var frmTime = new Frm_Time { IP = "127.0.0.1", TG = "5" })
            {
                IntPtr h = frmTime.Handle;
                var p1 = (Control)GetField(frmTime, "panelControl1");
                var btnSave = (Control)GetField(frmTime, "btn_luu");
                var lblIp = (Control)GetField(frmTime, "lbl_ip");
                Check(IsOwnVisible(p1) == !modern, "Frm_Time banner visibility matches " + mode);
                Check(btnSave != null && lblIp != null, "Frm_Time preserves core controls in " + mode);
                if (modern)
                {
                    Check(frmTime.ClientSize == new Size(440, 236), "Modern Frm_Time uses compact 440x236 dialog");
                    var footer = (Control)GetField(frmTime, "panelControl4");
                    footer.PerformLayout();
                    Check(IsOwnVisible(btnSave) && btnSave.Left >= 0 && btnSave.Right <= footer.ClientSize.Width && lblIp.Right < btnSave.Left,
                        "Modern Frm_Time footer keeps IP and Save strictly inside bounds without overlap");
                    Check(frmTime.AcceptButton == btnSave, "Modern Frm_Time wires Enter key to Save button");
                }
            }

            using (var frmNotWeigh = new Chemical_Not_Weigh())
            {
                IntPtr h = frmNotWeigh.Handle;
                var p2 = (Control)GetField(frmNotWeigh, "panelControl2");
                var gv1 = (GridView)GetField(frmNotWeigh, "gridView1");
                var gv2 = (GridView)GetField(frmNotWeigh, "gridView2");
                Check(IsOwnVisible(p2) == !modern, "Chemical_Not_Weigh banner visibility matches " + mode);
                Check(gv1 != null && gv2 != null, "Chemical_Not_Weigh preserves both grids in " + mode);
                if (modern)
                {
                    frmNotWeigh.PerformLayout();
                    var tb1 = (Control)GetField(frmNotWeigh, "panelControl3");
                    var btnAdd = (Control)GetField(frmNotWeigh, "btn_add");
                    var btnFind = (Control)GetField(frmNotWeigh, "btn_tim_kiem");
                    Check(IsOwnVisible(btnAdd) && btnAdd.Right <= tb1.ClientSize.Width && btnFind.Right < btnAdd.Left,
                        "Modern Chemical_Not_Weigh toolbar keeps Search and Add buttons visible inside bounds");
                }
            }

            using (var dlg = new frm_Dialogchoice(20m))
            {
                IntPtr h = dlg.Handle;
                dlg.PerformLayout();
                var tb = (TrackBar)GetField(dlg, "trackBar1");
                var lbl2 = (Label)GetField(dlg, "label2");
                var btnOk = (Button)GetField(dlg, "button1");
                Check(dlg.SelectedColor == 15 && tb.Value == 15 && tb.Maximum == 21, "frm_Dialogchoice preserves batch count bounds in " + mode);
                Check(modern ? lbl2.Text == "15 kg/tua" : lbl2.Text == "15", "frm_Dialogchoice formats kg/tua readout for " + mode);
                if (modern)
                {
                    var footer = (Panel)GetField(dlg, "_modernFooterPanel");
                    footer.PerformLayout();
                    Check(IsOwnVisible(btnOk) && btnOk.Width > 0 && btnOk.Height > 0, "Modern frm_Dialogchoice Confirm button is visible");
                    Check(btnOk.Left >= 0 && btnOk.Right <= footer.ClientSize.Width && btnOk.Top >= 0 && btnOk.Bottom <= footer.ClientSize.Height,
                        "Modern frm_Dialogchoice Confirm button stays completely inside footer bounds");
                }
            }
        }
    }

    private static void TestWeighChemicalDualShellAndParity(string tempRoot)
    {
        HashSet<string> classicG1Cols, classicG2Cols, classicG3Cols, classicG3ConfiguredCols;

        // 1. Classic mode baseline capture
        UiPreferenceStore.Save(UiMode.Classic);
        WeighForm classic = null;
        try
        {
            classic = new WeighForm();
            IntPtr h = classic.Handle;
            var gv1 = (GridView)GetField(classic, "gridView1");
            var gv2 = (GridView)GetField(classic, "gridView2");
            var gv3 = (GridView)GetField(classic, "gridView3");

            classicG1Cols = GetVisibleColumnFields(gv1);
            classicG2Cols = GetVisibleColumnFields(gv2);
            classicG3Cols = GetVisibleColumnFields(gv3);

            CallMethod(classic, "ConfigureDetailGridColumns");
            classicG3ConfiguredCols = GetVisibleColumnFields(gv3);

            var btnReport = (Control)GetField(classic, "btn_bao_cao");
            var btnMode = (Control)GetField(classic, "btn_che_do_can");
            var cbbTol = (Control)GetField(classic, "cbb_ti_le");
            Check(IsOwnVisible(btnReport), "Classic mode keeps btn_bao_cao visible");
            Check(btnMode.Text == "Chế độ: Hệ thống", "Classic mode keeps default system mode button text");
            Check(IsOwnVisible(cbbTol), "Classic mode keeps cbb_ti_le visible");

            // Classic ribbonContextMenu1 switch entry
            object ctxMenu = GetField(classic, "ribbonContextMenu1");
            object commands = ctxMenu.GetType().GetProperty("Commands").GetValue(ctxMenu);
            bool hasSwitchToModern = false;
            foreach (object cmd in (System.Collections.IEnumerable)commands)
            {
                string txt = Convert.ToString(cmd.GetType().GetProperty("Text").GetValue(cmd));
                if (txt.Contains("Giao diện Mới") || txt.Contains("Modern"))
                {
                    bool vis = (bool)cmd.GetType().GetProperty("Visible").GetValue(cmd);
                    if (vis) hasSwitchToModern = true;
                }
            }
            Check(hasSwitchToModern, "Classic ribbonContextMenu1 exposes visible switch-to-Modern item");
        }
        finally
        {
            KeepAwakeOff(classic);
            if (classic != null) classic.Dispose();
        }

        // 2. Modern mode checks at 1600x900 and 1920x1080 + Busy UI-switch guards
        UiPreferenceStore.Save(UiMode.Modern);
        WeighForm modern = null;
        try
        {
            modern = new WeighForm();
            modern.StartPosition = FormStartPosition.Manual;
            modern.WindowState = FormWindowState.Normal;
            IntPtr h = modern.Handle;

            // Final Adjustment 2: 100% Classic Columns preserved in Modern
            var gv1 = (GridView)GetField(modern, "gridView1");
            var gv2 = (GridView)GetField(modern, "gridView2");
            var gv3 = (GridView)GetField(modern, "gridView3");

            HashSet<string> modG1 = GetVisibleColumnFields(gv1);
            HashSet<string> modG2 = GetVisibleColumnFields(gv2);
            HashSet<string> modG3 = GetVisibleColumnFields(gv3);
            Check(!classicG1Cols.Except(modG1).Any(), "Modern gridView1 preserves 100% of Classic visible columns");
            Check(!classicG2Cols.Except(modG2).Any(), "Modern gridView2 preserves 100% of Classic visible columns");
            Check(!classicG3Cols.Except(modG3).Any(), "Modern gridView3 preserves 100% of Classic visible columns before ConfigureDetailGridColumns");
            Check(modG1.Contains("Stage"), "gridView1 preserves Stage column");
            Check(modG3.Contains("Per_DM"), "gridView3 preserves Per_DM column");

            CallMethod(modern, "ConfigureDetailGridColumns");

            var waitPanel = (DevExpress.XtraWaitForm.ProgressPanel)GetField(modern, "progressPanel1");
            Check(waitPanel != null && waitPanel.AppearanceCaption.ForeColor == UiTheme.HeaderNavy,
                "Modern progressPanel1 uses Navy industrial caption styling");
            Check(waitPanel != null && waitPanel.AppearanceCaption.Font.Size <= 14f && waitPanel.AppearanceDescription.Font.Size <= 11f,
                "Modern progressPanel1 uses compact non-clipping typography");
            CallMethod(modern, "CenterModernProgressPanel");
            Check(waitPanel.Width <= 400 && waitPanel.Height <= 100,
                "Modern progressPanel1 stays compact and centered");
            CallMethod(modern, "SyncModernGridStyles");
            HashSet<string> modG3Cfg = GetVisibleColumnFields(gv3);
            Check(!classicG3ConfiguredCols.Except(modG3Cfg).Any(), "Modern gridView3 preserves 100% of Classic visible columns after ConfigureDetailGridColumns");
            Check(gv3.Columns["DetailTargetUnit"] != null && gv3.Columns["DetailTargetUnit"].Visible && gv3.Columns["DetailTargetUnit"].Width >= 60, "Modern gridView3 preserves DetailTargetUnit");
            Check(gv3.Columns["Weight"].MinWidth >= 100, "Modern gridView3 preserves Weight.MinWidth >= 100");

            // Check both 1600x900 and 1920x1080 responsive layouts
            foreach (Size sz in new[] { new Size(1600, 900), new Size(1920, 1080) })
            {
                modern.Size = sz;
                CallMethod(modern, "OnModernUiResize");
                modern.PerformLayout();
                Application.DoEvents();

                string tag = sz.Width + "x" + sz.Height;

                // Final Adjustment 1 (Right-Column Swap): 2-tab card ABOVE Active Job Strip & gridControl3
                var tabCard = (Control)GetField(modern, "_rightTabCard");
                var tabLine = (Control)GetField(modern, "_tabBtnLineDetail");
                var tabReport = (Control)GetField(modern, "_tabBtnSystemReport");
                var palGrid2 = (Control)GetField(modern, "pal_grid_2");
                var grid2 = (Control)GetField(modern, "gridControl2");
                var reportHost = (Control)GetField(modern, "_reportHostPanel");
                var activeJob = (Control)GetField(modern, "_activeJobCard");
                var grid3 = (Control)GetField(modern, "gridControl3");

                Check(tabLine.Text == "Chi tiết theo Chuyền" && tabReport.Text == "Báo cáo Tỷ lệ", "Right 2-tab headers match spec at " + tag);
                Check(grid2.Parent == palGrid2 && reportHost.Parent == palGrid2, "pal_grid_2 hosts both gridControl2 and _reportHostPanel");
                Check(palGrid2.Parent == (Control)GetField(modern, "_rightTabContentPanel"), "2-tab card hosts pal_grid_2");

                var lineChart = (Control)GetField(modern, "_lineShareChart");
                Check(lineChart != null && lineChart.Parent == palGrid2, "LineShareChartControl is hosted inside pal_grid_2 at " + tag);
                if (palGrid2.ClientSize.Width >= 680)
                    Check(IsOwnVisible(lineChart) && lineChart.Width >= 230, "LineShareChartControl visible beside gridControl2 at " + tag);

                // Verify LineShareChart data grouping, descending sort, 2-way sync, and auto-hide on Report tab
                if (sz.Width == 1920)
                {
                    var dtLines = new DataTable();
                    dtLines.Columns.Add("Line", typeof(string));
                    dtLines.Columns.Add("RY", typeof(string));
                    dtLines.Columns.Add("Qty_DinhMuc", typeof(decimal));
                    dtLines.Rows.Add("B7-L1", "RY1", 0.450m);
                    dtLines.Rows.Add("B7-L3", "RY2", 0.650m);
                    dtLines.Rows.Add("B7-L1", "RY3", 0.350m); // grouped B7-L1 = 0.800 kg > B7-L3 = 0.650 kg
                    ((GridControl)grid2).DataSource = dtLines;
                    gv2.PopulateColumns();
                    CallMethod(modern, "SyncModernLineShareChart");

                    int itemCount = (int)lineChart.GetType().GetProperty("ItemCount").GetValue(lineChart);
                    Check(itemCount == 2, "LineShareChart groups duplicate lines cleanly");
                    string topLine = (string)lineChart.GetType().GetMethod("GetLineAt").Invoke(lineChart, new object[] { 0 });
                    Check(topLine == "B7-L1", "LineShareChart sorts highest glue kg line first");

                    // Click chart -> selects matching row in gridView2
                    CallMethod(modern, "OnModernLineShareClicked", lineChart, "B7-L3");
                    Check(Convert.ToString(gv2.GetRowCellValue(gv2.FocusedRowHandle, "Line")) == "B7-L3",
                        "Clicking bar in LineShareChart focuses matching row in gridView2");
                    using (var bmp = new Bitmap(lineChart.Width, Math.Max(80, lineChart.Height)))
                    {
                        lineChart.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    }

                    // Hides when Report tab is active, reappears when returning to Line Detail tab
                    CallMethod(modern, "UpdateModernTabStyles", true);
                    Check(!IsOwnVisible(lineChart), "LineShareChart hides when Báo cáo Tỷ lệ tab is active");
                    CallMethod(modern, "UpdateModernTabStyles", false);
                    Check(IsOwnVisible(lineChart), "LineShareChart reappears when returning to Chi tiết theo Chuyền tab");

                    // Empty state renders cleanly
                    ((GridControl)grid2).DataSource = null;
                    CallMethod(modern, "SyncModernLineShareChart");
                    Check((int)lineChart.GetType().GetProperty("ItemCount").GetValue(lineChart) == 0,
                        "LineShareChart clears cleanly on empty/outlist data");
                    using (var bmp = new Bitmap(lineChart.Width, Math.Max(80, lineChart.Height)))
                    {
                        lineChart.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    }
                }

                Rectangle tabRect = GetBoundsInForm(tabCard, modern);
                Rectangle jobRect = GetBoundsInForm(activeJob, modern);
                Rectangle g3Rect = GetBoundsInForm(grid3, modern);
                Check(tabRect.Height > 100 && jobRect.Height > 40 && g3Rect.Height > 100, "Right-column controls have positive layout heights at " + tag);
                Check(tabRect.Bottom <= g3Rect.Top && g3Rect.Bottom <= jobRect.Top,
                    "Right-column order: 2-tab card ABOVE gridControl3 ABOVE Active Job Strip at " + tag);

                // Top Bar labels, visibility, and OutlistUiTests sibling/order invariants
                var lblTime = (Control)GetField(modern, "labelControl2");
                var lblMerge = (Control)GetField(modern, "_lblMergePrefix");
                var cbb1 = (System.Windows.Forms.ComboBox)GetField(modern, "cbb_thoigian");
                var cbb2 = (System.Windows.Forms.ComboBox)GetField(modern, "cbb_thoigian2");
                var btnSearch = (Control)GetField(modern, "btn_timkiem");
                var btnMode = (Control)GetField(modern, "btn_che_do_can");
                var btnReport = (Control)GetField(modern, "btn_bao_cao");
                var lblCount = (Control)GetField(modern, "lbl_chat_da_can");
                var btnTools = (Control)GetField(modern, "_btnTools");

                Check(lblTime.Text == "Giờ:" && lblMerge.Text == "Gộp:", "Modern top bar uses Giờ: and Gộp: labels at " + tag);
                Check(!IsOwnVisible(btnReport), "btn_bao_cao is hidden in Modern top bar at " + tag);
                Check(btnMode.Text == "Chế độ: Hệ thống", "btn_che_do_can preserves default system text at " + tag);
                Check(cbb2.Parent == cbb1.Parent && btnMode.Parent == cbb1.Parent, "Top bar controls share direct parent at " + tag);
                Check(cbb2.Left >= cbb1.Right && cbb2.Top == cbb1.Top, "cbb_thoigian2 sits directly beside cbb_thoigian at " + tag);
                Check(cbb2.Height == cbb1.Height && cbb2.Font.Equals(cbb1.Font), "Both time combos share height and font at " + tag);
                Check(cbb2.Right < btnSearch.Left && btnMode.Left >= btnSearch.Right && btnMode.Right < lblCount.Left && lblCount.Right < btnTools.Left,
                    "Top bar left-to-right non-overlap order preserved at " + tag);
            }

            // ScaleGaugeControl no-clip regression across 1280x720, 1366x768, 1600x900, and 1920x1080
            var scalesPanel = (Control)GetField(modern, "_modernScalesPanel");
            var footerPanel = (Control)GetField(modern, "_modernFooterPanel");
            var gauge1 = (Control)GetField(modern, "_scaleGauge1");
            var gauge2 = (Control)GetField(modern, "_scaleGauge2");
            foreach (Size sz in new[] { new Size(1280, 720), new Size(1366, 768), new Size(1600, 900), new Size(1920, 1080) })
            {
                modern.Size = sz;
                CallMethod(modern, "OnModernUiResize");
                modern.PerformLayout();
                scalesPanel.PerformLayout();
                Application.DoEvents();

                string tag = sz.Width + "x" + sz.Height;
                Rectangle g1Rect = GetBoundsInForm(gauge1, modern);
                Rectangle g2Rect = GetBoundsInForm(gauge2, modern);
                Rectangle footerRect = GetBoundsInForm(footerPanel, modern);
                Check(scalesPanel.Height >= 128, "_modernScalesPanel.Height >= 128 at " + tag);
                Check(g1Rect.Height >= 120 && g2Rect.Height >= 120, "ScaleGaugeControl 1 & 2 preserve >= 120px height at " + tag);
                Check(g1Rect.Bottom <= footerRect.Top && g2Rect.Bottom <= footerRect.Top,
                    "ScaleGaugeControl 1 & 2 bottom <= _modernFooterPanel.Top (no clip) at " + tag);
            }

            // Read-only Sai số label synced with hidden cbb_ti_le
            var cbbTol = (System.Windows.Forms.ComboBox)GetField(modern, "cbb_ti_le");
            var lblTol = (Label)GetField(modern, "_lblToleranceBadge");
            Check(!IsOwnVisible(cbbTol), "cbb_ti_le is hidden in Modern mode");
            cbbTol.Items.Clear();
            cbbTol.Items.AddRange(new object[] { "2", "5" });
            cbbTol.SelectedIndex = 0;
            Check(lblTol.Text == "Sai số: 2%", "Sai số badge syncs with cbb_ti_le selection 2%");
            cbbTol.SelectedIndex = 1;
            Check(lblTol.Text == "Sai số: 5%", "Sai số badge updates when cbb_ti_le changes to 5%");

            // Busy UI-switch guard 1: OutlistBusy() == true blocks RequestSwitchUiModeAsync
            SetField(modern, "_saving", true);
            ((Task)CallMethod(modern, "RequestSwitchUiModeAsync", UiMode.Classic)).GetAwaiter().GetResult();
            Check(!(bool)GetProp(modern, "SwitchUiModeRequested") && UiPreferenceStore.Load() == UiMode.Modern, "RequestSwitchUiModeAsync blocked while _saving=true");
            Check(((Label)GetField(modern, "_lblModernStatus")).Text.Contains("WC-UI-SWITCH-BUSY"), "Busy switch reports WC-UI-SWITCH-BUSY");
            SetField(modern, "_saving", false);

            var lblBox = (Control)GetField(modern, "lbl_qrc_ma_thung");
            lblBox.Text = "PK_LOCK_TEST";
            ((Task)CallMethod(modern, "RequestSwitchUiModeAsync", UiMode.Classic)).GetAwaiter().GetResult();
            Check(!(bool)GetProp(modern, "SwitchUiModeRequested") && UiPreferenceStore.Load() == UiMode.Modern, "RequestSwitchUiModeAsync blocked when box QR is active");
            lblBox.Text = string.Empty;

            // Busy UI-switch guard 2: isolated temp SQLite partial count > 0 blocks RequestSwitchUiModeAsync
            string sqliteDir = Path.Combine(tempRoot, "sqlite-switch-guard");
            Directory.CreateDirectory(sqliteDir);
            Environment.CurrentDirectory = sqliteDir;
            SQLitePCL.Batteries_V2.Init();
            DataLocal.Instant.CreateTable();
            const string partialKey = "2026-12-26|8h30-9h30|B7|WP_OK|W_MAIN|1";
            DataLocal.Instant.SavePartialWeight(new TempSaveScale
            {
                BatchKey = partialKey,
                QtyDM = 20m,
                Weight = 10m,
                TargetWeight = 15m,
                Unit = "KG",
                CreatedAt = DateTime.Now
            });
            SetField(modern, "_SplitBatchKey", partialKey);
            ((Task)CallMethod(modern, "RequestSwitchUiModeAsync", UiMode.Classic)).GetAwaiter().GetResult();
            Check(!(bool)GetProp(modern, "SwitchUiModeRequested") && UiPreferenceStore.Load() == UiMode.Modern,
                "RequestSwitchUiModeAsync blocked when isolated SQLite has partial count > 0");
            Check(((Label)GetField(modern, "_lblModernStatus")).Text.Contains("WC-UI-SWITCH-BUSY"),
                "SQLite partial switch guard reports WC-UI-SWITCH-BUSY");

            // Clean state allows RequestSwitchUiModeAsync to persist and request switch
            SetField(modern, "_SplitBatchKey", null);
            ((Task)CallMethod(modern, "RequestSwitchUiModeAsync", UiMode.Classic)).GetAwaiter().GetResult();
            Check((bool)GetProp(modern, "SwitchUiModeRequested") && (UiMode)GetProp(modern, "RequestedUiMode") == UiMode.Classic,
                "Clean RequestSwitchUiModeAsync sets SwitchUiModeRequested=true and RequestedUiMode=Classic");
            Check(UiPreferenceStore.Load() == UiMode.Classic, "Clean RequestSwitchUiModeAsync persists target mode");
        }
        finally
        {
            KeepAwakeOff(modern);
            if (modern != null && !modern.IsDisposed)
                modern.Dispose();
        }
    }

    private static void TestFindNextUnweighedSummaryRow()
    {
        MethodInfo finder = typeof(WeighForm).GetMethod(
            "FindNextUnweighedSummaryRowHandle",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Check(finder != null, "FindNextUnweighedSummaryRowHandle method exists");

        using (var formHost = new Form())
        using (var grid = new GridControl())
        using (var view = new GridView(grid))
        {
            grid.MainView = view;
            formHost.Controls.Add(grid);
            IntPtr h = formHost.Handle;
            var dt = new DataTable();
            dt.Columns.Add("ChemicalID", typeof(string));
            dt.Columns.Add("Da_Can_Du", typeof(int));
            dt.Columns.Add("MergeHistoryTime", typeof(string));
            dt.Columns.Add("TargetKnown", typeof(bool));

            dt.Rows.Add("C0", 0, "", true);       // 0: unweighed
            dt.Rows.Add("C1", 1, "", true);       // 1: done
            dt.Rows.Add("C2", 0, "08h30", true);  // 2: merge history (skip)
            dt.Rows.Add("C3", 0, "", false);      // 3: unknown target (skip)
            dt.Rows.Add("C4", 1, "", true);       // 4: just completed
            dt.Rows.Add("C5", 0, "", true);       // 5: next unweighed after 4
            dt.Rows.Add("C6", 1, "", true);       // 6: done
            grid.DataSource = dt;
            grid.ForceInitialize();
            view.PopulateColumns();

            int next = (int)finder.Invoke(null, new object[] { view, 4 });
            Check(next == 5, "Selects next unweighed row immediately after completed row");

            dt.Rows[1]["Da_Can_Du"] = 1;
            int skipNext = (int)finder.Invoke(null, new object[] { view, 1 });
            Check(skipNext == 5, "Skips merge-history and unknown-target rows");

            dt.Rows[5]["Da_Can_Du"] = 1;
            int nearestPrior = (int)finder.Invoke(null, new object[] { view, 5 });
            Check(nearestPrior == 0, "Picks nearest unweighed row prior when none remain after completed row");

            dt.Rows[3]["TargetKnown"] = true;
            int closerPrior = (int)finder.Invoke(null, new object[] { view, 5 });
            Check(closerPrior == 3, "Picks closer prior unweighed row (3 over 0)");

            dt.Rows[0]["Da_Can_Du"] = 1;
            dt.Rows[3]["Da_Can_Du"] = 2;
            int partialFallback = (int)finder.Invoke(null, new object[] { view, 5 });
            Check(partialFallback == 3, "Falls back to partial (Da_Can_Du == 2) when no unweighed row remains");

            dt.Rows[3]["Da_Can_Du"] = 1;
            int allDone = (int)finder.Invoke(null, new object[] { view, 5 });
            Check(allDone == -1, "Returns -1 when all summary rows are completed");
        }
    }
}
