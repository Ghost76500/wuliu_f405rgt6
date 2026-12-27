using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;

namespace WuliuMonitor
{
    public static class Theme
    {
        public static bool IsDark { get; private set; }
        public static Color Bg { get; private set; }
        public static Color TopBar { get; private set; }
        public static Color Panel { get; private set; }
        public static Color PanelAlt { get; private set; }
        public static Color Tile { get; private set; }
        public static Color Border { get; private set; }
        public static Color Grid { get; private set; }
        public static Color Text { get; private set; }
        public static Color Muted { get; private set; }
        public static Color Faint { get; private set; }
        public static Color Cyan { get; private set; }
        public static Color Green { get; private set; }
        public static Color Amber { get; private set; }
        public static Color Orange { get; private set; }
        public static Color Red { get; private set; }
        public static Color Violet { get; private set; }
        public static Color Blue { get; private set; }
        public static Color Road { get; private set; }
        public static Color RoadEdge { get; private set; }
        public static Color PaleArea { get; private set; }
        public static Color StartZone { get; private set; }
        public static Color FunctionalZone { get; private set; }
        public static Color TopBarTop { get; private set; }
        public static Color TopBarBottom { get; private set; }
        public static Color PanelTop { get; private set; }
        public static Color PanelBottom { get; private set; }
        public static Color TileBorder { get; private set; }
        public static Color ChartGrid { get; private set; }
        public static Color ChartZero { get; private set; }
        public static Color LogSeparator { get; private set; }
        public static Color BadgeBg { get; private set; }
        public static Color BadgeBorder { get; private set; }
        public static Color BadgeHoverBg { get; private set; }
        public static Color MapFieldBg { get; private set; }
        public static Color MapOuterBorder { get; private set; }
        public static Color MapDisc { get; private set; }
        public static Color MapInnerRing { get; private set; }
        public static Color MapMarkerHole { get; private set; }
        public static Color MapLabelBg { get; private set; }
        public static Color MapBlockedLabelBg { get; private set; }
        public static Color MapGridText { get; private set; }
        public static Color VehicleOutline { get; private set; }
        public static Color WarningBg { get; private set; }
        public static Color AccentHover { get; private set; }
        public static Color AccentInk { get; private set; }
        public static Color AccentBorder { get; private set; }
        public static Color DangerHover { get; private set; }
        public static Color DangerInk { get; private set; }
        public static Color DangerBorder { get; private set; }
        public static Color ActiveBg { get; private set; }
        public static Color ActiveHoverBg { get; private set; }
        public static Color ActiveBorder { get; private set; }
        public static Color GhostBg { get; private set; }
        public static Color GhostHoverBg { get; private set; }
        public static Color SecondaryHoverBg { get; private set; }
        public static Color SecondaryHoverBorder { get; private set; }
        public static Color LogoInk { get; private set; }
        public static Color GripLineHover { get; private set; }
        public static Color GripLineActive { get; private set; }
        public static Color GripLineIdle { get; private set; }
        public static Color GripFill { get; private set; }
        public static Color GripFillHover { get; private set; }
        public static Color GripFillIdle { get; private set; }
        public static Color GripDot { get; private set; }
        public static Color ToggleTrack { get; private set; }
        public static Color ToggleKnob { get; private set; }
        public static Color ToggleIconOn { get; private set; }
        public static Color ToggleIconOff { get; private set; }

        static Theme()
        {
            SetDark(true);
        }

