using System;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using Weigh_Chemical_LVL.Cls;

namespace Weigh_Chemical_LVL.Frm
{
    public partial class Weigh_Chemical
    {
        private SimpleButton btn_bao_cao;
        private Panel _reportHostPanel;
        private Panel _reportHeaderPanel;
        private Panel _reportActionBar;
        private Label _lblReportDatePrefix;
        private Label _lblReportHeaderTitle;
        private DateEdit _dtpReportDate;
        private ComboBoxEdit _cbbReportTime;
        private Label _lblReportSummaryCount;
        private SimpleButton _btnReportRefresh;
        private SimpleButton _btnReportExpand;
        private SimpleButton _btnReportExport;
        private GridControl _gridReport;
        private GridView _gridViewReport;
        private bool _isReportPanelVisible;
        private bool _isLoadingSystemReport;
        private bool _syncingReportDate;
        private bool _syncingReportTime;
        private SystemWeighReport.ReportResult _lastDailySystemReport;
        private SystemWeighReport.ReportResult _lastSystemReport;

        private void InitializeReportUi()
        {
            if (cbb_thoigian == null || cbb_thoigian.Parent == null || pal_grid_2 == null)
                return;

            var toolbar = cbb_thoigian.Parent;
            btn_bao_cao = new SimpleButton
            {
                Name = "btn_bao_cao",
                Text = "Báo cáo",
                Location = new Point(btn_che_do_can != null ? btn_che_do_can.Right + 6 : 1338, 4),
                Size = new Size(106, 38),
                TabStop = false
            };
            btn_bao_cao.Appearance.Font = new Font("Segoe UI", 11.5F, FontStyle.Bold);
            btn_bao_cao.LookAndFeel.UseDefaultLookAndFeel = false;
            btn_bao_cao.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
            ApplyReportButtonStyle(false);
            btn_bao_cao.Click += btn_bao_cao_Click;
            toolbar.Controls.Add(btn_bao_cao);
            btn_bao_cao.BringToFront();

            BuildEmbeddedReportPanel();
        }

        private void ApplyReportButtonStyle(bool active)
        {
            if (btn_bao_cao == null) return;
            btn_bao_cao.Text = active ? "Đóng BC" : "Báo cáo";
            btn_bao_cao.Appearance.BackColor = active ? Color.FromArgb(192, 57, 43) : Color.FromArgb(31, 78, 120);
            btn_bao_cao.Appearance.Options.UseBackColor = true;
            btn_bao_cao.Appearance.ForeColor = Color.White;
            btn_bao_cao.Appearance.Options.UseForeColor = true;
        }

        private void BuildEmbeddedReportPanel()
        {
            _reportHostPanel = new Panel
            {
                Name = "panel_system_report",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Visible = false
            };

            // Header bar (xanh navy theo mẫu)
            _reportHeaderPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(31, 78, 120),
                Padding = new Padding(6, 2, 6, 2)
            };

            _lblReportHeaderTitle = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "LVL系统胶水称重率报告\r\nBÁO CÁO TỶ LỆ CÂN HỆ THỐNG"
            };

