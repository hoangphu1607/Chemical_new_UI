using System;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

namespace Weigh_Chemical_LVL.Cls
{
    public static class UiTheme
    {
        // Canvas & Surfaces
        public static readonly Color CanvasBg = Color.FromArgb(238, 242, 247);       // #EEF2F7
        public static readonly Color CardBg = Color.FromArgb(255, 255, 255);         // #FFFFFF
        public static readonly Color CardBorder = Color.FromArgb(203, 213, 225);     // #CBD5E1
        public static readonly Color HeaderNavy = Color.FromArgb(15, 39, 68);        // #0F2744
        public static readonly Color HeaderNavyMid = Color.FromArgb(31, 78, 120);    // #1F4E78
        public static readonly Color FooterDark = Color.FromArgb(15, 23, 42);        // #0F172A
        public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);       // #0F172A
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);      // #64748B

        // Semantic 3-Color Min / DM / Max Tokens
        public static readonly Color MinBoxBg = Color.FromArgb(254, 249, 195);       // #FEF9C3
        public static readonly Color MinBoxBorder = Color.FromArgb(202, 138, 4);     // #CA8A04
        public static readonly Color MinBoxFg = Color.FromArgb(133, 77, 14);       // #854D0E

        public static readonly Color DmBoxBg = Color.FromArgb(220, 252, 231);        // #DCFCE7
        public static readonly Color DmBoxBorder = Color.FromArgb(22, 163, 74);      // #16A34A
        public static readonly Color DmBoxFg = Color.FromArgb(22, 101, 52);        // #166534

        public static readonly Color MaxBoxBg = Color.FromArgb(254, 226, 226);       // #FEE2E2
        public static readonly Color MaxBoxBorder = Color.FromArgb(220, 38, 38);     // #DC2626
        public static readonly Color MaxBoxFg = Color.FromArgb(153, 27, 27);       // #991B1B

        // Scale 4-State LCD Colors
        public static readonly Color ScaleIdleBg = Color.FromArgb(15, 23, 42);       // #0F172A
        public static readonly Color ScaleOutOfRangeBg = Color.FromArgb(220, 38, 38); // #DC2626
        public static readonly Color ScaleInRangeBg = Color.FromArgb(21, 128, 61);   // #15803D
        public static readonly Color ScaleUnloadBg = Color.FromArgb(217, 119, 6);    // #D97706

        // System vs Outlist Amber Tokens
        public static readonly Color SystemPillBg = Color.FromArgb(220, 252, 231);   // #DCFCE7
        public static readonly Color SystemPillFg = Color.FromArgb(21, 128, 61);     // #15803D
        public static readonly Color AmberBg = Color.FromArgb(254, 243, 199);        // #FEF3C7
        public static readonly Color AmberFg = Color.FromArgb(180, 83, 9);           // #B45309
        public static readonly Color AmberBorder = Color.FromArgb(245, 158, 11);     // #F59E0B

        private static readonly Color GridHeaderBg = Color.FromArgb(241, 245, 249);
        private static readonly Color GridHeaderFg = Color.FromArgb(30, 41, 59);
        private static readonly Color GridLineColor = Color.FromArgb(226, 232, 240);
        private static readonly Color GridFocusedRowBg = Color.FromArgb(219, 234, 254);
        private static readonly Color GridFocusedRowAmberBg = Color.FromArgb(254, 243, 199);

        private static readonly string PreferredFontFamily = ResolvePreferredFontFamily();
        private static readonly Font GridHeaderFont = CreateUiFont(12f, FontStyle.Bold);
        private static readonly Font GridCellFont = CreateUiFont(12.25f, FontStyle.Regular);
        private static readonly Font GridFocusedRowFont = CreateUiFont(12.25f, FontStyle.Bold);
        private static readonly Font GridFooterFont = CreateUiFont(11.5f, FontStyle.Bold);

        private static string ResolvePreferredFontFamily()
        {
            try
            {
                using (var fonts = new InstalledFontCollection())
                {
                    if (fonts.Families.Any(f => string.Equals(f.Name, "Segoe UI", StringComparison.OrdinalIgnoreCase)))
                        return "Segoe UI";
                    if (fonts.Families.Any(f => string.Equals(f.Name, "Microsoft Sans Serif", StringComparison.OrdinalIgnoreCase)))
                        return "Microsoft Sans Serif";
                }
            }
            catch
            {
                // Fall back to system default font family if font enumeration fails.
            }

            return SystemFonts.DefaultFont.FontFamily.Name;
        }

        public static float GetScaleFactor(int screenWidth, int screenHeight)
        {
            if (screenWidth <= 0 || screenHeight <= 0)
                return 1.0f;

            float widthRatio = screenWidth / 1920f;
            float heightRatio = screenHeight / 1080f;
            float raw = Math.Min(widthRatio, heightRatio);

            // Preserve exact 1.0f at 1920x1080 and ~0.88f at 1600x900 with sensible clamping.
            float scale = raw < 1.0f
                ? 1.0f - (1.0f - raw) * 0.72f
                : raw;

            if (scale < 0.80f) return 0.80f;
            if (scale > 1.25f) return 1.25f;
            return scale;
        }

        public static int ScalePx(int px, float scale)
        {
            if (px == 0) return 0;
            int scaled = (int)Math.Round(px * scale, MidpointRounding.AwayFromZero);
            if (px > 0 && scaled < 1) return 1;
            if (px < 0 && scaled > -1) return -1;
            return scaled;
        }

        public static Font CreateUiFont(float size, FontStyle style = FontStyle.Regular)
        {
            float safeSize = size < 6f ? 6f : size;
            return new Font(PreferredFontFamily, safeSize, style);
        }

        public static void StyleModernButton(SimpleButton btn, Color bg, Color fg, Color? border = null)
        {
            if (btn == null) return;

            Color resolvedBorder = border ?? bg;
            Color hoverBg = bg.GetBrightness() > 0.65f
                ? ControlPaint.Dark(bg, 0.06f)
                : ControlPaint.Light(bg, 0.12f);
            Color pressedBg = ControlPaint.Dark(bg, 0.12f);

            btn.LookAndFeel.UseDefaultLookAndFeel = false;
            btn.LookAndFeel.Style = LookAndFeelStyle.Flat;
            btn.ButtonStyle = border.HasValue ? BorderStyles.Simple : BorderStyles.HotFlat;

            btn.Appearance.BackColor = bg;
            btn.Appearance.ForeColor = fg;
            btn.Appearance.BorderColor = resolvedBorder;
            btn.Appearance.Options.UseBackColor = true;
            btn.Appearance.Options.UseForeColor = true;
            btn.Appearance.Options.UseBorderColor = true;

            btn.AppearanceHovered.BackColor = hoverBg;
            btn.AppearanceHovered.ForeColor = fg;
            btn.AppearanceHovered.BorderColor = resolvedBorder;
            btn.AppearanceHovered.Options.UseBackColor = true;
            btn.AppearanceHovered.Options.UseForeColor = true;
            btn.AppearanceHovered.Options.UseBorderColor = true;

            btn.AppearancePressed.BackColor = pressedBg;
            btn.AppearancePressed.ForeColor = fg;
            btn.AppearancePressed.BorderColor = resolvedBorder;
            btn.AppearancePressed.Options.UseBackColor = true;
            btn.AppearancePressed.Options.UseForeColor = true;
            btn.AppearancePressed.Options.UseBorderColor = true;

            btn.AppearanceDisabled.BackColor = Color.FromArgb(241, 245, 249);
            btn.AppearanceDisabled.ForeColor = TextMuted;
            btn.AppearanceDisabled.BorderColor = CardBorder;
            btn.AppearanceDisabled.Options.UseBackColor = true;
            btn.AppearanceDisabled.Options.UseForeColor = true;
            btn.AppearanceDisabled.Options.UseBorderColor = true;
        }

        public static void StyleModernGrid(GridView view, GridControl grid, bool amberHeader = false)
        {
            if (view == null || grid == null) return;

            Color headerBg = amberHeader ? AmberBg : GridHeaderBg;
            Color headerFg = amberHeader ? AmberFg : GridHeaderFg;
            Color focusedBg = amberHeader ? GridFocusedRowAmberBg : GridFocusedRowBg;
            Color focusedFg = amberHeader ? AmberFg : HeaderNavy;

            view.BeginUpdate();
            try
            {
                grid.LookAndFeel.UseDefaultLookAndFeel = false;
                grid.LookAndFeel.Style = LookAndFeelStyle.Flat;

                view.PaintStyleName = "Web";
                view.BorderStyle = BorderStyles.NoBorder;
                view.OptionsView.ShowGroupPanel = false;
                view.OptionsView.ShowIndicator = false;
                view.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
                view.OptionsView.ShowVerticalLines = DefaultBoolean.False;
                view.OptionsView.EnableAppearanceEvenRow = false;
                view.OptionsView.EnableAppearanceOddRow = false;
                view.OptionsView.ColumnHeaderAutoHeight = DefaultBoolean.True;

                view.OptionsSelection.EnableAppearanceFocusedRow = true;
                view.OptionsSelection.EnableAppearanceFocusedCell = false;
                view.FocusRectStyle = DrawFocusRectStyle.RowFocus;

                view.RowHeight = Math.Max(view.RowHeight, 38);
                if (view.ColumnPanelRowHeight > 0 && view.ColumnPanelRowHeight < 44)
                    view.ColumnPanelRowHeight = 44;

                view.Appearance.HorzLine.BackColor = GridLineColor;
                view.Appearance.HorzLine.Options.UseBackColor = true;

                view.Appearance.Empty.BackColor = CardBg;
                view.Appearance.Empty.Options.UseBackColor = true;

                view.Appearance.HeaderPanel.BackColor = headerBg;
                view.Appearance.HeaderPanel.BackColor2 = headerBg;
                view.Appearance.HeaderPanel.ForeColor = headerFg;
                view.Appearance.HeaderPanel.Font = GridHeaderFont;
                view.Appearance.HeaderPanel.TextOptions.WordWrap = WordWrap.Wrap;
                view.Appearance.HeaderPanel.TextOptions.HAlignment = HorzAlignment.Center;
                view.Appearance.HeaderPanel.TextOptions.VAlignment = VertAlignment.Center;
                view.Appearance.HeaderPanel.Options.UseBackColor = true;
                view.Appearance.HeaderPanel.Options.UseForeColor = true;
                view.Appearance.HeaderPanel.Options.UseFont = true;
                view.Appearance.HeaderPanel.Options.UseTextOptions = true;

                view.Appearance.Row.BackColor = CardBg;
                view.Appearance.Row.ForeColor = TextPrimary;
                view.Appearance.Row.Font = GridCellFont;
                view.Appearance.Row.Options.UseBackColor = true;
                view.Appearance.Row.Options.UseForeColor = true;
                view.Appearance.Row.Options.UseFont = true;

                view.Appearance.EvenRow.BackColor = CardBg;
                view.Appearance.EvenRow.Options.UseBackColor = false;
                view.Appearance.OddRow.BackColor = CardBg;
                view.Appearance.OddRow.Options.UseBackColor = false;

                view.Appearance.FocusedRow.BackColor = focusedBg;
                view.Appearance.FocusedRow.BackColor2 = focusedBg;
                view.Appearance.FocusedRow.ForeColor = focusedFg;
                view.Appearance.FocusedRow.Font = GridFocusedRowFont;
                view.Appearance.FocusedRow.Options.UseBackColor = true;
                view.Appearance.FocusedRow.Options.UseForeColor = true;
                view.Appearance.FocusedRow.Options.UseFont = true;

                view.Appearance.FooterPanel.BackColor = GridHeaderBg;
                view.Appearance.FooterPanel.ForeColor = TextPrimary;
                view.Appearance.FooterPanel.Font = GridFooterFont;
                view.Appearance.FooterPanel.Options.UseBackColor = true;
                view.Appearance.FooterPanel.Options.UseForeColor = true;
                view.Appearance.FooterPanel.Options.UseFont = true;

                foreach (GridColumn col in view.Columns)
                {
                    col.AppearanceHeader.BackColor = headerBg;
                    col.AppearanceHeader.BackColor2 = headerBg;
                    col.AppearanceHeader.ForeColor = headerFg;
                    col.AppearanceHeader.Font = GridHeaderFont;
                    col.AppearanceHeader.Options.UseBackColor = true;
                    col.AppearanceHeader.Options.UseForeColor = true;
                    col.AppearanceHeader.Options.UseFont = true;

                    col.AppearanceCell.Font = GridCellFont;
                    col.AppearanceCell.Options.UseFont = true;

                    if (string.Equals(col.FieldName, "DetailTargetUnit", StringComparison.Ordinal))
                    {
                        int unitWidth = Math.Max(
                            60,
                            TextRenderer.MeasureText(col.Caption ?? string.Empty, col.AppearanceHeader.Font).Width + 16);
                        col.MinWidth = 0;
                        col.MaxWidth = 0;
                        col.MinWidth = unitWidth;
                        col.MaxWidth = unitWidth;
                        col.Width = unitWidth;
                    }
                    else if (string.Equals(view.Name, "gridView3", StringComparison.Ordinal)
                        && string.Equals(col.FieldName, "Weight", StringComparison.Ordinal))
                    {
                        col.MinWidth = Math.Max(col.MinWidth, 100);
                    }
                }
            }
            finally
            {
                view.EndUpdate();
            }
        }
    }
}
