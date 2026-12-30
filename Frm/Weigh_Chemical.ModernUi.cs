using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Weigh_Chemical_LVL.Cls;

namespace Weigh_Chemical_LVL.Frm
{
    public partial class Weigh_Chemical
    {
        private bool _isModernUi;
        internal bool SwitchUiModeRequested { get; private set; }
        internal UiMode RequestedUiMode { get; private set; }

        private float _lastModernScale = -1f;
        private float _modernFontScale = -1f;
        private Font _modernTopLabelFont;
        private Font _modernTopComboFont;
        private Font _modernTopBtnFont;
        private Font _modernJobTitleFont;
        private Font _modernJobBadgeFont;
        private Font _modernJobSubFont;
        private bool _centeringProgressPanel;
        private bool _modernLayoutSuspended;
        private bool _modernCom1Connected;
        private bool _modernCom2Connected;
        private int _modernStabilityScaleId;
        private double _modernStabilityProgress;
        private string _modernCountdownCaption;
        private Rectangle _countPillRect;

        // Top Bar additions (all direct children of panelControl3)
        private Label _lblMergePrefix;
        private SimpleButton _btnTools;
        private ContextMenuStrip _toolsMenu;
        private ToolStripMenuItem _menuCloseCom;
        private ToolStripMenuItem _menuOpenCom;
        private ToolStripMenuItem _menuReconnectCom;
        private ToolStripSeparator _menuSep1;
        private ToolStripMenuItem _menuNotWeigh;
        private ToolStripMenuItem _menuReweigh;
        private ToolStripMenuItem _menuClear;
        private ToolStripSeparator _menuSep2;
        private ToolStripMenuItem _menuSwitchClassic;

        // Outlist Banner
        private Panel _outlistBannerPanel;
        private Label _lblOutlistBanner;

        // Middle L2 Split & Right-Column Swap
        private TableLayoutPanel _l2MainTable;
        private Panel _leftSummaryCard;
        private Panel _leftCardHeader;
        private Label _lblLeftCardTitle;
        private SimpleButton _btnLeftRefresh;
        private Panel _leftCardBody;

        private TableLayoutPanel _rightColumnLayout;
        private Panel _rightTabCard;
        private Panel _tabHeaderPanel;
        private SimpleButton _tabBtnLineDetail;
        private SimpleButton _tabBtnSystemReport;
        private Panel _rightTabContentPanel;
        private LineShareChartControl _lineShareChart;
        private bool _lineShareDesiredVisible = true;

        private Panel _rightBottomPanel;
        private Panel _activeJobCard;
        private Panel _activeJobGap;
        private Panel _detailCard;
        private Panel _detailCardHeader;
        private Label _lblDetailCardTitle;
        private Panel _detailCardBody;

        // Active Job Strip controls
        private Label _lblModernChemTitle;
        private Label _lblModernWaitingBadge;
        private Label _lblModernBoxPrefix;
        private Label _lblModernBoxCode;
        private Label _lblToleranceBadge;
        private SimpleButton _btnModernTime;
        private SimpleButton _btnCancelTurn;
        private ToolTip _modernToolTip;

        // Bottom T-Bar (Status overlay, Dual Digital Scales, Footer)
        private Label _lblModernStatus;
        private Panel _modernScalesPanel;
        private TableLayoutPanel _scalesTable;
        private ScaleGaugeControl _scaleGauge1;
        private ScaleGaugeControl _scaleGauge2;
        private Panel _modernFooterPanel;
        private Label _footerUserLbl;
        private Panel _footerCom1Dot;
        private Label _footerCom1Lbl;
        private Panel _footerCom2Dot;
        private Label _footerCom2Lbl;
        private Label _footerClimateLbl;
        private Label _footerMetaLbl;

        private static string T(string vi, string en)
        {
            return Cls.Language.GroupENG ? en : vi;
        }

        private float GetModernScaleFactor()
        {
            int w = ClientSize.Width > 200 ? ClientSize.Width : (_W > 0 ? _W : 1600);
            int h = ClientSize.Height > 200 ? ClientSize.Height : (_H > 0 ? _H : 900);
            return UiTheme.GetScaleFactor(w, h);
        }

        private void EnsureModernFonts(float scale)
        {
            if (_modernTopComboFont != null && Math.Abs(scale - _modernFontScale) <= 0.02f)
                return;

            _modernFontScale = scale;
            _modernTopLabelFont = UiTheme.CreateUiFont(Math.Max(9f, 10.25f * scale), FontStyle.Bold);
            _modernTopComboFont = UiTheme.CreateUiFont(Math.Max(9.5f, 11f * scale), FontStyle.Bold);
            _modernTopBtnFont = UiTheme.CreateUiFont(Math.Max(9f, 10.25f * scale), FontStyle.Bold);
            _modernJobTitleFont = UiTheme.CreateUiFont(Math.Max(10f, 11.5f * scale), FontStyle.Bold);
            _modernJobBadgeFont = UiTheme.CreateUiFont(Math.Max(8.5f, 9.5f * scale), FontStyle.Bold);
            _modernJobSubFont = UiTheme.CreateUiFont(Math.Max(9f, 10f * scale), FontStyle.Bold);
        }

        private void InitializeModernUiShell()
        {
            _isModernUi = UiPreferenceStore.Load() == UiMode.Modern;
            if (!_isModernUi)
                return;

            SuspendLayout();
            try
            {
                float scale = GetModernScaleFactor();
                _lastModernScale = scale;

                BackColor = UiTheme.CanvasBg;
                Font = UiTheme.CreateUiFont(9.75f, FontStyle.Regular);
                _modernToolTip = new ToolTip { AutoPopDelay = 30000, InitialDelay = 200, ReshowDelay = 100 };
                if (components != null)
                    components.Add(_modernToolTip);

                BuildModernTopBar(scale);
                BuildModernOutlistBanner(scale);
                BuildModernL2Layout(scale);
                BuildModernStatusBanner(scale);
                BuildModernScalesRow(scale);
                BuildModernFooter(scale);
                ApplyModernDockOrder();
                WireModernSyncEvents();

                if (progressPanel1 != null)
                {
                    progressPanel1.Parent = this;
                    progressPanel1.Dock = DockStyle.None;
                    ConfigureModernProgressPanel();
                    progressPanel1.VisibleChanged += (s, e) =>
                    {
                        if (_isModernUi && progressPanel1.Visible)
                            CenterModernProgressPanel();
                    };
                    progressPanel1.SizeChanged += (s, e) =>
                    {
                        if (!_centeringProgressPanel && _isModernUi && progressPanel1.Visible)
                            CenterModernProgressPanel();
                    };
                }

                LayoutModernTopBar();
                LayoutModernActiveJobStrip();
                SyncModernOutlistVisuals(_isExtraWeighMode);
                SyncModernGridStyles();
                SyncModernToleranceDisplay();
                SyncModernActiveJobStrip();
                SyncModernScaleGauges();
                SyncModernStatusBanner(lbl_thongbao != null && lbl_thongbao.ForeColor == Color.Lime, lbl_thongbao?.Text);
                SyncModernFooter();
            }
            finally
            {
                ResumeLayout(true);
            }
        }

        private void BuildModernTopBar(float scale)
        {
            panelControl3.BorderStyle = BorderStyles.NoBorder;
            panelControl3.LookAndFeel.UseDefaultLookAndFeel = false;
            panelControl3.LookAndFeel.Style = LookAndFeelStyle.Flat;
            panelControl3.Appearance.BackColor = UiTheme.CardBg;
            panelControl3.Appearance.Options.UseBackColor = true;
            panelControl3.Height = UiTheme.ScalePx(52, scale);
            panelControl3.Paint -= ModernTopBar_Paint;
            panelControl3.Paint += ModernTopBar_Paint;

            labelControl1.Text = T("Ngày:", "Date:");
            labelControl3.Text = T("Xưởng:", "Building:");
            labelControl2.Text = T("Giờ:", "Time:");
            label1.Text = T("Đã cân:", "Weighed:");

            // Undock label1 and lbl_chat_da_can so LayoutModernTopBar positions all direct children cleanly.
            label1.Dock = DockStyle.None;
            label1.AutoSize = false;
            label1.TextAlign = ContentAlignment.MiddleRight;
            label1.BackColor = Color.FromArgb(239, 246, 255);
            label1.ForeColor = UiTheme.HeaderNavy;

            lbl_chat_da_can.Dock = DockStyle.None;
            lbl_chat_da_can.AutoSize = false;
            lbl_chat_da_can.TextAlign = ContentAlignment.MiddleCenter;
            lbl_chat_da_can.BackColor = Color.FromArgb(239, 246, 255);
            lbl_chat_da_can.ForeColor = Color.FromArgb(29, 78, 216);

            if (btn_bao_cao != null)
                btn_bao_cao.Visible = false;
            if (btn_Humidity != null)
                btn_Humidity.Visible = false;

            dt_tungay.Properties.Appearance.BackColor = UiTheme.CardBg;
            dt_tungay.Properties.Appearance.ForeColor = UiTheme.TextPrimary;
            dt_tungay.Properties.BorderStyle = BorderStyles.Simple;

            btn_timkiem.Text = T("Tìm Kiếm", "Search");
            btn_timkiem.ImageOptions.Image = null;
            UiTheme.StyleModernButton(btn_timkiem, UiTheme.HeaderNavy, Color.White, UiTheme.HeaderNavy);

            _lblMergePrefix = new Label
            {
                Name = "_lblMergePrefix",
                AutoSize = false,
                Text = T("Gộp:", "Merge:"),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent,
                ForeColor = UiTheme.TextPrimary
            };

            _btnTools = new SimpleButton
            {
                Name = "_btnTools",
                Text = T("⚙ Công cụ", "⚙ Tools"),
                TabStop = false
            };
            UiTheme.StyleModernButton(_btnTools, Color.FromArgb(241, 245, 249), UiTheme.TextPrimary, UiTheme.CardBorder);
            _btnTools.Click += BtnTools_Click;

            BuildToolsContextMenu();

            // Guarantee direct membership in panelControl3 (OutlistUiTests / MergedTimeUiTests invariant).
            EnsureDirectChild(panelControl3, _lblMergePrefix);
            EnsureDirectChild(panelControl3, _btnTools);
            EnsureDirectChild(panelControl3, dt_tungay);
            EnsureDirectChild(panelControl3, cbb_Xuong);
            EnsureDirectChild(panelControl3, cbb_thoigian);
            EnsureDirectChild(panelControl3, cbb_thoigian2);
            EnsureDirectChild(panelControl3, btn_timkiem);
            if (btn_che_do_can != null)
                EnsureDirectChild(panelControl3, btn_che_do_can);
            EnsureDirectChild(panelControl3, label1);
            EnsureDirectChild(panelControl3, lbl_chat_da_can);
        }

        private void ModernTopBar_Paint(object sender, PaintEventArgs e)
        {
            if (!_isModernUi) return;

            if (_countPillRect.Width > 4 && _countPillRect.Height > 4)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = CreateModernRoundedPath(_countPillRect, 6))
                using (var fill = new SolidBrush(Color.FromArgb(239, 246, 255)))
                using (var pen = new Pen(Color.FromArgb(191, 219, 254), 1f))
                {
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(pen, path);
                }
            }