        public static void SetDark(bool dark)
        {
            IsDark = dark;
            if (dark)
            {
                Bg = Color.FromArgb(6, 15, 27);
                TopBar = Color.FromArgb(8, 19, 34);
                Panel = Color.FromArgb(11, 25, 43);
                PanelAlt = Color.FromArgb(13, 31, 52);
                Tile = Color.FromArgb(8, 21, 37);
                Border = Color.FromArgb(26, 54, 82);
                Grid = Color.FromArgb(35, 66, 94);
                Text = Color.FromArgb(230, 242, 252);
                Muted = Color.FromArgb(125, 153, 178);
                Faint = Color.FromArgb(74, 103, 130);
                Cyan = Color.FromArgb(49, 211, 235);
                Green = Color.FromArgb(63, 224, 159);
                Amber = Color.FromArgb(255, 184, 77);
                Orange = Color.FromArgb(255, 132, 82);
                Red = Color.FromArgb(255, 101, 119);
                Violet = Color.FromArgb(167, 139, 250);
                Blue = Color.FromArgb(66, 153, 255);
                Road = Color.FromArgb(35, 55, 79);
                RoadEdge = Color.FromArgb(43, 67, 94);
                PaleArea = Color.FromArgb(116, 106, 74);
                StartZone = Color.FromArgb(29, 91, 190);
                FunctionalZone = Color.FromArgb(14, 31, 50);
                TopBarTop = Color.FromArgb(8, 20, 36);
                TopBarBottom = Color.FromArgb(6, 15, 27);
                PanelTop = Color.FromArgb(12, 27, 46);
                PanelBottom = Color.FromArgb(9, 22, 39);
                TileBorder = Color.FromArgb(21, 49, 75);
                ChartGrid = Color.FromArgb(25, 66, 101);
                ChartZero = Color.FromArgb(90, 117, 143, 168);
                LogSeparator = Color.FromArgb(16, 43, 69);
                BadgeBg = Color.FromArgb(18, 41, 62);
                BadgeBorder = Color.FromArgb(31, 77, 95);
                BadgeHoverBg = Color.FromArgb(31, 65, 76);
                MapFieldBg = Color.FromArgb(10, 23, 40);
                MapOuterBorder = Color.FromArgb(45, 84, 117);
                MapDisc = Color.FromArgb(8, 21, 37);
                MapInnerRing = Color.FromArgb(28, 61, 88);
                MapMarkerHole = Color.FromArgb(225, 8, 22, 37);
                MapLabelBg = Color.FromArgb(145, 7, 20, 35);
                MapBlockedLabelBg = Color.FromArgb(190, 7, 20, 35);
                MapGridText = Color.FromArgb(170, 207, 231, 246);
                VehicleOutline = Color.FromArgb(210, 226, 250);
                WarningBg = Color.FromArgb(42, 47, 29, 22);
                AccentHover = Color.FromArgb(90, 229, 246);
                AccentInk = Color.FromArgb(3, 20, 30);
                AccentBorder = Color.FromArgb(110, 235, 250);
                DangerHover = Color.FromArgb(255, 125, 139);
                DangerInk = Color.FromArgb(33, 7, 12);
                DangerBorder = Color.FromArgb(255, 150, 160);
                ActiveBg = Color.FromArgb(49, 39, 27);
                ActiveHoverBg = Color.FromArgb(66, 48, 28);
                ActiveBorder = Color.FromArgb(120, 91, 48);
                GhostBg = Color.FromArgb(8, 20, 35);
                GhostHoverBg = Color.FromArgb(19, 43, 67);
                SecondaryHoverBg = Color.FromArgb(22, 50, 77);
                SecondaryHoverBorder = Color.FromArgb(48, 91, 128);
                LogoInk = Color.FromArgb(5, 22, 35);
                GripLineHover = Color.FromArgb(67, 150, 172);
                GripLineActive = Color.FromArgb(27, 62, 88);
                GripLineIdle = Color.FromArgb(18, 40, 61);
                GripFill = Color.FromArgb(60, 104, 128);
                GripFillHover = Theme.Cyan;
                GripFillIdle = Color.FromArgb(28, 55, 78);
                GripDot = Color.FromArgb(180, 214, 232);
                ToggleTrack = Color.FromArgb(21, 47, 72);
                ToggleKnob = Color.FromArgb(49, 211, 235);
                ToggleIconOn = Color.FromArgb(4, 23, 35);
                ToggleIconOff = Color.FromArgb(112, 143, 169);
            }
            else
            {
                Bg = Color.FromArgb(237, 242, 247);
                TopBar = Color.FromArgb(255, 255, 255);
                Panel = Color.FromArgb(255, 255, 255);
                PanelAlt = Color.FromArgb(241, 246, 250);
                Tile = Color.FromArgb(247, 250, 253);
                Border = Color.FromArgb(202, 214, 226);
                Grid = Color.FromArgb(211, 222, 232);
                Text = Color.FromArgb(20, 37, 58);
                Muted = Color.FromArgb(77, 99, 122);
                Faint = Color.FromArgb(119, 137, 156);
                Cyan = Color.FromArgb(0, 126, 147);
                Green = Color.FromArgb(7, 137, 96);
                Amber = Color.FromArgb(182, 106, 0);
                Orange = Color.FromArgb(207, 83, 32);
                Red = Color.FromArgb(207, 55, 76);
                Violet = Color.FromArgb(102, 75, 198);
                Blue = Color.FromArgb(35, 105, 210);
                Road = Color.FromArgb(215, 224, 234);
                RoadEdge = Color.FromArgb(164, 181, 198);
                PaleArea = Color.FromArgb(244, 222, 163);
                StartZone = Color.FromArgb(47, 119, 208);
                FunctionalZone = Color.FromArgb(250, 251, 253);
                TopBarTop = Color.FromArgb(255, 255, 255);
                TopBarBottom = Color.FromArgb(248, 250, 252);
                PanelTop = Color.FromArgb(255, 255, 255);
                PanelBottom = Color.FromArgb(247, 250, 253);
                TileBorder = Color.FromArgb(211, 221, 231);
                ChartGrid = Color.FromArgb(220, 228, 236);
                ChartZero = Color.FromArgb(118, 137, 155);
                LogSeparator = Color.FromArgb(228, 235, 242);
                BadgeBg = Color.FromArgb(229, 243, 247);
                BadgeBorder = Color.FromArgb(113, 184, 197);
                BadgeHoverBg = Color.FromArgb(210, 236, 240);
                MapFieldBg = Color.FromArgb(249, 251, 253);
                MapOuterBorder = Color.FromArgb(148, 168, 186);
                MapDisc = Color.FromArgb(247, 250, 253);
                MapInnerRing = Color.FromArgb(207, 220, 231);
                MapMarkerHole = Color.FromArgb(230, 247, 250, 253);
                MapLabelBg = Color.FromArgb(205, 248, 251, 254);
                MapBlockedLabelBg = Color.FromArgb(205, 255, 230, 234);
                MapGridText = Color.FromArgb(195, 25, 54, 82);
                VehicleOutline = Color.FromArgb(255, 255, 255);
                WarningBg = Color.FromArgb(48, 255, 232, 178);
                AccentHover = Color.FromArgb(0, 148, 170);
                AccentInk = Color.FromArgb(255, 255, 255);
                AccentBorder = Color.FromArgb(0, 151, 173);
                DangerHover = Color.FromArgb(222, 67, 87);
                DangerInk = Color.FromArgb(255, 255, 255);
                DangerBorder = Color.FromArgb(220, 70, 90);
                ActiveBg = Color.FromArgb(255, 240, 211);
                ActiveHoverBg = Color.FromArgb(255, 232, 190);
                ActiveBorder = Color.FromArgb(220, 163, 69);
                GhostBg = Color.FromArgb(255, 255, 255);
                GhostHoverBg = Color.FromArgb(230, 239, 247);
                SecondaryHoverBg = Color.FromArgb(228, 238, 247);
                SecondaryHoverBorder = Color.FromArgb(143, 172, 197);
                LogoInk = Color.FromArgb(4, 28, 42);
                GripLineHover = Color.FromArgb(0, 132, 153);
                GripLineActive = Color.FromArgb(155, 183, 202);
                GripLineIdle = Color.FromArgb(213, 223, 232);
                GripFill = Color.FromArgb(125, 163, 184);
                GripFillHover = Theme.Cyan;
                GripFillIdle = Color.FromArgb(193, 208, 220);
                GripDot = Color.FromArgb(255, 255, 255);
                ToggleTrack = Color.FromArgb(203, 218, 232);
                ToggleKnob = Color.FromArgb(0, 132, 153);
                ToggleIconOn = Color.FromArgb(255, 255, 255);
                ToggleIconOff = Color.FromArgb(92, 113, 134);
            }
        }

