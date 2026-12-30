using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows.Forms;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Weigh_Chemical_LVL.Cls;

namespace Weigh_Chemical_LVL.Frm
{
    public partial class Frm_UserID
    {
        private bool _isModernUi;
        private bool _uiShellInitialized;
        private bool _classicSnapshotCaptured;

        private Panel _modernLeftPanel;
        private Panel _modernRightPanel;
        private Panel _txtUserHost;
        private Label _lblModernLoginHeader;
        private SimpleButton _btnModernLogin;
        private LoginModeToggleControl _modernUiToggle;
        private LoginModeToggleControl _classicUiToggle;
        private Image _modernFaceIcon;
        private string _modernCopyrightText = "Copyright © " + DateTime.Now.Year + " LHG-LVL SYSTEM";
        private string _modernLocalIp = "127.0.0.1";
        private bool _modernIsEng;

        // Snapshot of Classic Designer state for lossless switching back to Classic.
        private Size _classicClientSize;
        private string _classicFormText;
        private DockStyle _classicTxtDock;
        private Point _classicTxtLocation;
        private Size _classicTxtSize;
        private Color _classicTxtBackColor;
        private Color _classicTxtForeColor;
        private Font _classicTxtFont;
        private BorderStyles _classicTxtBorderStyle;
        private DockStyle _classicFacDock;
        private Point _classicFacLocation;
        private Size _classicFacSize;
        private Font _classicFacFont;
        private DockStyle _classicFaceDock;
        private Point _classicFaceLocation;
        private Size _classicFaceSize;
        private string _classicFaceText;
        private Font _classicFaceFont;
        private Image _classicFaceImage;
        private ImageLocation _classicFaceImageLocation;
        private ImageAlignToText _classicFaceImageAlign;
        private LookAndFeelStyle _classicFaceLookStyle;
        private bool _classicFaceUseDefaultLook;
        private BorderStyles _classicFaceButtonStyle;
        private Color _classicFaceBackColor;
        private Color _classicFaceForeColor;
        private bool _classicFaceUseBackColor;
        private bool _classicFaceUseForeColor;
        private AnchorStyles _classicLbl1Anchor;
        private Point _classicLbl1Location;
        private Font _classicLbl1Font;
        private Color _classicLbl1ForeColor;
        private AnchorStyles _classicLbl3Anchor;
        private Point _classicLbl3Location;
        private Font _classicLbl3Font;
        private Color _classicLbl3ForeColor;

        private void InitializeDualShellLoginUi()
        {
            if (_uiShellInitialized)
                return;

            _uiShellInitialized = true;
            CaptureClassicLoginSnapshot();
            _modernLocalIp = ResolveLocalIpv4Safe();

            _classicUiToggle = new LoginModeToggleControl(compact: true)
            {
                Name = "classicUiModeToggle",
                Size = new Size(216, 24),
                Anchor = AnchorStyles.Left,
                Margin = new Padding(3, 2, 3, 4)
            };
            _classicUiToggle.ModeSelected += OnLoginUiModeSelected;
            tableLayoutPanel1.Controls.Add(_classicUiToggle, 0, 2);
            tableLayoutPanel1.SetColumnSpan(_classicUiToggle, 2);

            ApplyLoginUiMode(UiPreferenceStore.Load());
        }

