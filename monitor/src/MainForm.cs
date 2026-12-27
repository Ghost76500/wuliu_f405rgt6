using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Windows.Forms;

namespace WuliuMonitor
{
    public sealed class MainForm : Form
    {
        private readonly AppSettings appSettings;
        private readonly TelemetryMapper mapper;
        private readonly TopBar topBar;
        private readonly MapView mapView;
        private readonly MetricsPanel metricsPanel;
        private readonly ChartPanel chartPanel;
        private readonly EventLogPanel logPanel;
        private readonly RawDataPanel rawPanel;
        private readonly CardBase[] rightCards;
        private readonly Timer uiTimer;
        private readonly LineAccumulator serialLines = new LineAccumulator();
        private readonly ConcurrentQueue<string> serialErrors = new ConcurrentQueue<string>();
        private readonly List<TelemetrySample> samples = new List<TelemetrySample>();
        private readonly List<TelemetrySample> trail = new List<TelemetrySample>();
        private readonly List<LogEntry> logEntries = new List<LogEntry>();
        private readonly List<RawLineEntry> rawLines = new List<RawLineEntry>();
        private readonly int[] rightHeights = new int[3];
        private readonly int[] rightMinimums = new int[] { 370, 110, 100 };
        private readonly int[] dragStartHeights = new int[3];
        private readonly Rectangle[] splitterRects = new Rectangle[2];

        private SerialPort serialPort;
        private StreamWriter csvWriter;
        private string csvPath = "";
        private SourceMode mode = SourceMode.None;
        private TelemetryFrame latestFrame;
        private TelemetrySample latestSample;
        private DemoSimulator demo;
        private List<TelemetryFrame> replayFrames;
        private int replayIndex;
        private bool replayEndedLogged;
        private DateTime lastTimerTickUtc;
        private DateTime lastProcessedUtc = DateTime.MinValue;
        private DateTime lastValidUtc = DateTime.MinValue;
        private DateTime lastInvalidLogUtc = DateTime.MinValue;
        private double demoAccumulator;
        private double replayAccumulator;
        private double currentRate;
        private double totalOdometerMeters;
        private long sequence;
        private long validCount;
        private long invalidCount;
        private bool announcedValid;
        private bool staleLogged;
        private bool closing;
        private int rightX;
        private int rightWidth;
        private int rightTotalHeight;
        private int dragSplitter = -1;
        private int hoverSplitter = -1;
        private int dragStartY;

        public MainForm()
        {
            appSettings = AppSettings.Load();
            Theme.SetDark(appSettings.DarkTheme);
            mapper = new TelemetryMapper(appSettings.Mapping);
            Text = "物流车上位机 v0.10.6";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Base;
            ClientSize = new Size(1500, 950);
            MinimumSize = new Size(1216, 839);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;
            KeyPreview = true;
            try
            {
                Icon embeddedIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                Icon = embeddedIcon != null ? embeddedIcon : AppIcon.Create();
            }
            catch
            {
                try { Icon = AppIcon.Create(); } catch { }
            }

            topBar = new TopBar();
            mapView = new MapView();
            metricsPanel = new MetricsPanel();
            chartPanel = new ChartPanel();
            logPanel = new EventLogPanel();
            rawPanel = new RawDataPanel();
            rightCards = new CardBase[] { metricsPanel, logPanel, rawPanel };
            for (int i = 0; i < rightCards.Length; i++)
            {
                rightCards[i].SetCollapsed(appSettings.RightPanelCollapsed[i]);
                rightCards[i].CollapseRequested += RightPanelCollapseRequested;
            }
            rawPanel.ClearClicked += RawPanelClearClicked;
            Controls.Add(topBar);
            Controls.Add(mapView);
            Controls.Add(metricsPanel);
            mapView.Controls.Add(chartPanel);
            Controls.Add(logPanel);
            Controls.Add(rawPanel);

            topBar.ConnectClicked += ConnectClicked;
            topBar.RefreshClicked += delegate { RefreshPorts(false); };
            topBar.DemoClicked += DemoClicked;
            topBar.ReplayClicked += ReplayClicked;
            topBar.MappingClicked += MappingClicked;
            topBar.ThemeToggled += ThemeToggled;
            topBar.SetNightMode(appSettings.DarkTheme);

            chartPanel.SetSamples(samples);
            logPanel.SetEntries(logEntries);
            rawPanel.SetEntries(rawLines);
            RefreshPorts(true);
            topBar.SetBaud(appSettings.BaudRate);

            uiTimer = new Timer();
            uiTimer.Interval = 40;
            uiTimer.Tick += UiTimerTick;
            lastTimerTickUtc = DateTime.UtcNow;
            uiTimer.Start();

            AddLog(LogLevel.Info, "上位机 v0.10.6 已启动，等待串口或演示数据");
            SetMode(SourceMode.None);
        }

