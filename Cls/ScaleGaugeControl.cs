using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Weigh_Chemical_LVL.Cls
{
    public enum ScaleStatus
    {
        Idle = 0,
        OutOfRange = 1,
        InRange = 2,
        WaitingUnload = 3
    }

    public sealed class ScaleGaugeControl : Control
    {
        private static readonly Color CardBgColor = Color.FromArgb(255, 255, 255);
        private static readonly Color IdleBorderColor = Color.FromArgb(203, 213, 225);       // #CBD5E1
        private static readonly Color OutOfRangeBorderColor = Color.FromArgb(220, 38, 38);   // #DC2626
        private static readonly Color InRangeBorderColor = Color.FromArgb(22, 163, 74);      // #16A34A
        private static readonly Color UnloadBorderColor = Color.FromArgb(217, 119, 6);       // #D97706

        private static readonly Color NavyBadgeBg = Color.FromArgb(15, 39, 68);              // #0F2744
        private static readonly Color ComOkColor = Color.FromArgb(34, 197, 94);              // #22C55E
        private static readonly Color ComErrColor = Color.FromArgb(239, 68, 68);             // #EF4444

        private static readonly Color MinBoxBg = Color.FromArgb(254, 249, 195);              // #FEF9C3
        private static readonly Color MinBoxBorder = Color.FromArgb(202, 138, 4);            // #CA8A04
        private static readonly Color MinBoxFg = Color.FromArgb(133, 77, 14);                // #854D0E

        private static readonly Color DmBoxBg = Color.FromArgb(220, 252, 231);               // #DCFCE7
        private static readonly Color DmBoxBorder = Color.FromArgb(22, 163, 74);             // #16A34A
        private static readonly Color DmBoxFg = Color.FromArgb(22, 101, 52);                 // #166534

        private static readonly Color MaxBoxBg = Color.FromArgb(254, 226, 226);              // #FEE2E2
        private static readonly Color MaxBoxBorder = Color.FromArgb(220, 38, 38);            // #DC2626
        private static readonly Color MaxBoxFg = Color.FromArgb(153, 27, 27);                // #991B1B

        private static readonly Color ScaleIdleBg = Color.FromArgb(15, 23, 42);              // #0F172A
        private static readonly Color ScaleOutOfRangeBg = Color.FromArgb(220, 38, 38);       // #DC2626
        private static readonly Color ScaleInRangeBg = Color.FromArgb(21, 128, 61);          // #15803D
        private static readonly Color ScaleUnloadBg = Color.FromArgb(217, 119, 6);           // #D97706

        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);             // #64748B
        private static readonly Color TrackBg = Color.FromArgb(226, 232, 240);               // #E2E8F0
        private static readonly Color TrackSafeZone = Color.FromArgb(34, 197, 94);           // #22C55E
        private static readonly Color NeedleYellowFill = Color.FromArgb(250, 204, 21);       // #FACC15
        private static readonly Color NeedleYellowBorder = Color.FromArgb(180, 83, 9);       // #B45309
        private static readonly Color UnloadStripBg = Color.FromArgb(254, 243, 199);         // #FEF3C7
        private static readonly Color UnloadStripFg = Color.FromArgb(180, 83, 9);            // #B45309

        // 7-segment bitmask: bit0=a (top), bit1=b (top-right), bit2=c (bottom-right),
        // bit3=d (bottom), bit4=e (bottom-left), bit5=f (top-left), bit6=g (middle)
        private static readonly int[] DigitSegmentMasks =
        {
            0x3F, // 0: a,b,c,d,e,f
            0x06, // 1: b,c
            0x5B, // 2: a,b,d,e,g
            0x4F, // 3: a,b,c,d,g
            0x66, // 4: b,c,f,g
            0x6D, // 5: a,c,d,f,g
            0x7D, // 6: a,c,d,e,f,g
            0x07, // 7: a,b,c
            0x7F, // 8: a,b,c,d,e,f,g
            0x6F  // 9: a,b,c,d,f,g
        };

        private int _scaleNumber = 1;
        private string _hotkeyLabel = "F1";
        private string _comPortName = "COM1";
        private bool _comConnected;
        private ScaleStatus _status = ScaleStatus.Idle;
        private string _weightText = "0.000";
        private string _unitText = "kg";
        private decimal _currentWeightKg;
        private decimal _minKg;
        private decimal _targetKg;
        private decimal _maxKg;
        private string _minDisplayText = "—";
        private string _targetDisplayText = "—";
        private string _maxDisplayText = "—";
        private double _stabilityProgress;
        private string _statusCaption = string.Empty;
        private string _countdownCaption = string.Empty;
        private bool _useVector7Segment = true;
        private float _needleRatioCurrent = 0.04f;
        private float _needleRatioTarget = 0.04f;
        private bool _hasNeedlePosition;
        private readonly Timer _needleAnimTimer;

        public ScaleGaugeControl()
        {
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.Transparent;
            MinimumSize = new Size(340, 120);
            Size = new Size(760, 200);

            _needleAnimTimer = new Timer { Interval = 16 };
            _needleAnimTimer.Tick += NeedleAnimTimer_Tick;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _needleAnimTimer.Stop();
                _needleAnimTimer.Tick -= NeedleAnimTimer_Tick;
                _needleAnimTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        private void NeedleAnimTimer_Tick(object sender, EventArgs e)
        {
            float diff = _needleRatioTarget - _needleRatioCurrent;
            if (Math.Abs(diff) <= 0.002f)
            {
                _needleRatioCurrent = _needleRatioTarget;
                _needleAnimTimer.Stop();
                Invalidate();
                return;
            }

            float step = diff * 0.24f;
            if (Math.Abs(step) < 0.0012f)
                step = diff > 0f ? 0.0012f : -0.0012f;

            _needleRatioCurrent += step;
            Invalidate();
        }

        private void UpdateNeedleAnimationTarget(bool snapImmediately)
        {
            _needleRatioTarget = ComputeNeedleRatio();
            if (snapImmediately || !_hasNeedlePosition || !IsHandleCreated || !Visible)
            {
                _needleRatioCurrent = _needleRatioTarget;
                _hasNeedlePosition = true;
                _needleAnimTimer.Stop();
                return;
            }

            if (Math.Abs(_needleRatioTarget - _needleRatioCurrent) > 0.002f)
            {
                if (!_needleAnimTimer.Enabled)
                    _needleAnimTimer.Start();
            }
            else
            {
                _needleRatioCurrent = _needleRatioTarget;
                _needleAnimTimer.Stop();
            }
        }

        public int ScaleNumber
        {
            get { return _scaleNumber; }
            set
            {
                int normalized = value <= 1 ? 1 : 2;
                if (_scaleNumber != normalized)
                {
                    _scaleNumber = normalized;
                    Invalidate();
                }
            }
        }

        public string HotkeyLabel
        {
            get { return _hotkeyLabel; }
            set
            {
                string normalized = value ?? string.Empty;
                if (!string.Equals(_hotkeyLabel, normalized, StringComparison.Ordinal))
                {
                    _hotkeyLabel = normalized;
                    Invalidate();
                }
            }
        }

        public string ComPortName
        {
            get { return _comPortName; }
            set
            {
                string normalized = value ?? string.Empty;
                if (!string.Equals(_comPortName, normalized, StringComparison.Ordinal))
                {
                    _comPortName = normalized;
                    Invalidate();
                }
            }
        }

        public bool ComConnected
        {
            get { return _comConnected; }
            set
            {
                if (_comConnected != value)
                {
                    _comConnected = value;
                    Invalidate();
                }
            }
        }

        public ScaleStatus Status
        {
            get { return _status; }
            set
            {
                if (_status != value)
                {
                    _status = value;
                    Invalidate();
                }
            }
        }

        public string WeightText
        {
            get { return _weightText; }
            set
            {
                string normalized = NormalizeWeightText(value);
                if (!string.Equals(_weightText, normalized, StringComparison.Ordinal))
                {
                    _weightText = normalized;
                    Invalidate();
                }
            }
        }

        public string UnitText
        {
            get { return _unitText; }
            set
            {
                string normalized = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
                if (!string.Equals(_unitText, normalized, StringComparison.Ordinal))
                {
                    _unitText = normalized;
                    Invalidate();
                }
            }
        }

        public decimal CurrentWeightKg
        {
            get { return _currentWeightKg; }
            set
            {
                if (_currentWeightKg != value)
                {
                    _currentWeightKg = value;
                    Invalidate();
                }
            }
        }

        public decimal MinKg
        {
            get { return _minKg; }
            set
            {
                if (_minKg != value)
                {
                    _minKg = value;
                    Invalidate();
                }
            }
        }

        public decimal TargetKg
        {
            get { return _targetKg; }
            set
            {
                if (_targetKg != value)
                {
                    _targetKg = value;
                    Invalidate();
                }
            }
        }

        public decimal MaxKg
        {
            get { return _maxKg; }
            set
            {
                if (_maxKg != value)
                {
                    _maxKg = value;
                    Invalidate();
                }
            }
        }

        public string MinDisplayText
        {
            get { return _minDisplayText; }
            set
            {
                string normalized = NormalizeLimitDisplay(value);
                if (!string.Equals(_minDisplayText, normalized, StringComparison.Ordinal))
                {
                    _minDisplayText = normalized;
                    Invalidate();
                }
            }
        }

        public string TargetDisplayText
        {
            get { return _targetDisplayText; }
            set
            {
                string normalized = NormalizeLimitDisplay(value);
                if (!string.Equals(_targetDisplayText, normalized, StringComparison.Ordinal))
                {
                    _targetDisplayText = normalized;
                    Invalidate();
                }
            }
        }

        public string MaxDisplayText
        {
            get { return _maxDisplayText; }
            set
            {
                string normalized = NormalizeLimitDisplay(value);
                if (!string.Equals(_maxDisplayText, normalized, StringComparison.Ordinal))
                {
                    _maxDisplayText = normalized;
                    Invalidate();
                }
            }
        }

        public double StabilityProgress
        {
            get { return _stabilityProgress; }
            set
            {
                double clamped = Clamp01(value);
                if (Math.Abs(_stabilityProgress - clamped) > 0.0001)
                {
                    _stabilityProgress = clamped;
                    Invalidate();
                }
            }
        }

        public string StatusCaption
        {
            get { return _statusCaption; }
            set
            {
                string normalized = value ?? string.Empty;
                if (!string.Equals(_statusCaption, normalized, StringComparison.Ordinal))
                {
                    _statusCaption = normalized;
                    Invalidate();
                }
            }
        }

        public string CountdownCaption
        {
            get { return _countdownCaption; }
            set
            {
                string normalized = value ?? string.Empty;
                if (!string.Equals(_countdownCaption, normalized, StringComparison.Ordinal))
                {
                    _countdownCaption = normalized;
                    Invalidate();
                }
            }
        }

        public bool UseVector7Segment
        {
            get { return _useVector7Segment; }
            set
            {
                if (_useVector7Segment != value)
                {
                    _useVector7Segment = value;
                    Invalidate();
                }
            }
        }

        public void SetScaleState(
            ScaleStatus status,
            string weightText,
            string unitText,
            decimal currentKg,
            decimal minKg,
            decimal targetKg,
            decimal maxKg,
            string minDisplay,
            string targetDisplay,
            string maxDisplay,
            double stabilityProgress,
            string statusCaption,
            string countdownCaption = null)
        {
            string normWeight = NormalizeWeightText(weightText);
            string normUnit = string.IsNullOrWhiteSpace(unitText) ? string.Empty : unitText.Trim();
            string normMinDisp = NormalizeLimitDisplay(minDisplay);
            string normTargetDisp = NormalizeLimitDisplay(targetDisplay);
            string normMaxDisp = NormalizeLimitDisplay(maxDisplay);
            double normProgress = Clamp01(stabilityProgress);
            string normStatusCap = statusCaption ?? string.Empty;
            string normCountCap = countdownCaption ?? string.Empty;

            bool changed =
                _status != status ||
                !string.Equals(_weightText, normWeight, StringComparison.Ordinal) ||
                !string.Equals(_unitText, normUnit, StringComparison.Ordinal) ||
                _currentWeightKg != currentKg ||
                _minKg != minKg ||
                _targetKg != targetKg ||
                _maxKg != maxKg ||
                !string.Equals(_minDisplayText, normMinDisp, StringComparison.Ordinal) ||
                !string.Equals(_targetDisplayText, normTargetDisp, StringComparison.Ordinal) ||
                !string.Equals(_maxDisplayText, normMaxDisp, StringComparison.Ordinal) ||
                Math.Abs(_stabilityProgress - normProgress) > 0.0001 ||
                !string.Equals(_statusCaption, normStatusCap, StringComparison.Ordinal) ||
                !string.Equals(_countdownCaption, normCountCap, StringComparison.Ordinal);

            if (!changed)
            {
                return;
            }

            ScaleStatus prevStatus = _status;
            _status = status;
            _weightText = normWeight;
            _unitText = normUnit;
            _currentWeightKg = currentKg;
            _minKg = minKg;
            _targetKg = targetKg;
            _maxKg = maxKg;
            _minDisplayText = normMinDisp;
            _targetDisplayText = normTargetDisp;
            _maxDisplayText = normMaxDisp;
            _stabilityProgress = normProgress;
            _statusCaption = normStatusCap;
            _countdownCaption = normCountCap;

            if (status == ScaleStatus.Idle && currentKg <= 0m)
            {
                _hasNeedlePosition = false;
                _needleAnimTimer.Stop();
                _needleRatioCurrent = ComputeNeedleRatio();
                _needleRatioTarget = _needleRatioCurrent;
            }
            else
            {
                UpdateNeedleAnimationTarget(snapImmediately: prevStatus == ScaleStatus.Idle);
            }

            Invalidate();
        }

        public static bool IsDigital7FontInstalled()
        {
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    return ifc.Families.Any(f =>
                        string.Equals(f.Name, "Digital-7", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(f.Name, "Digital-7 Mono", StringComparison.OrdinalIgnoreCase));
                }
            }
            catch
            {
                return false;
            }
        }

        public static void DrawSevenSegmentText(Graphics g, string text, RectangleF bounds, Color color, bool rightAlign = true)
        {
            if (g == null || string.IsNullOrEmpty(text) || bounds.Width <= 4f || bounds.Height <= 6f)
            {
                return;
            }

            SmoothingMode prevSmoothing = g.SmoothingMode;
            PixelOffsetMode prevOffset = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            try
            {
                float digitHeight = Math.Max(8f, bounds.Height);
                float digitWidth = digitHeight * 0.56f;
                float spacing = digitHeight * 0.14f;
                float dotAdvance = digitHeight * 0.22f;
                float spaceAdvance = digitHeight * 0.34f;
                float slant = digitHeight * 0.06f;

                float totalWidth = MeasureSevenSegmentWidth(text, digitWidth, spacing, dotAdvance, spaceAdvance, slant);
                if (totalWidth > bounds.Width && totalWidth > 0f)
                {
                    float scale = bounds.Width / totalWidth;
                    digitHeight *= scale;
                    digitWidth *= scale;
                    spacing *= scale;
                    dotAdvance *= scale;
                    spaceAdvance *= scale;
                    slant *= scale;
                    totalWidth = bounds.Width;
                }

                float top = bounds.Y + (bounds.Height - digitHeight) * 0.5f;
                float cursorX = rightAlign
                    ? bounds.Right - totalWidth
                    : bounds.X;

                float thickness = Math.Max(1.8f, digitHeight * 0.125f);
                float gap = Math.Max(0.8f, thickness * 0.16f);

                using (SolidBrush brush = new SolidBrush(color))
                {
                    for (int i = 0; i < text.Length; i++)
                    {
                        char ch = text[i];
                        bool isLast = i == text.Length - 1;

                        if (ch == ' ')
                        {
                            cursorX += spaceAdvance;
                            continue;
                        }

                        if (ch == '.' || ch == ',')
                        {
                            float dotSize = Math.Max(2.2f, thickness * 1.15f);
                            float dotX = cursorX + Math.Max(0f, (dotAdvance - dotSize) * 0.35f);
                            float dotY = top + digitHeight - dotSize;
                            g.FillRectangle(brush, dotX, dotY, dotSize, dotSize);
                            cursorX += dotAdvance + (isLast ? 0f : spacing * 0.45f);
                            continue;
                        }

                        if (ch == '-')
                        {
                            RectangleF cell = new RectangleF(cursorX, top, digitWidth, digitHeight);
                            DrawSegmentPolygon(g, brush, cell, 6, thickness, gap, slant);
                            cursorX += digitWidth + (isLast ? 0f : spacing);
                            continue;
                        }

                        if (ch >= '0' && ch <= '9')
                        {
                            int mask = DigitSegmentMasks[ch - '0'];
                            RectangleF cell = new RectangleF(cursorX, top, digitWidth, digitHeight);
                            for (int seg = 0; seg < 7; seg++)
                            {
                                if ((mask & (1 << seg)) != 0)
                                {
                                    DrawSegmentPolygon(g, brush, cell, seg, thickness, gap, slant);
                                }
                            }
                            cursorX += digitWidth + (isLast ? 0f : spacing);
                            continue;
                        }

                        // Unsupported character: advance cleanly without throwing
                        cursorX += spaceAdvance;
                    }
                }
            }
            finally
            {
                g.SmoothingMode = prevSmoothing;
                g.PixelOffsetMode = prevOffset;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float scale = Math.Max(0.75f, Math.Min(1.38f, Height / 148f));
            int pad = Math.Max(6, (int)Math.Round(7 * scale));
            int radius = Math.Max(6, (int)Math.Round(10 * scale));
            RectangleF outerRect = new RectangleF(1.5f, 1.5f, Math.Max(10f, Width - 3f), Math.Max(10f, Height - 3f));

            Color borderColor = GetBorderColor(_status);
            float borderWidth = _status == ScaleStatus.Idle ? 1.5f : 2.0f;

            using (GraphicsPath cardPath = CreateRoundedRectPath(outerRect, radius))
            using (SolidBrush cardBg = new SolidBrush(CardBgColor))
            using (Pen cardPen = new Pen(borderColor, borderWidth))
            {
                g.FillPath(cardBg, cardPath);
                g.DrawPath(cardPen, cardPath);
            }

            bool showStability = _status == ScaleStatus.InRange && _stabilityProgress > 0.001;
            bool hasBottomRow = ShouldShowBottomStrip();
            float bottomStripH = hasBottomRow ? Math.Max(showStability ? 34f : 28f, (showStability ? 38f : 31f) * Math.Min(scale, 1.18f)) : 0f;
            float bottomGap = hasBottomRow ? Math.Max(4f, 6f * Math.Min(scale, 1.15f)) : 0f;

            RectangleF contentArea = new RectangleF(
                outerRect.X + pad,
                outerRect.Y + pad,
                Math.Max(20f, outerRect.Width - pad * 2f),
                Math.Max(20f, outerRect.Height - pad * 2f - bottomStripH - bottomGap));

            // Column proportions: Navy badge + wider 3 stacked Min/DM/Max pills (for 16-18pt text) + large LCD display
            float colGap = Math.Max(6f, 8f * Math.Min(scale, 1.15f));
            float badgeW = Clamp(contentArea.Width * 0.118f, 74f, 110f);
            float pillsW = Clamp(contentArea.Width * 0.295f, 130f, 290f);
            float minLcdW = 135f * Math.Min(scale, 1.15f);
            if (badgeW + pillsW + minLcdW + colGap * 2f > contentArea.Width)
            {
                float avail = Math.Max(40f, contentArea.Width - minLcdW - colGap * 2f);
                badgeW = avail * 0.34f;
                pillsW = avail * 0.66f;
            }

            RectangleF badgeRect = new RectangleF(contentArea.X, contentArea.Y, badgeW, contentArea.Height);
            RectangleF pillsRect = new RectangleF(badgeRect.Right + colGap, contentArea.Y, pillsW, contentArea.Height);
            RectangleF lcdRect = new RectangleF(pillsRect.Right + colGap, contentArea.Y, Math.Max(30f, contentArea.Right - (pillsRect.Right + colGap)), contentArea.Height);

            DrawNavyBadge(g, badgeRect, scale);
            DrawLimitPills(g, pillsRect, scale);
            DrawLcdBox(g, lcdRect, scale);

            if (hasBottomRow)
            {
                RectangleF bottomRect = new RectangleF(
                    contentArea.X,
                    contentArea.Bottom + bottomGap,
                    contentArea.Width,
                    bottomStripH);
                DrawBottomStrip(g, bottomRect, scale);
            }
        }

        private void DrawNavyBadge(Graphics g, RectangleF rect, float scale)
        {
            float r = Math.Max(5f, 7f * scale);
            using (GraphicsPath path = CreateRoundedRectPath(rect, r))
            using (SolidBrush bg = new SolidBrush(NavyBadgeBg))
            {
                g.FillPath(bg, path);
            }

            string title = string.Format(CultureInfo.InvariantCulture, "CÂN {0}", _scaleNumber);
            string hotkey = string.IsNullOrWhiteSpace(_hotkeyLabel) ? ("F" + _scaleNumber) : _hotkeyLabel;
            string comText = string.IsNullOrWhiteSpace(_comPortName) ? "COM?" : _comPortName;

            using (Font titleFont = CreateSafeFont("Segoe UI", Math.Max(8f, 9.5f * scale), FontStyle.Bold))
            using (Font hotkeyFont = CreateSafeFont("Segoe UI", Math.Max(14f, 19f * scale), FontStyle.Bold))
            using (Font comFont = CreateSafeFont("Segoe UI", Math.Max(7.5f, 8.5f * scale), FontStyle.Bold))
            using (SolidBrush whiteBrush = new SolidBrush(Color.White))
            using (SolidBrush mutedWhite = new SolidBrush(Color.FromArgb(203, 213, 225)))
            using (StringFormat centerFmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                float topH = rect.Height * 0.25f;
                float midH = rect.Height * 0.45f;
                float botH = rect.Height - topH - midH;

                RectangleF topRect = new RectangleF(rect.X + 3f, rect.Y + 2f, rect.Width - 6f, topH);
                RectangleF midRect = new RectangleF(rect.X + 3f, rect.Y + topH, rect.Width - 6f, midH);
                RectangleF botRect = new RectangleF(rect.X + 4f, rect.Bottom - botH - 2f, rect.Width - 8f, botH);

                g.DrawString(title, titleFont, mutedWhite, topRect, centerFmt);
                g.DrawString(hotkey, hotkeyFont, whiteBrush, midRect, centerFmt);

                SizeF comSize = g.MeasureString(comText, comFont);
                float dotSize = Math.Max(6f, 7.5f * scale);
                float totalBotW = dotSize + 4f + comSize.Width;
                float startX = botRect.X + Math.Max(0f, (botRect.Width - totalBotW) * 0.5f);
                float dotY = botRect.Y + (botRect.Height - dotSize) * 0.5f;

                using (SolidBrush dotBrush = new SolidBrush(_comConnected ? ComOkColor : ComErrColor))
                {
                    g.FillEllipse(dotBrush, startX, dotY, dotSize, dotSize);
                }

                RectangleF comLabelRect = new RectangleF(startX + dotSize + 3f, botRect.Y, Math.Max(10f, botRect.Right - (startX + dotSize + 3f)), botRect.Height);
                using (StringFormat leftFmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                {
                    g.DrawString(comText, comFont, whiteBrush, comLabelRect, leftFmt);
                }
            }
        }

        private void DrawLimitPills(Graphics g, RectangleF rect, float scale)
        {
            float gap = Math.Max(3f, 4f * scale);
            float availH = Math.Max(48f, rect.Height - gap * 2f);
            float minH = Math.Max(16f, availH * 0.28f);
            float dmH = Math.Max(22f, availH * 0.44f);
            float maxH = Math.Max(16f, availH - minH - dmH);

            RectangleF minRect = new RectangleF(rect.X, rect.Y, rect.Width, minH);
            RectangleF dmRect = new RectangleF(rect.X, minRect.Bottom + gap, rect.Width, dmH);
            RectangleF maxRect = new RectangleF(rect.X, dmRect.Bottom + gap, rect.Width, maxH);

            // Min & Max: light yellow background; DM: keep green and render noticeably larger
            DrawSinglePill(g, minRect, "Min", _minDisplayText, MinBoxBg, MinBoxBorder, MinBoxFg, scale, isPrimary: false);
            DrawSinglePill(g, dmRect, "ĐM", _targetDisplayText, DmBoxBg, DmBoxBorder, DmBoxFg, scale, isPrimary: true);
            DrawSinglePill(g, maxRect, "Max", _maxDisplayText, MinBoxBg, MinBoxBorder, MinBoxFg, scale, isPrimary: false);
        }

        private static void DrawSinglePill(
            Graphics g,
            RectangleF rect,
            string label,
            string valueText,
            Color bgColor,
            Color borderColor,
            Color fgColor,
            float scale,
            bool isPrimary = false)
        {
            float radius = Math.Max(4f, 5f * scale);
            using (GraphicsPath path = CreateRoundedRectPath(rect, radius))
            using (SolidBrush bg = new SolidBrush(bgColor))
            using (Pen pen = new Pen(borderColor, isPrimary ? 1.8f : 1.2f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            float padX = Math.Max(7f, 10f * Math.Min(scale, 1.1f));
            float labelFontPt = isPrimary
                ? Clamp(rect.Height * 0.34f, 11.0f, 18.0f)
                : Clamp(rect.Height * 0.34f, 9.0f, 14.5f);
            float valFontPt = isPrimary
                ? Clamp(rect.Height * 0.39f, 12.0f, 20.5f)
                : Clamp(rect.Height * 0.37f, 9.5f, 15.5f);

            using (Font labelFont = CreateSafeFont("Segoe UI", labelFontPt, FontStyle.Bold))
            using (Font valFont = CreateSafeFont("Segoe UI", valFontPt, FontStyle.Bold))
            using (SolidBrush fg = new SolidBrush(fgColor))
            using (StringFormat leftFmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            using (StringFormat rightFmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                float labelW = Math.Max(36f, g.MeasureString("Max", labelFont).Width + 4f);
                RectangleF labelRect = new RectangleF(rect.X + padX, rect.Y, labelW, rect.Height);
                RectangleF valRect = new RectangleF(labelRect.Right + 2f, rect.Y, Math.Max(20f, rect.Right - padX - (labelRect.Right + 2f)), rect.Height);

                g.DrawString(label, labelFont, fg, labelRect, leftFmt);
                g.DrawString(string.IsNullOrWhiteSpace(valueText) ? "—" : valueText, valFont, fg, valRect, rightFmt);
            }
        }

        private void DrawLcdBox(Graphics g, RectangleF rect, float scale)
        {
            Color lcdBg = GetLcdBackgroundColor(_status);
            Color digitColor = _status == ScaleStatus.Idle
                ? Color.FromArgb(226, 232, 240)
                : Color.White;
            Color unitColor = _status == ScaleStatus.Idle
                ? Color.FromArgb(148, 163, 184)
                : Color.FromArgb(241, 245, 249);

            float radius = Math.Max(6f, 8f * scale);
            using (GraphicsPath path = CreateRoundedRectPath(rect, radius))
            using (SolidBrush bg = new SolidBrush(lcdBg))
            {
                g.FillPath(bg, path);
            }

            float innerPadX = Math.Max(10f, 14f * scale);
            float innerPadY = Math.Max(8f, 11f * scale);
            float unitW = string.IsNullOrEmpty(_unitText) ? 0f : Math.Max(26f, 36f * scale);
            float unitGap = string.IsNullOrEmpty(_unitText) ? 0f : Math.Max(6f, 8f * scale);

            RectangleF digitBounds = new RectangleF(
                rect.X + innerPadX,
                rect.Y + innerPadY,
                Math.Max(24f, rect.Width - innerPadX * 2f - unitW - unitGap),
                Math.Max(20f, rect.Height - innerPadY * 2f));

            if (!_useVector7Segment && IsDigital7FontInstalled())
            {
                string fontFamilyName = FindDigital7FamilyName();
                float ptSize = Math.Max(22f, digitBounds.Height * 0.78f);
                using (Font f = CreateSafeFont(fontFamilyName, ptSize, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(digitColor))
                using (StringFormat fmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(_weightText, f, b, digitBounds, fmt);
                }
            }
            else
            {
                DrawSevenSegmentText(g, _weightText, digitBounds, digitColor, rightAlign: true);
            }

            if (!string.IsNullOrEmpty(_unitText))
            {
                RectangleF unitRect = new RectangleF(
                    digitBounds.Right + unitGap,
                    rect.Y + innerPadY,
                    unitW,
                    Math.Max(16f, rect.Height - innerPadY * 2f));
                using (Font unitFont = CreateSafeFont("Segoe UI", Math.Max(12f, 16f * scale), FontStyle.Bold))
                using (SolidBrush unitBrush = new SolidBrush(unitColor))
                using (StringFormat unitFmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Far })
                {
                    g.DrawString(_unitText, unitFont, unitBrush, unitRect, unitFmt);
                }
            }
        }

        private void DrawBottomStrip(Graphics g, RectangleF rect, float scale)
        {
            if (_status == ScaleStatus.WaitingUnload)
            {
                float r = Math.Max(4f, 5f * scale);
                using (GraphicsPath path = CreateRoundedRectPath(rect, r))
                using (SolidBrush bg = new SolidBrush(UnloadStripBg))
                using (Pen pen = new Pen(UnloadBorderColor, 1f))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(pen, path);
                }

                string msg = string.IsNullOrWhiteSpace(_statusCaption)
                    ? "CHỜ NHẤC THÙNG VỀ 0 KG"
                    : _statusCaption;

                using (Font f = CreateSafeFont("Segoe UI", Math.Max(8f, 9f * scale), FontStyle.Bold))
                using (SolidBrush fg = new SolidBrush(UnloadStripFg))
                using (StringFormat fmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                {
                    RectangleF textRect = new RectangleF(rect.X + 8f, rect.Y, Math.Max(20f, rect.Width - 16f), rect.Height);
                    g.DrawString(msg, f, fg, textRect, fmt);
                }
                return;
            }

            // Gauge bar in top half of bottom strip, captions/stability bar in bottom half
            float trackH = Math.Max(7f, 8.5f * Math.Min(scale, 1.15f));
            float trackY = rect.Y + 6f;
            RectangleF trackRect = new RectangleF(rect.X + 4f, trackY, Math.Max(20f, rect.Width - 8f), trackH);
            DrawMinTargetMaxBar(g, trackRect, scale);

            RectangleF captionArea = new RectangleF(rect.X, trackRect.Bottom + 5f, rect.Width, Math.Max(12f, rect.Bottom - (trackRect.Bottom + 5f)));
            DrawStatusAndStabilityBar(g, captionArea, scale);
        }

        private void DrawMinTargetMaxBar(Graphics g, RectangleF trackRect, float scale)
        {
            float radius = trackRect.Height * 0.5f;
            using (GraphicsPath trackPath = CreateRoundedRectPath(trackRect, radius))
            using (SolidBrush trackBrush = new SolidBrush(TrackBg))
            {
                g.FillPath(trackBrush, trackPath);
            }

            bool hasActiveLimits = _maxKg > _minKg && _maxKg > 0m;
            if (hasActiveLimits)
            {
                float safeLeft = trackRect.X + trackRect.Width * 0.30f;
                float safeWidth = trackRect.Width * 0.40f;
                RectangleF safeRect = new RectangleF(safeLeft, trackRect.Y, safeWidth, trackRect.Height);

                using (SolidBrush safeBrush = new SolidBrush(TrackSafeZone))
                {
                    g.FillRectangle(safeBrush, safeRect);
                }

                // Tick marks at Min (30%), Target (50%), Max (70%)
                using (Pen tickPen = new Pen(Color.FromArgb(71, 85, 105), 1.4f))
                {
                    float xMin = trackRect.X + trackRect.Width * 0.30f;
                    float xTarget = trackRect.X + trackRect.Width * 0.50f;
                    float xMax = trackRect.X + trackRect.Width * 0.70f;
                    float tickTop = trackRect.Y - 2f;
                    float tickBot = trackRect.Bottom + 2f;
                    g.DrawLine(tickPen, xMin, tickTop, xMin, tickBot);
                    g.DrawLine(tickPen, xTarget, tickTop, xTarget, tickBot);
                    g.DrawLine(tickPen, xMax, tickTop, xMax, tickBot);
                }
            }

            // Larger, high-contrast smooth yellow indicator dot
            if (_status != ScaleStatus.Idle || _currentWeightKg > 0m)
            {
                float ratio = _hasNeedlePosition ? _needleRatioCurrent : ComputeNeedleRatio();
                float cx = trackRect.X + trackRect.Width * ratio;
                float cy = trackRect.Y + trackRect.Height * 0.5f;
                float dotRadius = Math.Max(7.5f, 8.5f * Math.Min(scale, 1.2f));

                using (SolidBrush haloBrush = new SolidBrush(Color.White))
                using (SolidBrush fillBrush = new SolidBrush(NeedleYellowFill))
                using (Pen borderPen = new Pen(NeedleYellowBorder, 2.0f))
                {
                    float haloR = dotRadius + 1.8f;
                    g.FillEllipse(haloBrush, cx - haloR, cy - haloR, haloR * 2f, haloR * 2f);
                    g.FillEllipse(fillBrush, cx - dotRadius, cy - dotRadius, dotRadius * 2f, dotRadius * 2f);
                    g.DrawEllipse(borderPen, cx - dotRadius, cy - dotRadius, dotRadius * 2f, dotRadius * 2f);
                }
            }
        }

        private void DrawStatusAndStabilityBar(Graphics g, RectangleF area, float scale)
        {
            bool showStability = _status == ScaleStatus.InRange && _stabilityProgress > 0.001;
            float progH = showStability ? Math.Max(4f, 4.5f * scale) : 0f;

            RectangleF textRect = showStability
                ? new RectangleF(area.X, area.Y, area.Width, Math.Max(14f, area.Height - progH - 3f))
                : area;

            Color captionColor = _status == ScaleStatus.OutOfRange
                ? OutOfRangeBorderColor
                : _status == ScaleStatus.InRange
                    ? ScaleInRangeBg
                    : _status == ScaleStatus.WaitingUnload
                        ? UnloadStripFg
                        : TextMuted;

            string leftText = string.IsNullOrWhiteSpace(_statusCaption)
                ? (_status == ScaleStatus.Idle ? "CHỜ QUÉT ĐƠN CHẤT" : string.Empty)
                : _statusCaption;

            using (Font f = CreateSafeFont("Segoe UI", Math.Max(7.5f, 8.5f * scale), FontStyle.Bold))
            using (SolidBrush leftBrush = new SolidBrush(captionColor))
            using (SolidBrush rightBrush = new SolidBrush(TextMuted))
            using (StringFormat leftFmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            using (StringFormat rightFmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                bool hasCountdown = !string.IsNullOrWhiteSpace(_countdownCaption);
                float rightW = hasCountdown ? Math.Min(area.Width * 0.38f, 130f * scale) : 0f;
                RectangleF leftRect = new RectangleF(textRect.X, textRect.Y, Math.Max(20f, textRect.Width - rightW), textRect.Height);

                if (!string.IsNullOrEmpty(leftText))
                {
                    g.DrawString(leftText, f, leftBrush, leftRect, leftFmt);
                }

                if (hasCountdown)
                {
                    RectangleF rightRect = new RectangleF(leftRect.Right, textRect.Y, rightW, textRect.Height);
                    g.DrawString(_countdownCaption, f, rightBrush, rightRect, rightFmt);
                }
            }

            if (showStability)
            {
                RectangleF stabTrack = new RectangleF(area.X, area.Bottom - progH, area.Width, progH);
                float r = progH * 0.5f;
                using (GraphicsPath trackPath = CreateRoundedRectPath(stabTrack, r))
                using (SolidBrush bg = new SolidBrush(TrackBg))
                {
                    g.FillPath(bg, trackPath);
                }

                float fillW = Math.Max(progH, (float)(stabTrack.Width * _stabilityProgress));
                RectangleF fillRect = new RectangleF(stabTrack.X, stabTrack.Y, Math.Min(stabTrack.Width, fillW), stabTrack.Height);
                using (GraphicsPath fillPath = CreateRoundedRectPath(fillRect, r))
                using (SolidBrush fillBrush = new SolidBrush(InRangeBorderColor))
                {
                    g.FillPath(fillBrush, fillPath);
                }
            }
        }

        private bool ShouldShowBottomStrip()
        {
            return _status != ScaleStatus.Idle ||
                   _stabilityProgress > 0.001 ||
                   !string.IsNullOrWhiteSpace(_statusCaption) ||
                   !string.IsNullOrWhiteSpace(_countdownCaption) ||
                   _maxKg > 0m;
        }

        private float ComputeNeedleRatio()
        {
            if (_maxKg <= _minKg || _maxKg <= 0m)
            {
                return _currentWeightKg <= 0m ? 0.03f : 0.50f;
            }

            double cur = Math.Max(0.0, (double)_currentWeightKg);
            double min = (double)_minKg;
            double max = (double)_maxKg;
            double target = (_targetKg >= _minKg && _targetKg <= _maxKg)
                ? (double)_targetKg
                : (min + max) * 0.5;

            // Map full [0 .. min] range linearly onto [3% .. 30%] so the dot moves realtime from the very first drop
            if (cur < min)
            {
                if (min <= 0.0)
                    return 0.03f;
                double t = cur / min;
                return Clamp((float)(0.03 + Clamp01(t) * 0.27), 0.03f, 0.30f);
            }

            if (cur <= max)
            {
                if (target > min && target < max)
                {
                    if (cur <= target)
                    {
                        double t = (cur - min) / (target - min);
                        return Clamp((float)(0.30 + Clamp01(t) * 0.20), 0.30f, 0.50f);
                    }
                    else
                    {
                        double t = (cur - target) / (max - target);
                        return Clamp((float)(0.50 + Clamp01(t) * 0.20), 0.50f, 0.70f);
                    }
                }

                double tLinear = (cur - min) / (max - min);
                return Clamp((float)(0.30 + Clamp01(tLinear) * 0.40), 0.30f, 0.70f);
            }

            // Smooth overshoot range above max: at least 25% of max or 2x tolerance window
            double span = Math.Max(0.001, Math.Max((max - min) * 2.0, max * 0.25));
            double tHigh = (cur - max) / span;
            return Clamp((float)(0.70 + Clamp01(tHigh) * 0.27), 0.70f, 0.97f);
        }

        private static string FindDigital7FamilyName()
        {
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    var mono = ifc.Families.FirstOrDefault(f => string.Equals(f.Name, "Digital-7 Mono", StringComparison.OrdinalIgnoreCase));
                    if (mono != null)
                    {
                        return mono.Name;
                    }
                    var std = ifc.Families.FirstOrDefault(f => string.Equals(f.Name, "Digital-7", StringComparison.OrdinalIgnoreCase));
                    if (std != null)
                    {
                        return std.Name;
                    }
                }
            }
            catch
            {
            }
            return "Segoe UI";
        }

        private static float MeasureSevenSegmentWidth(
            string text,
            float digitWidth,
            float spacing,
            float dotAdvance,
            float spaceAdvance,
            float slant)
        {
            float width = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                bool isLast = i == text.Length - 1;
                if (ch == ' ')
                {
                    width += spaceAdvance;
                }
                else if (ch == '.' || ch == ',')
                {
                    width += dotAdvance + (isLast ? 0f : spacing * 0.45f);
                }
                else if (ch == '-' || (ch >= '0' && ch <= '9'))
                {
                    width += digitWidth + (isLast ? 0f : spacing);
                }
                else
                {
                    width += spaceAdvance;
                }
            }
            return width + slant;
        }

        private static void DrawSegmentPolygon(
            Graphics g,
            Brush brush,
            RectangleF cell,
            int segmentIndex,
            float t,
            float gap,
            float slant)
        {
            float x = cell.X;
            float y = cell.Y;
            float w = cell.Width;
            float h = cell.Height;
            float halfH = h * 0.5f;
            float ht = t * 0.5f;

            // Slant helper: top shifts +slant, middle shifts +0.5*slant, bottom shifts 0
            Func<float, float> sx = py => x + slant * (1f - (py - y) / Math.Max(1f, h));

            PointF[] pts;
            switch (segmentIndex)
            {
                case 0: // a (top horizontal)
                {
                    float yTop = y;
                    float yBot = y + t;
                    float yMid = y + ht;
                    float left = sx(yMid) + gap + ht;
                    float right = sx(yMid) + w - gap - ht;
                    if (right <= left) return;
                    pts = new[]
                    {
                        new PointF(left, yMid),
                        new PointF(left + ht, yTop),
                        new PointF(right - ht, yTop),
                        new PointF(right, yMid),
                        new PointF(right - ht, yBot),
                        new PointF(left + ht, yBot)
                    };
                    break;
                }
                case 1: // b (top-right vertical)
                {
                    float y0 = y + gap + ht;
                    float y1 = y + halfH - gap - ht * 0.5f;
                    if (y1 <= y0) return;
                    float x0 = sx(y0) + w - t;
                    float x1 = sx(y1) + w - t;
                    pts = new[]
                    {
                        new PointF(x0 + ht, y0),
                        new PointF(x0 + t, y0 + ht),
                        new PointF(x1 + t, y1 - ht * 0.5f),
                        new PointF(x1 + ht, y1),
                        new PointF(x1, y1 - ht * 0.5f),
                        new PointF(x0, y0 + ht)
                    };
                    break;
                }
                case 2: // c (bottom-right vertical)
                {
                    float y0 = y + halfH + gap + ht * 0.5f;
                    float y1 = y + h - gap - ht;
                    if (y1 <= y0) return;
                    float x0 = sx(y0) + w - t;
                    float x1 = sx(y1) + w - t;
                    pts = new[]
                    {
                        new PointF(x0 + ht, y0),
                        new PointF(x0 + t, y0 + ht * 0.5f),
                        new PointF(x1 + t, y1 - ht),
                        new PointF(x1 + ht, y1),
                        new PointF(x1, y1 - ht),
                        new PointF(x0, y0 + ht * 0.5f)
                    };
                    break;
                }
                case 3: // d (bottom horizontal)
                {
                    float yTop = y + h - t;
                    float yBot = y + h;
                    float yMid = y + h - ht;
                    float left = sx(yMid) + gap + ht;
                    float right = sx(yMid) + w - gap - ht;
                    if (right <= left) return;
                    pts = new[]
                    {
                        new PointF(left, yMid),
                        new PointF(left + ht, yTop),
                        new PointF(right - ht, yTop),
                        new PointF(right, yMid),
                        new PointF(right - ht, yBot),
                        new PointF(left + ht, yBot)
                    };
                    break;
                }
                case 4: // e (bottom-left vertical)
                {
                    float y0 = y + halfH + gap + ht * 0.5f;
                    float y1 = y + h - gap - ht;
                    if (y1 <= y0) return;
                    float x0 = sx(y0);
                    float x1 = sx(y1);
                    pts = new[]
                    {
                        new PointF(x0 + ht, y0),
                        new PointF(x0 + t, y0 + ht * 0.5f),
                        new PointF(x1 + t, y1 - ht),
                        new PointF(x1 + ht, y1),
                        new PointF(x1, y1 - ht),
                        new PointF(x0, y0 + ht * 0.5f)
                    };
                    break;
                }
                case 5: // f (top-left vertical)
                {
                    float y0 = y + gap + ht;
                    float y1 = y + halfH - gap - ht * 0.5f;
                    if (y1 <= y0) return;
                    float x0 = sx(y0);
                    float x1 = sx(y1);
                    pts = new[]
                    {
                        new PointF(x0 + ht, y0),
                        new PointF(x0 + t, y0 + ht),
                        new PointF(x1 + t, y1 - ht * 0.5f),
                        new PointF(x1 + ht, y1),
                        new PointF(x1, y1 - ht * 0.5f),
                        new PointF(x0, y0 + ht)
                    };
                    break;
                }
                case 6: // g (middle horizontal)
                {
                    float yMid = y + halfH;
                    float yTop = yMid - ht;
                    float yBot = yMid + ht;
                    float left = sx(yMid) + gap + ht;
                    float right = sx(yMid) + w - gap - ht;
                    if (right <= left) return;
                    pts = new[]
                    {
                        new PointF(left, yMid),
                        new PointF(left + ht, yTop),
                        new PointF(right - ht, yTop),
                        new PointF(right, yMid),
                        new PointF(right - ht, yBot),
                        new PointF(left + ht, yBot)
                    };
                    break;
                }
                default:
                    return;
            }

            g.FillPolygon(brush, pts);
        }

        private static Color GetBorderColor(ScaleStatus status)
        {
            switch (status)
            {
                case ScaleStatus.OutOfRange:
                    return OutOfRangeBorderColor;
                case ScaleStatus.InRange:
                    return InRangeBorderColor;
                case ScaleStatus.WaitingUnload:
                    return UnloadBorderColor;
                default:
                    return IdleBorderColor;
            }
        }

        private static Color GetLcdBackgroundColor(ScaleStatus status)
        {
            switch (status)
            {
                case ScaleStatus.OutOfRange:
                    return ScaleOutOfRangeBg;
                case ScaleStatus.InRange:
                    return ScaleInRangeBg;
                case ScaleStatus.WaitingUnload:
                    return ScaleUnloadBg;
                default:
                    return ScaleIdleBg;
            }
        }

        private static Color GetNeedleColor(ScaleStatus status)
        {
            return status == ScaleStatus.Idle ? TextMuted : NeedleYellowFill;
        }

        private static GraphicsPath CreateRoundedRectPath(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float r = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) * 0.5f);
            if (r <= 0.5f)
            {
                path.AddRectangle(bounds);
                return path;
            }

            float d = r * 2f;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Font CreateSafeFont(string family, float size, FontStyle style)
        {
            try
            {
                return new Font(family, size, style);
            }
            catch
            {
                return new Font(SystemFonts.DefaultFont.FontFamily, size, style);
            }
        }

        private static string NormalizeWeightText(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "0.000";
            }
            return value.Trim();
        }

        private static string NormalizeLimitDisplay(string value)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                string.Equals(value.Trim(), "Nothing", StringComparison.OrdinalIgnoreCase))
            {
                return "—";
            }
            return value.Trim();
        }

        private static double Clamp01(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return 0.0;
            }
            if (value < 0.0) return 0.0;
            if (value > 1.0) return 1.0;
            return value;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