            // Sub-bar: pickDate chọn ngày (mặc định ngày hiện tại) + đếm tổng + các nút thao tác gọn
            _reportActionBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.FromArgb(242, 246, 250),
                Padding = new Padding(6, 3, 6, 3)
            };

            var leftFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0)
            };

            _lblReportDatePrefix = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(31, 78, 120),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Text = "Ngày:",
                Margin = new Padding(0, 4, 4, 0)
            };

            _dtpReportDate = CreateReportDateEdit(DateTime.Today, width: 102, height: 24, fontSize: 8.5F);
            _dtpReportDate.Name = "dtp_report_date";
            _dtpReportDate.EditValueChanged += async (s, e) =>
            {
                if (_syncingReportDate || !_isReportPanelVisible) return;
                await LoadSystemWeighReportAsync(_dtpReportDate.DateTime.Date);
            };

            _cbbReportTime = CreateReportTimeComboEdit(width: 98, height: 24, fontSize: 8.5F);
            _cbbReportTime.Name = "cbb_report_time";
            _cbbReportTime.Properties.Items.Add(SystemWeighReport.AllTimesLabel);
            _cbbReportTime.SelectedIndex = 0;
            _cbbReportTime.SelectedIndexChanged += (s, e) =>
            {
                if (_syncingReportTime || _lastDailySystemReport == null) return;
                ApplyReportTimeFilter(Convert.ToString(_cbbReportTime.SelectedItem));
            };

            _lblReportSummaryCount = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(31, 78, 120),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Text = "",
                Margin = new Padding(0, 4, 0, 0)
            };

            leftFlow.Controls.Add(_lblReportDatePrefix);
            leftFlow.Controls.Add(_dtpReportDate);
            leftFlow.Controls.Add(_cbbReportTime);
            leftFlow.Controls.Add(_lblReportSummaryCount);

            var btnFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 1, 0, 0)
            };

            _btnReportRefresh = CreateReportActionButton("Làm mới", Color.FromArgb(41, 128, 185), 68);
            _btnReportRefresh.Click += async (s, e) => await LoadSystemWeighReportAsync(_dtpReportDate.DateTime.Date);

            _btnReportExpand = CreateReportActionButton("Phóng to", Color.FromArgb(44, 62, 80), 72);
            _btnReportExpand.Click += (s, e) => ShowExpandedReportDialog();

            _btnReportExport = CreateReportActionButton("Excel", Color.FromArgb(39, 174, 96), 56);
            _btnReportExport.Click += (s, e) => ExportReportToExcel(_gridViewReport);

            btnFlow.Controls.Add(_btnReportRefresh);
            btnFlow.Controls.Add(_btnReportExpand);
            btnFlow.Controls.Add(_btnReportExport);

            _reportActionBar.Controls.Add(btnFlow);
            _reportActionBar.Controls.Add(leftFlow);
            _reportHeaderPanel.Controls.Add(_lblReportHeaderTitle);

            // GridControl báo cáo
            _gridReport = new GridControl { Dock = DockStyle.Fill, Name = "gridControl_report" };
            _gridViewReport = new GridView(_gridReport);
            _gridReport.MainView = _gridViewReport;
            ConfigureSystemReportGridView(_gridViewReport, isExpanded: false);
            _gridViewReport.DoubleClick += (s, e) => HandleReportRowDoubleClick(_gridViewReport);

            _reportHostPanel.Controls.Add(_gridReport);
            _reportHostPanel.Controls.Add(_reportActionBar);
            _reportHostPanel.Controls.Add(_reportHeaderPanel);

            if (UiPreferenceStore.Load() == UiMode.Modern)
                ApplyModernReportPanelTheme(force: true);

            pal_grid_2.Controls.Add(_reportHostPanel);
            _reportHostPanel.BringToFront();
        }

        private bool IsModernReportUi()
        {
            return _isModernUi || UiPreferenceStore.Load() == UiMode.Modern;
        }

        private void ApplyModernReportPanelTheme(bool force = false)
        {
            if ((!force && !_isModernUi) || _reportHostPanel == null)
                return;

            _reportHostPanel.BackColor = UiTheme.CardBg;

            if (_reportHeaderPanel != null)
            {
                _reportHeaderPanel.Height = 30;
                _reportHeaderPanel.BackColor = UiTheme.CardBg;
                _reportHeaderPanel.Padding = new Padding(10, 4, 10, 0);
            }

            if (_lblReportHeaderTitle != null)
            {
                _lblReportHeaderTitle.ForeColor = UiTheme.HeaderNavy;
                _lblReportHeaderTitle.Font = UiTheme.CreateUiFont(9.5F, FontStyle.Bold);
                _lblReportHeaderTitle.TextAlign = ContentAlignment.MiddleLeft;
                string factoryLabel = Info.CurrentFactory.ToString();
                _lblReportHeaderTitle.Text = $"{factoryLabel}系统胶水称重率报告 / BÁO CÁO TỶ LỆ CÂN HỆ THỐNG";
            }

            if (_reportActionBar != null)
            {
                _reportActionBar.Height = 34;
                _reportActionBar.BackColor = UiTheme.CardBg;
                _reportActionBar.Padding = new Padding(10, 3, 10, 4);
            }

            if (_lblReportDatePrefix != null)
            {
                _lblReportDatePrefix.ForeColor = UiTheme.TextMuted;
                _lblReportDatePrefix.Font = UiTheme.CreateUiFont(8.5F, FontStyle.Bold);
                _lblReportDatePrefix.Margin = new Padding(0, 5, 4, 0);
            }

            if (_dtpReportDate != null)
            {
                _dtpReportDate.Size = new Size(106, 26);
                _dtpReportDate.Properties.Appearance.Font = UiTheme.CreateUiFont(8.5F, FontStyle.Bold);
                _dtpReportDate.Properties.Appearance.ForeColor = UiTheme.TextPrimary;
                _dtpReportDate.Properties.Appearance.BorderColor = UiTheme.CardBorder;
                _dtpReportDate.Properties.Appearance.Options.UseBorderColor = true;
            }

            if (_cbbReportTime != null)
            {
                _cbbReportTime.Size = new Size(104, 26);
                _cbbReportTime.Properties.Appearance.Font = UiTheme.CreateUiFont(8.5F, FontStyle.Bold);
                _cbbReportTime.Properties.Appearance.ForeColor = UiTheme.TextPrimary;
                _cbbReportTime.Properties.Appearance.BorderColor = UiTheme.CardBorder;
                _cbbReportTime.Properties.Appearance.Options.UseBorderColor = true;
                _cbbReportTime.Properties.AppearanceDropDown.Font = UiTheme.CreateUiFont(8.5F, FontStyle.Bold);
            }

            if (_lblReportSummaryCount != null)
            {
                _lblReportSummaryCount.ForeColor = UiTheme.HeaderNavy;
                _lblReportSummaryCount.Font = UiTheme.CreateUiFont(8.5F, FontStyle.Bold);
                _lblReportSummaryCount.Margin = new Padding(2, 5, 0, 0);
            }

            if (_btnReportRefresh != null)
            {
                _btnReportRefresh.Size = new Size(78, 26);
                _btnReportRefresh.Appearance.Font = UiTheme.CreateUiFont(8.5F, FontStyle.Bold);
                UiTheme.StyleModernButton(_btnReportRefresh, UiTheme.CardBg, UiTheme.TextPrimary, UiTheme.CardBorder);
            }

            if (_btnReportExpand != null)
            {
                _btnReportExpand.Size = new Size(80, 26);
                _btnReportExpand.Appearance.Font = UiTheme.CreateUiFont(8.5F, FontStyle.Bold);
                UiTheme.StyleModernButton(_btnReportExpand, UiTheme.CardBg, UiTheme.TextPrimary, UiTheme.CardBorder);
            }

            if (_btnReportExport != null)
            {
                _btnReportExport.Size = new Size(64, 26);
                _btnReportExport.Appearance.Font = UiTheme.CreateUiFont(8.5F, FontStyle.Bold);
                UiTheme.StyleModernButton(_btnReportExport, UiTheme.DmBoxBg, UiTheme.DmBoxFg, UiTheme.DmBoxBorder);
            }

            if (_gridReport != null && _gridViewReport != null)
            {
                StyleModernSystemReportGrid(_gridViewReport, _gridReport, isExpanded: false);
            }
        }

        private static void StyleModernSystemReportGrid(GridView view, GridControl grid, bool isExpanded)
        {
            if (view == null || grid == null) return;

            UiTheme.StyleModernGrid(view, grid);
            view.FocusRectStyle = DrawFocusRectStyle.None;
            view.OptionsSelection.EnableAppearanceFocusedRow = false;
            view.RowHeight = isExpanded ? 40 : 28;

            float headerFontSize = isExpanded ? 10.5F : 8.5F;
            float rowFontSize = isExpanded ? 11F : 9F;
            Font headerFont = UiTheme.CreateUiFont(headerFontSize, FontStyle.Bold);
            Font rowFont = UiTheme.CreateUiFont(rowFontSize, FontStyle.Regular);

            view.Appearance.HeaderPanel.Font = headerFont;
            view.Appearance.HeaderPanel.TextOptions.HAlignment = HorzAlignment.Center;
            view.Appearance.HeaderPanel.TextOptions.VAlignment = VertAlignment.Center;
            view.Appearance.HeaderPanel.TextOptions.WordWrap = WordWrap.Wrap;

            view.Appearance.Row.Font = rowFont;
            view.Appearance.Row.TextOptions.HAlignment = HorzAlignment.Center;
            view.Appearance.Row.TextOptions.VAlignment = VertAlignment.Center;
            view.Appearance.Row.Options.UseTextOptions = true;

            foreach (GridColumn col in view.Columns)
            {
                col.AppearanceHeader.Font = headerFont;
                col.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
                col.AppearanceHeader.TextOptions.WordWrap = WordWrap.Wrap;
                col.AppearanceCell.Font = rowFont;
                col.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
                col.AppearanceCell.TextOptions.VAlignment = VertAlignment.Center;
            }
        }

        private static DateEdit CreateReportDateEdit(DateTime initialDate, int width, int height, float fontSize)
        {
            var editor = new DateEdit
            {
                DateTime = initialDate.Date,
                Size = new Size(width, height),
                Margin = new Padding(0, 1, 5, 0),
                TabStop = false
            };
            editor.Properties.AutoHeight = false;
            editor.Properties.BorderStyle = BorderStyles.Simple;
            editor.Properties.DisplayFormat.FormatType = FormatType.DateTime;
            editor.Properties.DisplayFormat.FormatString = "dd/MM/yyyy";
            editor.Properties.EditFormat.FormatType = FormatType.DateTime;
            editor.Properties.EditFormat.FormatString = "dd/MM/yyyy";
            editor.Properties.Mask.EditMask = "dd/MM/yyyy";
            editor.Properties.Mask.UseMaskAsDisplayFormat = true;
            editor.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
            editor.Properties.Appearance.Font = new Font("Segoe UI", fontSize, FontStyle.Bold);
            editor.Properties.Appearance.BackColor = Color.White;
            editor.Properties.Appearance.ForeColor = Color.FromArgb(20, 48, 84);
            editor.Properties.Appearance.Options.UseFont = true;
            editor.Properties.Appearance.Options.UseBackColor = true;
            editor.Properties.Appearance.Options.UseForeColor = true;
            return editor;
        }

        private static ComboBoxEdit CreateReportTimeComboEdit(int width, int height, float fontSize)
        {
            var combo = new ComboBoxEdit
            {
                Size = new Size(width, height),
                Margin = new Padding(0, 1, 6, 0),
                TabStop = false
            };
            combo.Properties.AutoHeight = false;
            combo.Properties.BorderStyle = BorderStyles.Simple;
            combo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
            combo.Properties.Appearance.Font = new Font("Segoe UI", fontSize, FontStyle.Bold);
            combo.Properties.Appearance.BackColor = Color.White;
            combo.Properties.Appearance.ForeColor = Color.FromArgb(20, 48, 84);
            combo.Properties.Appearance.Options.UseFont = true;
            combo.Properties.Appearance.Options.UseBackColor = true;
            combo.Properties.Appearance.Options.UseForeColor = true;
            combo.Properties.AppearanceDropDown.Font = new Font("Segoe UI", fontSize, FontStyle.Bold);
            combo.Properties.AppearanceDropDown.Options.UseFont = true;
            return combo;
        }

        private static SimpleButton CreateReportActionButton(string text, Color backColor, int width)
        {
            var btn = new SimpleButton
            {
                Text = text,
                Size = new Size(width, 24),
                Margin = new Padding(3, 0, 0, 0),
                TabStop = false
            };
            btn.LookAndFeel.UseDefaultLookAndFeel = false;
            btn.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
            btn.Appearance.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btn.Appearance.BackColor = backColor;
            btn.Appearance.Options.UseBackColor = true;
            btn.Appearance.ForeColor = Color.White;
            btn.Appearance.Options.UseForeColor = true;
            return btn;
        }

        private static void ConfigureSystemReportGridView(GridView view, bool isExpanded)
        {
            view.OptionsBehavior.Editable = false;
            view.OptionsBehavior.ReadOnly = true;
            view.OptionsView.ShowGroupPanel = false;
            view.OptionsView.ShowIndicator = false;
            view.OptionsView.EnableAppearanceEvenRow = false;
            view.OptionsView.ColumnAutoWidth = true;
            view.OptionsView.ColumnHeaderAutoHeight = DefaultBoolean.True;
            view.OptionsCustomization.AllowSort = false;
            view.OptionsCustomization.AllowFilter = false;
            view.OptionsCustomization.AllowColumnMoving = false;
            view.OptionsMenu.EnableColumnMenu = false;
            view.FocusRectStyle = DrawFocusRectStyle.None;
            view.RowHeight = isExpanded ? 42 : 28;

            float headerFontSize = isExpanded ? 11F : 8.5F;
            float rowFontSize = isExpanded ? 11.5F : 9F;

            view.Appearance.HeaderPanel.BackColor = Color.FromArgb(31, 78, 120);
            view.Appearance.HeaderPanel.ForeColor = Color.White;
            view.Appearance.HeaderPanel.Font = new Font("Segoe UI", headerFontSize, FontStyle.Bold);
            view.Appearance.HeaderPanel.TextOptions.HAlignment = HorzAlignment.Center;
            view.Appearance.HeaderPanel.TextOptions.VAlignment = VertAlignment.Center;
            view.Appearance.HeaderPanel.TextOptions.WordWrap = WordWrap.Wrap;
            view.Appearance.HeaderPanel.Options.UseBackColor = true;
            view.Appearance.HeaderPanel.Options.UseForeColor = true;
            view.Appearance.HeaderPanel.Options.UseFont = true;
            view.Appearance.HeaderPanel.Options.UseTextOptions = true;

            view.Appearance.Row.Font = new Font("Segoe UI", rowFontSize, FontStyle.Regular);
            view.Appearance.Row.TextOptions.HAlignment = HorzAlignment.Center;
            view.Appearance.Row.TextOptions.VAlignment = VertAlignment.Center;
            view.Appearance.Row.Options.UseFont = true;
            view.Appearance.Row.Options.UseTextOptions = true;

            view.Columns.Clear();

            var colFactory = view.Columns.AddVisible("Factory", "产线\nXưởng");
            colFactory.Width = isExpanded ? 120 : 62;

            var colTotal = view.Columns.AddVisible("TotalCount", "化学品总数\nTổng số chất");
            colTotal.Width = isExpanded ? 140 : 76;

            var colWeighed = view.Columns.AddVisible("WeighedCount", "已称重数量\nSố chất đã cân");
            colWeighed.Width = isExpanded ? 140 : 78;

            var colRate = view.Columns.AddVisible("RatePercent", "系统称重率 (%)\n% cân hệ thống");
            colRate.Width = isExpanded ? 150 : 88;
            colRate.DisplayFormat.FormatType = FormatType.Numeric;
            colRate.DisplayFormat.FormatString = "0.00'%'";

            var colProgress = view.Columns.AddVisible("ProgressValue", "进度\nTiến trình");
            colProgress.Width = isExpanded ? 280 : 135;

            foreach (GridColumn col in view.Columns)
            {
                col.AppearanceHeader.BackColor = Color.FromArgb(31, 78, 120);
                col.AppearanceHeader.ForeColor = Color.White;
                col.AppearanceHeader.Options.UseBackColor = true;
                col.AppearanceHeader.Options.UseForeColor = true;
                col.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
                col.AppearanceHeader.TextOptions.WordWrap = WordWrap.Wrap;
                col.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
                col.AppearanceCell.TextOptions.VAlignment = VertAlignment.Center;
            }

            view.RowCellStyle += SystemReport_RowCellStyle;
            view.CustomDrawCell += SystemReport_CustomDrawCell;
        }

        private static void SystemReport_RowCellStyle(object sender, RowCellStyleEventArgs e)
        {
            var view = sender as GridView;
            if (view == null || e.RowHandle < 0) return;

            bool isTotal = Convert.ToBoolean(view.GetRowCellValue(e.RowHandle, "IsTotalRow") ?? false);
            decimal rate = Convert.ToDecimal(view.GetRowCellValue(e.RowHandle, "RatePercent") ?? 0m);

            if (isTotal)
            {
                e.Appearance.BackColor = Color.FromArgb(221, 235, 247);
                e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
                e.Appearance.ForeColor = Color.FromArgb(20, 48, 84);
                e.Appearance.Options.UseBackColor = true;
                e.Appearance.Options.UseFont = true;
                e.Appearance.Options.UseForeColor = true;
            }
            else if (rate < 100m)
            {
                e.Appearance.BackColor = Color.FromArgb(255, 245, 245);
                if (e.Column.FieldName == "Factory" || e.Column.FieldName == "RatePercent")
                {
                    e.Appearance.ForeColor = Color.FromArgb(192, 57, 43);
                    e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
                    e.Appearance.Options.UseForeColor = true;
                    e.Appearance.Options.UseFont = true;
                }
                e.Appearance.Options.UseBackColor = true;
            }
            else
            {
                // Đủ 100%: giữ nguyên style nhưng đổi toàn bộ màu đỏ sang xanh lá
                e.Appearance.BackColor = Color.FromArgb(240, 255, 244);
                if (e.Column.FieldName == "Factory" || e.Column.FieldName == "RatePercent")
                {
                    e.Appearance.ForeColor = Color.FromArgb(30, 132, 73);
                    e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
                    e.Appearance.Options.UseForeColor = true;
                    e.Appearance.Options.UseFont = true;
                }
                e.Appearance.Options.UseBackColor = true;
            }
        }

        private static void SystemReport_CustomDrawCell(object sender, RowCellCustomDrawEventArgs e)
        {
            var view = sender as GridView;
            if (view == null || e.RowHandle < 0) return;

            bool isTotal = Convert.ToBoolean(view.GetRowCellValue(e.RowHandle, "IsTotalRow") ?? false);
            decimal rate = Convert.ToDecimal(view.GetRowCellValue(e.RowHandle, "RatePercent") ?? 0m);
            bool isComplete = rate >= 100m;

            if (e.Column.FieldName == "ProgressValue")
            {
                e.Handled = true;
                Color cellBg = isTotal
                    ? Color.FromArgb(221, 235, 247)
                    : (isComplete ? Color.FromArgb(240, 255, 244) : Color.FromArgb(255, 245, 245));
                using (var bgBrush = new SolidBrush(cellBg))
                    e.Graphics.FillRectangle(bgBrush, e.Bounds);

                Rectangle barArea = new Rectangle(
                    e.Bounds.X + 4,
                    e.Bounds.Y + 4,
                    Math.Max(0, e.Bounds.Width - 8),
                    Math.Max(0, e.Bounds.Height - 8));

                using (var trackBrush = new SolidBrush(Color.FromArgb(236, 240, 241)))
                    e.Graphics.FillRectangle(trackBrush, barArea);

                decimal clamped = Math.Max(0m, Math.Min(100m, rate));
                int fillWidth = (int)Math.Round(barArea.Width * (double)(clamped / 100m));
                if (fillWidth > 0)
                {
                    Color barColor = isComplete
                        ? Color.FromArgb(0, 200, 83)
                        : Color.FromArgb(231, 76, 60);
                    using (var fillBrush = new SolidBrush(barColor))
                        e.Graphics.FillRectangle(fillBrush, new Rectangle(barArea.X, barArea.Y, fillWidth, barArea.Height));
                }

                using (var borderPen = new Pen(Color.FromArgb(189, 195, 199)))
                    e.Graphics.DrawRectangle(borderPen, barArea.X, barArea.Y, Math.Max(0, barArea.Width - 1), Math.Max(0, barArea.Height - 1));

                return;
            }

            // Vẽ viền đậm nổi bật quanh dòng xưởng: đỏ khi < 100%, xanh lá khi = 100%
            if (!isTotal)
            {
                e.DefaultDraw();
                Color borderColor = isComplete
                    ? Color.FromArgb(39, 174, 96)
                    : Color.FromArgb(220, 53, 69);
                using (var pen = new Pen(borderColor, 1.5f))
                {
                    e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Top, e.Bounds.Right, e.Bounds.Top);
                    e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                    if (e.Column.VisibleIndex == 0)
                        e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Top, e.Bounds.Left, e.Bounds.Bottom);
                }
                e.Handled = true;
            }
        }

        private async Task SetReportPanelVisibleAsync(bool visible)
        {
            if (_reportHostPanel == null) return;

            if (!visible)
            {
                _isReportPanelVisible = false;
                ApplyReportButtonStyle(false);
                _reportHostPanel.Visible = false;
                if (gridControl2 != null)
                {
                    gridControl2.Visible = true;
                    gridControl2.Enabled = true;
                }
                return;
            }

            if (_isModernUi)
                ApplyModernReportPanelTheme();

            _isReportPanelVisible = true;
            ApplyReportButtonStyle(true);
            _reportHostPanel.Visible = true;
            if (gridControl2 != null)
                gridControl2.Visible = false;
            _reportHostPanel.BringToFront();

            DateTime selectedDate = _dtpReportDate != null && _dtpReportDate.DateTime != DateTime.MinValue
                ? _dtpReportDate.DateTime.Date
                : DateTime.Today;
            await LoadSystemWeighReportAsync(selectedDate);
        }

        private async void btn_bao_cao_Click(object sender, EventArgs e)
        {
            if (_reportHostPanel == null) return;
            await SetReportPanelVisibleAsync(!_isReportPanelVisible);
        }

        private void PopulateReportTimeCombo(ComboBoxEdit combo, string[] availableTimes, string preferredTime)
        {
            if (combo == null) return;
            combo.Properties.Items.BeginUpdate();
            try
            {
                combo.Properties.Items.Clear();
                combo.Properties.Items.Add(SystemWeighReport.AllTimesLabel);
                if (availableTimes != null)
                {
                    foreach (string t in availableTimes)
                        combo.Properties.Items.Add(t);
                }
            }
            finally
            {
                combo.Properties.Items.EndUpdate();
            }
            int idx = 0;
            if (!string.IsNullOrWhiteSpace(preferredTime))
            {
                for (int i = 0; i < combo.Properties.Items.Count; i++)
                {
                    if (string.Equals(Convert.ToString(combo.Properties.Items[i]), preferredTime, StringComparison.OrdinalIgnoreCase))
                    {
                        idx = i;
                        break;
                    }
                }
            }
            combo.SelectedIndex = idx;
        }

        private SystemWeighReport.ReportResult ApplyReportTimeFilter(string selectedTime)
        {
            if (_lastDailySystemReport == null) return null;
            var filtered = _lastDailySystemReport.FilterByTime(selectedTime);
            _lastSystemReport = filtered;
            _gridReport.DataSource = filtered.Summary;
            _gridViewReport.RefreshData();
            if (_cbbReportTime != null && !string.Equals(Convert.ToString(_cbbReportTime.SelectedItem), filtered.SelectedTime, StringComparison.OrdinalIgnoreCase))
            {
                _syncingReportTime = true;
                try { PopulateReportTimeCombo(_cbbReportTime, filtered.AvailableTimes, filtered.SelectedTime); }
                finally { _syncingReportTime = false; }
            }
            if (_lblReportSummaryCount != null)
            {
                _lblReportSummaryCount.Text = filtered.Summary.Rows.Count > 0
                    ? $"({filtered.WeighedCompounds}/{filtered.TotalCompounds})"
                    : "(Không có dữ liệu)";
            }
            return filtered;
        }

        private async Task<SystemWeighReport.ReportResult> LoadSystemWeighReportAsync(DateTime? targetDate = null, string preferredTime = null)
        {
            if (_isLoadingSystemReport) return _lastSystemReport;
            _isLoadingSystemReport = true;
            if (_btnReportRefresh != null) _btnReportRefresh.Enabled = false;
            if (btn_bao_cao != null) btn_bao_cao.Enabled = false;
            if (_dtpReportDate != null) _dtpReportDate.Enabled = false;
            if (_cbbReportTime != null) _cbbReportTime.Enabled = false;

            try
            {
                DateTime fallbackDate = _dtpReportDate != null && _dtpReportDate.DateTime != DateTime.MinValue
                    ? _dtpReportDate.DateTime.Date
                    : DateTime.Today;
                DateTime reportDate = (targetDate ?? fallbackDate).Date;
                string desiredTime = preferredTime ?? (_cbbReportTime != null ? Convert.ToString(_cbbReportTime.SelectedItem) : SystemWeighReport.AllTimesLabel);

                if (_dtpReportDate != null && _dtpReportDate.DateTime.Date != reportDate)
                {
                    _syncingReportDate = true;
                    try { _dtpReportDate.DateTime = reportDate; }
                    finally { _syncingReportDate = false; }
                }

                string factoryLabel = Info.CurrentFactory.ToString();
                if (_lblReportHeaderTitle != null)
                    _lblReportHeaderTitle.Text = IsModernReportUi()
                        ? $"{factoryLabel}系统胶水称重率报告 / BÁO CÁO TỶ LỆ CÂN HỆ THỐNG"
                        : $"{factoryLabel}系统胶水称重率报告\r\nBÁO CÁO TỶ LỆ CÂN HỆ THỐNG";
                if (_lblReportSummaryCount != null)
                    _lblReportSummaryCount.Text = "Đang tải...";

                var fullDay = await SystemWeighReport.LoadDailyReportAsync(reportDate, SystemWeighReport.AllTimesLabel);
                if (IsDisposed || !IsHandleCreated) return null;

                _lastDailySystemReport = fullDay;
                _syncingReportTime = true;
                try { PopulateReportTimeCombo(_cbbReportTime, fullDay.AvailableTimes, desiredTime); }
                finally { _syncingReportTime = false; }

                string actualTime = _cbbReportTime != null ? Convert.ToString(_cbbReportTime.SelectedItem) : SystemWeighReport.AllTimesLabel;
                return ApplyReportTimeFilter(actualTime);
            }
            catch (Exception ex)
            {
                WeighDiagnostics.Record("WC-REPORT-ERROR", null, "LOAD_SYSTEM_REPORT", 0, ex.Message);
                if (_lblReportSummaryCount != null)
                    _lblReportSummaryCount.Text = "Lỗi tải [WC-REPORT-ERROR]";
                _Thong_Bao_Can(false, "Không tải được báo cáo tỷ lệ cân hệ thống: " + ex.Message, "WC-REPORT-ERROR");
                return null;
            }
            finally
            {
                _isLoadingSystemReport = false;
                if (!IsDisposed)
                {
                    if (_btnReportRefresh != null) _btnReportRefresh.Enabled = true;
                    if (btn_bao_cao != null) btn_bao_cao.Enabled = true;
                    if (_dtpReportDate != null) _dtpReportDate.Enabled = true;
                    if (_cbbReportTime != null) _cbbReportTime.Enabled = true;
                }
            }
        }

        private void ShowExpandedReportDialog()
        {
            if (_lastSystemReport == null || _lastSystemReport.Summary == null)
            {
                DiagnosticMessageBox.Show("Chưa có dữ liệu báo cáo. Hãy bấm Làm mới trước.", "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string FormatHeader(SystemWeighReport.ReportResult r)
            {
                string timeTag = string.Equals(r.SelectedTime, SystemWeighReport.AllTimesLabel, StringComparison.OrdinalIgnoreCase)
                    ? "Tất cả khung giờ"
                    : "Khung giờ: " + r.SelectedTime;
                return $"{Info.CurrentFactory}系统胶水称重率报告\r\nBÁO CÁO TỶ LỆ CÂN HỆ THỐNG — {r.ReportDate:dd/MM/yyyy} ({timeTag})";
            }

            bool modern = IsModernReportUi();
            using (var dlg = new Form
            {
                Text = $"Báo cáo tỷ lệ cân hệ thống — {_lastSystemReport.ReportDate:dd/MM/yyyy} ({_lastSystemReport.SelectedTime})",
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(1040, 580),
                MinimumSize = new Size(820, 440),
                BackColor = modern ? UiTheme.CanvasBg : Color.White
            })
            {
                var header = new Label
                {
                    Dock = DockStyle.Top,
                    Height = modern ? 58 : 62,
                    BackColor = modern ? UiTheme.HeaderNavy : Color.FromArgb(31, 78, 120),
                    ForeColor = Color.White,
                    Font = modern ? UiTheme.CreateUiFont(13F, FontStyle.Bold) : new Font("Segoe UI", 14F, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Text = FormatHeader(_lastSystemReport)
                };

                var topBar = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = modern ? 44 : 40,
                    BackColor = modern ? UiTheme.CardBg : Color.FromArgb(242, 246, 250),
                    Padding = modern ? new Padding(12, 8, 12, 8) : new Padding(10, 6, 10, 6)
                };
                var leftPick = new FlowLayoutPanel
                {
                    Dock = DockStyle.Left,
                    AutoSize = true,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    BackColor = Color.Transparent
                };

                var lblDate = new Label
                {
                    AutoSize = true,
                    ForeColor = modern ? UiTheme.HeaderNavy : Color.FromArgb(31, 78, 120),
                    Font = modern ? UiTheme.CreateUiFont(9.5F, FontStyle.Bold) : new Font("Segoe UI", 10F, FontStyle.Bold),
                    Text = "Ngày:",
                    Margin = new Padding(0, 4, 4, 0)
                };

                var dtpExpanded = CreateReportDateEdit(_lastSystemReport.ReportDate, width: 114, height: 26, fontSize: 10F);
                dtpExpanded.Margin = new Padding(0, 1, 10, 0);

                var lblTime = new Label
                {
                    AutoSize = true,
                    ForeColor = modern ? UiTheme.HeaderNavy : Color.FromArgb(31, 78, 120),
                    Font = modern ? UiTheme.CreateUiFont(9.5F, FontStyle.Bold) : new Font("Segoe UI", 10F, FontStyle.Bold),
                    Text = "Khung giờ:",
                    Margin = new Padding(0, 4, 4, 0)
                };

                var cbbExpandedTime = CreateReportTimeComboEdit(width: 114, height: 26, fontSize: 10F);
                cbbExpandedTime.Margin = new Padding(0, 1, 12, 0);
                bool syncingExpanded = true;
                PopulateReportTimeCombo(cbbExpandedTime, _lastSystemReport.AvailableTimes, _lastSystemReport.SelectedTime);
                syncingExpanded = false;

                var lblHint = new Label
                {
                    AutoSize = true,
                    ForeColor = modern ? UiTheme.TextMuted : Color.FromArgb(52, 73, 94),
                    Font = modern ? UiTheme.CreateUiFont(9F, FontStyle.Italic) : new Font("Segoe UI", 9.5F, FontStyle.Italic),
                    Text = "Nhấp đúp vào xưởng (hoặc TỔNG) để xem chất chưa cân xong.",
                    Margin = new Padding(0, 5, 0, 0)
                };

                leftPick.Controls.Add(lblDate);
                leftPick.Controls.Add(dtpExpanded);
                leftPick.Controls.Add(lblTime);
                leftPick.Controls.Add(cbbExpandedTime);
                leftPick.Controls.Add(lblHint);

                var grid = new GridControl { Dock = DockStyle.Fill };
                var view = new GridView(grid);
                grid.MainView = view;
                ConfigureSystemReportGridView(view, isExpanded: true);
                if (modern)
                {
                    dtpExpanded.Properties.Appearance.Font = UiTheme.CreateUiFont(9.5F, FontStyle.Bold);
                    dtpExpanded.Properties.Appearance.ForeColor = UiTheme.TextPrimary;
                    dtpExpanded.Properties.Appearance.BorderColor = UiTheme.CardBorder;
                    dtpExpanded.Properties.Appearance.Options.UseBorderColor = true;
                    cbbExpandedTime.Properties.Appearance.Font = UiTheme.CreateUiFont(9.5F, FontStyle.Bold);
                    cbbExpandedTime.Properties.Appearance.ForeColor = UiTheme.TextPrimary;
                    cbbExpandedTime.Properties.Appearance.BorderColor = UiTheme.CardBorder;
                    cbbExpandedTime.Properties.Appearance.Options.UseBorderColor = true;
                    StyleModernSystemReportGrid(view, grid, isExpanded: true);
                }
                grid.DataSource = _lastSystemReport.Summary.Copy();
                view.DoubleClick += (s, e) => HandleReportRowDoubleClick(view);

                dtpExpanded.EditValueChanged += async (s, e) =>
                {
                    if (syncingExpanded) return;
                    dtpExpanded.Enabled = false;
                    cbbExpandedTime.Enabled = false;
                    try
                    {
                        var updated = await LoadSystemWeighReportAsync(dtpExpanded.DateTime.Date, Convert.ToString(cbbExpandedTime.SelectedItem));
                        if (updated != null && !dlg.IsDisposed)
                        {
                            syncingExpanded = true;
                            try { PopulateReportTimeCombo(cbbExpandedTime, updated.AvailableTimes, updated.SelectedTime); }
                            finally { syncingExpanded = false; }
                            dlg.Text = $"Báo cáo tỷ lệ cân hệ thống — {updated.ReportDate:dd/MM/yyyy} ({updated.SelectedTime})";
                            header.Text = FormatHeader(updated);
                            grid.DataSource = updated.Summary.Copy();
                            view.RefreshData();
                        }
                    }
                    finally
                    {
                        if (!dlg.IsDisposed)
                        {
                            dtpExpanded.Enabled = true;
                            cbbExpandedTime.Enabled = true;
                        }
                    }
                };

                cbbExpandedTime.SelectedIndexChanged += (s, e) =>
                {
                    if (syncingExpanded) return;
                    var updated = ApplyReportTimeFilter(Convert.ToString(cbbExpandedTime.SelectedItem));
                    if (updated != null && !dlg.IsDisposed)
                    {
                        dlg.Text = $"Báo cáo tỷ lệ cân hệ thống — {updated.ReportDate:dd/MM/yyyy} ({updated.SelectedTime})";
                        header.Text = FormatHeader(updated);
                        grid.DataSource = updated.Summary.Copy();
                        view.RefreshData();
                    }
                };

                var btnExport = CreateReportActionButton("Xuất Excel (.xlsx)", Color.FromArgb(39, 174, 96), 130);
                if (modern)
                {
                    btnExport.Appearance.Font = UiTheme.CreateUiFont(9.5F, FontStyle.Bold);
                    UiTheme.StyleModernButton(btnExport, UiTheme.DmBoxBg, UiTheme.DmBoxFg, UiTheme.DmBoxBorder);
                }
                btnExport.Dock = DockStyle.Right;
                btnExport.Click += (s, e) => ExportReportToExcel(view);

                topBar.Controls.Add(leftPick);
                topBar.Controls.Add(btnExport);

                dlg.Controls.Add(grid);
                dlg.Controls.Add(topBar);
                dlg.Controls.Add(header);
                dlg.ShowDialog(this);
            }
        }

        private void HandleReportRowDoubleClick(GridView view)
        {
            if (view == null || view.FocusedRowHandle < 0 || _lastSystemReport == null || _lastSystemReport.UnweighedAll == null)
                return;

            bool isTotal = Convert.ToBoolean(view.GetRowCellValue(view.FocusedRowHandle, "IsTotalRow") ?? false);
            string factory = Convert.ToString(view.GetRowCellValue(view.FocusedRowHandle, "Factory"))?.Trim() ?? string.Empty;

            DataTable filtered = _lastSystemReport.UnweighedAll.Clone();
            foreach (DataRow row in _lastSystemReport.UnweighedAll.Rows)
            {
                if (isTotal || string.Equals(Convert.ToString(row["Factory"]).Trim(), factory, StringComparison.OrdinalIgnoreCase))
                    filtered.ImportRow(row);
            }

            if (filtered.Rows.Count == 0)
            {
                string scope = isTotal ? "tất cả các xưởng" : "xưởng " + factory;
                DiagnosticMessageBox.Show(
                    $"Ngày {_lastSystemReport.ReportDate:dd/MM/yyyy}, {scope} đã cân hoàn tất 100% các chất hệ thống.",
                    "Hoàn tất 100%",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            bool modern = IsModernReportUi();
            using (var dlg = new Form
            {
                Text = $"Các chất chưa cân xong — {(isTotal ? "Tất cả xưởng" : "Xưởng " + factory)} ({_lastSystemReport.ReportDate:dd/MM/yyyy})",
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(920, 480),
                MinimumSize = new Size(720, 360),
                BackColor = modern ? UiTheme.CanvasBg : SystemColors.Control
            })
            {
                var grid = new GridControl { Dock = DockStyle.Fill };
                var detailView = new GridView(grid);
                grid.MainView = detailView;
                detailView.OptionsBehavior.Editable = false;
                detailView.OptionsBehavior.ReadOnly = true;
                detailView.OptionsView.ShowGroupPanel = false;
                detailView.OptionsView.ColumnAutoWidth = true;
                detailView.RowHeight = 28;
                detailView.Appearance.HeaderPanel.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                detailView.Appearance.Row.Font = new Font("Segoe UI", 9.5F);

                grid.DataSource = filtered;
                detailView.PopulateColumns();

                if (detailView.Columns["Factory"] != null) detailView.Columns["Factory"].Caption = "Xưởng";
                if (detailView.Columns["ReportTime"] != null) detailView.Columns["ReportTime"].Caption = "Khung giờ";
                if (detailView.Columns["ChemicalID"] != null) detailView.Columns["ChemicalID"].Caption = "Mã hợp chất";
                if (detailView.Columns["ChemicalName"] != null) detailView.Columns["ChemicalName"].Caption = "Tên hợp chất";
                if (detailView.Columns["Stage"] != null) detailView.Columns["Stage"].Caption = "Công đoạn";
                if (detailView.Columns["Total_DinhMuc"] != null)
                {
                    detailView.Columns["Total_DinhMuc"].Caption = "Định mức (kg)";
                    detailView.Columns["Total_DinhMuc"].DisplayFormat.FormatType = FormatType.Numeric;
                    detailView.Columns["Total_DinhMuc"].DisplayFormat.FormatString = "0.###";
                }
                if (detailView.Columns["WeighedComponents"] != null) detailView.Columns["WeighedComponents"].Visible = false;
                if (detailView.Columns["RequiredComponents"] != null) detailView.Columns["RequiredComponents"].Visible = false;
                if (detailView.Columns["StatusText"] != null) detailView.Columns["StatusText"].Caption = "Trạng thái";

                if (modern)
                    UiTheme.StyleModernGrid(detailView, grid);

                detailView.RowCellStyle += (s, e) =>
                {
                    if (e.RowHandle < 0) return;
                    string status = Convert.ToString(detailView.GetRowCellValue(e.RowHandle, "StatusText"));
                    if (status != null && status.StartsWith("Cân dở", StringComparison.OrdinalIgnoreCase))
                    {
                        e.Appearance.ForeColor = Color.DarkOrange;
                        e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
                        e.Appearance.Options.UseForeColor = true;
                        e.Appearance.Options.UseFont = true;
                    }
                };

                var top = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = modern ? 40 : 36,
                    BackColor = modern ? UiTheme.CardBg : Color.FromArgb(242, 246, 250),
                    Padding = modern ? new Padding(12, 7, 12, 7) : new Padding(10, 5, 10, 5)
                };
                var lblCount = new Label
                {
                    Dock = DockStyle.Left,
                    AutoSize = false,
                    Width = 560,
                    Font = modern ? UiTheme.CreateUiFont(9.5F, FontStyle.Bold) : new Font("Segoe UI", 10F, FontStyle.Bold),
                    ForeColor = modern ? UiTheme.MaxBoxFg : Color.FromArgb(192, 57, 43),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Text = $"Còn {filtered.Rows.Count} hợp chất chưa cân đủ (Xưởng: {(isTotal ? "Tất cả" : factory)})"
                };
                var btnExport = CreateReportActionButton("Xuất Excel", Color.FromArgb(39, 174, 96), 95);
                if (modern)
                {
                    btnExport.Appearance.Font = UiTheme.CreateUiFont(9F, FontStyle.Bold);
                    UiTheme.StyleModernButton(btnExport, UiTheme.DmBoxBg, UiTheme.DmBoxFg, UiTheme.DmBoxBorder);
                }
                btnExport.Dock = DockStyle.Right;
                btnExport.Click += (s, e) => ExportReportToExcel(detailView);
                top.Controls.Add(lblCount);
                top.Controls.Add(btnExport);

                dlg.Controls.Add(grid);
                dlg.Controls.Add(top);
                if (modern)
                {
                    var header = new Label
                    {
                        Dock = DockStyle.Top,
                        Height = 42,
                        BackColor = UiTheme.HeaderNavy,
                        ForeColor = Color.White,
                        Font = UiTheme.CreateUiFont(11F, FontStyle.Bold),
                        TextAlign = ContentAlignment.MiddleLeft,
                        Padding = new Padding(12, 0, 12, 0),
                        Text = dlg.Text
                    };
                    dlg.Controls.Add(header);
                }
                dlg.ShowDialog(this);
            }
        }

        private void ExportReportToExcel(GridView view)
        {
            if (view == null || view.RowCount == 0)
            {
                DiagnosticMessageBox.Show("Không có dữ liệu để xuất Excel.", "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string dateTag = _lastSystemReport != null
                ? _lastSystemReport.ReportDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
                : DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            string timeTag = _lastSystemReport != null && !string.Equals(_lastSystemReport.SelectedTime, SystemWeighReport.AllTimesLabel, StringComparison.OrdinalIgnoreCase)
                ? "_" + _lastSystemReport.SelectedTime.Replace(":", "h").Replace("/", "-")
                : "_All";

            using (var saveDlg = new SaveFileDialog
            {
                Title = "Lưu báo cáo tỷ lệ cân hệ thống",
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"BaoCao_TyLeCanHeThong_{Info.CurrentFactory}_{dateTag}{timeTag}.xlsx",
                RestoreDirectory = true
            })
            {
                if (saveDlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    view.ExportToXlsx(saveDlg.FileName);
                    _Thong_Bao_Can(true, "Đã xuất báo cáo Excel thành công.", "WC-REPORT-EXPORT-OK");
                }
                catch (Exception ex)
                {
                    WeighDiagnostics.Record("WC-REPORT-EXPORT-ERROR", null, "EXPORT_XLSX", 0, ex.Message);
                    DiagnosticMessageBox.Show("Không thể xuất file Excel:\n" + ex.Message, "Lỗi xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