        private void ThemeToggled(object sender, EventArgs e)
        {
            bool dark = topBar.NightMode;
            appSettings.DarkTheme = dark;
            ApplyThemeMode();
            appSettings.Save();
            AddLog(LogLevel.Info, dark ? "已切换为夜间模式" : "已切换为日间模式");
        }

        private void ApplyThemeMode()
        {
            Theme.SetDark(appSettings.DarkTheme);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            topBar.ApplyTheme();
            CardBase[] themed = new CardBase[] { mapView, chartPanel, metricsPanel, logPanel, rawPanel };
            for (int i = 0; i < themed.Length; i++)
            {
                themed[i].BackColor = Theme.Bg;
                themed[i].ForeColor = Theme.Text;
                themed[i].Invalidate();
            }
            Invalidate(true);
        }

        public void SetThemeForPreview(bool dark)
        {
            appSettings.DarkTheme = dark;
            topBar.SetNightMode(dark);
            ApplyThemeMode();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutDashboard();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LayoutDashboard();
            mapView.SetData(null, null, trail, mapper);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (rightCards == null) return;
            for (int i = 0; i < splitterRects.Length; i++)
            {
                Rectangle rect = splitterRects[i];
                if (rect.Height <= 0) continue;
                bool active = !rightCards[i].Collapsed && !rightCards[i + 1].Collapsed;
                bool highlighted = active && (hoverSplitter == i || dragSplitter == i);
                Color lineColor = highlighted ? Theme.GripLineHover : (active ? Theme.GripLineActive : Theme.GripLineIdle);
                int cy = rect.Top + rect.Height / 2;
                using (Pen line = new Pen(lineColor, 1F))
                    e.Graphics.DrawLine(line, rect.Left + 18, cy, rect.Right - 18, cy);
                Rectangle grip = new Rectangle(rect.Left + rect.Width / 2 - 22, cy - 2, 44, 4);
                UiPaint.FillRoundRect(e.Graphics, active ? (highlighted ? Theme.GripFillHover : Theme.GripFill) : Theme.GripFillIdle, grip, 2F);
                if (active)
                {
                    using (SolidBrush dots = new SolidBrush(highlighted ? Theme.AccentInk : Theme.GripDot))
                    {
                        for (int d = -1; d <= 1; d++)
                            e.Graphics.FillEllipse(dots, rect.Left + rect.Width / 2 + d * 9 - 1, cy - 1, 2, 2);
                    }
                }
            }
        }