        private void CaptureClassicLoginSnapshot()
        {
            if (_classicSnapshotCaptured)
                return;

            _classicSnapshotCaptured = true;
            _classicClientSize = this.ClientSize;
            _classicFormText = this.Text;

            _classicTxtDock = txt_user.Dock;
            _classicTxtLocation = txt_user.Location;
            _classicTxtSize = txt_user.Size;
            _classicTxtBackColor = txt_user.Properties.Appearance.BackColor;
            _classicTxtForeColor = txt_user.Properties.Appearance.ForeColor;
            _classicTxtFont = txt_user.Properties.Appearance.Font;
            _classicTxtBorderStyle = txt_user.Properties.BorderStyle;

            _classicFacDock = cbb_fac.Dock;
            _classicFacLocation = cbb_fac.Location;
            _classicFacSize = cbb_fac.Size;
            _classicFacFont = cbb_fac.Font;

            _classicFaceDock = btn_Face.Dock;
            _classicFaceLocation = btn_Face.Location;
            _classicFaceSize = btn_Face.Size;
            _classicFaceText = btn_Face.Text;
            _classicFaceFont = btn_Face.Appearance.Font;
            _classicFaceImage = btn_Face.ImageOptions.Image;
            _classicFaceImageLocation = btn_Face.ImageOptions.Location;
            _classicFaceImageAlign = btn_Face.ImageOptions.ImageToTextAlignment;
            _classicFaceLookStyle = btn_Face.LookAndFeel.Style;
            _classicFaceUseDefaultLook = btn_Face.LookAndFeel.UseDefaultLookAndFeel;
            _classicFaceButtonStyle = btn_Face.ButtonStyle;
            _classicFaceBackColor = btn_Face.Appearance.BackColor;
            _classicFaceForeColor = btn_Face.Appearance.ForeColor;
            _classicFaceUseBackColor = btn_Face.Appearance.Options.UseBackColor;
            _classicFaceUseForeColor = btn_Face.Appearance.Options.UseForeColor;

            _classicLbl1Anchor = labelControl1.Anchor;
            _classicLbl1Location = labelControl1.Location;
            _classicLbl1Font = labelControl1.Appearance.Font;
            _classicLbl1ForeColor = labelControl1.Appearance.ForeColor;

            _classicLbl3Anchor = labelControl3.Anchor;
            _classicLbl3Location = labelControl3.Location;
            _classicLbl3Font = labelControl3.Appearance.Font;
            _classicLbl3ForeColor = labelControl3.Appearance.ForeColor;
        }

