using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace WuliuMonitor
{
    public sealed class MetricsPanel : CardBase
    {
        private TelemetryFrame frame;
        private TelemetrySample sample;
        private SourceMode mode;
        private double rate;
        private bool fresh;

        public MetricsPanel()
        {
            BackColor = Theme.Bg;
        }

        public void SetData(TelemetryFrame newFrame, TelemetrySample newSample)
        {
            frame = newFrame;
            sample = newSample;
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
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintCard(g);
            using (SolidBrush accent = new SolidBrush(Theme.Cyan))
                g.FillRectangle(accent, 22, 21, 3, 18);
            TextRenderer.DrawText(g, "实时遥测", Theme.Header, new Rectangle(34, 15, 120, 28),
                Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "LIVE TELEMETRY", Theme.Tiny, new Rectangle(124, 18, 150, 24),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            DrawCollapseGlyph(g, Width - 25, 29, Collapsed);
            if (Collapsed) return;

            const int margin = 20;
            const int gap = 9;
            int top = 55;
            int bottom = Height - 58;
            float tileW = (Width - margin * 2 - gap) / 2F;
            float tileH = (bottom - top - gap * 3) / 4F;
            if (tileH < 46F) tileH = 46F;

            string fieldX = sample != null ? F(sample.FieldXMm / 1000.0, "0.000") : "--";
            string fieldY = sample != null ? F(sample.FieldYMm / 1000.0, "0.000") : "--";
            string yaw = sample != null ? F(sample.YawDeg, "0.0") + "°" : "--";
            string target = "--";
            string speed = sample != null ? F(sample.Speed, "0.000") : "--";
            string wz = sample != null ? F(sample.Wz, "0.000") : "--";
            string vx = sample != null ? F(sample.Vx, "0.000") : "--";
            string vy = sample != null ? F(sample.Vy, "0.000") : "--";

            DrawTile(g, new RectangleF(margin, top, tileW, tileH), "场地 X", "FIELD X", fieldX, "m", Theme.Cyan);
            DrawTile(g, new RectangleF(margin + tileW + gap, top, tileW, tileH), "场地 Y", "FIELD Y", fieldY, "m", Theme.Cyan);
            DrawTile(g, new RectangleF(margin, top + (tileH + gap), tileW, tileH), "控制航向", "YAW", yaw, "rad 归一化", Theme.Violet);
            DrawTile(g, new RectangleF(margin + tileW + gap, top + (tileH + gap), tileW, tileH), "目标航向", "TARGET", target, "待增强固件", Theme.Faint);
            DrawTile(g, new RectangleF(margin, top + (tileH + gap) * 2F, tileW, tileH), "合速度", "|v|", speed, "m/s", Theme.Green);
            DrawTile(g, new RectangleF(margin + tileW + gap, top + (tileH + gap) * 2F, tileW, tileH), "角速度", "WZ", wz, "rad/s", Theme.Amber);
            DrawTile(g, new RectangleF(margin, top + (tileH + gap) * 3F, tileW, tileH), "前向速度", "VX", vx, "m/s", Theme.Green);
            DrawTile(g, new RectangleF(margin + tileW + gap, top + (tileH + gap) * 3F, tileW, tileH), "左向速度", "VY", vy, "m/s", Theme.Amber);

            using (Pen separator = new Pen(Theme.Border, 1F))
                g.DrawLine(separator, margin, Height - 55, Width - margin, Height - 55);

            Color dotColor = Theme.Faint;
            string state = "未连接数据源";
            if (mode == SourceMode.Serial)
            {
                dotColor = fresh ? Theme.Green : Theme.Amber;
                state = fresh ? "串口遥测正常" : "等待串口数据";
            }
            else if (mode == SourceMode.Demo)
            {
                dotColor = Theme.Amber;
                state = "模拟演示";
            }
            else if (mode == SourceMode.Replay)
            {
                dotColor = Theme.Violet;
                state = "日志回放";
            }
            if (mode != SourceMode.None && rate > 0.1)
                state += "  ·  " + F(rate, "0.0") + " Hz";

            using (SolidBrush dot = new SolidBrush(dotColor))
                g.FillEllipse(dot, margin, Height - 42, 8, 8);
            TextRenderer.DrawText(g, state, Theme.Small, new Rectangle(margin + 14, Height - 46, Width - margin * 2 - 14, 22),
                dotColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            string raw = frame != null ? frame.RawLine : "Data:x,y,yaw,vx,vy,wz";
            TextRenderer.DrawText(g, raw, Theme.Number, new Rectangle(margin, Height - 27, Width - margin * 2, 19),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void DrawTile(Graphics g, RectangleF rect, string label, string english, string value, string unit, Color accent)
        {
            UiPaint.FillRoundRect(g, Theme.Tile, rect, 10F);
            UiPaint.DrawRoundRect(g, Theme.TileBorder, rect, 10F, 1F);
            bool compact = rect.Height < 62F;
            using (Pen mark = new Pen(accent, 2.3F))
            {
                mark.StartCap = LineCap.Round;
                mark.EndCap = LineCap.Round;
                g.DrawLine(mark, rect.X + 1.5F, rect.Y + (compact ? 13 : 17), rect.X + 1.5F, rect.Y + Math.Min(rect.Height - (compact ? 12 : 17), compact ? 37 : 39));
            }
            TextRenderer.DrawText(g, label, Theme.Small,
                new Rectangle((int)rect.X + 12, (int)rect.Y + (compact ? 3 : 6), (int)rect.Width - 24, compact ? 17 : 19), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, english, Theme.Tiny,
                new Rectangle((int)rect.X + 12, (int)rect.Y + (compact ? 4 : 7), (int)rect.Width - 18, compact ? 15 : 17), Theme.Faint,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            using (Font valueFont = new Font("Segoe UI", compact ? 14.5F : (rect.Width < 155 ? 15.5F : 18F), FontStyle.Bold))
            {
                TextRenderer.DrawText(g, value, valueFont,
                    compact
                        ? new Rectangle((int)rect.X + 12, (int)rect.Y + 19, (int)rect.Width - 24, (int)rect.Height - 22)
                        : new Rectangle((int)rect.X + 12, (int)rect.Y + 24, (int)rect.Width - 24, (int)rect.Height - 42),
                    Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            TextRenderer.DrawText(g, unit, Theme.Tiny,
                compact
                    ? new Rectangle((int)rect.X + 12, (int)rect.Bottom - 17, (int)rect.Width - 24, 14)
                    : new Rectangle((int)rect.X + 12, (int)rect.Bottom - 19, (int)rect.Width - 24, 15), accent,
                compact
                    ? (TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix)
                    : (TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix));
        }
    }

    public sealed class ChartPanel : CardBase
    {
        private List<TelemetrySample> samples;

        public ChartPanel()
        {
            BackColor = Theme.Bg;
        }

        public void SetSamples(List<TelemetrySample> sharedSamples)
        {
            samples = sharedSamples;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintCard(g);
            using (SolidBrush accent = new SolidBrush(Theme.Cyan))
                g.FillRectangle(accent, 22, 21, 3, 18);
            TextRenderer.DrawText(g, "运动曲线", Theme.Header, new Rectangle(34, 15, 120, 28),
                Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            bool narrow = Width < 270;
            TextRenderer.DrawText(g, narrow ? "2 分钟" : "2 分钟滚动窗口", Theme.Tiny,
                narrow ? new Rectangle(Width - 72, 18, 56, 24) : new Rectangle(Width - 150, 18, 130, 24),
                Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            bool stacked = Height > Width * 1.02F || Width < 480;
            RectangleF speedRect;
            RectangleF yawRect;
            RectangleF wzRect;
            if (stacked)
            {
                int left = 14;
                int gap = 8;
                int top = 49;
                int bottom = Height - 12;
                float chartH = (bottom - top - gap * 2) / 3F;
                float chartW = Width - left * 2;
                speedRect = new RectangleF(left, top, chartW, chartH);
                yawRect = new RectangleF(left, top + chartH + gap, chartW, chartH);
                wzRect = new RectangleF(left, top + (chartH + gap) * 2F, chartW, chartH);
            }
            else
            {
                const int left = 20;
                const int gap = 12;
                int top = 51;
                int bottom = Height - 17;
                float chartW = (Width - left * 2 - gap * 2) / 3F;
                speedRect = new RectangleF(left, top, chartW, bottom - top);
                yawRect = new RectangleF(left + chartW + gap, top, chartW, bottom - top);
                wzRect = new RectangleF(left + (chartW + gap) * 2F, top, chartW, bottom - top);
            }

            double maxSpeed = 0.6;
            double maxWz = 1.0;
            if (samples != null)
            {
                for (int i = 0; i < samples.Count; i++)
                {
                    if (samples[i].Speed > maxSpeed) maxSpeed = samples[i].Speed;
                    if (Math.Abs(samples[i].Wz) > maxWz) maxWz = Math.Abs(samples[i].Wz);
                }
            }
            maxSpeed = Math.Ceiling(maxSpeed * 1.18 * 5.0) / 5.0;
            maxWz = Math.Ceiling(maxWz * 1.18 * 2.0) / 2.0;
            if (maxSpeed < 0.6) maxSpeed = 0.6;
            if (maxWz < 1.0) maxWz = 1.0;

            DrawSpeedChart(g, speedRect, maxSpeed);
            DrawYawChart(g, yawRect);
            DrawWzChart(g, wzRect, maxWz);
        }

        private void DrawSpeedChart(Graphics g, RectangleF rect, double maxY)
        {
            DrawChartFrame(g, rect, "线速度  m/s", -1.0, maxY, 0.0, maxY);
            if (samples == null || samples.Count < 2) return;
            DrawSeries(g, rect, -1.0, maxY, Theme.Cyan, delegate(int i) { return samples[i].Speed; }, 2.2F);
            DrawSeries(g, rect, -1.0, maxY, Theme.Green, delegate(int i) { return samples[i].Vx; }, 1.6F);
            DrawSeries(g, rect, -1.0, maxY, Theme.Amber, delegate(int i) { return samples[i].Vy; }, 1.6F);
            TelemetrySample last = samples[samples.Count - 1];
            DrawLegend(g, rect, Theme.Cyan, "|v|", 0);
            DrawLegend(g, rect, Theme.Green, "vx", 1);
            DrawLegend(g, rect, Theme.Amber, "vy", 2);
            DrawTopValue(g, rect, F(last.Speed, "0.000"));
        }

        private void DrawYawChart(Graphics g, RectangleF rect)
        {
            DrawChartFrame(g, rect, "控制航向  °", -180.0, 180.0, -180.0, 180.0);
            if (samples == null || samples.Count < 2) return;
            DrawSeries(g, rect, -180.0, 180.0, Theme.Violet, delegate(int i) { return samples[i].YawDeg; }, 2.1F);
            TelemetrySample last = samples[samples.Count - 1];
            DrawTopValue(g, rect, F(last.YawDeg, "0.0") + "°");
        }

        private void DrawWzChart(Graphics g, RectangleF rect, double maxAbs)
        {
            DrawChartFrame(g, rect, "角速度  rad/s", -maxAbs, maxAbs, -maxAbs, maxAbs);
            if (samples == null || samples.Count < 2) return;
            DrawSeries(g, rect, -maxAbs, maxAbs, Theme.Amber, delegate(int i) { return samples[i].Wz; }, 2.1F);
            TelemetrySample last = samples[samples.Count - 1];
            DrawTopValue(g, rect, F(last.Wz, "0.000"));
        }

        private delegate double SampleSelector(int index);

        private void DrawChartFrame(Graphics g, RectangleF rect, string title, double minY, double maxY, double labelMin, double labelMax)
        {
            UiPaint.FillRoundRect(g, Theme.Tile, rect, 9F);
            UiPaint.DrawRoundRect(g, Theme.TileBorder, rect, 9F, 1F);
            TextRenderer.DrawText(g, title, Theme.Small, new Rectangle((int)rect.X + 10, (int)rect.Y + 5, (int)rect.Width - 20, 19),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            RectangleF plot = PlotRect(rect);
            using (Pen grid = new Pen(Theme.ChartGrid, 1F))
            {
                for (int i = 0; i <= 4; i++)
                {
                    float y = plot.Top + plot.Height * i / 4F;
                    g.DrawLine(grid, plot.Left, y, plot.Right, y);
                }
                for (int i = 0; i <= 6; i++)
                {
                    float x = plot.Left + plot.Width * i / 6F;
                    g.DrawLine(grid, x, plot.Top, x, plot.Bottom);
                }
            }
            using (Pen axis = new Pen(Theme.Grid, 1.2F))
            {
                g.DrawLine(axis, plot.Left, plot.Top, plot.Left, plot.Bottom);
                g.DrawLine(axis, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
                if (minY < 0 && maxY > 0)
                {
                    float zero = ValueY(0.0, minY, maxY, plot);
                    using (Pen zeroPen = new Pen(Theme.ChartZero, 1F))
                    {
                        zeroPen.DashStyle = DashStyle.Dash;
                        g.DrawLine(zeroPen, plot.Left, zero, plot.Right, zero);
                    }
                }
            }
            TextRenderer.DrawText(g, F(labelMax, FormatForRange(labelMax - labelMin)), Theme.Tiny,
                new Rectangle((int)rect.X + 4, (int)plot.Top - 5, 34, 15), Theme.Faint,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, F(labelMin, FormatForRange(labelMax - labelMin)), Theme.Tiny,
                new Rectangle((int)rect.X + 4, (int)plot.Bottom - 9, 34, 15), Theme.Faint,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private static string FormatForRange(double range)
        {
            if (range >= 100.0) return "0";
            if (range >= 10.0) return "0.0";
            return "0.00";
        }

        private RectangleF PlotRect(RectangleF rect)
        {
            if (rect.Width < 430F || rect.Height < 120F)
            {
                return new RectangleF(rect.Left + 34F, rect.Top + 46F, rect.Width - 42F, rect.Height - 55F);
            }
            return new RectangleF(rect.Left + 40F, rect.Top + 47F, rect.Width - 50F, rect.Height - 69F);
        }

        private void DrawSeries(Graphics g, RectangleF rect, double minY, double maxY, Color color, SampleSelector selector, float width)
        {
            RectangleF plot = PlotRect(rect);
            int count = samples.Count;
            PointF[] points = new PointF[count];
            for (int i = 0; i < count; i++)
            {
                double value = selector(i);
                if (double.IsNaN(value) || double.IsInfinity(value)) value = minY;
                float x = plot.Left + plot.Width * (count <= 1 ? 1F : (float)i / (count - 1));
                points[i] = new PointF(x, ValueY(value, minY, maxY, plot));
            }
            using (Pen glow = new Pen(Color.FromArgb(30, color), width + 4F))
            using (Pen line = new Pen(color, width))
            {
                glow.LineJoin = LineJoin.Round;
                line.LineJoin = LineJoin.Round;
                if (points.Length > 1)
                {
                    g.DrawLines(glow, points);
                    g.DrawLines(line, points);
                }
            }
        }

        private float ValueY(double value, double minY, double maxY, RectangleF plot)
        {
            if (maxY <= minY) return plot.Bottom;
            double ratio = (value - minY) / (maxY - minY);
            if (ratio < 0.0) ratio = 0.0;
            if (ratio > 1.0) ratio = 1.0;
            return plot.Bottom - (float)ratio * plot.Height;
        }

        private void DrawTopValue(Graphics g, RectangleF rect, string text)
        {
            using (Font font = new Font("Consolas", 9F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, text, font,
                    new Rectangle((int)rect.Right - 105, (int)rect.Top + 5, 95, 19), Theme.Text,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void DrawLegend(Graphics g, RectangleF rect, Color color, string text, int slot)
        {
            int x = (int)rect.X + 12 + slot * 42;
            int y = (int)rect.Top + 21;
            using (SolidBrush b = new SolidBrush(color)) g.FillEllipse(b, x, y + 4, 6, 6);
            TextRenderer.DrawText(g, text, Theme.Tiny, new Rectangle(x + 9, y, 32, 16), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    public sealed class EventLogPanel : CardBase
    {
        private List<LogEntry> entries;

        public EventLogPanel()
        {
            BackColor = Theme.Bg;
        }

        public void SetEntries(List<LogEntry> sharedEntries)
        {
            entries = sharedEntries;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintCard(g);
            using (SolidBrush accent = new SolidBrush(Theme.Cyan))
                g.FillRectangle(accent, 22, 21, 3, 18);
            TextRenderer.DrawText(g, "事件记录", Theme.Header, new Rectangle(34, 15, 120, 28),
                Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "SESSION LOG", Theme.Tiny, new Rectangle(124, 18, 140, 24),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            DrawCollapseGlyph(g, Width - 25, 29, Collapsed);
            if (Collapsed) return;

            int top = 53;
            int bottom = Height - 15;
            int rowH = 25;
            int capacity = Math.Max(1, (bottom - top) / rowH);
            if (entries == null || entries.Count == 0)
            {
                TextRenderer.DrawText(g, "暂无事件", Theme.Base, new Rectangle(22, top + 15, Width - 44, 28),
                    Theme.Faint, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                return;
            }
            int start = Math.Max(0, entries.Count - capacity);
            int y = top;
            for (int i = start; i < entries.Count; i++)
            {
                LogEntry entry = entries[i];
                Color color;
                switch (entry.Level)
                {
                    case LogLevel.Success: color = Theme.Green; break;
                    case LogLevel.Warning: color = Theme.Amber; break;
                    case LogLevel.Error: color = Theme.Red; break;
                    default: color = Theme.Cyan; break;
                }
                using (SolidBrush dot = new SolidBrush(color))
                    g.FillEllipse(dot, 22, y + 9, 7, 7);
                string time = entry.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                TextRenderer.DrawText(g, time, Theme.Number, new Rectangle(37, y, 76, rowH), Theme.Faint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                string message = UiPaint.Ellipsis(g, entry.Message, Theme.Small, Width - 115 - 18);
                TextRenderer.DrawText(g, message, Theme.Small, new Rectangle(115, y, Width - 115 - 17, rowH), Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if (i < entries.Count - 1)
                {
                    using (Pen sep = new Pen(Theme.LogSeparator, 1F))
                        g.DrawLine(sep, 38, y + rowH - 1, Width - 18, y + rowH - 1);
                }
                y += rowH;
            }
        }
    }

    public sealed class RawDataPanel : CardBase
    {
        private List<RawLineEntry> entries;
        private SourceMode mode;
        private bool clearHovered;

        public event EventHandler ClearClicked;

        public RawDataPanel()
        {
            BackColor = Theme.Bg;
        }

        public void SetEntries(List<RawLineEntry> sharedEntries)
        {
            entries = sharedEntries;
            Invalidate();
        }

        public void SetState(SourceMode sourceMode)
        {
            mode = sourceMode;
            Invalidate();
        }

        private Rectangle ClearButtonRect
        {
            get { return new Rectangle(Width - 114, 15, 54, 26); }
        }

        private Rectangle SourceBadgeRect
        {
            get { return new Rectangle(Width - 176, 15, 54, 24); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hover = ClearButtonRect.Contains(e.Location);
            if (hover != clearHovered)
            {
                clearHovered = hover;
                Invalidate();
            }
            Cursor = (hover || e.Y <= 52) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (clearHovered)
            {
                clearHovered = false;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && ClearButtonRect.Contains(e.Location))
            {
                if (ClearClicked != null) ClearClicked(this, EventArgs.Empty);
                return;
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PaintCard(g);
            using (SolidBrush accent = new SolidBrush(Theme.Green))
                g.FillRectangle(accent, 22, 21, 3, 18);
            TextRenderer.DrawText(g, "原始数据", Theme.Header, new Rectangle(34, 15, 120, 28),
                Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, Width < 400 ? "RAW" : "RAW STREAM", Theme.Tiny, new Rectangle(124, 18, Width < 400 ? 36 : 130, 24),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            string source = "等待数据";
            Color sourceColor = Theme.Muted;
            if (mode == SourceMode.Serial) { source = "串口"; sourceColor = Theme.Green; }
            else if (mode == SourceMode.Demo) { source = "演示"; sourceColor = Theme.Amber; }
            else if (mode == SourceMode.Replay) { source = "回放"; sourceColor = Theme.Violet; }
            Rectangle sourceRect = SourceBadgeRect;
            UiPaint.FillRoundRect(g, Theme.BadgeBg, sourceRect, 12F);
            TextRenderer.DrawText(g, source, Theme.Tiny, sourceRect, sourceColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            bool hasEntries = entries != null && entries.Count > 0;
            Rectangle clearRect = ClearButtonRect;
            UiPaint.FillRoundRect(g, clearHovered ? Theme.BadgeHoverBg : Theme.BadgeBg, clearRect, 10F);
            UiPaint.DrawRoundRect(g, clearHovered ? Theme.Cyan : Theme.BadgeBorder, clearRect, 10F, 1F);
            TextRenderer.DrawText(g, "清零", Theme.Tiny, clearRect, hasEntries ? Theme.Cyan : Theme.Faint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            DrawCollapseGlyph(g, Width - 24, 29, Collapsed);
            if (Collapsed) return;

            int top = 51;
            int bottom = Height - 12;
            bool compact = Width < 420;
            int rowH = compact ? 30 : 21;
            int capacity = Math.Max(1, (bottom - top) / rowH);
            if (entries == null || entries.Count == 0)
            {
                TextRenderer.DrawText(g, "Data:x,y,yaw,vx,vy,wz", Theme.Number,
                    new Rectangle(20, top + 8, Width - 40, 24), Theme.Faint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            int start = Math.Max(0, entries.Count - capacity);
            int y = top;
            using (Font rawFont = new Font("Consolas", compact ? 7.5F : 8.5F, FontStyle.Regular))
            {
                for (int i = start; i < entries.Count; i++)
                {
                    RawLineEntry entry = entries[i];
                    Color rowColor = entry.Valid ? Theme.Green : Theme.Amber;
                    using (SolidBrush dot = new SolidBrush(rowColor))
                        g.FillEllipse(dot, 20, y + (compact ? 7 : 8), 5, 5);
                    if (compact)
                    {
                        string firstPart;
                        string secondPart;
                        SplitRawForWrap(entry.Text, Math.Max(22, (Width - 48) / 9), out firstPart, out secondPart);
                        TextRenderer.DrawText(g, firstPart, rawFont, new Rectangle(32, y - 1, Width - 46, 15),
                            entry.Valid ? Theme.Text : Theme.Amber,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                        if (secondPart.Length > 0)
                        {
                            TextRenderer.DrawText(g, secondPart, rawFont, new Rectangle(32, y + 13, Width - 46, 15),
                                entry.Valid ? Theme.Text : Theme.Amber,
                                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                        }
                    }
                    else
                    {
                        string line = UiPaint.Ellipsis(g, entry.Text, rawFont, Width - 32 - 14);
                        TextRenderer.DrawText(g, line, rawFont, new Rectangle(32, y, Width - 32 - 14, rowH),
                            entry.Valid ? Theme.Text : Theme.Amber,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                    y += rowH;
                }
            }
        }

        private static void SplitRawForWrap(string text, int maxChars, out string first, out string second)
        {
            first = text ?? "";
            second = "";
            if (first.Length <= maxChars) return;
            int split = maxChars;
            for (int i = maxChars; i >= maxChars / 2; i--)
            {
                if (i < first.Length && first[i] == ',')
                {
                    split = i + 1;
                    break;
                }
            }
            second = first.Substring(split);
            first = first.Substring(0, split);
        }
    }
}