        public static readonly Font Base = new Font("Microsoft YaHei UI", 9.3F, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Small = new Font("Microsoft YaHei UI", 8.3F, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Tiny = new Font("Microsoft YaHei UI", 7.5F, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Bold = new Font("Microsoft YaHei UI", 9.3F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Header = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Title = new Font("Microsoft YaHei UI", 15.5F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Metric = new Font("Segoe UI", 19.5F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font MetricLarge = new Font("Segoe UI", 28F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Number = new Font("Consolas", 10F, FontStyle.Regular, GraphicsUnit.Point);
    }

    public static class UiPaint
    {
        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            float diameter = radius * 2.0F;
            if (diameter > rect.Width) diameter = rect.Width;
            if (diameter > rect.Height) diameter = rect.Height;
            GraphicsPath path = new GraphicsPath();
            if (diameter <= 1.0F)
            {
                path.AddRectangle(rect);
                path.CloseFigure();
                return path;
            }
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRoundRect(Graphics g, Color color, RectangleF rect, float radius)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawRoundRect(Graphics g, Color color, RectangleF rect, float radius, float width)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                pen.Alignment = PenAlignment.Inset;
                g.DrawPath(pen, path);
            }
        }

        public static void Configure(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static string Ellipsis(Graphics g, string text, Font font, int maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (g.MeasureString(text, font).Width <= maxWidth) return text;
            string result = text;
            while (result.Length > 1 && g.MeasureString(result + "…", font).Width > maxWidth)
            {
                result = result.Substring(0, result.Length - 1);
            }
            return result + "…";
        }
    }

    public enum ButtonKind
    {
        Accent,
        Secondary,
        Ghost,
        Danger,
        Active
    }

    public sealed class PillButton : Button
    {
        private bool hovered;
        private bool pressed;
        private ButtonKind kind;
        private int radius = 10;

        public ButtonKind Kind
        {
            get { return kind; }
            set { kind = value; Invalidate(); }
        }

        public int Radius
        {
            get { return radius; }
            set { radius = value; Invalidate(); }
        }

        public PillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = Theme.Bold;
            Cursor = Cursors.Hand;
            TabStop = false;
            UseVisualStyleBackColor = false;
            BackColor = Theme.Bg;
            MouseEnter += delegate { hovered = true; Invalidate(); };
            MouseLeave += delegate { hovered = false; pressed = false; Invalidate(); };
            MouseDown += delegate { pressed = true; Invalidate(); };
            MouseUp += delegate { pressed = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            UiPaint.Configure(g);
            Color fill;
            Color fore;
            Color border;
            switch (kind)
            {
                case ButtonKind.Accent:
                    fill = hovered ? Theme.AccentHover : Theme.Cyan;
                    fore = Theme.AccentInk;
                    border = Theme.AccentBorder;
                    break;
                case ButtonKind.Danger:
                    fill = hovered ? Theme.DangerHover : Theme.Red;
                    fore = Theme.DangerInk;
                    border = Theme.DangerBorder;
                    break;
                case ButtonKind.Active:
                    fill = hovered ? Theme.ActiveHoverBg : Theme.ActiveBg;
                    fore = Theme.Amber;
                    border = Theme.ActiveBorder;
                    break;
                case ButtonKind.Ghost:
                    fill = hovered ? Theme.GhostHoverBg : Theme.GhostBg;
                    fore = Theme.Text;
                    border = Theme.Border;
                    break;
                default:
                    fill = hovered ? Theme.SecondaryHoverBg : Theme.PanelAlt;
                    fore = Theme.Text;
                    border = hovered ? Theme.SecondaryHoverBorder : Theme.Border;
                    break;
            }
            if (pressed) fill = ControlPaint.Dark(fill, 0.08F);
            RectangleF rect = new RectangleF(1, 1, Width - 2, Height - 2);
            if (fill != Color.Transparent) UiPaint.FillRoundRect(g, fill, rect, radius);
            UiPaint.DrawRoundRect(g, border, rect, radius, 1.0F);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public sealed class ThemeToggle : Control
    {
        private bool isNight;
        private bool hovered;

        public event EventHandler NightChanged;

        public bool IsNight
        {
            get { return isNight; }
            set
            {
                if (isNight == value) return;
                isNight = value;
                Invalidate();
            }
        }

        public ThemeToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(72, 32);
            Cursor = Cursors.Hand;
            TabStop = false;
            AccessibleName = "日间夜间模式切换";
            MouseEnter += delegate { hovered = true; Invalidate(); };
            MouseLeave += delegate { hovered = false; Invalidate(); };
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            isNight = !isNight;
            Invalidate();
            if (NightChanged != null) NightChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            UiPaint.Configure(g);
            g.Clear(Parent != null ? Parent.BackColor : Theme.TopBar);
            RectangleF track = new RectangleF(1.5F, 4F, Width - 3F, Height - 8F);
            UiPaint.FillRoundRect(g, Theme.ToggleTrack, track, track.Height / 2F);
            UiPaint.DrawRoundRect(g, hovered ? Theme.Cyan : Theme.Border, track, track.Height / 2F, 1F);

            int knobSize = 24;
            int knobX = isNight ? Width - knobSize - 4 : 4;
            int knobY = (Height - knobSize) / 2;
            using (SolidBrush shadow = new SolidBrush(Theme.IsDark ? Color.FromArgb(80, 0, 0, 0) : Color.FromArgb(35, 40, 65, 90)))
                g.FillEllipse(shadow, knobX, knobY + 2, knobSize, knobSize);
            using (SolidBrush knob = new SolidBrush(Theme.ToggleKnob))
                g.FillEllipse(knob, knobX, knobY, knobSize, knobSize);

            float cy = Height / 2F;
            float sunX = 18F;
            float moonX = Width - 18F;
            Color sunColor = !isNight ? Theme.ToggleIconOn : Theme.ToggleIconOff;
            Color moonColor = isNight ? Theme.ToggleIconOn : Theme.ToggleIconOff;
            using (SolidBrush sunBrush = new SolidBrush(sunColor))
            using (Pen sunPen = new Pen(sunColor, 1.4F))
            {
                sunPen.StartCap = LineCap.Round;
                sunPen.EndCap = LineCap.Round;
                g.FillEllipse(sunBrush, sunX - 3.3F, cy - 3.3F, 6.6F, 6.6F);
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * Math.PI / 4.0;
                    float dx = (float)Math.Cos(angle);
                    float dy = (float)Math.Sin(angle);
                    g.DrawLine(sunPen, sunX + dx * 5.8F, cy + dy * 5.8F, sunX + dx * 8.2F, cy + dy * 8.2F);
                }
            }
            using (SolidBrush moonBrush = new SolidBrush(moonColor))
            {
                g.FillEllipse(moonBrush, moonX - 6.5F, cy - 6.5F, 13F, 13F);
            }
            using (SolidBrush cut = new SolidBrush(Theme.ToggleKnob))
            {
                g.FillEllipse(cut, moonX - 2.2F, cy - 7.2F, 11F, 11F);
            }
        }
    }

    public sealed class TopBar : Control
    {
        private readonly ComboBox portCombo;
        private readonly ComboBox baudCombo;
        private readonly PillButton refreshButton;
        private readonly PillButton connectButton;
        private readonly PillButton demoButton;
        private readonly PillButton replayButton;
        private readonly PillButton mappingButton;
        private readonly ThemeToggle themeToggle;

        public event EventHandler ConnectClicked;
        public event EventHandler RefreshClicked;
        public event EventHandler DemoClicked;
        public event EventHandler ReplayClicked;
        public event EventHandler MappingClicked;
        public event EventHandler ThemeToggled;

        public string SelectedPort
        {
            get { return portCombo.SelectedItem != null ? portCombo.SelectedItem.ToString() : ""; }
        }

        public int SelectedBaud
        {
            get
            {
                int value;
                if (baudCombo.SelectedItem != null &&
                    int.TryParse(baudCombo.SelectedItem.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    return value;
                return 115200;
            }
        }

        public bool NightMode
        {
            get { return themeToggle.IsNight; }
        }

        public TopBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;

            portCombo = new ComboBox();
            portCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            portCombo.FlatStyle = FlatStyle.Flat;
            portCombo.BackColor = Theme.PanelAlt;
            portCombo.ForeColor = Theme.Text;
            portCombo.Font = Theme.Base;
            portCombo.IntegralHeight = false;
            portCombo.MaxDropDownItems = 12;

            baudCombo = new ComboBox();
            baudCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            baudCombo.FlatStyle = FlatStyle.Flat;
            baudCombo.BackColor = Theme.PanelAlt;
            baudCombo.ForeColor = Theme.Text;
            baudCombo.Font = Theme.Base;
            baudCombo.IntegralHeight = false;
            baudCombo.MaxDropDownItems = 12;
            baudCombo.Items.AddRange(new object[]
            {
                "1200", "2400", "4800", "9600", "19200", "38400",
                "57600", "115200", "230400", "460800", "921600"
            });
            baudCombo.SelectedItem = "115200";

            refreshButton = new PillButton();
            refreshButton.Text = "刷新";
            refreshButton.Kind = ButtonKind.Secondary;
            refreshButton.Click += delegate { if (RefreshClicked != null) RefreshClicked(this, EventArgs.Empty); };

            connectButton = new PillButton();
            connectButton.Text = "连接串口";
            connectButton.Kind = ButtonKind.Accent;
            connectButton.Click += delegate { if (ConnectClicked != null) ConnectClicked(this, EventArgs.Empty); };

            demoButton = new PillButton();
            demoButton.Text = "演示模式";
            demoButton.Kind = ButtonKind.Active;
            demoButton.Click += delegate { if (DemoClicked != null) DemoClicked(this, EventArgs.Empty); };

            replayButton = new PillButton();
            replayButton.Text = "打开回放";
            replayButton.Kind = ButtonKind.Ghost;
            replayButton.Click += delegate { if (ReplayClicked != null) ReplayClicked(this, EventArgs.Empty); };

            mappingButton = new PillButton();
            mappingButton.Text = "坐标设置";
            mappingButton.Kind = ButtonKind.Ghost;
            mappingButton.Click += delegate { if (MappingClicked != null) MappingClicked(this, EventArgs.Empty); };

            themeToggle = new ThemeToggle();
            themeToggle.NightChanged += delegate { if (ThemeToggled != null) ThemeToggled(this, EventArgs.Empty); };

            Controls.Add(portCombo);
            Controls.Add(baudCombo);
            Controls.Add(refreshButton);
            Controls.Add(connectButton);
            Controls.Add(demoButton);
            Controls.Add(replayButton);
            Controls.Add(mappingButton);
            Controls.Add(themeToggle);
        }

        public void SetPorts(string[] ports, string preferred)
        {
            portCombo.BeginUpdate();
            portCombo.Items.Clear();
            if (ports == null || ports.Length == 0)
            {
                portCombo.Items.Add("无串口");
            }
            else
            {
                for (int i = 0; i < ports.Length; i++) portCombo.Items.Add(ports[i]);
            }
            portCombo.EndUpdate();
            if (!string.IsNullOrEmpty(preferred) && portCombo.Items.Contains(preferred))
            {
                portCombo.SelectedItem = preferred;
            }
            else if (portCombo.Items.Count > 0)
            {
                portCombo.SelectedIndex = 0;
            }
        }

        public void SetBaud(int baudRate)
        {
            string text = baudRate.ToString(CultureInfo.InvariantCulture);
            if (baudCombo.Items.Contains(text)) baudCombo.SelectedItem = text;
            else baudCombo.SelectedItem = "115200";
        }

        public void SetNightMode(bool night)
        {
            themeToggle.IsNight = night;
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            portCombo.BackColor = Theme.PanelAlt;
            portCombo.ForeColor = Theme.Text;
            baudCombo.BackColor = Theme.PanelAlt;
            baudCombo.ForeColor = Theme.Text;
            refreshButton.BackColor = Theme.Bg;
            connectButton.BackColor = Theme.Bg;
            demoButton.BackColor = Theme.Bg;
            replayButton.BackColor = Theme.Bg;
            mappingButton.BackColor = Theme.Bg;
            themeToggle.BackColor = Theme.Bg;
            Invalidate(true);
        }

        public void SetMode(SourceMode mode, bool serialOpen)
        {
            connectButton.Text = serialOpen ? "断开串口" : "连接串口";
            connectButton.Kind = serialOpen ? ButtonKind.Danger : ButtonKind.Accent;
            demoButton.Text = mode == SourceMode.Demo ? "停止演示" : "演示模式";
            demoButton.Kind = mode == SourceMode.Demo ? ButtonKind.Danger : ButtonKind.Active;
            replayButton.Text = mode == SourceMode.Replay ? "停止回放" : "打开回放";
            replayButton.Kind = mode == SourceMode.Replay ? ButtonKind.Danger : ButtonKind.Ghost;
            bool idle = mode == SourceMode.None;
            portCombo.Enabled = idle;
            baudCombo.Enabled = idle;
            refreshButton.Enabled = idle;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutControls();
        }

        private void LayoutControls()
        {
            if (portCombo == null) return;
            int h = 34;
            int y = 27;
            int x = Width - 20;
            themeToggle.Size = new Size(72, 32);
            themeToggle.Location = new Point(Width - 20 - themeToggle.Width, (Height - 32) / 2 + 2);
            x = themeToggle.Left - 8;
            mappingButton.Size = new Size(82, h);
            replayButton.Size = new Size(88, h);
            demoButton.Size = new Size(90, h);
            connectButton.Size = new Size(104, h);
            refreshButton.Size = new Size(54, h);
            portCombo.Size = new Size(86, h);
            baudCombo.Size = new Size(96, h);
            x -= mappingButton.Width; mappingButton.Location = new Point(x, y); x -= 8;
            x -= replayButton.Width; replayButton.Location = new Point(x, y); x -= 8;
            x -= demoButton.Width; demoButton.Location = new Point(x, y); x -= 8;
            x -= connectButton.Width; connectButton.Location = new Point(x, y); x -= 8;
            x -= refreshButton.Width; refreshButton.Location = new Point(x, y); x -= 6;
            x -= baudCombo.Width; baudCombo.Location = new Point(x, y + 2); x -= 8;
            x -= portCombo.Width; portCombo.Location = new Point(x, y + 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            UiPaint.Configure(g);
            g.Clear(Theme.Bg);
            using (LinearGradientBrush bg = new LinearGradientBrush(
                new Rectangle(0, 0, Width, Height), Theme.TopBarTop, Theme.TopBarBottom, 0F))
            {
                g.FillRectangle(bg, 0, 0, Width, Height);
            }
            using (Pen line = new Pen(Theme.Border, 1F))
            {
                g.DrawLine(line, 0, Height - 1, Width, Height - 1);
            }

            Rectangle logoRect = new Rectangle(18, 13, 44, 44);
            using (LinearGradientBrush logoBrush = new LinearGradientBrush(
                logoRect, Theme.Cyan, Color.FromArgb(45, 132, 245), 45F))
            {
                using (GraphicsPath path = UiPaint.RoundRect(logoRect, 12))
                {
                    g.FillPath(logoBrush, path);
                }
            }
            using (Pen carPen = new Pen(Theme.LogoInk, 2.2F))
            using (SolidBrush carBrush = new SolidBrush(Theme.LogoInk))
            {
                g.DrawRectangle(carPen, 28, 27, 23, 15);
                g.FillRectangle(carBrush, 36, 31, 10, 6);
                g.FillEllipse(carBrush, 30, 40, 6, 6);
                g.FillEllipse(carBrush, 43, 40, 6, 6);
                g.DrawLine(carPen, 40, 24, 40, 30);
                g.FillEllipse(carBrush, 37, 21, 6, 6);
            }

            TextRenderer.DrawText(g, "物流车监控台", Theme.Title, new Rectangle(78, 8, 190, 31),
                Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "LOGISTICS VEHICLE TELEMETRY", Theme.Tiny,
                new Rectangle(79, 39, 250, 18), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            Rectangle badge = new Rectangle(257, 17, 58, 22);
            UiPaint.FillRoundRect(g, Theme.BadgeBg, badge, 11);
            UiPaint.DrawRoundRect(g, Theme.BadgeBorder, badge, 11, 1);
            TextRenderer.DrawText(g, "v0.10.6", new Font("Segoe UI", 8F, FontStyle.Bold), badge,
                Theme.Cyan, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, "串口", Theme.Tiny, new Rectangle(portCombo.Left, 7, portCombo.Width, 18),
                Theme.Faint, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "波特率 · 8N1", Theme.Tiny, new Rectangle(baudCombo.Left, 7, baudCombo.Width, 18),
                Theme.Faint, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}