        private void EnsureModernLoginControlsCreated()
        {
            if (_modernLeftPanel != null)
                return;

            _modernFaceIcon = CreateFaceIdIconBitmap();

            _modernLeftPanel = new Panel
            {
                Name = "modernLoginLeftPanel",
                Dock = DockStyle.Left,
                Width = 285,
                BackColor = UiTheme.HeaderNavy
            };
            _modernLeftPanel.Paint += ModernLeftPanel_Paint;

            _modernRightPanel = new Panel
            {
                Name = "modernLoginRightPanel",
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CardBg
            };

            _lblModernLoginHeader = new Label
            {
                Name = "lblModernLoginHeader",
                AutoSize = false,
                Location = new Point(28, 32),
                Size = new Size(319, 32),
                Font = UiTheme.CreateUiFont(15f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.CardBg,
                TextAlign = ContentAlignment.MiddleLeft
            };

            _txtUserHost = new Panel
            {
                Name = "txtUserHostPanel",
                Location = new Point(28, 100),
                Size = new Size(319, 40),
                BackColor = Color.White,
                Padding = new Padding(10, 6, 1, 1)
            };
            _txtUserHost.Paint += ModernInputHost_Paint;

            txt_user.EnabledChanged += (s, e) =>
            {
                if (_btnModernLogin != null)
                    _btnModernLogin.Enabled = txt_user.Enabled;
            };

            _modernUiToggle = new LoginModeToggleControl(compact: false)
            {
                Name = "modernUiModeToggle",
                Location = new Point(28, 232),
                Size = new Size(319, 36)
            };
            _modernUiToggle.ModeSelected += OnLoginUiModeSelected;

            _btnModernLogin = new SimpleButton
            {
                Name = "btnModernLogin",
                Text = string.Empty,
                Dock = DockStyle.Right,
                Width = 42,
                TabIndex = 8,
                Cursor = Cursors.Hand,
                AccessibleName = "Đăng nhập"
            };
            _btnModernLogin.AllowFocus = false;
            _btnModernLogin.ButtonStyle = BorderStyles.NoBorder;
            _btnModernLogin.LookAndFeel.UseDefaultLookAndFeel = false;
            _btnModernLogin.LookAndFeel.Style = LookAndFeelStyle.Flat;
            UiTheme.StyleModernButton(_btnModernLogin, Color.White, UiTheme.HeaderNavy);
            _btnModernLogin.AppearanceHovered.BackColor = Color.FromArgb(241, 245, 249);
            _btnModernLogin.AppearanceHovered.Options.UseBackColor = true;
            _btnModernLogin.AppearancePressed.BackColor = Color.FromArgb(226, 232, 240);
            _btnModernLogin.AppearancePressed.Options.UseBackColor = true;
            _btnModernLogin.Paint += BtnModernLogin_Paint;
            _btnModernLogin.Click += BtnModernLogin_Click;

            var loginTip = new ToolTip();
            this.Disposed += (s, e) => loginTip.Dispose();
            loginTip.SetToolTip(_btnModernLogin, "Đăng nhập (Enter)");

            _modernRightPanel.Controls.Add(_lblModernLoginHeader);
            _modernRightPanel.Controls.Add(_txtUserHost);
            _modernRightPanel.Controls.Add(_modernUiToggle);

            this.Controls.Add(_modernRightPanel);
            this.Controls.Add(_modernLeftPanel);
        }

        private void ApplyLoginUiMode(UiMode mode)
        {
            _isModernUi = mode == UiMode.Modern;
            this.SuspendLayout();
            try
            {
                if (_isModernUi)
                {
                    EnsureModernLoginControlsCreated();

                    tableLayoutPanel1.Visible = false;
                    _modernLeftPanel.Visible = true;
                    _modernRightPanel.Visible = true;

                    this.ClientSize = new Size(660, 386);
                    this.BackColor = UiTheme.CardBg;

                    _txtUserHost.Padding = new Padding(10, 1, 1, 1);
                    _txtUserHost.Controls.Clear();
                    _txtUserHost.Controls.Add(txt_user);
                    _txtUserHost.Controls.Add(_btnModernLogin);
                    _btnModernLogin.Dock = DockStyle.Right;
                    _btnModernLogin.Width = 42;
                    txt_user.Dock = DockStyle.Fill;
                    txt_user.Properties.AutoHeight = false;
                    txt_user.Properties.BorderStyle = BorderStyles.NoBorder;
                    txt_user.Properties.Appearance.BackColor = Color.White;
                    txt_user.Properties.Appearance.ForeColor = UiTheme.TextPrimary;
                    txt_user.Properties.Appearance.Font = UiTheme.CreateUiFont(12.5f, FontStyle.Regular);
                    txt_user.Properties.Appearance.TextOptions.VAlignment = VertAlignment.Center;
                    txt_user.Properties.Appearance.Options.UseBackColor = true;
                    txt_user.Properties.Appearance.Options.UseForeColor = true;
                    txt_user.Properties.Appearance.Options.UseFont = true;
                    txt_user.Properties.Appearance.Options.UseTextOptions = true;

                    _modernRightPanel.Controls.Add(labelControl1);
                    labelControl1.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                    labelControl1.Location = new Point(28, 76);
                    labelControl1.Appearance.Font = UiTheme.CreateUiFont(9.5f, FontStyle.Bold);
                    labelControl1.Appearance.ForeColor = Color.FromArgb(51, 65, 85);
                    labelControl1.Appearance.Options.UseFont = true;
                    labelControl1.Appearance.Options.UseForeColor = true;

                    _modernRightPanel.Controls.Add(labelControl3);
                    labelControl3.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                    labelControl3.Location = new Point(28, 156);
                    labelControl3.Appearance.Font = UiTheme.CreateUiFont(9.5f, FontStyle.Bold);
                    labelControl3.Appearance.ForeColor = Color.FromArgb(51, 65, 85);
                    labelControl3.Appearance.Options.UseFont = true;
                    labelControl3.Appearance.Options.UseForeColor = true;

                    _modernRightPanel.Controls.Add(cbb_fac);
                    cbb_fac.Dock = DockStyle.None;
                    cbb_fac.FlatStyle = FlatStyle.Flat;
                    cbb_fac.Location = new Point(28, 178);
                    cbb_fac.Size = new Size(319, 36);
                    cbb_fac.Font = UiTheme.CreateUiFont(11.5f, FontStyle.Regular);

                    _modernRightPanel.Controls.Add(btn_Face);
                    btn_Face.Dock = DockStyle.None;
                    btn_Face.Location = new Point(28, 286);
                    btn_Face.Size = new Size(319, 42);
                    btn_Face.Text = "Face ID";
                    btn_Face.ImageOptions.Image = _modernFaceIcon;
                    btn_Face.ImageOptions.Location = ImageLocation.MiddleLeft;
                    btn_Face.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;
                    btn_Face.Appearance.Font = UiTheme.CreateUiFont(10.5f, FontStyle.Bold);
                    btn_Face.Appearance.Options.UseFont = true;
                    UiTheme.StyleModernButton(btn_Face, Color.White, UiTheme.TextPrimary, UiTheme.CardBorder);

                    _btnModernLogin.Enabled = txt_user.Enabled;
                    _modernUiToggle.Mode = UiMode.Modern;
                    SyncModernLoginFactoryState();
                }
                else
                {
                    if (_modernLeftPanel != null) _modernLeftPanel.Visible = false;
                    if (_modernRightPanel != null) _modernRightPanel.Visible = false;

                    tableLayoutPanel1.Visible = true;
                    this.ClientSize = _classicClientSize;
                    this.Text = _classicFormText;
                    this.BackColor = SystemColors.Control;

                    tableLayoutPanel1.Controls.Add(labelControl1, 0, 0);
                    labelControl1.Anchor = _classicLbl1Anchor;
                    labelControl1.Location = _classicLbl1Location;
                    labelControl1.Appearance.Font = _classicLbl1Font;
                    labelControl1.Appearance.ForeColor = _classicLbl1ForeColor;

                    tableLayoutPanel1.Controls.Add(txt_user, 1, 0);
                    txt_user.Properties.AutoHeight = true;
                    txt_user.Dock = _classicTxtDock;
                    txt_user.Location = _classicTxtLocation;
                    txt_user.Size = _classicTxtSize;
                    txt_user.Properties.BorderStyle = _classicTxtBorderStyle;
                    txt_user.Properties.Appearance.BackColor = _classicTxtBackColor;
                    txt_user.Properties.Appearance.ForeColor = _classicTxtForeColor;
                    txt_user.Properties.Appearance.Font = _classicTxtFont;
                    txt_user.Properties.Appearance.Options.UseBackColor = true;
                    txt_user.Properties.Appearance.Options.UseForeColor = _classicTxtForeColor != Color.Empty;
                    txt_user.Properties.Appearance.Options.UseFont = true;

                    tableLayoutPanel1.Controls.Add(labelControl3, 0, 1);
                    labelControl3.Anchor = _classicLbl3Anchor;
                    labelControl3.Location = _classicLbl3Location;
                    labelControl3.Appearance.Font = _classicLbl3Font;
                    labelControl3.Appearance.ForeColor = _classicLbl3ForeColor;

                    tableLayoutPanel1.Controls.Add(cbb_fac, 1, 1);
                    cbb_fac.FlatStyle = FlatStyle.Standard;
                    cbb_fac.Dock = _classicFacDock;
                    cbb_fac.Location = _classicFacLocation;
                    cbb_fac.Size = _classicFacSize;
                    cbb_fac.Font = _classicFacFont;

                    tableLayoutPanel1.Controls.Add(btn_Face, 2, 0);
                    tableLayoutPanel1.SetRowSpan(btn_Face, 2);
                    btn_Face.Dock = _classicFaceDock;
                    btn_Face.Location = _classicFaceLocation;
                    btn_Face.Size = _classicFaceSize;
                    btn_Face.Text = _classicFaceText;
                    btn_Face.Appearance.Font = _classicFaceFont;
                    btn_Face.ImageOptions.Image = _classicFaceImage;
                    btn_Face.ImageOptions.Location = _classicFaceImageLocation;
                    btn_Face.ImageOptions.ImageToTextAlignment = _classicFaceImageAlign;
                    btn_Face.LookAndFeel.Style = _classicFaceLookStyle;
                    btn_Face.LookAndFeel.UseDefaultLookAndFeel = _classicFaceUseDefaultLook;
                    btn_Face.ButtonStyle = _classicFaceButtonStyle;
                    btn_Face.Appearance.BackColor = _classicFaceBackColor;
                    btn_Face.Appearance.ForeColor = _classicFaceForeColor;
                    btn_Face.Appearance.Options.UseBackColor = _classicFaceUseBackColor;
                    btn_Face.Appearance.Options.UseForeColor = _classicFaceUseForeColor;
                    btn_Face.AppearanceHovered.Options.UseBackColor = false;
                    btn_Face.AppearanceHovered.Options.UseForeColor = false;
                    btn_Face.AppearanceHovered.Options.UseBorderColor = false;
                    btn_Face.AppearancePressed.Options.UseBackColor = false;
                    btn_Face.AppearancePressed.Options.UseForeColor = false;
                    btn_Face.AppearancePressed.Options.UseBorderColor = false;
                    btn_Face.AppearanceDisabled.Options.UseBackColor = false;
                    btn_Face.AppearanceDisabled.Options.UseForeColor = false;
                    btn_Face.AppearanceDisabled.Options.UseBorderColor = false;

                    bool isEng = IsLoginEnglish();
                    labelControl1.Text = isEng ? "ID CARD" : "SỐ THẺ";
                    labelControl3.Text = isEng ? "FACTORY" : "NHÀ MÁY";

                    _classicUiToggle.Mode = UiMode.Classic;
                }
            }
            finally
            {
                this.ResumeLayout(true);
            }

            StartPosition = FormStartPosition.CenterScreen;
            if (this.IsHandleCreated)
                CenterToScreen();
        }

        private void OnLoginUiModeSelected(object sender, UiMode mode)
        {
            UiPreferenceStore.Save(mode);
            if ((mode == UiMode.Modern) != _isModernUi)
                ApplyLoginUiMode(mode);
        }

        private void BtnModernLogin_Click(object sender, EventArgs e)
        {
            txt_user_KeyPress(txt_user, new KeyPressEventArgs((char)Keys.Enter));
        }

        private bool IsLoginEnglish()
        {
            string fac = cbb_fac != null ? (cbb_fac.Text ?? string.Empty).Trim().ToUpperInvariant() : string.Empty;
            return Language.GroupENG || fac == "LYY" || fac == "POL";
        }

        private void SyncModernLoginFactoryState()
        {
            if (!_isModernUi)
                return;

            UpdateModernLoginFactoryBadge(cbb_fac != null ? cbb_fac.Text : string.Empty);
            SyncModernLoginLanguage(IsLoginEnglish());
            if (_btnModernLogin != null)
                _btnModernLogin.Enabled = txt_user.Enabled;
        }

        private void UpdateModernLoginFactoryBadge(string factory)
        {
            string resolved = (factory ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(resolved))
            {
                string defaultFac = Properties.Settings.Default.DefaultFactory;
                resolved = string.IsNullOrWhiteSpace(defaultFac) ? "LVL" : defaultFac.Trim().ToUpperInvariant();
            }

            _modernCopyrightText = string.Format("Copyright © {0} LHG-{1} SYSTEM", DateTime.Now.Year, resolved);
            if (_modernLeftPanel != null)
                _modernLeftPanel.Invalidate();
        }

        private void SyncModernLoginLanguage(bool eng)
        {
            _modernIsEng = eng;
            if (!_isModernUi)
                return;

            this.Text = eng ? "System Login" : "Đăng nhập hệ thống";
            if (_lblModernLoginHeader != null)
                _lblModernLoginHeader.Text = eng ? "Staff Login" : "Xác thực Nhân viên";

            labelControl1.Text = eng ? "ID Card" : "Số thẻ";
            labelControl3.Text = eng ? "Factory" : "Nhà máy";

            if (_btnModernLogin != null)
                _btnModernLogin.AccessibleName = eng ? "Login" : "Đăng nhập";

            if (_modernLeftPanel != null)
                _modernLeftPanel.Invalidate();
        }

        private void BtnModernLogin_Paint(object sender, PaintEventArgs e)
        {
            SimpleButton btn = sender as SimpleButton;
            if (btn == null) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Flat subtle left divider inside textbox
            using (Pen divPen = new Pen(UiTheme.CardBorder, 1f))
            {
                g.DrawLine(divPen, 0, 7, 0, btn.Height - 7);
            }

            // Crisp right arrow icon (→)
            Color arrowColor = btn.Enabled ? UiTheme.HeaderNavy : UiTheme.TextMuted;
            float cx = btn.Width * 0.5f;
            float cy = btn.Height * 0.5f;
            using (Pen arrowPen = new Pen(arrowColor, 2.2f) { StartCap = LineCap.Flat, EndCap = LineCap.Flat, LineJoin = LineJoin.Miter })
            {
                g.DrawLine(arrowPen, cx - 9f, cy, cx + 8f, cy);
                g.DrawLines(arrowPen, new[]
                {
                    new PointF(cx + 1.5f, cy - 6.5f),
                    new PointF(cx + 8.5f, cy),
                    new PointF(cx + 1.5f, cy + 6.5f)
                });
            }
        }

        private void ModernLeftPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float panelW = _modernLeftPanel.Width;
            float panelH = _modernLeftPanel.Height;

            // System Title (clean flat, centered)
            string title = _modernIsEng
                ? "Chemical Weighing\n& Mixing System"
                : "Hệ Thống Cân Pha\nKeo Hóa Chất";
            using (Font titleFont = UiTheme.CreateUiFont(17f, FontStyle.Bold))
            using (SolidBrush titleBrush = new SolidBrush(Color.White))
            using (StringFormat centerFmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(title, titleFont, titleBrush, new RectangleF(16f, 34f, panelW - 32f, 70f), centerFmt);
            }

            // Larger centered flat balance scale logo
            float logoW = 128f;
            float logoH = 104f;
            float logoX = (panelW - logoW) * 0.5f;
            float logoY = 132f;
            DrawScaleIcon(g, new RectangleF(logoX, logoY, logoW, logoH), Color.FromArgb(203, 213, 225));

            // Flat bottom divider & IP / Version / Copyright
            using (Pen sepPen = new Pen(Color.FromArgb(30, 58, 95), 1f))
            {
                g.DrawLine(sepPen, 20f, panelH - 58f, panelW - 20f, panelH - 58f);
            }

            string ipVer = string.Format("IP: {0}  |  Ver: {1}", _modernLocalIp, Application.ProductVersion);
            using (Font ipFont = UiTheme.CreateUiFont(8.5f, FontStyle.Regular))
            using (SolidBrush ipBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            using (Font copyFont = UiTheme.CreateUiFont(8.5f, FontStyle.Bold))
            using (SolidBrush copyBrush = new SolidBrush(Color.FromArgb(226, 232, 240)))
            {
                g.DrawString(ipVer, ipFont, ipBrush, new RectangleF(20f, panelH - 48f, panelW - 32f, 18f));
                g.DrawString(_modernCopyrightText, copyFont, copyBrush, new RectangleF(20f, panelH - 27f, panelW - 32f, 18f));
            }
        }

        private void ModernInputHost_Paint(object sender, PaintEventArgs e)
        {
            Panel host = sender as Panel;
            if (host == null) return;
            using (Pen pen = new Pen(UiTheme.CardBorder, 1f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, host.Width - 1, host.Height - 1);
            }
        }

        private static void DrawScaleIcon(Graphics g, RectangleF bounds, Color strokeColor)
        {
            float cx = bounds.X + bounds.Width * 0.5f;
            float topY = bounds.Y + bounds.Height * 0.08f;
            float beamY = bounds.Y + bounds.Height * 0.24f;
            float leftX = bounds.X + bounds.Width * 0.16f;
            float rightX = bounds.Right - bounds.Width * 0.16f;
            float panY = bounds.Y + bounds.Height * 0.64f;
            float panHalfW = bounds.Width * 0.14f;
            float baseY = bounds.Bottom - bounds.Height * 0.04f;
            float strokeW = Math.Max(2.0f, bounds.Height * 0.032f);

            using (Pen pen = new Pen(strokeColor, strokeW) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                // Center pillar & base
                g.DrawLine(pen, cx, topY, cx, baseY);
                g.DrawLine(pen, cx - bounds.Width * 0.24f, baseY, cx + bounds.Width * 0.24f, baseY);
                g.DrawLine(pen, cx - bounds.Width * 0.16f, baseY - bounds.Height * 0.10f, cx + bounds.Width * 0.16f, baseY - bounds.Height * 0.10f);

                // Beam
                g.DrawLine(pen, leftX, beamY, rightX, beamY);

                // Left pan
                g.DrawLine(pen, leftX, beamY, leftX - panHalfW * 0.85f, panY);
                g.DrawLine(pen, leftX, beamY, leftX + panHalfW * 0.85f, panY);
                g.DrawArc(pen, leftX - panHalfW, panY - bounds.Height * 0.08f, panHalfW * 2f, bounds.Height * 0.18f, 0f, 180f);

                // Right pan
                g.DrawLine(pen, rightX, beamY, rightX - panHalfW * 0.85f, panY);
                g.DrawLine(pen, rightX, beamY, rightX + panHalfW * 0.85f, panY);
                g.DrawArc(pen, rightX - panHalfW, panY - bounds.Height * 0.08f, panHalfW * 2f, bounds.Height * 0.18f, 0f, 180f);
            }
        }

        private static Image CreateFaceIdIconBitmap()
        {
            Bitmap bmp = new Bitmap(20, 20);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (Pen pen = new Pen(UiTheme.TextPrimary, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    // Four corner brackets
                    g.DrawLines(pen, new[] { new PointF(2, 6), new PointF(2, 2), new PointF(6, 2) });
                    g.DrawLines(pen, new[] { new PointF(14, 2), new PointF(18, 2), new PointF(18, 6) });
                    g.DrawLines(pen, new[] { new PointF(2, 14), new PointF(2, 18), new PointF(6, 18) });
                    g.DrawLines(pen, new[] { new PointF(14, 18), new PointF(18, 18), new PointF(18, 14) });

                    // Eyes, nose, smile
                    g.DrawLine(pen, 7f, 7f, 7f, 8.5f);
                    g.DrawLine(pen, 13f, 7f, 13f, 8.5f);
                    g.DrawLine(pen, 10f, 7f, 10f, 11f);
                    g.DrawArc(pen, 7f, 9.5f, 6f, 4.5f, 15f, 150f);
                }
            }
            return bmp;
        }

        private static string ResolveLocalIpv4Safe()
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;

                    foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.IsLoopback(ip.Address))
                            return ip.Address.ToString();
                    }
                }
            }
            catch
            {
                // Ignore local NIC enumeration errors and fall back to loopback.
            }

            return "127.0.0.1";
        }

        private sealed class LoginModeToggleControl : Control
        {
            private readonly bool _compact;
            private UiMode _mode = UiMode.Modern;

            public event EventHandler<UiMode> ModeSelected;

            public LoginModeToggleControl(bool compact)
            {
                _compact = compact;
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
                Cursor = Cursors.Hand;
            }

            public UiMode Mode
            {
                get { return _mode; }
                set
                {
                    if (_mode == value) return;
                    _mode = value;
                    Invalidate();
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                UiMode clicked = e.X < Width / 2 ? UiMode.Modern : UiMode.Classic;
                Mode = clicked;
                EventHandler<UiMode> handler = ModeSelected;
                if (handler != null)
                    handler(this, clicked);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (SolidBrush trackBg = new SolidBrush(Color.FromArgb(241, 245, 249)))
                using (Pen trackBorder = new Pen(UiTheme.CardBorder, 1f))
                {
                    g.FillRectangle(trackBg, outer);
                    g.DrawRectangle(trackBorder, outer.X, outer.Y, outer.Width, outer.Height);
                }

                float pad = 2f;
                float halfW = (Width - pad * 2f) / 2f;
                RectangleF leftRect = new RectangleF(pad, pad, halfW, Height - pad * 2f);
                RectangleF rightRect = new RectangleF(pad + halfW, pad, halfW, Height - pad * 2f);
                RectangleF activeRect = _mode == UiMode.Modern ? leftRect : rightRect;

                using (SolidBrush activeBg = new SolidBrush(UiTheme.HeaderNavy))
                {
                    g.FillRectangle(activeBg, activeRect);
                }

                float fontSize = _compact ? 8f : 9f;
                StringFormat sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                using (Font activeFont = UiTheme.CreateUiFont(fontSize, FontStyle.Bold))
                using (Font inactiveFont = UiTheme.CreateUiFont(fontSize, FontStyle.Regular))
                using (SolidBrush activeFg = new SolidBrush(Color.White))
                using (SolidBrush inactiveFg = new SolidBrush(Color.FromArgb(71, 85, 105)))
                {
                    g.DrawString(
                        "Giao diện Mới",
                        _mode == UiMode.Modern ? activeFont : inactiveFont,
                        _mode == UiMode.Modern ? activeFg : inactiveFg,
                        leftRect,
                        sf);
                    g.DrawString(
                        "Giao diện Cũ",
                        _mode == UiMode.Classic ? activeFont : inactiveFont,
                        _mode == UiMode.Classic ? activeFg : inactiveFg,
                        rightRect,
                        sf);
                }
            }
        }
    }
}
