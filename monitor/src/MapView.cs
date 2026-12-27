using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace WuliuMonitor
{
    public abstract class CardBase : Control
    {
        public bool Collapsed { get; private set; }
        public event EventHandler CollapseRequested;

        protected CardBase()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Font = Theme.Base;
        }

        public void SetCollapsed(bool collapsed)
        {
            if (Collapsed == collapsed) return;
            Collapsed = collapsed;
            Invalidate();
        }

        protected virtual bool IsHeaderToggleArea(MouseEventArgs e)
        {
            return e.Button == MouseButtons.Left && e.Y >= 0 && e.Y <= 52;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = IsHeaderToggleArea(new MouseEventArgs(MouseButtons.Left, 0, e.X, e.Y, 0)) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (IsHeaderToggleArea(e) && CollapseRequested != null)
                CollapseRequested(this, EventArgs.Empty);
        }

        protected void DrawCollapseGlyph(Graphics g, int centerX, int centerY, bool collapsed)
        {
            using (Pen pen = new Pen(Theme.Muted, 1.8F))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                if (collapsed)
                {
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(centerX - 2.5F, centerY - 5F),
                        new PointF(centerX + 2.5F, centerY),
                        new PointF(centerX - 2.5F, centerY + 5F)
                    });
                }
                else
                {
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(centerX - 5F, centerY - 2.5F),
                        new PointF(centerX, centerY + 2.5F),
                        new PointF(centerX + 5F, centerY - 2.5F)
                    });
                }
            }
        }

        protected void PaintCard(Graphics g)
        {
            UiPaint.Configure(g);
            g.Clear(Theme.Bg);
            RectangleF rect = new RectangleF(0.5F, 0.5F, Width - 1.5F, Height - 1.5F);
            using (LinearGradientBrush fill = new LinearGradientBrush(
                new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)),
                Theme.PanelTop, Theme.PanelBottom, 90F))
            {
                using (GraphicsPath path = UiPaint.RoundRect(rect, 14F))
                {
                    g.FillPath(fill, path);
                }
            }
            UiPaint.DrawRoundRect(g, Theme.Border, rect, 14F, 1.0F);
        }

        protected static string F(double value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }
    }

    public sealed class MapView : CardBase
    {
        private TelemetryFrame frame;
        private TelemetrySample sample;
        private List<TelemetrySample> trail;
        private TelemetryMapper mapper;
        private bool showGrid = true;
        private SourceMode mode = SourceMode.None;
        private double rate;
        private bool fresh;
        private bool outOfField;
        private double odometerMeters;
        private RectangleF mapRect;

        public bool ShowGrid
        {
            get { return showGrid; }
            set { showGrid = value; Invalidate(); }
        }

        public MapView()
        {
            BackColor = Theme.Bg;
        }

        public void SetData(TelemetryFrame newFrame, TelemetrySample newSample,
                            List<TelemetrySample> sharedTrail, TelemetryMapper sharedMapper)
        {
            frame = newFrame;
            sample = newSample;
            trail = sharedTrail;
            mapper = sharedMapper;
            outOfField = sample != null &&
                (sample.FieldXMm < -100.0 || sample.FieldXMm > 2500.0 ||
                 sample.FieldYMm < -100.0 || sample.FieldYMm > 2500.0);
            Invalidate();
        }

        public void SetState(SourceMode sourceMode, double currentRate, bool isFresh)
        {
            mode = sourceMode;
            rate = currentRate;
            fresh = isFresh;
            Invalidate();
        }

        public void Clear()
        {
            frame = null;
            sample = null;
            outOfField = false;
            odometerMeters = 0.0;
            Invalidate();
        }

        public void SetOdometer(double meters)
        {
            odometerMeters = meters;
            Invalidate();
        }

        private float X(double mm)
        {
            return mapRect.Left + (float)(mm / 2400.0) * mapRect.Width;
        }

        private float Y(double mm)
        {
            return mapRect.Bottom - (float)(mm / 2400.0) * mapRect.Height;
        }

        private PointF OldPoint(double oldX, double oldY)
        {
            // The v0.10.1 map is rotated clockwise around the 2.4 m square:
            // newX = oldY, newY = 2400 - oldX.
            return new PointF(X(oldY), Y(2400.0 - oldX));
        }

        private RectangleF OldRect(double oldX, double oldY, double oldWidth, double oldHeight)
        {
            return new RectangleF(
                X(oldY),
                Y(2400.0 - oldX),
                (float)(oldHeight / 2400.0 * mapRect.Width),
                (float)(oldWidth / 2400.0 * mapRect.Height));
        }

        private RectangleF RotatedRect(double newX, double newY, double width, double height)
        {
            return new RectangleF(X(newX), Y(newY + height), (float)(width / 2400.0 * mapRect.Width),
                                  (float)(height / 2400.0 * mapRect.Height));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintCard(g);
            DrawHeader(g);

            float availableHeight = Height - 78F;
            float availableWidth = Width - 44F;
            float size = Math.Min(availableHeight, availableWidth * 0.68F);
            float maximumWithInfo = Width - 22F - 24F - 270F - 18F;
            if (size > maximumWithInfo) size = maximumWithInfo;
            if (size < 220F) size = Math.Max(160F, availableHeight);
            mapRect = new RectangleF(22F, 60F, size, size);

            DrawField(g);
            DrawTrail(g);
            DrawVehicle(g);

            float circleOverflow = mapRect.Width * (2620F / 2400F - 1F) + 3F;
            float infoGap = mapRect.Width < 560F ? Math.Max(24F, circleOverflow) : 24F;
            float rightX = mapRect.Right + infoGap;
            float rightW = Width - rightX - 18F;
            if (rightW > 200F)
            {
                DrawSidePanel(g, new RectangleF(rightX, 60F, rightW, Height - 78F));
            }
        }

        public Rectangle GetEmbeddedChartBounds()
        {
            float availableHeight = Height - 78F;
            float availableWidth = Width - 44F;
            float size = Math.Min(availableHeight, availableWidth * 0.68F);
            float maximumWithInfo = Width - 22F - 24F - 270F - 18F;
            if (size > maximumWithInfo) size = maximumWithInfo;
            if (size < 220F) size = Math.Max(160F, availableHeight);
            float infoX = 22F + size + 24F;
            float infoW = Width - infoX - 18F;
            const int top = 334;
            // Keep the protruding raw-material turntable visible beside the upper info area.
            float chartLeft = Math.Max(infoX + 8F, 22F + size * (2620F / 2400F) + 3F);
            int chartRight = (int)Math.Floor(infoX + infoW + 4F);
            int left = (int)Math.Ceiling(chartLeft);
            return new Rectangle(
                left,
                top,
                Math.Max(120, chartRight - left),
                Math.Max(120, Height - top - 12));
        }

        private void DrawHeader(Graphics g)
        {
            using (SolidBrush accent = new SolidBrush(Theme.Cyan))
            {
                g.FillRectangle(accent, 22, 21, 3, 18);
            }
            TextRenderer.DrawText(g, "场地态势", Theme.Header, new Rectangle(34, 15, 120, 28),
                Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "FIELD POSITION", Theme.Tiny, new Rectangle(124, 18, 150, 24),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            string source = "等待数据";
            Color sourceColor = Theme.Muted;
            if (mode == SourceMode.Serial)
            {
                source = fresh ? "串口实时" : "串口等待";
                sourceColor = fresh ? Theme.Green : Theme.Amber;
            }
            else if (mode == SourceMode.Demo)
            {
                source = "模拟演示";
                sourceColor = Theme.Amber;
            }
            else if (mode == SourceMode.Replay)
            {
                source = "日志回放";
                sourceColor = Theme.Violet;
            }

            string badgeText = source;
            if (rate > 0.1 && mode != SourceMode.None)
                badgeText += "  " + rate.ToString("0.0", CultureInfo.InvariantCulture) + " Hz";
            Font measureFont = Theme.Small;
            int badgeW = (int)g.MeasureString(badgeText, measureFont).Width + 30;
            Rectangle badge = new Rectangle(Width - badgeW - 20, 15, badgeW, 27);
            UiPaint.FillRoundRect(g, Theme.BadgeBg, badge, 13);
            using (SolidBrush dot = new SolidBrush(sourceColor))
            {
                g.FillEllipse(dot, badge.X + 10, badge.Y + 9, 8, 8);
            }
            TextRenderer.DrawText(g, badgeText, measureFont,
                new Rectangle(badge.X + 22, badge.Y, badge.Width - 28, badge.Height),
                sourceColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private void DrawField(Graphics g)
        {
            RectangleF field = mapRect;
            UiPaint.FillRoundRect(g, Theme.MapFieldBg, field, 7F);

            GraphicsState state = g.Save();
            using (GraphicsPath clip = UiPaint.RoundRect(field, 7F))
            {
                g.SetClip(clip, CombineMode.Intersect);
                // The real board is predominantly gray. Functional work strips and colored zones are
                // overlaid on that field rather than treating the non-cross area as empty space.
                using (SolidBrush road = new SolidBrush(Theme.Road))
                    g.FillRectangle(road, field);

                using (SolidBrush functional = new SolidBrush(Theme.FunctionalZone))
                {
                    // Measured from the board drawing: storage 150 x 580 mm on the left edge,
                    // rough processing 580 x 150 mm on the bottom edge.
                    RectangleF storage = OldRect(0, 910, 150, 580);
                    RectangleF rough = OldRect(910, 0, 580, 150);
                    using (GraphicsPath p = UiPaint.RoundRect(storage, 2F)) g.FillPath(functional, p);
                    using (GraphicsPath p = UiPaint.RoundRect(rough, 2F)) g.FillPath(functional, p);
                }

                double[,] blocks = new double[,]
                {
                    // Actual annotated layout: 450 x 450 mm blocks with a 400 mm central corridor.
                    { 550, 550 }, { 1400, 550 }, { 550, 1400 }, { 1400, 1400 }
                };
                using (SolidBrush pale = new SolidBrush(Theme.PaleArea))
                {
                    for (int i = 0; i < 4; i++)
                    {
                        RectangleF r = OldRect(blocks[i, 0], blocks[i, 1], 450, 450);
                        using (GraphicsPath path = UiPaint.RoundRect(r, 3F)) g.FillPath(pale, path);
                    }
                }

                // Start zones 1 and 2: blue 300 x 300 mm at the right-hand corners.
                using (SolidBrush blue = new SolidBrush(Theme.StartZone))
                {
                    RectangleF start1 = OldRect(2100, 2100, 300, 300);
                    RectangleF start2 = OldRect(2100, 0, 300, 300);
                    using (GraphicsPath p1 = UiPaint.RoundRect(start1, 3F)) g.FillPath(blue, p1);
                    using (GraphicsPath p2 = UiPaint.RoundRect(start2, 3F)) g.FillPath(blue, p2);
                }

                DrawOfficialMarkers(g);

                if (showGrid) DrawRadarGrid(g);

                using (Pen outer = new Pen(Theme.RoadEdge, 1.3F))
                {
                    g.DrawRectangle(outer, field.X, field.Y, field.Width, field.Height);
                }
            }
            g.Restore(state);
            UiPaint.DrawRoundRect(g, Theme.MapOuterBorder, field, 7F, 1.2F);
            DrawBoundaryFeatures(g);

            // Coordinate axes are intentionally placed outside the inner clip.
            using (Pen axis = new Pen(Theme.Muted, 1.4F))
            using (SolidBrush text = new SolidBrush(Theme.Muted))
            {
                float ax = field.Left - 9;
                float ay = field.Bottom + 9;
                g.DrawLine(axis, ax, ay, ax + 22, ay);
                g.DrawLine(axis, ax, ay, ax, ay - 22);
                g.FillPolygon(text, new PointF[] { new PointF(ax + 27, ay), new PointF(ax + 20, ay - 3), new PointF(ax + 20, ay + 3) });
                g.FillPolygon(text, new PointF[] { new PointF(ax, ay - 27), new PointF(ax - 3, ay - 20), new PointF(ax + 3, ay - 20) });
            }
        }

        private void DrawOfficialMarkers(Graphics g)
        {
            // Slot markers inside the measured functional strips.
            using (SolidBrush raw = new SolidBrush(Color.FromArgb(215, Theme.Amber)))
            using (SolidBrush dark = new SolidBrush(Theme.MapMarkerHole))
            using (Pen pen = new Pen(Color.FromArgb(220, Theme.Amber), 2F))
            {
                // Temporary storage: three slots on the 150 mm strip, 150 mm pitch.
                for (int i = 0; i < 3; i++)
                {
                    PointF p = OldPoint(75, 1350 - i * 150);
                    g.FillEllipse(dark, p.X - 7, p.Y - 7, 14, 14);
                    g.DrawEllipse(pen, p.X - 7, p.Y - 7, 14, 14);
                    g.FillEllipse(raw, p.X - 3, p.Y - 3, 6, 6);
                }

                // Rough processing positions centered on its 580 x 150 mm strip.
                for (int i = 0; i < 3; i++)
                {
                    PointF p = OldPoint(1050 + i * 150, 75);
                    g.FillEllipse(dark, p.X - 8, p.Y - 8, 16, 16);
                    g.DrawEllipse(pen, p.X - 8, p.Y - 8, 16, 16);
                    g.FillEllipse(raw, p.X - 3, p.Y - 3, 6, 6);
                }
            }

            // Labels are kept upright in the rotated field frame.
            DrawTag(g, RotatedRect(2110, 1395, 220, 62), "原料区", Theme.Amber);
            DrawTag(g, RotatedRect(1960, 1325, 400, 55), "中心 1100–1300", Theme.Amber);
            DrawTag(g, RotatedRect(1510, 2280, 220, 75), "暂存区", Theme.Amber);
            DrawTag(g, RotatedRect(2, 920, 196, 72), "粗加工区", Theme.Amber);
            DrawTag(g, RotatedRect(2140, 75, 220, 100), "启停1", Color.FromArgb(220, 240, 255));
            DrawTag(g, RotatedRect(20, 148, 260, 68), "启停2", Color.FromArgb(220, 240, 255));
            DrawTag(g, RotatedRect(20, 78, 260, 64), "原点 (0,0)", Color.FromArgb(220, 240, 255));
        }

        private void DrawTag(Graphics g, RectangleF rect, string text, Color color)
        {
            using (Font font = new Font("Microsoft YaHei UI", text.Length >= 4 ? 6.0F : 6.8F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, text, font, Rectangle.Round(rect), color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void DrawBoundaryFeatures(Graphics g)
        {
            // QR board from the measured board drawing: ~200 x 10 mm, centered on the boundary
            // at the midpoint of its allowed 1100-1300 mm placement range.
            RectangleF qr = RotatedRect(1100, -18, 200, 12);
            UiPaint.FillRoundRect(g, Theme.Green, qr, Math.Max(1F, qr.Height / 2F));

            using (Pen rangePen = new Pen(Color.FromArgb(155, Theme.Green), 1F))
            using (Pen tickPen = new Pen(Color.FromArgb(190, Theme.Green), 1.2F))
            {
                float bracketY = Y(-42);
                g.DrawLine(rangePen, X(1100), bracketY, X(1300), bracketY);
                g.DrawLine(tickPen, X(1100), bracketY - 4, X(1100), bracketY + 4);
                g.DrawLine(tickPen, X(1300), bracketY - 4, X(1300), bracketY + 4);
                g.DrawLine(tickPen, X(1200), bracketY - 3, X(1200), bracketY + 3);
            }
            DrawTag(g, RotatedRect(1030, -122, 340, 58), "1100–1300", Theme.Green);
            DrawTag(g, RotatedRect(1060, 38, 280, 56), "二维码板", Theme.Green);

            // Raw-material turntable: diameter 300 mm, centered at the boundary. Its center can
            // slide along the 1100-1300 mm corridor; the nominal drawing position is 1200 mm.
            RectangleF rangeBand = RotatedRect(2335, 1100, 65, 200);
            UiPaint.FillRoundRect(g, Theme.WarningBg, rangeBand, 5F);
            using (Pen dashed = new Pen(Color.FromArgb(140, Theme.Amber), 1F))
            {
                dashed.DashStyle = DashStyle.Dash;
                g.DrawRectangle(dashed, rangeBand.X, rangeBand.Y, rangeBand.Width, rangeBand.Height);
            }

            float radius = (float)(150.0 / 2400.0 * mapRect.Width);
            PointF center = OldPoint(1200, 2470);
            using (SolidBrush fill = new SolidBrush(Theme.FunctionalZone))
            using (Pen outline = new Pen(Color.FromArgb(225, Theme.Amber), 2F))
            using (SolidBrush hole = new SolidBrush(Color.FromArgb(215, Theme.Amber)))
            {
                g.FillEllipse(fill, center.X - radius, center.Y - radius, radius * 2F, radius * 2F);
                g.DrawEllipse(outline, center.X - radius, center.Y - radius, radius * 2F, radius * 2F);
                float hr = radius * 0.105F;
                PointF[] holes = new PointF[]
                {
                    new PointF(center.X + radius * 0.37F, center.Y - radius * 0.36F),
                    new PointF(center.X + radius * 0.37F, center.Y + radius * 0.36F),
                    new PointF(center.X - radius * 0.43F, center.Y)
                };
                for (int i = 0; i < holes.Length; i++)
                    g.FillEllipse(hole, holes[i].X - hr, holes[i].Y - hr, hr * 2F, hr * 2F);
            }
        }

        private void DrawRadarGrid(Graphics g)
        {
            using (Pen gridPen = new Pen(Color.FromArgb(50, Theme.Cyan), 1F))
            {
                gridPen.DashStyle = DashStyle.Dot;
                for (int i = 1; i < 5; i++)
                {
                    PointF h1 = OldPoint(i * 480, 0);
                    PointF h2 = OldPoint(i * 480, 2400);
                    PointF v1 = OldPoint(0, i * 480);
                    PointF v2 = OldPoint(2400, i * 480);
                    g.DrawLine(gridPen, h1, h2);
                    g.DrawLine(gridPen, v1, v2);
                }
            }
            using (Font idFont = new Font("Segoe UI", 7.2F, FontStyle.Bold))
            using (SolidBrush idBrush = new SolidBrush(Theme.MapGridText))
            {
                for (int row = 0; row < 5; row++)
                {
                    for (int col = 0; col < 5; col++)
                    {
                        int id = row * 5 + ((row % 2 == 0) ? col : 4 - col);
                        bool blocked = id == 6 || id == 8 || id == 16 || id == 18;
                        PointF center = OldPoint(col * 480 + 240, row * 480 + 240);
                        float cx = center.X;
                        float cy = center.Y;
                        RectangleF labelRect = new RectangleF(cx - 10, cy - 9, 20, 18);
                        UiPaint.FillRoundRect(g, blocked ? Theme.MapBlockedLabelBg : Theme.MapLabelBg, labelRect, 8F);
                        TextRenderer.DrawText(g, id.ToString("00", CultureInfo.InvariantCulture), idFont,
                            Rectangle.Round(labelRect), blocked ? Theme.Red : idBrush.Color,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                }
            }
        }

        private void DrawTrail(Graphics g)
        {
            if (trail == null || trail.Count < 2) return;
            GraphicsState state = g.Save();
            using (GraphicsPath clip = UiPaint.RoundRect(mapRect, 7F))
            {
                g.SetClip(clip, CombineMode.Intersect);
                using (Pen glow = new Pen(Color.FromArgb(34, Theme.Cyan), 7F))
                using (Pen line = new Pen(Color.FromArgb(190, Theme.Cyan), 2.1F))
                {
                    glow.LineJoin = LineJoin.Round;
                    line.LineJoin = LineJoin.Round;
                    PointF[] points = new PointF[trail.Count];
                    for (int i = 0; i < trail.Count; i++)
                    {
                        points[i] = new PointF(X(trail[i].FieldXMm), Y(trail[i].FieldYMm));
                    }
                    if (points.Length > 1)
                    {
                        g.DrawLines(glow, points);
                        g.DrawLines(line, points);
                    }
                }
            }
            g.Restore(state);
        }

        private void DrawVehicle(Graphics g)
        {
            if (sample == null) return;
            float vx = X(sample.FieldXMm);
            float vy = Y(sample.FieldYMm);
            if (vx < mapRect.Left - 30 || vx > mapRect.Right + 30 || vy < mapRect.Top - 30 || vy > mapRect.Bottom + 30)
                return;

            double heading = AngleMath.DegToRad(sample.HeadingFieldDeg);
            float ux = (float)Math.Cos(heading);
            float uy = -(float)Math.Sin(heading);
            float lx = -uy;
            float ly = ux;

            if (sample.Speed > 0.015)
            {
                double fvx = sample.Vx * Math.Cos(heading) - sample.Vy * Math.Sin(heading);
                double fvy = sample.Vx * Math.Sin(heading) + sample.Vy * Math.Cos(heading);
                float scale = 88F;
                float endX = vx + (float)fvx * scale;
                float endY = vy - (float)fvy * scale;
                using (Pen vectorGlow = new Pen(Color.FromArgb(70, Theme.Amber), 6F))
                using (Pen vector = new Pen(Theme.Amber, 2.2F))
                {
                    vectorGlow.EndCap = LineCap.Round;
                    vector.EndCap = LineCap.Round;
                    g.DrawLine(vectorGlow, vx, vy, endX, endY);
                    g.DrawLine(vector, vx, vy, endX, endY);
                }
                double angle = Math.Atan2(endY - vy, endX - vx);
                PointF tip = new PointF(endX, endY);
                PointF a = new PointF(endX - (float)Math.Cos(angle - 0.45) * 10F, endY - (float)Math.Sin(angle - 0.45) * 10F);
                PointF b = new PointF(endX - (float)Math.Cos(angle + 0.45) * 10F, endY - (float)Math.Sin(angle + 0.45) * 10F);
                using (SolidBrush arrow = new SolidBrush(Theme.Amber)) g.FillPolygon(arrow, new PointF[] { tip, a, b });
            }

            using (SolidBrush glow = new SolidBrush(Color.FromArgb(45, Theme.Cyan)))
            using (SolidBrush body = new SolidBrush(Theme.Cyan))
            using (Pen outline = new Pen(Theme.VehicleOutline, 1.3F))
            {
                g.FillEllipse(glow, vx - 20, vy - 20, 40, 40);
                PointF[] hull = new PointF[]
                {
                    new PointF(vx + ux * 17F, vy + uy * 17F),
                    new PointF(vx - ux * 10F + lx * 9F, vy - uy * 10F + ly * 9F),
                    new PointF(vx - ux * 6F, vy - uy * 6F),
                    new PointF(vx - ux * 10F - lx * 9F, vy - uy * 10F - ly * 9F)
                };
                g.FillPolygon(body, hull);
                g.DrawPolygon(outline, hull);
            }
        }

        private void DrawSidePanel(Graphics g, RectangleF area)
        {
            float cx = area.X + area.Width / 2F;
            float cy = area.Top + 40F;
            float radius = 35F;
            using (SolidBrush disk = new SolidBrush(Theme.MapDisc))
                g.FillEllipse(disk, cx - radius, cy - radius, radius * 2, radius * 2);
            using (Pen ring = new Pen(Theme.Border, 2F))
                g.DrawEllipse(ring, cx - radius, cy - radius, radius * 2, radius * 2);
            using (Pen inner = new Pen(Theme.MapInnerRing, 1F))
                g.DrawEllipse(inner, cx - radius + 7, cy - radius + 7, radius * 2 - 14, radius * 2 - 14);
            using (Pen tick = new Pen(Theme.Faint, 1.1F))
            {
                for (int deg = 0; deg < 360; deg += 30)
                {
                    double a = AngleMath.DegToRad(deg);
                    float x1 = cx + (float)Math.Cos(a) * (radius - 4);
                    float y1 = cy - (float)Math.Sin(a) * (radius - 4);
                    float x2 = cx + (float)Math.Cos(a) * (radius + 1);
                    float y2 = cy - (float)Math.Sin(a) * (radius + 1);
                    g.DrawLine(tick, x1, y1, x2, y2);
                }
            }

            using (SolidBrush axisText = new SolidBrush(Theme.Muted))
            using (Font axisFont = new Font("Segoe UI", 6.8F, FontStyle.Bold))
            {
                g.DrawString("+X", axisFont, axisText, cx + radius - 2, cy - 8);
                g.DrawString("+Y", axisFont, axisText, cx - 7, cy - radius - 11);
            }

            if (sample != null)
            {
                double heading = AngleMath.DegToRad(sample.HeadingFieldDeg);
                float hx = (float)Math.Cos(heading);
                float hy = -(float)Math.Sin(heading);
                using (Pen arrowGlow = new Pen(Color.FromArgb(65, Theme.Cyan), 6F))
                using (Pen arrow = new Pen(Theme.Cyan, 2.4F))
                {
                    arrowGlow.EndCap = LineCap.Round;
                    arrow.EndCap = LineCap.Round;
                    g.DrawLine(arrowGlow, cx - hx * 8F, cy - hy * 8F, cx + hx * 23F, cy + hy * 23F);
                    g.DrawLine(arrow, cx - hx * 8F, cy - hy * 8F, cx + hx * 23F, cy + hy * 23F);
                }
                using (SolidBrush center = new SolidBrush(Theme.Cyan))
                    g.FillEllipse(center, cx - 4, cy - 4, 8, 8);
            }

            float headingY = area.Top + 80F;
            TextRenderer.DrawText(g, "场地航向  FIELD HEADING", Theme.Tiny,
                new Rectangle((int)area.X, (int)headingY, (int)area.Width, 16), Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            string headingValue = sample != null ? sample.HeadingFieldDeg.ToString("000.0", CultureInfo.InvariantCulture) + "°" : "--";
            using (Font compactHeading = new Font("Segoe UI", 22F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, headingValue, compactHeading,
                    new Rectangle((int)area.X, (int)headingY + 15, (int)area.Width, 39), Theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            float boxTop = area.Top + 143F;
            float gap = 7F;
            float boxW = (area.Width - gap) / 2F;
            RectangleF rawBox = new RectangleF(area.X, boxTop, boxW, 60F);
            RectangleF fieldBox = new RectangleF(area.X + boxW + gap, boxTop, boxW, 60F);
            DrawCoordinateBox(g, rawBox, "OPS 原始坐标", sample != null ? F(sample.XRawM, "0.000") + "," + F(sample.YRawM, "0.000") : "--", "m");
            string fieldValue = sample != null ? F(sample.FieldXMm / 1000.0, "0.000") + "," + F(sample.FieldYMm / 1000.0, "0.000") : "--";
            DrawCoordinateBox(g, fieldBox, "场地映射坐标", fieldValue, "m");

            float legendY = boxTop + 67F;
            DrawLegend(g, area.X, legendY, Theme.Cyan, "车辆位置 / 航向");
            DrawLegend(g, area.X + area.Width / 2F, legendY, Theme.Amber, "速度矢量");
            legendY += 19F;
            DrawLegend(g, area.X, legendY, Theme.Red, "屏蔽格 6/8/16/18");
            DrawLegend(g, area.X + area.Width / 2F, legendY, Theme.Green, "二维码板");

            float footerY = legendY + 22F;
            if (outOfField)
            {
                string warning = "坐标超出场地，请检查坐标设置";
                RectangleF wr = new RectangleF(area.X, footerY, area.Width, 21F);
                UiPaint.FillRoundRect(g, Theme.WarningBg, wr, 8F);
                TextRenderer.DrawText(g, warning, Theme.Tiny, Rectangle.Round(wr), Theme.Amber,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else if (sample != null)
            {
                string foot = "轨迹里程  " + F(odometerMeters, "0.00") + " m";
                TextRenderer.DrawText(g, foot, Theme.Tiny,
                    new Rectangle((int)area.X, (int)footerY, (int)area.Width, 20),
                    Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void DrawCoordinateBox(Graphics g, RectangleF rect, string label, string value, string unit)
        {
            UiPaint.FillRoundRect(g, Theme.Tile, rect, 9F);
            UiPaint.DrawRoundRect(g, Theme.Border, rect, 9F, 1F);
            bool compact = rect.Height < 70F;
            TextRenderer.DrawText(g, label, Theme.Tiny,
                new Rectangle((int)rect.X + 8, (int)rect.Y + (compact ? 4 : 7), (int)rect.Width - 16, compact ? 15 : 18), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            using (Font numberFont = new Font("Consolas", rect.Width < 130 ? 7.4F : (rect.Width < 160 ? 8.4F : 12.5F), FontStyle.Bold))
            {
                TextRenderer.DrawText(g, value, numberFont,
                    new Rectangle((int)rect.X + 8, (int)rect.Y + (compact ? 19 : 28), (int)rect.Width - 16, compact ? 24 : 28), Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            TextRenderer.DrawText(g, unit, Theme.Tiny,
                new Rectangle((int)rect.X + 8, (int)rect.Bottom - (compact ? 16 : 25), (int)rect.Width - 16, compact ? 13 : 16), Theme.Faint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private void DrawLegend(Graphics g, float x, float y, Color color, string text)
        {
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillEllipse(brush, x, y + 5, 8, 8);
            }
            TextRenderer.DrawText(g, text, Theme.Tiny, new Rectangle((int)x + 14, (int)y, 110, 18),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