        private int HitTestSplitter(Point point)
        {
            for (int i = 0; i < splitterRects.Length; i++)
            {
                if (!splitterRects[i].Contains(point)) continue;
                if (rightCards[i].Collapsed || rightCards[i + 1].Collapsed) return -1;
                return i;
            }
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int hit = HitTestSplitter(e.Location);
            if (hit < 0) return;
            dragSplitter = hit;
            hoverSplitter = hit;
            dragStartY = e.Y;
            for (int i = 0; i < 3; i++) dragStartHeights[i] = rightHeights[i];
            Capture = true;
            Cursor = Cursors.SizeNS;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragSplitter >= 0)
            {
                int index = dragSplitter;
                int pairTotal = dragStartHeights[index] + dragStartHeights[index + 1];
                int upper = dragStartHeights[index] + (e.Y - dragStartY);
                int minUpper = rightCards[index].Collapsed ? 50 : rightMinimums[index];
                int minLower = rightCards[index + 1].Collapsed ? 50 : rightMinimums[index + 1];
                upper = Math.Max(minUpper, Math.Min(pairTotal - minLower, upper));
                rightHeights[index] = upper;
                rightHeights[index + 1] = pairTotal - upper;
                appSettings.RightPanelWeights[index] = upper;
                appSettings.RightPanelWeights[index + 1] = pairTotal - upper;
                PositionRightPanels();
                return;
            }
            int hit = HitTestSplitter(e.Location);
            if (hit != hoverSplitter)
            {
                hoverSplitter = hit;
                Invalidate();
            }
            Cursor = hit >= 0 ? Cursors.SizeNS : Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || dragSplitter < 0) return;
            dragSplitter = -1;
            Capture = false;
            hoverSplitter = HitTestSplitter(e.Location);
            Cursor = hoverSplitter >= 0 ? Cursors.SizeNS : Cursors.Default;
            appSettings.Save();
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (dragSplitter < 0 && hoverSplitter >= 0)
            {
                hoverSplitter = -1;
                Invalidate();
            }
        }

        private void LayoutDashboard()
        {
            if (topBar == null || mapView == null) return;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            const int margin = 16;
            const int gap = 14;
            topBar.Location = new Point(12, 10);
            topBar.Size = new Size(w - 24, 70);
            int bodyTop = 88;
            int bodyHeight = Math.Max(300, h - bodyTop - margin);
            int rightW = Math.Max(350, Math.Min(446, (int)(w * 0.305)));
            int leftW = w - margin * 2 - gap - rightW;
            mapView.Bounds = new Rectangle(margin, bodyTop, leftW, bodyHeight);
            Rectangle chartLocal = mapView.GetEmbeddedChartBounds();
            chartPanel.Bounds = chartLocal;
            chartPanel.BringToFront();
            int rightX = margin + leftW + gap;
            this.rightX = rightX;
            this.rightWidth = rightW;
            rightTotalHeight = bodyHeight - gap * 2;
            AllocateRightHeights();
            PositionRightPanels();
        }

        private void AllocateRightHeights()
        {
            const int collapsedHeight = 50;
            int collapsedCount = 0;
            int expandedCount = 0;
            double minimumSum = 0.0;
            for (int i = 0; i < 3; i++)
            {
                if (rightCards[i].Collapsed) collapsedCount++;
                else
                {
                    expandedCount++;
                    minimumSum += rightMinimums[i];
                }
            }
            for (int i = 0; i < 3; i++) rightHeights[i] = 0;
            int remaining = rightTotalHeight - collapsedCount * collapsedHeight;
            for (int i = 0; i < 3; i++)
                if (rightCards[i].Collapsed) rightHeights[i] = collapsedHeight;
            if (expandedCount == 0) return;

            if (remaining <= minimumSum)
            {
                int used = collapsedCount * collapsedHeight;
                int last = -1;
                for (int i = 0; i < 3; i++)
                {
                    if (rightCards[i].Collapsed) continue;
                    last = i;
                    int share = (int)Math.Floor(remaining * (double)rightMinimums[i] / minimumSum);
                    rightHeights[i] = Math.Max(collapsedHeight, share);
                    used += rightHeights[i];
                }
                if (last >= 0) rightHeights[last] += rightTotalHeight - used;
                return;
            }

            double[] targets = new double[3];
            bool[] locked = new bool[3];
            double available = remaining;
            int guard = 0;
            while (guard++ < 6)
            {
                double weightSum = 0.0;
                for (int i = 0; i < 3; i++)
                    if (!rightCards[i].Collapsed && !locked[i]) weightSum += Math.Max(0.01, appSettings.RightPanelWeights[i]);
                if (weightSum <= 0.0) break;
                bool clamped = false;
                for (int i = 0; i < 3; i++)
                {
                    if (rightCards[i].Collapsed || locked[i]) continue;
                    double target = available * Math.Max(0.01, appSettings.RightPanelWeights[i]) / weightSum;
                    targets[i] = target;
                    if (target < rightMinimums[i])
                    {
                        targets[i] = rightMinimums[i];
                        locked[i] = true;
                        available -= rightMinimums[i];
                        clamped = true;
                    }
                }
                if (!clamped) break;
            }

            int usedPixels = collapsedCount * collapsedHeight;
            int lastExpanded = -1;
            for (int i = 0; i < 3; i++)
                if (!rightCards[i].Collapsed) lastExpanded = i;
            for (int i = 0; i < 3; i++)
            {
                if (rightCards[i].Collapsed || i == lastExpanded) continue;
                rightHeights[i] = Math.Max(rightMinimums[i], (int)Math.Round(targets[i]));
                usedPixels += rightHeights[i];
            }
            if (lastExpanded >= 0) rightHeights[lastExpanded] = Math.Max(collapsedHeight, rightTotalHeight - usedPixels);
        }

        private void PositionRightPanels()
        {
            const int gap = 14;
            int y = rightTotalHeight > 0 ? ClientSize.Height - 16 - rightTotalHeight : 88;
            // The body starts at a fixed offset; derive it reliably because rightTotalHeight excludes top/bottom margins.
            y = 88;
            for (int i = 0; i < rightCards.Length; i++)
            {
                rightCards[i].Bounds = new Rectangle(rightX, y, rightWidth, rightHeights[i]);
                y += rightHeights[i];
                if (i < rightCards.Length - 1)
                {
                    splitterRects[i] = new Rectangle(rightX, y, rightWidth, gap);
                    y += gap;
                }
            }
            Invalidate();
        }

        private void RightPanelCollapseRequested(object sender, EventArgs e)
        {
            int index = Array.IndexOf(rightCards, sender as CardBase);
            if (index < 0) return;
            bool collapsed = !rightCards[index].Collapsed;
            rightCards[index].SetCollapsed(collapsed);
            appSettings.RightPanelCollapsed[index] = collapsed;
            AllocateRightHeights();
            PositionRightPanels();
            appSettings.Save();
            string[] names = new string[] { "实时遥测", "事件记录", "原始数据" };
            AddLog(LogLevel.Info, names[index] + "窗格已" + (collapsed ? "收起" : "展开"));
        }

        private void RawPanelClearClicked(object sender, EventArgs e)
        {
            int removed = rawLines.Count;
            rawLines.Clear();
            rawPanel.Invalidate();
            AddLog(LogLevel.Info, "原始数据窗口已清零" + (removed > 0 ? "（清除 " + removed.ToString(CultureInfo.InvariantCulture) + " 条显示缓存，CSV 不受影响）" : ""));
        }

        private void RefreshPorts(bool initial)
        {
            string preferred = initial ? appSettings.PortName : topBar.SelectedPort;
            string[] ports;
            try { ports = SerialPort.GetPortNames(); }
            catch { ports = new string[0]; }
            Array.Sort(ports, ComparePortNames);
            topBar.SetPorts(ports, preferred);
            if (!initial)
            {
                if (ports.Length == 0) AddLog(LogLevel.Warning, "未发现可用串口，请检查 USB-TTL 驱动与连接");
                else AddLog(LogLevel.Info, "已刷新串口列表，共发现 " + ports.Length + " 个端口");
            }
        }

        private static int ComparePortNames(string a, string b)
        {
            int na;
            int nb;
            string sa = a ?? "";
            string sb = b ?? "";
            if (sa.StartsWith("COM", StringComparison.OrdinalIgnoreCase) && sb.StartsWith("COM", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(sa.Substring(3), out na) && int.TryParse(sb.Substring(3), out nb))
            {
                return na.CompareTo(nb);
            }
            return string.Compare(sa, sb, StringComparison.OrdinalIgnoreCase);
        }

        private void ConnectClicked(object sender, EventArgs e)
        {
            if (mode == SourceMode.Serial)
            {
                AddLog(LogLevel.Info, "串口已由用户断开");
                StopCurrentSource(false);
                return;
            }
            StartSerial();
        }

        private void StartSerial()
        {
            string portName = topBar.SelectedPort;
            if (string.IsNullOrEmpty(portName) || portName == "无串口")
            {
                AddLog(LogLevel.Warning, "连接失败：没有选择可用串口");
                MessageBox.Show(this, "未发现可用串口。请先连接 USB-TTL 并确认驱动已安装。", "无法连接串口",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            StopCurrentSource(true);
            ResetTelemetry();
            int baudRate = topBar.SelectedBaud;
            SerialPort candidate = null;
            try
            {
                candidate = new SerialPort();
                candidate.PortName = portName;
                candidate.BaudRate = baudRate;
                candidate.DataBits = 8;
                candidate.Parity = Parity.None;
                candidate.StopBits = StopBits.One;
                candidate.Handshake = Handshake.None;
                candidate.Encoding = Encoding.ASCII;
                candidate.ReadTimeout = 250;
                candidate.WriteTimeout = 250;
                candidate.DtrEnable = false;
                candidate.RtsEnable = false;
                candidate.DataReceived += SerialDataReceived;
                candidate.Open();
                serialPort = candidate;
                serialLines.Clear();
                appSettings.PortName = portName;
                appSettings.BaudRate = baudRate;
                appSettings.Mapping = mapper.Settings.Clone();
                appSettings.Save();
                SetMode(SourceMode.Serial);
                OpenCsvWriter();
                AddLog(LogLevel.Success, "已打开 " + portName + " · " + baudRate.ToString(CultureInfo.InvariantCulture) + " 8N1 · 只接收不发送");
            }
            catch (Exception ex)
            {
                if (candidate != null)
                {
                    try { candidate.DataReceived -= SerialDataReceived; candidate.Dispose(); } catch { }
                }
                serialPort = null;
                AddLog(LogLevel.Error, "串口打开失败：" + ex.Message);
                MessageBox.Show(this, "无法打开 " + portName + "：\r\n" + ex.Message, "串口错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SerialDataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            SerialPort port = sender as SerialPort;
            if (port == null) return;
            try
            {
                if (port.IsOpen)
                {
                    string chunk = port.ReadExisting();
                    serialLines.Append(chunk);
                }
            }
            catch (Exception ex)
            {
                serialErrors.Enqueue(ex.Message);
            }
        }

        private void OpenCsvWriter()
        {
            CloseCsvWriter();
            try
            {
                string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                Directory.CreateDirectory(logDir);
                string fileName = "telemetry_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".csv";
                csvPath = Path.Combine(logDir, fileName);
                csvWriter = new StreamWriter(csvPath, false, new UTF8Encoding(false));
                csvWriter.WriteLine(CsvTelemetryLog.Header);
                csvWriter.Flush();
                AddLog(LogLevel.Info, "CSV 记录已开启：logs\\" + fileName);
            }
            catch (Exception ex)
            {
                csvWriter = null;
                csvPath = "";
                AddLog(LogLevel.Warning, "CSV 记录无法创建：" + ex.Message);
            }
        }

        private void CloseCsvWriter()
        {
            if (csvWriter != null)
            {
                try { csvWriter.Flush(); csvWriter.Dispose(); } catch { }
                csvWriter = null;
            }
            csvPath = "";
        }

        private void DemoClicked(object sender, EventArgs e)
        {
            if (mode == SourceMode.Demo)
            {
                AddLog(LogLevel.Info, "模拟演示已停止");
                StopCurrentSource(false);
                return;
            }
            StopCurrentSource(true);
            ResetTelemetry();
            demo = new DemoSimulator();
            demoAccumulator = 0.0;
            SetMode(SourceMode.Demo);
            AddLog(LogLevel.Success, "模拟演示已启动：矩形巡航路线，速度约 0.42 m/s");
            ProcessDemoStep();
            demoAccumulator = 0.0;
        }

        private void ReplayClicked(object sender, EventArgs e)
        {
            if (mode == SourceMode.Replay)
            {
                AddLog(LogLevel.Info, "日志回放已停止");
                StopCurrentSource(false);
                return;
            }

            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Title = "打开上位机 CSV 或串口文本日志";
            dialog.Filter = "遥测日志 (*.csv;*.log;*.txt)|*.csv;*.log;*.txt|所有文件 (*.*)|*.*";
            dialog.CheckFileExists = true;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            List<TelemetryFrame> frames = new List<TelemetryFrame>();
            int errors = 0;
            try
            {
                using (StreamReader reader = new StreamReader(dialog.FileName, Encoding.UTF8, true))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (frames.Count >= 500000) break;
                        string clean = line.Trim();
                        if (clean.Length == 0 || clean.StartsWith("host_time,", StringComparison.OrdinalIgnoreCase))
                            continue;
                        TelemetryFrame frame;
                        string ignoredError;
                        if (TelemetryParser.TryParseCsv(clean, out frame) || TelemetryParser.TryParse(clean, out frame, out ignoredError))
                        {
                            frame.HostTime = DateTime.Now;
                            frames.Add(frame);
                        }
                        else
                        {
                            errors++;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "读取日志失败：\r\n" + ex.Message, "回放错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                AddLog(LogLevel.Error, "回放文件读取失败：" + ex.Message);
                return;
            }
            if (frames.Count == 0)
            {
                MessageBox.Show(this, "文件中没有找到可回放的 Data: 遥测帧。", "没有数据", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            StopCurrentSource(true);
            ResetTelemetry();
            replayFrames = frames;
            replayIndex = 0;
            replayAccumulator = 0.1;
            replayEndedLogged = false;
            SetMode(SourceMode.Replay);
            AddLog(LogLevel.Success, "开始回放 " + Path.GetFileName(dialog.FileName) + "，共 " + frames.Count.ToString("N0", CultureInfo.InvariantCulture) + " 帧" +
                (errors > 0 ? "，忽略 " + errors + " 行" : ""));
        }

        private void MappingClicked(object sender, EventArgs e)
        {
            using (MappingDialog dialog = new MappingDialog(mapper.Settings))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.ResultSettings == null) return;
                mapper.Update(dialog.ResultSettings);
                appSettings.Mapping = mapper.Settings.Clone();
                appSettings.PortName = mode == SourceMode.Serial ? serialPort.PortName : appSettings.PortName;
                appSettings.BaudRate = topBar.SelectedBaud;
                appSettings.Save();
                trail.Clear();
                samples.Clear();
                totalOdometerMeters = 0.0;
                if (latestFrame != null)
                {
                    latestSample = mapper.Map(latestFrame);
                    samples.Add(latestSample);
                    trail.Add(latestSample);
                    mapView.SetData(latestFrame, latestSample, trail, mapper);
                    mapView.SetOdometer(totalOdometerMeters);
                    metricsPanel.SetData(latestFrame, latestSample);
                    chartPanel.Refresh();
                }
                AddLog(LogLevel.Success, "坐标映射已更新：X" + Signed(mapper.Settings.OffsetXMm) + " mm，Y" + Signed(mapper.Settings.OffsetYMm) +
                    " mm，旋转 " + F(mapper.Settings.RotationDeg, "0.0") + "°，航向偏置 " + F(mapper.Settings.YawOffsetDeg, "0.0") + "°");
                UpdatePresentation();
            }
        }

        private static string Signed(double value)
        {
            return (value >= 0 ? "+" : "") + value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string F(double value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        private void UiTimerTick(object sender, EventArgs e)
        {
            if (closing) return;
            DateTime nowUtc = DateTime.UtcNow;
            double dt = (nowUtc - lastTimerTickUtc).TotalSeconds;
            lastTimerTickUtc = nowUtc;
            if (dt < 0.0 || dt > 1.0) dt = uiTimer.Interval / 1000.0;

            if (mode == SourceMode.Serial)
            {
                string serialError;
                while (serialErrors.TryDequeue(out serialError))
                {
                    AddLog(LogLevel.Error, "串口读取异常：" + serialError);
                    StopCurrentSource(false);
                    break;
                }
                if (mode == SourceMode.Serial)
                {
                    List<string> lines = serialLines.DrainLines();
                    for (int i = 0; i < lines.Count; i++)
                    {
                        TelemetryFrame frame;
                        string parseError;
                        bool validLine = TelemetryParser.TryParse(lines[i], out frame, out parseError);
                        RecordRawLine(lines[i], validLine);
                        if (validLine)
                        {
                            ProcessFrame(frame, true);
                        }
                        else
                        {
                            HandleInvalidLine(parseError);
                        }
                    }
                    if (_serialOpenedUtc != DateTime.MinValue && lastValidUtc == DateTime.MinValue &&
                        !staleLogged && (nowUtc - _serialOpenedUtc).TotalSeconds > 2.0)
                    {
                        staleLogged = true;
                        AddLog(LogLevel.Warning, "串口已打开但 2 秒内没有有效 Data: 帧，请检查 PA2 TX、GND 和波特率");
                    }
                }
            }
            else if (mode == SourceMode.Demo)
            {
                demoAccumulator += dt;
                int guard = 0;
                while (demoAccumulator >= 0.1 && guard < 5)
                {
                    demoAccumulator -= 0.1;
                    ProcessDemoStep();
                    guard++;
                }
            }
            else if (mode == SourceMode.Replay && replayFrames != null)
            {
                replayAccumulator += dt;
                int guard = 0;
                while (replayAccumulator >= 0.1 && replayIndex < replayFrames.Count && guard < 5)
                {
                    replayAccumulator -= 0.1;
                    TelemetryFrame frame = replayFrames[replayIndex++];
                    frame.HostTime = DateTime.Now;
                    ProcessFrame(frame, false);
                    currentRate = 10.0;
                    guard++;
                }
                if (replayIndex >= replayFrames.Count && !replayEndedLogged)
                {
                    replayEndedLogged = true;
                    currentRate = 0.0;
                    AddLog(LogLevel.Success, "回放完成，共显示 " + replayFrames.Count.ToString("N0", CultureInfo.InvariantCulture) + " 帧");
                }
            }

            UpdatePresentation();
        }

        private DateTime _serialOpenedUtc = DateTime.MinValue;

        private void ProcessDemoStep()
        {
            if (demo == null) demo = new DemoSimulator();
            TelemetryFrame frame = demo.Step(0.1, ++sequence);
            frame.Sequence = sequence;
            ProcessFrame(frame, false);
        }

        private void ProcessFrame(TelemetryFrame frame, bool record)
        {
            DateTime nowUtc = DateTime.UtcNow;
            if (lastProcessedUtc != DateTime.MinValue)
            {
                double interval = (nowUtc - lastProcessedUtc).TotalSeconds;
                if (interval > 0.015 && interval < 1.0)
                {
                    double instantRate = 1.0 / interval;
                    currentRate = currentRate <= 0.1 ? instantRate : currentRate * 0.82 + instantRate * 0.18;
                }
            }
            lastProcessedUtc = nowUtc;
            lastValidUtc = nowUtc;
            if (record) sequence++;
            frame.Sequence = sequence;
            TelemetrySample sample = mapper.Map(frame);
            latestFrame = frame;
            latestSample = sample;
            if (mode == SourceMode.Demo || mode == SourceMode.Replay)
                RecordRawLine(frame.RawLine, true);
            samples.Add(sample);
            if (samples.Count > 1200) samples.RemoveAt(0);

            if (trail.Count > 0)
            {
                TelemetrySample lastPosition = trail[trail.Count - 1];
                double odx = sample.FieldXMm - lastPosition.FieldXMm;
                double ody = sample.FieldYMm - lastPosition.FieldYMm;
                double odistance = Math.Sqrt(odx * odx + ody * ody);
                if (odistance >= 0.35) totalOdometerMeters += odistance / 1000.0;
            }

            bool addTrail = true;
            if (trail.Count > 0)
            {
                TelemetrySample last = trail[trail.Count - 1];
                double dx = sample.FieldXMm - last.FieldXMm;
                double dy = sample.FieldYMm - last.FieldYMm;
                if (dx * dx + dy * dy < 4.0) addTrail = false;
            }
            if (addTrail) trail.Add(sample);
            if (trail.Count > 1200) trail.RemoveAt(0);

            mapView.SetData(latestFrame, latestSample, trail, mapper);
            mapView.SetOdometer(totalOdometerMeters);
            metricsPanel.SetData(latestFrame, latestSample);
            chartPanel.Invalidate();

            if (record && csvWriter != null)
            {
                try
                {
                    csvWriter.WriteLine(CsvTelemetryLog.Format(frame));
                    csvWriter.Flush();
                }
                catch (Exception ex)
                {
                    AddLog(LogLevel.Warning, "CSV 写入失败，已停止记录：" + ex.Message);
                    CloseCsvWriter();
                }
            }

            validCount++;
            if (!announcedValid)
            {
                announcedValid = true;
                if (mode == SourceMode.Serial)
                    AddLog(LogLevel.Success, "已识别 Data: 文本协议，开始显示实时遥测");
            }
        }

        private void HandleInvalidLine(string parseError)
        {
            invalidCount++;
            DateTime now = DateTime.UtcNow;
            if (invalidCount == 1 || (invalidCount % 25 == 0 && (now - lastInvalidLogUtc).TotalSeconds > 2.0))
            {
                lastInvalidLogUtc = now;
                AddLog(LogLevel.Warning, "丢弃无效串口行 " + invalidCount.ToString(CultureInfo.InvariantCulture) + " 条；最近原因：" + parseError);
            }
        }

        private void UpdatePresentation()
        {
            DateTime now = DateTime.UtcNow;
            bool fresh = false;
            if (mode == SourceMode.Serial)
            {
                fresh = lastValidUtc != DateTime.MinValue && (now - lastValidUtc).TotalSeconds < 1.5;
                if (!fresh)
                {
                    if (lastValidUtc != DateTime.MinValue && currentRate > 0.0)
                        currentRate *= 0.6;
                    if (lastValidUtc != DateTime.MinValue && !staleLogged && (now - lastValidUtc).TotalSeconds > 1.8)
                    {
                        staleLogged = true;
                        AddLog(LogLevel.Warning, "遥测超过 1.5 秒未更新，请检查车辆供电与串口连接");
                    }
                }
                else
                {
                    staleLogged = false;
                }
            }
            else if (mode == SourceMode.Demo)
            {
                fresh = latestSample != null;
            }
            else if (mode == SourceMode.Replay)
            {
                fresh = latestSample != null && !replayEndedLogged;
            }
            mapView.SetState(mode, currentRate, fresh);
            metricsPanel.SetState(mode, currentRate, fresh);
            rawPanel.SetState(mode);
        }

        private void ResetTelemetry()
        {
            latestFrame = null;
            latestSample = null;
            samples.Clear();
            trail.Clear();
            validCount = 0;
            invalidCount = 0;
            sequence = 0;
            currentRate = 0.0;
            totalOdometerMeters = 0.0;
            lastProcessedUtc = DateTime.MinValue;
            lastValidUtc = DateTime.MinValue;
            lastInvalidLogUtc = DateTime.MinValue;
            announcedValid = false;
            staleLogged = false;
            replayEndedLogged = false;
            replayFrames = null;
            replayIndex = 0;
            rawLines.Clear();
            mapView.Clear();
            mapView.SetData(null, null, trail, mapper);
            metricsPanel.Clear();
            chartPanel.Invalidate();
        }

        private void StopCurrentSource(bool resetTelemetry)
        {
            CloseCsvWriter();
            if (serialPort != null)
            {
                try
                {
                    serialPort.DataReceived -= SerialDataReceived;
                    if (serialPort.IsOpen) serialPort.Close();
                }
                catch { }
                try { serialPort.Dispose(); } catch { }
                serialPort = null;
            }
            serialLines.Clear();
            string ignored;
            while (serialErrors.TryDequeue(out ignored)) { }
            _serialOpenedUtc = DateTime.MinValue;
            demo = null;
            demoAccumulator = 0.0;
            replayAccumulator = 0.0;
            if (resetTelemetry) ResetTelemetry();
            SetMode(SourceMode.None);
            UpdatePresentation();
        }

        private void SetMode(SourceMode newMode)
        {
            mode = newMode;
            if (newMode == SourceMode.Serial) _serialOpenedUtc = DateTime.UtcNow;
            topBar.SetMode(newMode, newMode == SourceMode.Serial);
            UpdatePresentation();
        }

        private void AddLog(LogLevel level, string message)
        {
            logEntries.Add(new LogEntry(DateTime.Now, level, message ?? ""));
            if (logEntries.Count > 300) logEntries.RemoveAt(0);
            logPanel.Invalidate();
        }

        private void RecordRawLine(string rawLine, bool valid)
        {
            string printable = TelemetryParser.PrintableRaw(rawLine);
            rawLines.Add(new RawLineEntry(DateTime.Now, printable, valid));
            if (rawLines.Count > 600) rawLines.RemoveAt(0);
            rawPanel.Invalidate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            uiTimer.Stop();
            appSettings.Mapping = mapper.Settings.Clone();
            if (serialPort != null) appSettings.PortName = serialPort.PortName;
            appSettings.BaudRate = topBar.SelectedBaud;
            appSettings.DarkTheme = topBar.NightMode;
            appSettings.Save();
            StopCurrentSource(false);
            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.G && e.Control) mapView.ShowGrid = !mapView.ShowGrid;
            if (e.KeyCode == Keys.L && e.Control) ReplayClicked(this, EventArgs.Empty);
        }

        // Used by the command-line preview renderer; it does not affect normal operation.
        public void PreparePreview()
        {
            StopCurrentSource(true);
            ResetTelemetry();
            demo = new DemoSimulator();
            SetMode(SourceMode.Demo);
            for (int i = 0; i < 270; i++) ProcessDemoStep();
            currentRate = 10.0;
            demoAccumulator = 0.0;
            UpdatePresentation();
        }
    }

    public static class AppIcon
    {
        public static Icon Create()
        {
            using (Bitmap bitmap = new Bitmap(64, 64))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    UiPaint.Configure(g);
                    g.Clear(Color.Transparent);
                    Rectangle rect = new Rectangle(2, 2, 60, 60);
                    using (System.Drawing.Drawing2D.LinearGradientBrush brush = new System.Drawing.Drawing2D.LinearGradientBrush(
                        rect, Theme.Cyan, Theme.Blue, 45F))
                    using (System.Drawing.Drawing2D.GraphicsPath path = UiPaint.RoundRect(rect, 16))
                    {
                        g.FillPath(brush, path);
                    }
                    using (SolidBrush mark = new SolidBrush(Theme.LogoInk))
                    using (Pen pen = new Pen(mark, 3F))
                    {
                        g.FillRectangle(mark, 17, 29, 33, 20);
                        g.FillRectangle(mark, 27, 35, 14, 8);
                        g.FillEllipse(mark, 20, 47, 9, 9);
                        g.FillEllipse(mark, 39, 47, 9, 9);
                    }
                }
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(handle))
                    {
                        return (Icon)temporary.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(handle);
                }
            }
        }

        private static class NativeMethods
        {
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern bool DestroyIcon(IntPtr handle);
        }
    }
}