            using (var borderPen = new Pen(UiTheme.CardBorder, 1f))
            {
                e.Graphics.DrawLine(borderPen, 0, panelControl3.Height - 1, panelControl3.Width, panelControl3.Height - 1);
            }
        }

        private void BuildToolsContextMenu()
        {
            _toolsMenu = new ContextMenuStrip
            {
                Font = UiTheme.CreateUiFont(10f, FontStyle.Regular),
                ShowImageMargin = false
            };
            if (components != null)
                components.Add(_toolsMenu);

            _menuCloseCom = new ToolStripMenuItem(T("Đóng Cổng COM", "Close COM Ports"));
            _menuCloseCom.Click += (s, e) => btn_dongketnoi_Click(s, null);

            _menuOpenCom = new ToolStripMenuItem(T("Mở Cổng 2 COM", "Open 2 COM Ports"));
            _menuOpenCom.Click += (s, e) => btn_moketnoi_Click(s, null);

            _menuReconnectCom = new ToolStripMenuItem(T("Kết Nối Lại", "Reconnect COM"));
            _menuReconnectCom.Click += (s, e) => btn_kn_lai_Click(s, null);

            _menuSep1 = new ToolStripSeparator();

            _menuNotWeigh = new ToolStripMenuItem(T("Thêm Hóa Chất Không Cân", "Add Non-Weigh Chemical"));
            _menuNotWeigh.Click += (s, e) => btn_chemical_not_weigh_Click(s, null);

            _menuReweigh = new ToolStripMenuItem(T("Cân Lại", "Reweigh"));
            _menuReweigh.Click += (s, e) => btn_can_lai_Click(s, null);

            _menuClear = new ToolStripMenuItem(T("Hủy Thao Tác", "Cancel Operation"));
            _menuClear.Click += (s, e) => btn_clear_Click(s, null);

            _menuSep2 = new ToolStripSeparator();

            _menuSwitchClassic = new ToolStripMenuItem(T("Chuyển sang Giao diện Cũ", "Switch to Classic UI"));
            _menuSwitchClassic.Font = UiTheme.CreateUiFont(10f, FontStyle.Bold);
            _menuSwitchClassic.Click += async (s, e) => await RequestSwitchUiModeAsync(UiMode.Classic);

            _toolsMenu.Items.AddRange(new ToolStripItem[]
            {
                _menuCloseCom,
                _menuOpenCom,
                _menuReconnectCom,
                _menuSep1,
                _menuNotWeigh,
                _menuReweigh,
                _menuClear,
                _menuSep2,
                _menuSwitchClassic
            });
        }

        private async void BtnTools_Click(object sender, EventArgs e)
        {
            if (!_isModernUi || _toolsMenu == null || _btnTools == null)
                return;

            bool isAdmin = false;
            try
            {
                if (!string.IsNullOrWhiteSpace(_User_Can))
                    isAdmin = await ClsExecuteSQL._Check_Admin(_User_Can);
            }
            catch
            {
                isAdmin = false;
            }

            if (IsDisposed) return;

            _menuCloseCom.Visible = isAdmin;
            _menuOpenCom.Visible = isAdmin;
            _menuReconnectCom.Visible = isAdmin;
            _menuSep1.Visible = isAdmin;

            _toolsMenu.Show(_btnTools, new Point(0, _btnTools.Height + 2));
        }

        private void BuildModernOutlistBanner(float scale)
        {
            _outlistBannerPanel = new Panel
            {
                Name = "_outlistBannerPanel",
                Dock = DockStyle.Top,
                Height = UiTheme.ScalePx(34, scale),
                BackColor = UiTheme.AmberBg,
                Padding = new Padding(UiTheme.ScalePx(14, scale), 0, UiTheme.ScalePx(14, scale), 0),
                Visible = false
            };
            _outlistBannerPanel.Paint += (s, e) =>
            {
                using (var pen = new Pen(UiTheme.AmberBorder, 1f))
                {
                    e.Graphics.DrawLine(pen, 0, _outlistBannerPanel.Height - 1, _outlistBannerPanel.Width, _outlistBannerPanel.Height - 1);
                }
            };

            _lblOutlistBanner = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = UiTheme.AmberFg,
                BackColor = Color.Transparent,
                Font = UiTheme.CreateUiFont(Math.Max(9f, 10f * scale), FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = T(
                    "CHẾ ĐỘ CÂN THÊM (OUTLIST) — Quét mã hợp chất để tạo lượt mới, nhập định mức rồi quét mã thùng để cân.",
                    "EXTRA WEIGH MODE (OUTLIST) — Scan a compound code to create a new lot, enter target weight, then scan box QR to weigh.")
            };

            _outlistBannerPanel.Controls.Add(_lblOutlistBanner);
            Controls.Add(_outlistBannerPanel);
        }

        private void BuildModernL2Layout(float scale)
        {
            int pad = UiTheme.ScalePx(10, scale);
            int halfGap = UiTheme.ScalePx(5, scale);

            // Keep pal_thong_tin logically active offscreen so lbl_cho_can.VisibleChanged,
            // _canh_lbl_chocan(), and cbb_ti_le.GetSelectedPercentage() keep 100% compatibility.
            pal_thong_tin.Dock = DockStyle.None;
            pal_thong_tin.Location = new Point(-10000, -10000);
            pal_thong_tin.Size = new Size(1200, 98);
            pal_thong_tin.Visible = true;
            pal_thong_tin.TabStop = false;
            cbb_ti_le.Visible = false;

            splitterControl1.Visible = false;
            pal_grid_1_2.Visible = false;
            pal_grid_3.Visible = false;

            _l2MainTable = new TableLayoutPanel
            {
                Name = "_l2MainTable",
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(pad, UiTheme.ScalePx(8, scale), pad, UiTheme.ScalePx(6, scale))
            };
            _l2MainTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
            _l2MainTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));
            _l2MainTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // LEFT COLUMN: Summary Card (gridControl1)
            _leftSummaryCard = CreateBorderedCard("_leftSummaryCard", UiTheme.CardBorder);
            _leftSummaryCard.Dock = DockStyle.Fill;
            _leftSummaryCard.Margin = new Padding(0, 0, halfGap, 0);

            _leftCardHeader = new Panel
            {
                Name = "_leftCardHeader",
                Dock = DockStyle.Top,
                Height = UiTheme.ScalePx(36, scale),
                BackColor = UiTheme.HeaderNavy,
                Padding = new Padding(UiTheme.ScalePx(12, scale), 0, UiTheme.ScalePx(8, scale), 0)
            };

            _lblLeftCardTitle = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Font = UiTheme.CreateUiFont(Math.Max(9.5f, 10.5f * scale), FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = T("BẢNG TỔNG HỢP HÓA CHẤT PHA KEO HÀNG NGÀY", "DAILY CHEMICAL MIXING PLAN")
            };

            _btnLeftRefresh = new SimpleButton
            {
                Name = "_btnLeftRefresh",
                Dock = DockStyle.Right,
                Width = UiTheme.ScalePx(32, scale),
                Text = "↻",
                TabStop = false
            };
            _btnLeftRefresh.Appearance.Font = UiTheme.CreateUiFont(11f, FontStyle.Bold);
            UiTheme.StyleModernButton(_btnLeftRefresh, UiTheme.HeaderNavyMid, Color.White, UiTheme.HeaderNavyMid);
            _btnLeftRefresh.Click += btn_timkiem_Click;

            _leftCardHeader.Controls.Add(_lblLeftCardTitle);
            _leftCardHeader.Controls.Add(_btnLeftRefresh);

            _leftCardBody = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CardBg,
                Padding = new Padding(1)
            };
            gridControl1.Parent = _leftCardBody;
            gridControl1.Dock = DockStyle.Fill;

            _leftSummaryCard.Controls.Add(_leftCardBody);
            _leftSummaryCard.Controls.Add(_leftCardHeader);

            // RIGHT COLUMN (Final Adjustment 1: 2-tab Card ON TOP, Active Job Strip + gridControl3 BELOW)
            _rightColumnLayout = new TableLayoutPanel
            {
                Name = "_rightColumnLayout",
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(halfGap, 0, 0, 0),
                Padding = new Padding(0)
            };
            _rightColumnLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _rightColumnLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
            _rightColumnLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));

            // TOP RIGHT (~42%): 2-Tab Card (Chi tiết theo Chuyền | Báo cáo Tỷ lệ)
            _rightTabCard = CreateBorderedCard("_rightTabCard", UiTheme.CardBorder);
            _rightTabCard.Dock = DockStyle.Fill;
            _rightTabCard.Margin = new Padding(0, 0, 0, UiTheme.ScalePx(6, scale));

            _tabHeaderPanel = new Panel
            {
                Name = "_tabHeaderPanel",
                Dock = DockStyle.Top,
                Height = UiTheme.ScalePx(38, scale),
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(UiTheme.ScalePx(8, scale), UiTheme.ScalePx(5, scale), UiTheme.ScalePx(8, scale), UiTheme.ScalePx(5, scale))
            };
            _tabHeaderPanel.Paint += (s, e) =>
            {
                using (var pen = new Pen(UiTheme.CardBorder, 1f))
                {
                    e.Graphics.DrawLine(pen, 0, _tabHeaderPanel.Height - 1, _tabHeaderPanel.Width, _tabHeaderPanel.Height - 1);
                }
            };

            _tabBtnLineDetail = new SimpleButton
            {
                Name = "_tabBtnLineDetail",
                Text = T("Chi tiết theo Chuyền", "Line Details"),
                Location = new Point(UiTheme.ScalePx(8, scale), UiTheme.ScalePx(5, scale)),
                Size = new Size(UiTheme.ScalePx(170, scale), UiTheme.ScalePx(28, scale)),
                TabStop = false
            };
            _tabBtnLineDetail.Appearance.Font = UiTheme.CreateUiFont(Math.Max(9f, 9.75f * scale), FontStyle.Bold);
            _tabBtnLineDetail.Click += async (s, e) => await SwitchModernRightTabAsync(false);

            _tabBtnSystemReport = new SimpleButton
            {
                Name = "_tabBtnSystemReport",
                Text = T("Báo cáo Tỷ lệ", "System Report"),
                Location = new Point(_tabBtnLineDetail.Right + UiTheme.ScalePx(6, scale), UiTheme.ScalePx(5, scale)),
                Size = new Size(UiTheme.ScalePx(148, scale), UiTheme.ScalePx(28, scale)),
                TabStop = false
            };
            _tabBtnSystemReport.Appearance.Font = UiTheme.CreateUiFont(Math.Max(9f, 9.75f * scale), FontStyle.Bold);
            _tabBtnSystemReport.Click += async (s, e) => await SwitchModernRightTabAsync(true);

            _tabHeaderPanel.Controls.Add(_tabBtnLineDetail);
            _tabHeaderPanel.Controls.Add(_tabBtnSystemReport);

            _rightTabContentPanel = new Panel
            {
                Name = "_rightTabContentPanel",
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CardBg,
                Padding = new Padding(1)
            };

            // Reparent pal_grid_2 as a unit so gridControl2 and _reportHostPanel stay siblings.
            pal_grid_2.BorderStyle = BorderStyles.NoBorder;
            pal_grid_2.Parent = _rightTabContentPanel;
            pal_grid_2.Dock = DockStyle.Fill;

            _lineShareChart = new LineShareChartControl
            {
                Name = "_lineShareChart",
                Dock = DockStyle.Right,
                Width = 320,
                TitleText = T("TỶ TRỌNG THEO CHUYỀN (kg)", "LINE SHARE (kg)"),
                EmptyText = T("Không có dữ liệu chuyền", "No line data")
            };
            _lineShareChart.LineClicked += OnModernLineShareClicked;
            pal_grid_2.Controls.Add(_lineShareChart);
            pal_grid_2.Resize += (s, e) => SyncModernLineShareVisibility();
            EnsureLineShareDockOrder();

            _rightTabCard.Controls.Add(_rightTabContentPanel);
            _rightTabCard.Controls.Add(_tabHeaderPanel);
            UpdateModernTabStyles(false);

            // BOTTOM RIGHT (~58%): Active Job Strip + Component Detail Card (gridControl3)
            _rightBottomPanel = new Panel
            {
                Name = "_rightBottomPanel",
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                Margin = new Padding(0)
            };

            BuildModernActiveJobCard(scale);

            _activeJobGap = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = UiTheme.ScalePx(6, scale),
                BackColor = UiTheme.CanvasBg
            };

            _detailCard = CreateBorderedCard("_detailCard", UiTheme.CardBorder);
            _detailCard.Dock = DockStyle.Fill;

            _detailCardHeader = new Panel
            {
                Name = "_detailCardHeader",
                Dock = DockStyle.Top,
                Height = UiTheme.ScalePx(34, scale),
                BackColor = UiTheme.HeaderNavy,
                Padding = new Padding(UiTheme.ScalePx(12, scale), 0, UiTheme.ScalePx(12, scale), 0)
            };

            _lblDetailCardTitle = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Font = UiTheme.CreateUiFont(Math.Max(9.5f, 10.5f * scale), FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = T("CHI TIẾT HỢP CHẤT — ĐƠN CHẤT", "COMPOUND — COMPONENT DETAILS")
            };
            _detailCardHeader.Controls.Add(_lblDetailCardTitle);

            _detailCardBody = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CardBg,
                Padding = new Padding(1)
            };
            gridControl3.Parent = _detailCardBody;
            gridControl3.Dock = DockStyle.Fill;

            _detailCard.Controls.Add(_detailCardBody);
            _detailCard.Controls.Add(_detailCardHeader);

            // Dock order inside _rightBottomPanel: Fill first (index 0), then gap (Bottom), then activeJobCard (Bottom, outermost).
            _rightBottomPanel.Controls.Add(_detailCard);
            _rightBottomPanel.Controls.Add(_activeJobGap);
            _rightBottomPanel.Controls.Add(_activeJobCard);

            _rightColumnLayout.Controls.Add(_rightTabCard, 0, 0);
            _rightColumnLayout.Controls.Add(_rightBottomPanel, 0, 1);

            _l2MainTable.Controls.Add(_leftSummaryCard, 0, 0);
            _l2MainTable.Controls.Add(_rightColumnLayout, 1, 0);

            Controls.Add(_l2MainTable);
        }

        private void BuildModernActiveJobCard(float scale)
        {
            _activeJobCard = CreateBorderedCard("_activeJobCard", UiTheme.CardBorder);
            _activeJobCard.Dock = DockStyle.Bottom;
            _activeJobCard.Height = UiTheme.ScalePx(70, scale);
            _activeJobCard.Resize += (s, e) => LayoutModernActiveJobStrip();

            _lblModernChemTitle = new Label
            {
                Name = "_lblModernChemTitle",
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = UiTheme.HeaderNavy,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            _lblModernWaitingBadge = new Label
            {
                Name = "_lblModernWaitingBadge",
                AutoSize = false,
                BackColor = UiTheme.SystemPillBg,
                ForeColor = UiTheme.SystemPillFg,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = T("Đang chờ cân", "Waiting..."),
                Visible = false
            };

            _lblModernBoxPrefix = new Label
            {
                Name = "_lblModernBoxPrefix",
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = UiTheme.TextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = T("Thùng:", "Box:")
            };

            _lblModernBoxCode = new Label
            {
                Name = "_lblModernBoxCode",
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(15, 118, 110),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            _lblToleranceBadge = new Label
            {
                Name = "_lblToleranceBadge",
                AutoSize = false,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle,
                TextAlign = ContentAlignment.MiddleCenter
            };
            _lblToleranceBadge.MouseHover += LblToleranceBadge_MouseHover;

            _btnModernTime = new SimpleButton
            {
                Name = "_btnModernTime",
                TabStop = false
            };
            UiTheme.StyleModernButton(
                _btnModernTime,
                Color.FromArgb(239, 246, 255),
                Color.FromArgb(29, 78, 216),
                Color.FromArgb(191, 219, 254));
            _btnModernTime.Click += (s, e) => btn_time_Click(s, e);

            _btnCancelTurn = new SimpleButton
            {
                Name = "_btnCancelTurn",
                Text = T("✕ Hủy lượt", "✕ Cancel"),
                TabStop = false
            };
            UiTheme.StyleModernButton(
                _btnCancelTurn,
                Color.FromArgb(254, 242, 242),
                Color.FromArgb(185, 28, 28),
                Color.FromArgb(254, 202, 202));
            _btnCancelTurn.Click += BtnCancelTurn_Click;

            _activeJobCard.Controls.AddRange(new Control[]
            {
                _lblModernChemTitle,
                _lblModernWaitingBadge,
                _lblModernBoxPrefix,
                _lblModernBoxCode,
                _lblToleranceBadge,
                _btnModernTime,
                _btnCancelTurn
            });
        }

        private void LblToleranceBadge_MouseHover(object sender, EventArgs e)
        {
            if (!_isModernUi || _modernToolTip == null || _lblToleranceBadge == null)
                return;

            string cleanText = (cbb_ti_le?.Text ?? string.Empty).Trim().TrimEnd('%').Trim();
            if (decimal.TryParse(cleanText, out decimal per))
            {
                decimal result = per / 100.0m;
                _modernToolTip.Show($"{per}% = {per} / 100 = {result}", _lblToleranceBadge, 30000);
            }
        }

        private async void BtnCancelTurn_Click(object sender, EventArgs e)
        {
            if (!_isModernUi) return;

            if (_pendingCommittedSave != null)
            {
                await RefreshCommittedSaveAsync();
                return;
            }

            string msg = T(
                "Bạn có chắc muốn hủy lượt cân đang thao tác? Các đơn chất đã lưu lên hệ thống vẫn được giữ nguyên.",
                "Are you sure you want to cancel the current weighing turn? Already committed components remain saved.");
            var answer = DiagnosticMessageBox.Show(
                this,
                msg,
                T("Xác nhận hủy lượt", "Confirm Cancel"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (answer != DialogResult.Yes)
                return;

            await CancelWeighingAsync();
            SyncModernActiveJobStrip();
            SyncModernScaleGauges();
        }

        private void BuildModernStatusBanner(float scale)
        {
            pal_thong_bao.BorderStyle = BorderStyles.NoBorder;
            pal_thong_bao.LookAndFeel.UseDefaultLookAndFeel = false;
            pal_thong_bao.LookAndFeel.Style = LookAndFeelStyle.Flat;
            pal_thong_bao.Appearance.BackColor = Color.FromArgb(30, 41, 59);
            pal_thong_bao.Appearance.Options.UseBackColor = true;
            pal_thong_bao.Height = UiTheme.ScalePx(38, scale);

            _lblModernStatus = new Label
            {
                Name = "_lblModernStatus",
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                Font = UiTheme.CreateUiFont(Math.Max(9.5f, 10.5f * scale), FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(UiTheme.ScalePx(14, scale), 0, UiTheme.ScalePx(14, scale), 0),
                AutoEllipsis = true
            };

            pal_thong_bao.Controls.Add(_lblModernStatus);
            _lblModernStatus.BringToFront();
        }

        private void BuildModernScalesRow(float scale)
        {
            pal_can.Visible = false;

            int pad = UiTheme.ScalePx(10, scale);
            int padY = Math.Max(4, UiTheme.ScalePx(4, scale));
            int halfGap = UiTheme.ScalePx(5, scale);

            _modernScalesPanel = new Panel
            {
                Name = "_modernScalesPanel",
                Dock = DockStyle.Bottom,
                Height = Math.Max(148, Math.Max(120 + padY * 2, UiTheme.ScalePx(206, scale))),
                BackColor = UiTheme.CanvasBg,
                Padding = new Padding(pad, padY, pad, padY)
            };

            _scalesTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0)
            };
            _scalesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            _scalesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            _scalesTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _scaleGauge1 = new ScaleGaugeControl
            {
                Name = "_scaleGauge1",
                ScaleNumber = 1,
                HotkeyLabel = "F1",
                ComPortName = "COM1",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, halfGap, 0)
            };

            _scaleGauge2 = new ScaleGaugeControl
            {
                Name = "_scaleGauge2",
                ScaleNumber = 2,
                HotkeyLabel = "F2",
                ComPortName = "COM2",
                Dock = DockStyle.Fill,
                Margin = new Padding(halfGap, 0, 0, 0)
            };

            _scalesTable.Controls.Add(_scaleGauge1, 0, 0);
            _scalesTable.Controls.Add(_scaleGauge2, 1, 0);
            _modernScalesPanel.Controls.Add(_scalesTable);
            Controls.Add(_modernScalesPanel);
        }

        private void BuildModernFooter(float scale)
        {
            panelControl2.Visible = false;

            _modernFooterPanel = new Panel
            {
                Name = "_modernFooterPanel",
                Dock = DockStyle.Bottom,
                Height = UiTheme.ScalePx(28, scale),
                BackColor = UiTheme.FooterDark,
                Padding = new Padding(UiTheme.ScalePx(12, scale), 0, UiTheme.ScalePx(12, scale), 0)
            };

            Font footerFont = UiTheme.CreateUiFont(Math.Max(8f, 8.75f * scale), FontStyle.Bold);
            Color fgMuted = Color.FromArgb(203, 213, 225);

            _footerUserLbl = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Left,
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Font = footerFont,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 0, 12, 0)
            };

            _footerCom1Dot = CreateStatusDotPanel();
            _footerCom1Lbl = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Left,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                Font = footerFont,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 12, 0)
            };

            _footerCom2Dot = CreateStatusDotPanel();
            _footerCom2Lbl = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Left,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                Font = footerFont,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 12, 0)
            };

            _footerClimateLbl = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Left,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                Font = footerFont,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 12, 0)
            };

            _footerMetaLbl = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Right,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                Font = footerFont,
                TextAlign = ContentAlignment.MiddleRight
            };

            // Add Dock=Left items in reverse display order so Leftmost is added last (or set child index).
            _modernFooterPanel.Controls.Add(_footerMetaLbl);
            _modernFooterPanel.Controls.Add(_footerClimateLbl);
            _modernFooterPanel.Controls.Add(_footerCom2Lbl);
            _modernFooterPanel.Controls.Add(_footerCom2Dot);
            _modernFooterPanel.Controls.Add(_footerCom1Lbl);
            _modernFooterPanel.Controls.Add(_footerCom1Dot);
            _modernFooterPanel.Controls.Add(_footerUserLbl);
            Controls.Add(_modernFooterPanel);
        }

        private static Panel CreateStatusDotPanel()
        {
            var dot = new Panel
            {
                Dock = DockStyle.Left,
                Width = 10,
                BackColor = Color.Transparent,
                Tag = false
            };
            dot.Paint += (s, e) =>
            {
                bool ok = dot.Tag is bool b && b;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int size = 8;
                int y = Math.Max(0, (dot.Height - size) / 2);
                using (var br = new SolidBrush(ok ? Color.FromArgb(34, 197, 94) : Color.FromArgb(239, 68, 68)))
                {
                    e.Graphics.FillEllipse(br, 1, y, size, size);
                }
            };
            return dot;
        }

        private void ApplyModernDockOrder()
        {
            // Higher index in Controls is docked first (outermost edge); index 0 is docked last (Fill).
            int count = Controls.Count;
            if (count == 0) return;

            Controls.SetChildIndex(panelControl3, count - 1);
            if (_modernFooterPanel != null) Controls.SetChildIndex(_modernFooterPanel, count - 2);
            if (_outlistBannerPanel != null) Controls.SetChildIndex(_outlistBannerPanel, count - 3);
            if (_modernScalesPanel != null) Controls.SetChildIndex(_modernScalesPanel, count - 4);
            Controls.SetChildIndex(pal_thong_bao, count - 5);
            if (_l2MainTable != null) Controls.SetChildIndex(_l2MainTable, 0);
        }

        private void WireModernSyncEvents()
        {
            EventHandler syncJobHandler = (s, e) =>
            {
                if (_isModernUi)
                    SyncModernActiveJobStrip();
            };
            EventHandler syncTopBarHandler = (s, e) =>
            {
                if (_isModernUi)
                    LayoutModernTopBar();
            };
            EventHandler syncScaleHandler = (s, e) =>
            {
                if (_isModernUi)
                    SyncModernScaleGauges();
            };

            // Event-driven sync for untouched SaveFlow.cs / ScanFlow.cs mutations
            lbl_ma_hc.TextChanged += syncJobHandler;
            lbl_ten_hc.TextChanged += syncJobHandler;
            lbl_cho_can.VisibleChanged += syncJobHandler;
            lbl_cho_can.TextChanged += syncJobHandler;
            lbl_qrc_ma_thung.TextChanged += syncJobHandler;
            lbl_can_luu.TextChanged += syncJobHandler;
            lbl_times.TextChanged += syncJobHandler;
            btn_time.EnabledChanged += syncJobHandler;
            cbb_ti_le.SelectedIndexChanged += (s, e) =>
            {
                if (_isModernUi)
                {
                    SyncModernToleranceDisplay();
                    SyncModernActiveJobStrip();
                }
            };
            cbb_ti_le.TextChanged += (s, e) =>
            {
                if (_isModernUi)
                    SyncModernToleranceDisplay();
            };
            cbb_ti_le.EnabledChanged += syncJobHandler;
            lbl_chat_da_can.TextChanged += syncTopBarHandler;

            // Keep status overlay synced even when _Thong_Bao_Can is called from existing paths
            lbl_thongbao.TextChanged += (s, e) =>
            {
                if (_isModernUi)
                    SyncModernStatusBanner(lbl_thongbao.ForeColor == Color.Lime, lbl_thongbao.Text);
            };

            // 2-way sync between gridView2 and LineShareChartControl
            if (gridControl2 != null)
            {
                gridControl2.DataSourceChanged += (s, e) => SyncModernLineShareChart();
            }
            if (gridView2 != null)
            {
                gridView2.RowCountChanged += (s, e) => SyncModernLineShareChart();
                gridView2.ColumnFilterChanged += (s, e) => SyncModernLineShareChart();
                gridView2.FocusedRowChanged += (s, e) => SyncModernLineShareSelection();
            }
            if (_reportHostPanel != null)
            {
                _reportHostPanel.VisibleChanged += (s, e) => SyncModernLineShareVisibility();
            }
            lbl_thongbao.ForeColorChanged += (s, e) =>
            {
                if (_isModernUi)
                    SyncModernStatusBanner(lbl_thongbao.ForeColor == Color.Lime, lbl_thongbao.Text);
            };

            // Keep Dual ScaleGauges synced with Classic labels
            lbl_Can1.TextChanged += syncScaleHandler;
            lbl_Unit1.TextChanged += syncScaleHandler;
            lbl_Can1.BackColorChanged += syncScaleHandler;
            lbl_Can2.TextChanged += syncScaleHandler;
            lbl_Unit2.TextChanged += syncScaleHandler;
            lbl_Can2.BackColorChanged += syncScaleHandler;
            lbl_min.TextChanged += syncScaleHandler;
            lbl_max.TextChanged += syncScaleHandler;
            lbl_DinhMuc.TextChanged += syncScaleHandler;
            lbl_ten_can1.ForeColorChanged += (s, e) =>
            {
                if (_isModernUi)
                    SyncModernScaleStatus(1, lbl_ten_can1.ForeColor == ScaleColorGreen);
            };
            lbl_ten_can2.ForeColorChanged += (s, e) =>
            {
                if (_isModernUi)
                    SyncModernScaleStatus(2, lbl_ten_can2.ForeColor == ScaleColorGreen);
            };
        }

        private static Panel CreateBorderedCard(string name, Color borderColor)
        {
            var card = new Panel
            {
                Name = name,
                BackColor = UiTheme.CardBg,
                Padding = new Padding(1),
                Tag = borderColor
            };
            card.Paint += (s, e) =>
            {
                Color c = card.Tag is Color tc ? tc : UiTheme.CardBorder;
                using (var pen = new Pen(c, 1f))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, Math.Max(0, card.Width - 1), Math.Max(0, card.Height - 1));
                }
            };
            return card;
        }

        private static GraphicsPath CreateModernRoundedPath(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            if (d <= 2)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void EnsureDirectChild(Control parent, Control child)
        {
            if (parent == null || child == null) return;
            if (child.Parent != parent)
                parent.Controls.Add(child);
        }

        private void ApplyModernUiAfterLoad()
        {
            if (!_isModernUi)
                return;

            this.Text = T("Hệ Thống Cân Hóa Chất — LVL", "Chemical Weighing System — LVL");

            _modernCom1Connected = (_IsScaleOk.ContainsKey(1) && _IsScaleOk[1]) || lbl_ten_can1.ForeColor == ScaleColorGreen;
            _modernCom2Connected = (_IsScaleOk.ContainsKey(2) && _IsScaleOk[2]) || lbl_ten_can2.ForeColor == ScaleColorGreen;

            SyncModernToleranceDisplay();
            SyncModernActiveJobStrip();
            SyncModernScaleStatus(1, _modernCom1Connected);
            SyncModernScaleStatus(2, _modernCom2Connected);
            SyncModernScaleGauges();
            SyncModernGridStyles();
            SyncModernFooter();
            LayoutModernTopBar();
            LayoutModernActiveJobStrip();
        }

        private void LayoutModernTopBar()
        {
            if (!_isModernUi || panelControl3 == null || cbb_thoigian == null || cbb_thoigian2 == null)
                return;

            if (_modernLayoutSuspended)
                return;

            _modernLayoutSuspended = true;
            try
            {
                float scale = GetModernScaleFactor();
                int barH = UiTheme.ScalePx(52, scale);
                if (panelControl3.Height != barH)
                    panelControl3.Height = barH;

                int panelW = panelControl3.ClientSize.Width > 200 ? panelControl3.ClientSize.Width : ClientSize.Width;
                if (panelW < 800) panelW = 1600;

                int padX = UiTheme.ScalePx(12, scale);
                int gap = UiTheme.ScalePx(8, scale);
                int smallGap = UiTheme.ScalePx(4, scale);

                // Shared font for cbb_thoigian and cbb_thoigian2 so Height and Font.Equals() are guaranteed identical.
                EnsureModernFonts(scale);
                Font labelFont = _modernTopLabelFont;
                Font comboFont = _modernTopComboFont;
                Font btnFont = _modernTopBtnFont;

                labelControl1.Appearance.Font = labelFont;
                labelControl1.Appearance.ForeColor = UiTheme.TextPrimary;
                labelControl1.Appearance.Options.UseFont = true;
                labelControl1.Appearance.Options.UseForeColor = true;

                labelControl3.Appearance.Font = labelFont;
                labelControl3.Appearance.ForeColor = UiTheme.TextPrimary;
                labelControl3.Appearance.Options.UseFont = true;
                labelControl3.Appearance.Options.UseForeColor = true;

                labelControl2.Appearance.Font = labelFont;
                labelControl2.Appearance.ForeColor = UiTheme.TextPrimary;
                labelControl2.Appearance.Options.UseFont = true;
                labelControl2.Appearance.Options.UseForeColor = true;

                _lblMergePrefix.Font = labelFont;

                dt_tungay.Properties.Appearance.Font = comboFont;
                dt_tungay.Properties.Appearance.Options.UseFont = true;

                cbb_Xuong.Font = comboFont;
                cbb_thoigian.Font = comboFont;
                cbb_thoigian2.Font = comboFont;
                cbb_thoigian2.Height = cbb_thoigian.Height;

                int ctrlH = Math.Max(26, cbb_thoigian.Height);
                int topY = Math.Max(4, (barH - ctrlH) / 2);

                dt_tungay.Properties.AutoHeight = false;
                dt_tungay.Height = ctrlH;

                btn_timkiem.Appearance.Font = btnFont;
                btn_timkiem.Appearance.Options.UseFont = true;
                btn_timkiem.Height = ctrlH;

                if (btn_che_do_can != null)
                {
                    btn_che_do_can.Appearance.Font = btnFont;
                    btn_che_do_can.Appearance.Options.UseFont = true;
                    btn_che_do_can.Height = ctrlH;
                }

                _btnTools.Appearance.Font = btnFont;
                _btnTools.Appearance.Options.UseFont = true;
                _btnTools.Height = ctrlH;

                label1.Font = labelFont;
                lbl_chat_da_can.Font = btnFont;

                // Right group widths
                int toolsW = Math.Max(UiTheme.ScalePx(106, scale), TextRenderer.MeasureText(_btnTools.Text, btnFont).Width + UiTheme.ScalePx(24, scale));
                int countValW = Math.Max(UiTheme.ScalePx(54, scale), TextRenderer.MeasureText(lbl_chat_da_can.Text ?? "0/0", btnFont).Width + UiTheme.ScalePx(14, scale));
                int countPrefixW = Math.Max(UiTheme.ScalePx(56, scale), TextRenderer.MeasureText(label1.Text ?? "Đã cân:", labelFont).Width + UiTheme.ScalePx(10, scale));
                int modeW = btn_che_do_can != null
                    ? Math.Max(UiTheme.ScalePx(154, scale), TextRenderer.MeasureText(btn_che_do_can.Text, btnFont).Width + UiTheme.ScalePx(24, scale))
                    : 0;

                int rightEdge = panelW - padX;
                int toolsX = rightEdge - toolsW;
                int countValX = toolsX - gap - countValW - UiTheme.ScalePx(4, scale);
                int countPrefixX = countValX - countPrefixW;
                int pillPad = UiTheme.ScalePx(6, scale);
                int modeX = (btn_che_do_can != null) ? (countPrefixX - pillPad - gap - modeW) : countPrefixX;

                // Left group widths
                int lblDateW = TextRenderer.MeasureText(labelControl1.Text, labelFont).Width + 4;
                int dateW = UiTheme.ScalePx(130, scale);
                int lblFacW = TextRenderer.MeasureText(labelControl3.Text, labelFont).Width + 4;
                int facW = UiTheme.ScalePx(66, scale);
                int lblTimeW = TextRenderer.MeasureText(labelControl2.Text, labelFont).Width + 4;
                int timeW = UiTheme.ScalePx(142, scale);
                int lblMergeW = TextRenderer.MeasureText(_lblMergePrefix.Text, labelFont).Width + 4;
                int mergeW = UiTheme.ScalePx(142, scale);
                int searchW = Math.Max(UiTheme.ScalePx(110, scale), TextRenderer.MeasureText(btn_timkiem.Text, btnFont).Width + UiTheme.ScalePx(26, scale));

                int leftNeeded = padX + lblDateW + smallGap + dateW + gap
                    + lblFacW + smallGap + facW + gap
                    + lblTimeW + smallGap + timeW + gap
                    + lblMergeW + smallGap + mergeW + gap
                    + searchW;

                // Compress combos gracefully if window is narrow so btn_timkiem.Right <= btn_che_do_can.Left
                int maxLeftEnd = modeX - gap;
                if (leftNeeded > maxLeftEnd)
                {
                    int overflow = leftNeeded - maxLeftEnd;
                    int shrinkEach = (overflow + 2) / 3;
                    dateW = Math.Max(90, dateW - shrinkEach);
                    timeW = Math.Max(96, timeW - shrinkEach);
                    mergeW = Math.Max(96, mergeW - shrinkEach);
                    facW = Math.Max(54, facW - Math.Min(12, shrinkEach / 2));
                    searchW = Math.Max(82, searchW - Math.Min(20, shrinkEach / 2));
                    smallGap = 2;
                    gap = Math.Max(4, gap - 2);

                    int remaining = (padX + lblDateW + smallGap + dateW + gap
                        + lblFacW + smallGap + facW + gap
                        + lblTimeW + smallGap + timeW + gap
                        + lblMergeW + smallGap + mergeW + gap
                        + searchW) - (modeX - gap);
                    if (remaining > 0)
                    {
                        int shrinkRight = Math.Min(remaining, Math.Max(0, modeW - 126));
                        modeW -= shrinkRight;
                        remaining -= shrinkRight;
                        int shrinkTools = Math.Min(remaining, Math.Max(0, toolsW - 86));
                        toolsW -= shrinkTools;
                        remaining -= shrinkTools;
                        int shrinkCount = Math.Min(remaining, Math.Max(0, countPrefixW - 44));
                        countPrefixW -= shrinkCount;

                        toolsX = rightEdge - toolsW;
                        countValX = toolsX - gap - countValW - UiTheme.ScalePx(4, scale);
                        countPrefixX = countValX - countPrefixW;
                        modeX = (btn_che_do_can != null) ? (countPrefixX - pillPad - gap - modeW) : countPrefixX;
                    }
                }

                // Position left group
                int x = padX;
                PlaceTopLabel(labelControl1, x, topY, ctrlH, lblDateW);
                x += lblDateW + smallGap;

                dt_tungay.Location = new Point(x, topY);
                dt_tungay.Size = new Size(dateW, ctrlH);
                x += dateW + gap;

                PlaceTopLabel(labelControl3, x, topY, ctrlH, lblFacW);
                x += lblFacW + smallGap;

                cbb_Xuong.Location = new Point(x, topY);
                cbb_Xuong.Size = new Size(facW, ctrlH);
                x += facW + gap;

                PlaceTopLabel(labelControl2, x, topY, ctrlH, lblTimeW);
                x += lblTimeW + smallGap;

                cbb_thoigian.Location = new Point(x, topY);
                cbb_thoigian.Size = new Size(timeW, ctrlH);
                x += timeW + gap;

                _lblMergePrefix.Location = new Point(x, topY);
                _lblMergePrefix.Size = new Size(lblMergeW, ctrlH);
                x += lblMergeW + smallGap;

                cbb_thoigian2.Location = new Point(x, topY);
                cbb_thoigian2.Size = new Size(mergeW, ctrlH);
                x += mergeW + gap;

                btn_timkiem.Location = new Point(x, topY);
                btn_timkiem.Size = new Size(searchW, ctrlH);

                // Ensure right group never overlaps left group even at extreme widths
                int minRightStart = btn_timkiem.Right + Math.Max(4, gap);
                if (modeX < minRightStart)
                {
                    int delta = minRightStart - modeX;
                    modeX += delta;
                    countPrefixX += delta;
                    countValX += delta;
                    toolsX += delta;
                }

                if (btn_che_do_can != null)
                {
                    btn_che_do_can.Location = new Point(modeX, topY);
                    btn_che_do_can.Size = new Size(modeW, ctrlH);
                }

                label1.Location = new Point(countPrefixX, topY + 2);
                label1.Size = new Size(countPrefixW, ctrlH - 4);

                lbl_chat_da_can.Location = new Point(countValX, topY + 2);
                lbl_chat_da_can.Size = new Size(countValW, ctrlH - 4);

                _countPillRect = new Rectangle(
                    label1.Left - pillPad,
                    topY,
                    (lbl_chat_da_can.Right - label1.Left) + pillPad * 2,
                    ctrlH);

                _btnTools.Location = new Point(toolsX, topY);
                _btnTools.Size = new Size(toolsW, ctrlH);

                if (btn_bao_cao != null) btn_bao_cao.Visible = false;
                if (btn_Humidity != null) btn_Humidity.Visible = false;

                panelControl3.Invalidate();
            }
            finally
            {
                _modernLayoutSuspended = false;
            }
        }

        private static void PlaceTopLabel(LabelControl lbl, int x, int topY, int ctrlH, int width)
        {
            lbl.AutoSizeMode = LabelAutoSizeMode.None;
            lbl.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
            lbl.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            lbl.Appearance.Options.UseTextOptions = true;
            lbl.Location = new Point(x, topY);
            lbl.Size = new Size(width, ctrlH);
        }

        private void LayoutModernActiveJobStrip()
        {
            if (!_isModernUi || _activeJobCard == null)
                return;

            float scale = GetModernScaleFactor();
            int cardW = _activeJobCard.ClientSize.Width > 100 ? _activeJobCard.ClientSize.Width : 780;
            int cardH = _activeJobCard.ClientSize.Height > 40 ? _activeJobCard.ClientSize.Height : UiTheme.ScalePx(70, scale);
            int padX = UiTheme.ScalePx(12, scale);
            int padY = UiTheme.ScalePx(8, scale);
            int gap = UiTheme.ScalePx(6, scale);

            EnsureModernFonts(scale);
            Font titleFont = _modernJobTitleFont;
            Font badgeFont = _modernJobBadgeFont;
            Font subFont = _modernJobSubFont;

            _lblModernChemTitle.Font = titleFont;
            _lblModernWaitingBadge.Font = badgeFont;
            _lblModernBoxPrefix.Font = subFont;
            _lblModernBoxCode.Font = subFont;
            _lblToleranceBadge.Font = badgeFont;
            _btnModernTime.Appearance.Font = badgeFont;
            _btnModernTime.Appearance.Options.UseFont = true;
            _btnCancelTurn.Appearance.Font = badgeFont;
            _btnCancelTurn.Appearance.Options.UseFont = true;

            int btnH = UiTheme.ScalePx(30, scale);
            int btnY = Math.Max(4, (cardH - btnH) / 2);

            int cancelW = Math.Max(UiTheme.ScalePx(92, scale), TextRenderer.MeasureText(_btnCancelTurn.Text, badgeFont).Width + UiTheme.ScalePx(20, scale));
            int timeW = Math.Max(UiTheme.ScalePx(116, scale), TextRenderer.MeasureText(_btnModernTime.Text, badgeFont).Width + UiTheme.ScalePx(22, scale));
            int tolW = Math.Max(UiTheme.ScalePx(84, scale), TextRenderer.MeasureText(_lblToleranceBadge.Text, badgeFont).Width + UiTheme.ScalePx(18, scale));

            int cancelX = cardW - padX - cancelW;
            int timeX = cancelX - gap - timeW;
            int tolX = timeX - gap - tolW;

            _btnCancelTurn.Location = new Point(cancelX, btnY);
            _btnCancelTurn.Size = new Size(cancelW, btnH);

            _btnModernTime.Location = new Point(timeX, btnY);
            _btnModernTime.Size = new Size(timeW, btnH);

            _lblToleranceBadge.Location = new Point(tolX, btnY);
            _lblToleranceBadge.Size = new Size(tolW, btnH);

            int leftAvail = Math.Max(140, tolX - padX - gap * 2);
            int topRowH = UiTheme.ScalePx(24, scale);
            int botRowH = UiTheme.ScalePx(22, scale);
            int botRowY = padY + topRowH + UiTheme.ScalePx(4, scale);

            int waitW = _lblModernWaitingBadge.Visible
                ? Math.Min(UiTheme.ScalePx(120, scale), TextRenderer.MeasureText(_lblModernWaitingBadge.Text, badgeFont).Width + 16)
                : 0;
            int titleW = _lblModernWaitingBadge.Visible
                ? Math.Max(80, leftAvail - waitW - gap)
                : leftAvail;

            _lblModernChemTitle.Location = new Point(padX, padY);
            _lblModernChemTitle.Size = new Size(titleW, topRowH);

            if (_lblModernWaitingBadge.Visible)
            {
                _lblModernWaitingBadge.Location = new Point(padX + titleW + gap, padY + 1);
                _lblModernWaitingBadge.Size = new Size(waitW, topRowH - 2);
            }

            int boxPrefixW = TextRenderer.MeasureText(_lblModernBoxPrefix.Text, subFont).Width + 4;
            _lblModernBoxPrefix.Location = new Point(padX, botRowY);
            _lblModernBoxPrefix.Size = new Size(boxPrefixW, botRowH);

            _lblModernBoxCode.Location = new Point(_lblModernBoxPrefix.Right + 4, botRowY);
            _lblModernBoxCode.Size = new Size(Math.Max(60, leftAvail - boxPrefixW - 4), botRowH);
        }

        private void OnModernUiResize()
        {
            if (!_isModernUi)
                return;

            float scale = GetModernScaleFactor();
            bool scaleChanged = Math.Abs(scale - _lastModernScale) > 0.02f;
            if (scaleChanged)
            {
                _lastModernScale = scale;
                if (_outlistBannerPanel != null) _outlistBannerPanel.Height = UiTheme.ScalePx(34, scale);
                if (_modernFooterPanel != null) _modernFooterPanel.Height = UiTheme.ScalePx(28, scale);
                if (_modernScalesPanel != null)
                {
                    int padX = UiTheme.ScalePx(10, scale);
                    int padY = Math.Max(4, UiTheme.ScalePx(4, scale));
                    _modernScalesPanel.Padding = new Padding(padX, padY, padX, padY);
                    int minH = (_scaleGauge1 != null ? _scaleGauge1.MinimumSize.Height : 120) + _modernScalesPanel.Padding.Vertical;
                    _modernScalesPanel.Height = Math.Max(148, Math.Max(minH, UiTheme.ScalePx(206, scale)));
                }
                if (pal_thong_bao != null) pal_thong_bao.Height = UiTheme.ScalePx(38, scale);
                if (_activeJobCard != null) _activeJobCard.Height = UiTheme.ScalePx(70, scale);
                if (_leftCardHeader != null) _leftCardHeader.Height = UiTheme.ScalePx(36, scale);
                if (_detailCardHeader != null) _detailCardHeader.Height = UiTheme.ScalePx(34, scale);
                if (_tabHeaderPanel != null) _tabHeaderPanel.Height = UiTheme.ScalePx(38, scale);
            }

            LayoutModernTopBar();
            LayoutModernActiveJobStrip();
            CenterModernProgressPanel();
            SyncModernFooter();
        }

        private void ConfigureModernProgressPanel()
        {
            if (progressPanel1 == null)
                return;

            progressPanel1.LookAndFeel.UseDefaultLookAndFeel = false;
            progressPanel1.LookAndFeel.Style = LookAndFeelStyle.Flat;
            progressPanel1.BorderStyle = BorderStyles.Simple;
            progressPanel1.ContentAlignment = ContentAlignment.MiddleCenter;
            progressPanel1.ShowCaption = true;
            progressPanel1.ShowDescription = true;
            progressPanel1.Caption = T("Đang tải dữ liệu...", "Loading data...");
            progressPanel1.Description = T("Vui lòng chờ trong giây lát", "Please wait a moment");

            progressPanel1.Appearance.BackColor = UiTheme.CardBg;
            progressPanel1.Appearance.BorderColor = UiTheme.HeaderNavyMid;
            progressPanel1.Appearance.ForeColor = UiTheme.HeaderNavy;
            progressPanel1.Appearance.Font = UiTheme.CreateUiFont(10f, FontStyle.Regular);
            progressPanel1.Appearance.Options.UseBackColor = true;
            progressPanel1.Appearance.Options.UseBorderColor = true;
            progressPanel1.Appearance.Options.UseForeColor = true;
            progressPanel1.Appearance.Options.UseFont = true;

            progressPanel1.AppearanceCaption.Font = UiTheme.CreateUiFont(12.5f, FontStyle.Bold);
            progressPanel1.AppearanceCaption.ForeColor = UiTheme.HeaderNavy;
            progressPanel1.AppearanceCaption.Options.UseFont = true;
            progressPanel1.AppearanceCaption.Options.UseForeColor = true;
            progressPanel1.AppearanceCaption.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
            progressPanel1.AppearanceCaption.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            progressPanel1.AppearanceCaption.TextOptions.WordWrap = DevExpress.Utils.WordWrap.NoWrap;
            progressPanel1.AppearanceCaption.Options.UseTextOptions = true;

            progressPanel1.AppearanceDescription.Font = UiTheme.CreateUiFont(9.5f, FontStyle.Regular);
            progressPanel1.AppearanceDescription.ForeColor = UiTheme.TextMuted;
            progressPanel1.AppearanceDescription.Options.UseFont = true;
            progressPanel1.AppearanceDescription.Options.UseForeColor = true;
            progressPanel1.AppearanceDescription.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
            progressPanel1.AppearanceDescription.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            progressPanel1.AppearanceDescription.TextOptions.WordWrap = DevExpress.Utils.WordWrap.NoWrap;
            progressPanel1.AppearanceDescription.Options.UseTextOptions = true;

            progressPanel1.Paint -= ModernProgressPanel_Paint;
            progressPanel1.Paint += ModernProgressPanel_Paint;
        }

        private void ModernProgressPanel_Paint(object sender, PaintEventArgs e)
        {
            if (!_isModernUi || progressPanel1 == null)
                return;

            using (var accentBrush = new SolidBrush(UiTheme.HeaderNavy))
            {
                e.Graphics.FillRectangle(accentBrush, 0, 0, progressPanel1.Width, 4);
            }
            using (var borderPen = new Pen(UiTheme.HeaderNavyMid, 1.5f))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, progressPanel1.Width - 1, progressPanel1.Height - 1);
            }
        }

        private void CenterModernProgressPanel()
        {
            if (!_isModernUi || progressPanel1 == null)
                return;

            _centeringProgressPanel = true;
            try
            {
                float scale = GetModernScaleFactor();
                int w = Math.Min(Math.Max(280, ClientSize.Width - 40), UiTheme.ScalePx(360, scale));
                int h = Math.Max(78, UiTheme.ScalePx(84, scale));
                progressPanel1.Size = new Size(w, h);
                progressPanel1.Location = new Point(
                    Math.Max(0, (ClientSize.Width - w) / 2),
                    Math.Max(0, (ClientSize.Height - h) / 2));
                if (progressPanel1.Visible)
                    progressPanel1.BringToFront();
            }
            finally
            {
                _centeringProgressPanel = false;
            }
        }

        private async Task SwitchModernRightTabAsync(bool showReport)
        {
            if (!_isModernUi) return;

            UpdateModernTabStyles(showReport);
            if (_isReportPanelVisible != showReport)
                await SetReportPanelVisibleAsync(showReport);
        }

        private void UpdateModernTabStyles(bool reportActive)
        {
            if (_tabBtnLineDetail == null || _tabBtnSystemReport == null)
                return;

            if (reportActive)
            {
                UiTheme.StyleModernButton(_tabBtnLineDetail, Color.FromArgb(241, 245, 249), Color.FromArgb(71, 85, 105), UiTheme.CardBorder);
                UiTheme.StyleModernButton(_tabBtnSystemReport, UiTheme.HeaderNavy, Color.White, UiTheme.HeaderNavy);
            }
            else
            {
                UiTheme.StyleModernButton(_tabBtnLineDetail, UiTheme.HeaderNavy, Color.White, UiTheme.HeaderNavy);
                UiTheme.StyleModernButton(_tabBtnSystemReport, Color.FromArgb(241, 245, 249), Color.FromArgb(71, 85, 105), UiTheme.CardBorder);
            }

            SyncModernLineShareVisibility(reportActive);
        }

        private void EnsureLineShareDockOrder()
        {
            if (!_isModernUi || pal_grid_2 == null || _lineShareChart == null || gridControl2 == null)
                return;

            // Right-docked chart must be docked before Fill-docked gridControl2 (higher index = outer edge).
            pal_grid_2.Controls.SetChildIndex(_lineShareChart, pal_grid_2.Controls.Count - 1);
            pal_grid_2.Controls.SetChildIndex(gridControl2, 0);
        }

        private void SyncModernLineShareVisibility(bool? forceReportVisible = null)
        {
            if (!_isModernUi || _lineShareChart == null || pal_grid_2 == null)
                return;

            bool reportVisible = forceReportVisible ?? (_isReportPanelVisible || (_reportHostPanel != null && _reportHostPanel.Visible));
            int availW = pal_grid_2.ClientSize.Width;
            bool enoughWidth = availW >= 680;
            bool show = !reportVisible && enoughWidth;

            if (show)
            {
                int targetW = Math.Max(230, Math.Min(420, (int)Math.Round(availW * 0.39)));
                if (_lineShareChart.Width != targetW)
                    _lineShareChart.Width = targetW;
            }

            if (_lineShareDesiredVisible != show || (Visible && _lineShareChart.Visible != show))
            {
                _lineShareDesiredVisible = show;
                _lineShareChart.Visible = show;
            }

            if (show)
                EnsureLineShareDockOrder();
        }

        private void SyncModernLineShareChart()
        {
            if (!_isModernUi || _lineShareChart == null)
                return;

            var items = new System.Collections.Generic.List<LineShareItem>();
            var dt = gridControl2?.DataSource as System.Data.DataTable;
            if (dt != null && dt.Columns.Contains("Line") && dt.Columns.Contains("Qty_DinhMuc"))
            {
                var grouped = new System.Collections.Generic.Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                foreach (System.Data.DataRow row in dt.Rows)
                {
                    if (row.RowState == System.Data.DataRowState.Deleted)
                        continue;

                    string line = Convert.ToString(row["Line"] ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(line))
                        line = T("(Khác)", "(Other)");

                    decimal qty = 0m;
                    object rawQty = row["Qty_DinhMuc"];
                    if (rawQty != null && rawQty != DBNull.Value)
                        decimal.TryParse(Convert.ToString(rawQty), NumberStyles.Any, CultureInfo.CurrentCulture, out qty);
                    if (qty <= 0m && rawQty != null && rawQty != DBNull.Value)
                        decimal.TryParse(Convert.ToString(rawQty), NumberStyles.Any, CultureInfo.InvariantCulture, out qty);

                    if (grouped.ContainsKey(line))
                        grouped[line] += qty;
                    else
                        grouped[line] = qty;
                }

                decimal totalKg = 0m;
                foreach (var kv in grouped)
                {
                    if (kv.Value > 0m)
                        totalKg += kv.Value;
                }

                if (totalKg > 0m)
                {
                    foreach (var kv in grouped)
                    {
                        if (kv.Value <= 0m) continue;
                        items.Add(new LineShareItem
                        {
                            Line = kv.Key,
                            TotalKg = kv.Value,
                            Percent = (double)(kv.Value / totalKg * 100m)
                        });
                    }
                    items.Sort((a, b) =>
                    {
                        int cmp = b.TotalKg.CompareTo(a.TotalKg);
                        return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a.Line, b.Line);
                    });
                }
            }

            _lineShareChart.TitleText = T("TỶ TRỌNG THEO CHUYỀN (kg)", "LINE SHARE (kg)");
            _lineShareChart.EmptyText = T("Không có dữ liệu chuyền", "No line data");
            _lineShareChart.SetData(items, GetFocusedGrid2Line());
            SyncModernLineShareVisibility();
        }

        private string GetFocusedGrid2Line()
        {
            if (gridView2 == null || gridView2.FocusedRowHandle < 0)
                return null;
            object val = gridView2.GetRowCellValue(gridView2.FocusedRowHandle, "Line");
            return val == null || val == DBNull.Value ? null : Convert.ToString(val).Trim();
        }

        private void SyncModernLineShareSelection()
        {
            if (!_isModernUi || _lineShareChart == null)
                return;
            _lineShareChart.SelectedLine = GetFocusedGrid2Line();
        }

        private void OnModernLineShareClicked(object sender, string lineName)
        {
            if (!_isModernUi || gridView2 == null || string.IsNullOrWhiteSpace(lineName))
                return;

            for (int rowHandle = 0; rowHandle < gridView2.DataRowCount; rowHandle++)
            {
                string val = Convert.ToString(gridView2.GetRowCellValue(rowHandle, "Line") ?? string.Empty).Trim();
                if (string.Equals(val, lineName, StringComparison.OrdinalIgnoreCase))
                {
                    gridView2.FocusedRowHandle = rowHandle;
                    gridView2.MakeRowVisible(rowHandle);
                    _lineShareChart.SelectedLine = lineName;
                    return;
                }
            }
        }

        private void SyncModernToleranceDisplay()
        {
            if (!_isModernUi || _lblToleranceBadge == null)
                return;

            string raw = (cbb_ti_le?.Text ?? string.Empty).Trim();
            string pctText = string.IsNullOrWhiteSpace(raw) ? "—" : (raw.EndsWith("%") ? raw : raw + "%");
            _lblToleranceBadge.Text = T("Sai số: ", "Tol: ") + pctText;
            LayoutModernActiveJobStrip();
        }

        private void SyncModernActiveJobStrip()
        {
            if (!_isModernUi || _activeJobCard == null)
                return;

            string code = (lbl_ma_hc?.Text ?? string.Empty).Trim();
            string name = (lbl_ten_hc?.Text ?? string.Empty).Trim();
            bool hasChem = !string.IsNullOrWhiteSpace(code) || !string.IsNullOrWhiteSpace(name);

            if (hasChem)
            {
                _lblModernChemTitle.Text = string.IsNullOrWhiteSpace(code)
                    ? name
                    : (string.IsNullOrWhiteSpace(name) ? code : code + " — " + name);
                _lblModernChemTitle.ForeColor = UiTheme.HeaderNavy;
            }
            else
            {
                _lblModernChemTitle.Text = T("Chưa chọn đơn chất để cân", "No chemical selected");
                _lblModernChemTitle.ForeColor = UiTheme.TextMuted;
            }

            bool waiting = _ChoCan || (lbl_cho_can != null && lbl_cho_can.Visible);
            _lblModernWaitingBadge.Visible = waiting;
            _lblModernWaitingBadge.Text = T("Đang chờ cân...", "Waiting...");

            string box = (lbl_qrc_ma_thung?.Text ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(box))
            {
                _lblModernBoxCode.Text = box;
                _lblModernBoxCode.ForeColor = Color.FromArgb(15, 118, 110);
            }
            else
            {
                _lblModernBoxCode.Text = T("Chưa quét mã thùng", "No box scanned");
                _lblModernBoxCode.ForeColor = UiTheme.TextMuted;
            }

            string tgcText = (lbl_times?.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(tgcText))
                tgcText = (_TGC > 0 ? _TGC : 3).ToString(CultureInfo.InvariantCulture) + "s";

            string savedScale = (lbl_can_luu?.Text ?? string.Empty).Trim();
            _btnModernTime.Text = string.IsNullOrWhiteSpace(savedScale)
                ? "⏱ " + tgcText
                : "⏱ " + tgcText + " · " + T("Lưu ", "Saved ") + savedScale;
            _btnModernTime.Enabled = (btn_time == null || btn_time.Enabled) && !_ChoCan;

            bool canCancel = !string.IsNullOrWhiteSpace(box)
                || _ChoCan
                || !string.IsNullOrWhiteSpace(_can_xong)
                || _pendingCommittedSave != null
                || _DaCoHoaChat;
            _btnCancelTurn.Enabled = canCancel && !_cancelWeighing;

            SyncModernToleranceDisplay();
        }

        private void SyncModernScaleStatus(int scaleId, bool connected)
        {
            if (!_isModernUi)
                return;

            if (scaleId == 1)
                _modernCom1Connected = connected;
            else if (scaleId == 2)
                _modernCom2Connected = connected;

            if (_scaleGauge1 != null)
            {
                _scaleGauge1.ComPortName = ResolveComDisplayName(1);
                _scaleGauge1.ComConnected = _modernCom1Connected;
            }
            if (_scaleGauge2 != null)
            {
                _scaleGauge2.ComPortName = ResolveComDisplayName(2);
                _scaleGauge2.ComConnected = _modernCom2Connected;
            }

            SyncModernFooter();
        }

        private string ResolveComDisplayName(int scaleId)
        {
            string raw = scaleId == 1
                ? (!string.IsNullOrWhiteSpace(COM_Name1) ? COM_Name1 : lbl_COM1?.Text)
                : (!string.IsNullOrWhiteSpace(COM_Name2) ? COM_Name2 : lbl_COM2?.Text);

            if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("labelCommand", StringComparison.OrdinalIgnoreCase))
                return "COM" + scaleId;

            return raw.Trim();
        }

        private void SyncModernScaleGauges()
        {
            if (!_isModernUi || _scaleGauge1 == null || _scaleGauge2 == null)
                return;

            decimal minKg = 0m;
            decimal targetKg = 0m;
            decimal maxKg = 0m;
            bool grams = false;

            if (_DaCoHoaChat && _Qty_DM > 0m)
            {
                try
                {
                    decimal per = GetSelectedPercentage();
                    GetCurrentWeighLimits(_Qty_DM, per, out targetKg, out minKg, out maxKg, out _);
                    grams = DetailUsesGrams(GetPartialUnitBasisKg(_Qty_DM, targetKg));
                }
                catch
                {
                    minKg = 0m;
                    targetKg = 0m;
                    maxKg = 0m;
                }
            }

            SyncSingleScaleGauge(_scaleGauge1, 1, lbl_Can1, lbl_Unit1, lbl_min, lbl_DinhMuc, lbl_max, minKg, targetKg, maxKg, grams);
            SyncSingleScaleGauge(_scaleGauge2, 2, lbl_Can2, lbl_Unit2, lbl_min2, lbl_DinhMuc2, lbl_max2, minKg, targetKg, maxKg, grams);
        }

        private void SyncSingleScaleGauge(
            ScaleGaugeControl gauge,
            int scaleId,
            Label lblCan,
            Label lblUnit,
            LabelControl lblMin,
            LabelControl lblDm,
            LabelControl lblMax,
            decimal minKg,
            decimal targetKg,
            decimal maxKg,
            bool limitGrams)
        {
            gauge.ComPortName = ResolveComDisplayName(scaleId);
            gauge.ComConnected = scaleId == 1 ? _modernCom1Connected : _modernCom2Connected;

            string rawWeight = (lblCan?.Text ?? "0.000").Trim();
            if (string.IsNullOrWhiteSpace(rawWeight))
                rawWeight = "0.000";

            string rawUnit = (lblUnit?.Text ?? string.Empty).Trim();
            string unitDisplay = string.IsNullOrWhiteSpace(rawUnit)
                ? "kg"
                : (rawUnit.Equals("G", StringComparison.OrdinalIgnoreCase) ? "g" : "kg");

            decimal currentKg = 0m;
            if (decimal.TryParse(rawWeight, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal parsedWeight)
                || decimal.TryParse(rawWeight, NumberStyles.Any, CultureInfo.InvariantCulture, out parsedWeight))
            {
                currentKg = rawUnit.Equals("G", StringComparison.OrdinalIgnoreCase) ? parsedWeight / 1000m : parsedWeight;
            }

            string minDisp = _DaCoHoaChat ? NormalizeModernLimitDisplay(lblMin?.Text) : "—";
            string maxDisp = _DaCoHoaChat ? NormalizeModernLimitDisplay(lblMax?.Text) : "—";
            string dmRaw = _DaCoHoaChat ? NormalizeModernLimitDisplay(lblDm?.Text) : "—";
            string dmDisp = dmRaw == "—"
                ? "—"
                : (dmRaw.EndsWith("g", StringComparison.OrdinalIgnoreCase) ? dmRaw : dmRaw + (limitGrams ? " g" : " kg"));

            bool hasSaved = scaleId < _ScaleHasSavedValue.Length && _ScaleHasSavedValue[scaleId];
            bool waitingUnload = (scaleId < _AwaitingSplitUnload.Length && _AwaitingSplitUnload[scaleId])
                || (lblCan != null && lblCan.BackColor == Color.Goldenrod);

            ScaleStatus status;
            double stabProgress = 0.0;
            string countdownCap = null;
            string statusCap;

            if (waitingUnload)
            {
                status = ScaleStatus.WaitingUnload;
                statusCap = T(
                    "CHỜ NHẤC THÙNG VỀ 0 KG ĐỂ CÂN TUA TIẾP THEO",
                    "REMOVE CONTAINER TO 0 KG FOR NEXT BATCH");
            }
            else if (hasSaved)
            {
                status = ScaleStatus.InRange;
                statusCap = T("ĐÃ LƯU LƯỢT TRƯỚC", "SAVED PREVIOUS TURN");
            }
            else if (!_DaCoHoaChat)
            {
                status = ScaleStatus.Idle;
                minKg = 0m;
                targetKg = 0m;
                maxKg = 0m;
                minDisp = "—";
                dmDisp = "—";
                maxDisp = "—";
                statusCap = T("CHỜ QUÉT ĐƠN CHẤT", "WAITING FOR COMPONENT SCAN");
            }
            else
            {
                bool inRange = (lblCan != null && lblCan.BackColor == ScaleColorGreen)
                    || (currentKg > 0m && maxKg > 0m && currentKg >= minKg && currentKg <= maxKg && (lblCan == null || lblCan.BackColor != ScaleColorRed));

                if (inRange)
                {
                    status = ScaleStatus.InRange;
                    if (_saving && !_cancelWeighing && _modernStabilityScaleId == scaleId && _modernStabilityProgress > 0.0001)
                    {
                        stabProgress = _modernStabilityProgress;
                        countdownCap = _modernCountdownCaption;
                        statusCap = T("ĐẠT · ĐANG GIỮ ỔN ĐỊNH", "IN RANGE · STABILIZING");
                    }
                    else
                    {
                        statusCap = T("ĐẠT GIỚI HẠN", "IN RANGE");
                    }
                }
                else
                {
                    status = ScaleStatus.OutOfRange;
                    if (currentKg <= 0m)
                    {
                        statusCap = T("ĐẶT HÓA CHẤT LÊN CÂN", "PLACE CHEMICAL ON SCALE");
                    }
                    else if (minKg > 0m && currentKg < minKg)
                    {
                        string diffText = FormatModernDiff(minKg - currentKg, limitGrams);
                        statusCap = T($"CHƯA ĐẠT — THIẾU {diffText}", $"UNDER MIN (-{diffText})");
                    }
                    else if (maxKg > 0m && currentKg > maxKg)
                    {
                        string diffText = FormatModernDiff(currentKg - maxKg, limitGrams);
                        statusCap = T($"VƯỢT ĐỊNH MỨC (+{diffText})", $"OVER MAX (+{diffText})");
                    }
                    else
                    {
                        statusCap = T("CHƯA ĐẠT", "OUT OF RANGE");
                    }
                }
            }

            gauge.SetScaleState(
                status,
                rawWeight,
                unitDisplay,
                currentKg,
                minKg,
                targetKg,
                maxKg,
                minDisp,
                dmDisp,
                maxDisp,
                stabProgress,
                statusCap,
                countdownCap);
        }

        private void SyncModernStabilityProgress(int scaleId, double progress, string countdownText)
        {
            if (!_isModernUi)
                return;

            if (scaleId <= 0 || progress <= 0.0 || string.IsNullOrWhiteSpace(countdownText) || _cancelWeighing)
            {
                _modernStabilityScaleId = 0;
                _modernStabilityProgress = 0.0;
                _modernCountdownCaption = null;
            }
            else
            {
                _modernStabilityScaleId = scaleId;
                _modernStabilityProgress = Math.Max(0.0, Math.Min(1.0, progress));
                _modernCountdownCaption = countdownText;
            }

            SyncModernScaleGauges();
        }

        private static string NormalizeModernLimitDisplay(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || string.Equals(raw.Trim(), "Nothing", StringComparison.OrdinalIgnoreCase))
                return "—";

            return raw.Trim().Replace("(g)", "g").Replace("(kg)", "kg");
        }

        private static string FormatModernDiff(decimal diffKg, bool grams)
        {
            if (grams)
                return Math.Round(diffKg * 1000m, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.CurrentCulture) + " g";
            return Math.Round(diffKg, 3, MidpointRounding.AwayFromZero).ToString("0.000", CultureInfo.CurrentCulture) + " kg";
        }

        private void SyncModernOutlistVisuals(bool extraMode)
        {
            if (!_isModernUi)
                return;

            if (btn_che_do_can != null)
            {
                if (extraMode)
                    UiTheme.StyleModernButton(btn_che_do_can, UiTheme.AmberBg, UiTheme.AmberFg, UiTheme.AmberBorder);
                else
                    UiTheme.StyleModernButton(btn_che_do_can, UiTheme.SystemPillBg, UiTheme.SystemPillFg, Color.FromArgb(134, 239, 172));
            }

            if (_outlistBannerPanel != null)
                _outlistBannerPanel.Visible = extraMode;

            if (_leftCardHeader != null && _lblLeftCardTitle != null)
            {
                _leftCardHeader.BackColor = extraMode ? Color.FromArgb(180, 83, 9) : UiTheme.HeaderNavy;
                _lblLeftCardTitle.Text = extraMode
                    ? T("DANH SÁCH CÂN THÊM (OUTLIST)", "EXTRA WEIGHING LIST (OUTLIST)")
                    : T("BẢNG TỔNG HỢP HÓA CHẤT PHA KEO HÀNG NGÀY", "DAILY CHEMICAL MIXING PLAN");
            }

            if (_btnLeftRefresh != null)
            {
                Color btnBg = extraMode ? Color.FromArgb(217, 119, 6) : UiTheme.HeaderNavyMid;
                UiTheme.StyleModernButton(_btnLeftRefresh, btnBg, Color.White, btnBg);
            }

            if (_leftSummaryCard != null)
            {
                _leftSummaryCard.Tag = extraMode ? UiTheme.AmberBorder : UiTheme.CardBorder;
                _leftSummaryCard.Invalidate();
            }

            SyncModernGridStyles();
            LayoutModernTopBar();
        }

        private void SyncModernGridStyles()
        {
            if (!_isModernUi)
                return;

            if (gridView1 != null && gridControl1 != null)
            {
                UiTheme.StyleModernGrid(gridView1, gridControl1, amberHeader: _isExtraWeighMode);
                gridView1.OptionsView.ShowViewCaption = false;
                gridView1.RowHeight = Math.Max(gridView1.RowHeight, 40);
            }

            if (gridView2 != null && gridControl2 != null)
            {
                UiTheme.StyleModernGrid(gridView2, gridControl2, amberHeader: false);
                gridView2.OptionsView.ShowViewCaption = false;
                gridView2.RowHeight = Math.Max(gridView2.RowHeight, 38);
                SyncModernLineShareChart();
            }

            if (gridView3 != null && gridControl3 != null)
            {
                UiTheme.StyleModernGrid(gridView3, gridControl3, amberHeader: false);
                gridView3.OptionsView.ShowViewCaption = false;
                gridView3.RowHeight = Math.Max(gridView3.RowHeight, 38);
            }
        }

        private void SyncModernStatusBanner(bool isSuccess, string text)
        {
            if (!_isModernUi || _lblModernStatus == null || pal_thong_bao == null)
                return;

            string trimmed = (text ?? string.Empty).Trim();
            Color bg;
            Color fg;
            string display;

            if (string.IsNullOrEmpty(trimmed))
            {
                bg = Color.FromArgb(30, 41, 59);
                fg = Color.FromArgb(203, 213, 225);
                display = T("Sẵn sàng — Quét mã thùng hoặc chọn hợp chất để bắt đầu.", "Ready — Scan box QR or select a compound to begin.");
            }
            else if (isSuccess)
            {
                bg = Color.FromArgb(20, 83, 45);
                fg = Color.White;
                display = trimmed;
            }
            else
            {
                bg = Color.FromArgb(127, 29, 29);
                fg = Color.White;
                display = trimmed;
            }

            pal_thong_bao.Appearance.BackColor = bg;
            _lblModernStatus.BackColor = bg;
            _lblModernStatus.ForeColor = fg;
            _lblModernStatus.Text = display;
        }

        private void SyncModernFooter()
        {
            if (!_isModernUi || _modernFooterPanel == null)
                return;

            string userText = !string.IsNullOrWhiteSpace(_User_Can) ? _User_Can : (Cls.Info.User ?? "—");
            string clockTime = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            _footerUserLbl.Text = $"User: {userText}  ({clockTime})";

            string com1 = ResolveComDisplayName(1);
            string com2 = ResolveComDisplayName(2);
            _footerCom1Dot.Tag = _modernCom1Connected;
            _footerCom1Dot.Invalidate();
            _footerCom1Lbl.Text = _modernCom1Connected ? $"{com1} OK" : $"{com1} OFF";

            _footerCom2Dot.Tag = _modernCom2Connected;
            _footerCom2Dot.Invalidate();
            _footerCom2Lbl.Text = _modernCom2Connected ? $"{com2} OK" : $"{com2} OFF";

            string temp = Cls.Info.Temp;
            string hum = Cls.Info.Hum;
            if (!string.IsNullOrWhiteSpace(temp) || !string.IsNullOrWhiteSpace(hum))
                _footerClimateLbl.Text = $"{temp ?? "0"}°C / {hum ?? "0"}%";
            else
                _footerClimateLbl.Text = string.Empty;

            string server = string.IsNullOrWhiteSpace(_ipServer) ? "—" : _ipServer;
            string fac = string.IsNullOrWhiteSpace(_Fac) ? Cls.Info.CurrentFactory.ToString() : _Fac;
            string uiTag = T("UI Mới", "Modern UI");
            _footerMetaLbl.Text = $"Server: {server} · Factory: {fac} · Ver {Application.ProductVersion} · {uiTag}";
        }

        private async Task RequestSwitchUiModeAsync(UiMode targetMode)
        {
            if (OutlistBusy()
                || _isLoadingSystemReport
                || (_committedRefreshTask != null && !_committedRefreshTask.IsCompleted)
                || _DaCoHoaChat
                || _saving
                || _ChoCan
                || _cancelWeighing)
            {
                string msg = T(
                    "Đang cân, quét mã, lưu hoặc tải báo cáo; chưa thể chuyển giao diện.",
                    "Cannot switch UI while weighing, scanning, saving, or loading report is in progress.");
                _Thong_Bao_Can(false, msg, "WC-UI-SWITCH-BUSY");
                if (Visible)
                    DiagnosticMessageBox.Show(this, msg, T("Chuyển giao diện", "Switch UI Mode"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!string.IsNullOrWhiteSpace(_SplitBatchKey)
                && Database.DataLocal.Instant.GetPartialCount(_SplitBatchKey) > 0)
            {
                string msg = T(
                    "Còn tua cân tạm trong bộ nhớ; hãy hoàn tất hoặc hủy lượt trước khi chuyển giao diện.",
                    "Unfinished split-weigh partial batches exist in local storage. Finish or cancel the turn before switching UI.");
                _Thong_Bao_Can(false, msg, "WC-UI-SWITCH-BUSY");
                if (Visible)
                    DiagnosticMessageBox.Show(this, msg, T("Chuyển giao diện", "Switch UI Mode"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                await ReleasePendingScanLocksAsync(true);
            }
            catch
            {
            }

            UiPreferenceStore.Save(targetMode);
            RequestedUiMode = targetMode;
            SwitchUiModeRequested = true;
            Close();
        }

        private sealed class LineShareItem
        {
            public string Line { get; set; }
            public decimal TotalKg { get; set; }
            public double Percent { get; set; }
        }

        private sealed class LineShareChartControl : Control
        {
            private const int HeaderHeight = 32;
            private const int RowHeight = 34;
            private const int SidePad = 12;

            private readonly System.Collections.Generic.List<LineShareItem> _items = new System.Collections.Generic.List<LineShareItem>();
            private decimal _totalKg;
            private decimal _maxKg;
            private string _selectedLine;
            private int _hoveredIndex = -1;
            private int _scrollOffset;
            private string _titleText = "TỶ TRỌNG THEO CHUYỀN (kg)";
            private string _emptyText = "Không có dữ liệu chuyền";

            public event EventHandler<string> LineClicked;

            public LineShareChartControl()
            {
                SetStyle(
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
                DoubleBuffered = true;
                BackColor = UiTheme.CardBg;
            }

            public string TitleText
            {
                get { return _titleText; }
                set
                {
                    string next = value ?? string.Empty;
                    if (!string.Equals(_titleText, next, StringComparison.Ordinal))
                    {
                        _titleText = next;
                        Invalidate();
                    }
                }
            }

            public string EmptyText
            {
                get { return _emptyText; }
                set
                {
                    string next = value ?? string.Empty;
                    if (!string.Equals(_emptyText, next, StringComparison.Ordinal))
                    {
                        _emptyText = next;
                        Invalidate();
                    }
                }
            }

            public string SelectedLine
            {
                get { return _selectedLine; }
                set
                {
                    string next = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                    if (!string.Equals(_selectedLine, next, StringComparison.OrdinalIgnoreCase))
                    {
                        _selectedLine = next;
                        EnsureSelectedVisible();
                        Invalidate();
                    }
                }
            }

            public int ItemCount
            {
                get { return _items.Count; }
            }

            public string GetLineAt(int index)
            {
                return (index >= 0 && index < _items.Count) ? _items[index].Line : null;
            }

            public void SetData(System.Collections.Generic.List<LineShareItem> items, string selectedLine)
            {
                _items.Clear();
                _totalKg = 0m;
                _maxKg = 0m;
                if (items != null)
                {
                    _items.AddRange(items);
                    foreach (var it in _items)
                    {
                        _totalKg += it.TotalKg;
                        if (it.TotalKg > _maxKg)
                            _maxKg = it.TotalKg;
                    }
                }
                _selectedLine = string.IsNullOrWhiteSpace(selectedLine) ? null : selectedLine.Trim();
                _hoveredIndex = -1;
                ClampScroll();
                EnsureSelectedVisible();
                Invalidate();
            }

            private int MaxScroll
            {
                get
                {
                    int bodyH = Math.Max(0, Height - HeaderHeight - 6);
                    int contentH = _items.Count * RowHeight;
                    return Math.Max(0, contentH - bodyH);
                }
            }

            private void ClampScroll()
            {
                int max = MaxScroll;
                if (_scrollOffset < 0) _scrollOffset = 0;
                if (_scrollOffset > max) _scrollOffset = max;
            }

            private void EnsureSelectedVisible()
            {
                if (string.IsNullOrEmpty(_selectedLine)) return;
                int idx = _items.FindIndex(x => string.Equals(x.Line, _selectedLine, StringComparison.OrdinalIgnoreCase));
                if (idx < 0) return;
                int bodyH = Math.Max(RowHeight, Height - HeaderHeight - 6);
                int top = idx * RowHeight;
                int bot = top + RowHeight;
                if (top < _scrollOffset) _scrollOffset = top;
                else if (bot > _scrollOffset + bodyH) _scrollOffset = bot - bodyH;
                ClampScroll();
            }

            private int HitTestIndex(int y)
            {
                if (y < HeaderHeight + 2 || _items.Count == 0) return -1;
                int idx = (y - HeaderHeight - 4 + _scrollOffset) / RowHeight;
                return (idx >= 0 && idx < _items.Count) ? idx : -1;
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                ClampScroll();
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                if (MaxScroll <= 0) return;
                _scrollOffset -= Math.Sign(e.Delta) * RowHeight;
                ClampScroll();
                Invalidate();
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int idx = HitTestIndex(e.Y);
                if (idx != _hoveredIndex)
                {
                    _hoveredIndex = idx;
                    Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
                    Invalidate();
                }
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (_hoveredIndex != -1)
                {
                    _hoveredIndex = -1;
                    Cursor = Cursors.Default;
                    Invalidate();
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                int idx = HitTestIndex(e.Y);
                if (idx >= 0 && idx < _items.Count)
                {
                    var handler = LineClicked;
                    if (handler != null)
                        handler(this, _items[idx].Line);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Width < 40 || Height < 40) return;

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                // Card interior & left divider
                g.Clear(UiTheme.CardBg);
                using (var headerBg = new SolidBrush(Color.FromArgb(241, 245, 249)))
                {
                    g.FillRectangle(headerBg, 0, 0, Width, HeaderHeight);
                }
                using (var divPen = new Pen(UiTheme.CardBorder, 1f))
                {
                    g.DrawLine(divPen, 0, 0, 0, Height);
                    g.DrawLine(divPen, 0, HeaderHeight - 1, Width, HeaderHeight - 1);
                }

                // Header title + summary
                string summary = _items.Count > 0
                    ? string.Format(CultureInfo.InvariantCulture, "{0} · {1:F3} kg", _items.Count, _totalKg)
                    : string.Empty;
                using (var titleFont = UiTheme.CreateUiFont(9f, FontStyle.Bold))
                using (var sumFont = UiTheme.CreateUiFont(8.5f, FontStyle.Bold))
                using (var titleBrush = new SolidBrush(Color.FromArgb(30, 41, 59)))
                using (var sumBrush = new SolidBrush(UiTheme.HeaderNavyMid))
                using (var leftFmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                using (var rightFmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                {
                    int sumW = string.IsNullOrEmpty(summary) ? 0 : 96;
                    g.DrawString(_titleText, titleFont, titleBrush, new RectangleF(SidePad, 0, Math.Max(40, Width - SidePad * 2 - sumW - 4), HeaderHeight), leftFmt);
                    if (sumW > 0)
                        g.DrawString(summary, sumFont, sumBrush, new RectangleF(Width - SidePad - sumW, 0, sumW, HeaderHeight), rightFmt);
                }

                if (_items.Count == 0 || _maxKg <= 0m)
                {
                    using (var emptyFont = UiTheme.CreateUiFont(9.5f, FontStyle.Regular))
                    using (var emptyBrush = new SolidBrush(UiTheme.TextMuted))
                    using (var centerFmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        g.DrawString(_emptyText, emptyFont, emptyBrush, new RectangleF(10, HeaderHeight, Width - 20, Math.Max(20, Height - HeaderHeight)), centerFmt);
                    }
                    return;
                }

                Rectangle clipRect = new Rectangle(1, HeaderHeight, Width - 1, Math.Max(0, Height - HeaderHeight));
                var prevClip = g.Clip;
                g.SetClip(clipRect);
                try
                {
                    int maxScroll = MaxScroll;
                    int rightScrollbarGap = maxScroll > 0 ? 8 : 0;
                    int barMaxW = Math.Max(40, Width - SidePad * 2 - rightScrollbarGap);

                    using (var nameFont = UiTheme.CreateUiFont(9.5f, FontStyle.Bold))
                    using (var valFont = UiTheme.CreateUiFont(8.75f, FontStyle.Regular))
                    using (var valBoldFont = UiTheme.CreateUiFont(8.75f, FontStyle.Bold))
                    using (var trackBrush = new SolidBrush(Color.FromArgb(226, 232, 240)))
                    using (var normalBarBrush = new SolidBrush(Color.FromArgb(59, 130, 246)))
                    using (var hoverBarBrush = new SolidBrush(Color.FromArgb(37, 99, 235)))
                    using (var selBarBrush = new SolidBrush(UiTheme.HeaderNavyMid))
                    using (var selRowBrush = new SolidBrush(Color.FromArgb(219, 234, 254)))
                    using (var hoverRowBrush = new SolidBrush(Color.FromArgb(241, 245, 249)))
                    using (var textBrush = new SolidBrush(UiTheme.TextPrimary))
                    using (var selTextBrush = new SolidBrush(UiTheme.HeaderNavy))
                    using (var mutedBrush = new SolidBrush(Color.FromArgb(71, 85, 105)))
                    using (var leftFmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    using (var rightFmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                    {
                        for (int i = 0; i < _items.Count; i++)
                        {
                            int y = HeaderHeight + 4 + i * RowHeight - _scrollOffset;
                            if (y + RowHeight < HeaderHeight || y > Height) continue;

                            var item = _items[i];
                            bool isSel = !string.IsNullOrEmpty(_selectedLine) && string.Equals(item.Line, _selectedLine, StringComparison.OrdinalIgnoreCase);
                            bool isHov = i == _hoveredIndex;

                            if (isSel)
                                g.FillRectangle(selRowBrush, 1, y, Width - 1 - rightScrollbarGap, RowHeight);
                            else if (isHov)
                                g.FillRectangle(hoverRowBrush, 1, y, Width - 1 - rightScrollbarGap, RowHeight);

                            int valW = Math.Min(138, Math.Max(90, barMaxW / 2));
                            RectangleF labelRect = new RectangleF(SidePad, y + 3, Math.Max(30, barMaxW - valW - 4), 16);
                            RectangleF valRect = new RectangleF(SidePad + barMaxW - valW, y + 3, valW, 16);
                            string valText = string.Format(CultureInfo.InvariantCulture, "{0:F3} kg · {1:F1}%", item.TotalKg, item.Percent);

                            g.DrawString(item.Line, nameFont, isSel ? selTextBrush : textBrush, labelRect, leftFmt);
                            g.DrawString(valText, isSel ? valBoldFont : valFont, isSel ? selTextBrush : mutedBrush, valRect, rightFmt);

                            int trackY = y + 22;
                            int trackH = 7;
                            g.FillRectangle(trackBrush, SidePad, trackY, barMaxW, trackH);
                            int fillW = Math.Max(4, (int)Math.Round(barMaxW * (double)(item.TotalKg / _maxKg)));
                            Brush barBrush = isSel ? selBarBrush : (isHov ? hoverBarBrush : normalBarBrush);
                            g.FillRectangle(barBrush, SidePad, trackY, fillW, trackH);
                        }
                    }

                    // Minimal vertical scrollbar indicator when overflowed
                    if (maxScroll > 0)
                    {
                        int trackH = Math.Max(20, Height - HeaderHeight - 8);
                        int thumbH = Math.Max(18, (int)Math.Round(trackH * ((double)clipRect.Height / (_items.Count * RowHeight))));
                        int thumbY = HeaderHeight + 4 + (int)Math.Round((trackH - thumbH) * ((double)_scrollOffset / maxScroll));
                        using (var sbBrush = new SolidBrush(Color.FromArgb(180, 148, 163, 184)))
                        {
                            g.FillRectangle(sbBrush, Width - 6, thumbY, 4, thumbH);
                        }
                    }
                }
                finally
                {
                    g.Clip = prevClip;
                }
            }
        }
    }
}
