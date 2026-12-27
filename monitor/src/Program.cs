using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WuliuMonitor
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string selfTestPath = FindArgument(args, "--self-test=");
            if (!string.IsNullOrEmpty(selfTestPath))
            {
                bool passed;
                string report = SelfTest.Run(out passed);
                try { File.WriteAllText(selfTestPath, report, new UTF8Encoding(false)); } catch { }
                return passed ? 0 : 1;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string previewPath = FindArgument(args, "--render-preview=");
            if (!string.IsNullOrEmpty(previewPath))
            {
                try
                {
                    RenderPreview(previewPath, Array.LastIndexOf(args, "--preview-min") >= 0,
                        Array.LastIndexOf(args, "--preview-day") >= 0,
                        Array.LastIndexOf(args, "--preview-night") >= 0);
                    return 0;
                }
                catch
                {
                    return 2;
                }
            }
            Application.Run(new MainForm());
            return 0;
        }

        private static string FindArgument(string[] args, string prefix)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != null && args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return args[i].Substring(prefix.Length).Trim('"');
            }
            return null;
        }

        private static void RenderPreview(string path, bool minimumSize, bool dayMode, bool nightMode)
        {
            using (MainForm form = new MainForm())
            {
                if (minimumSize) form.ClientSize = new Size(1200, 800);
                if (dayMode) form.SetThemeForPreview(false);
                else if (nightMode) form.SetThemeForPreview(true);
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(40, 40);
                form.Opacity = 0.02;
                form.Show();
                Application.DoEvents();
                form.PreparePreview();
                Application.DoEvents();
                Thread.Sleep(80);
                Application.DoEvents();
                using (Bitmap bitmap = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
                    string directory = Path.GetDirectoryName(Path.GetFullPath(path));
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    bitmap.Save(path, ImageFormat.Png);
                }
                form.Close();
            }
        }
    }

    internal static class SelfTest
    {
        public static string Run(out bool passed)
        {
            StringBuilder report = new StringBuilder();
            int failures = 0;
            passed = false;
            Action<string, bool, string> check = delegate(string name, bool condition, string detail)
            {
                report.AppendLine((condition ? "PASS " : "FAIL ") + name + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
                if (!condition) failures++;
            };

            TelemetryFrame frame;
            string error;
            bool ok = TelemetryParser.TryParse("Data:-0.229,0.770,-1.571,0.120,-0.020,0.500\r\n", out frame, out error);
            check("legacy frame parses", ok && frame != null, error);
            check("legacy six fields", ok && frame.X == -0.229 && frame.Y == 0.770 && frame.Yaw == -1.571 &&
                  frame.Vx == 0.120 && frame.Vy == -0.020 && frame.Wz == 0.500, ok ? frame.RawLine : "");

            ok = TelemetryParser.TryParse("noise Data:1.000,2.000,3.000,4.000,5.000,6.000\r\n", out frame, out error);
            check("prefix resynchronization", ok && frame != null && frame.X == 1.0, error);
            ok = TelemetryParser.TryParse("Data:1,2,3,4,5", out frame, out error);
            check("missing field rejected", !ok, error);
            ok = TelemetryParser.TryParse("Data:NaN,0,0,0,0,0", out frame, out error);
            check("NaN rejected", !ok, error);
            ok = TelemetryParser.TryParse("Data:1,2,0,0,0,0\r\nData:3,4,0,0,0,0", out frame, out error);
            check("newline-delimited concatenation keeps first frame", ok && frame != null && frame.X == 1.0 && frame.Y == 2.0, error);

            LineAccumulator lines = new LineAccumulator();
            lines.Append("first");
            lines.Append(" line\nsecond line\r\npartial");
            List<string> drained = lines.DrainLines();
            check("fragmented serial line assembly", drained.Count == 2 && drained[0] == "first line" && drained[1] == "second line\r", drained.Count.ToString(CultureInfo.InvariantCulture));
            lines.Append(" tail\n");
            drained = lines.DrainLines();
            check("partial tail retained", drained.Count == 1 && drained[0] == "partial tail", drained.Count.ToString(CultureInfo.InvariantCulture));

            TelemetryMapper mapper = new TelemetryMapper(MappingSettings.CreateInferredDefault());
            TelemetryFrame mappedFrame = new TelemetryFrame();
            mappedFrame.X = 0.0;
            mappedFrame.Y = 0.0;
            mappedFrame.Yaw = 0.0;
            TelemetrySample sample = mapper.Map(mappedFrame);
            check("new field origin maps start zone 2 to (0,0)", Math.Abs(sample.FieldXMm) < 1e-9 && Math.Abs(sample.FieldYMm) < 1e-9,
                sample.FieldXMm.ToString("F3", CultureInfo.InvariantCulture) + "," + sample.FieldYMm.ToString("F3", CultureInfo.InvariantCulture));
            check("yaw=0 maps to upward heading", Math.Abs(sample.HeadingFieldDeg - 90.0) < 1e-9, sample.HeadingFieldDeg.ToString("F3", CultureInfo.InvariantCulture));
            mappedFrame.X = -0.30;
            mappedFrame.Y = -0.40;
            sample = mapper.Map(mappedFrame);
            check("OPS planar axes are inverted into field frame", Math.Abs(sample.FieldXMm - 300.0) < 1e-6 && Math.Abs(sample.FieldYMm - 400.0) < 1e-6,
                sample.FieldXMm.ToString("F3", CultureInfo.InvariantCulture) + "," + sample.FieldYMm.ToString("F3", CultureInfo.InvariantCulture));

            DemoSimulator simulator = new DemoSimulator();
            bool demoFinite = true;
            double minX = Double.MaxValue, maxX = Double.MinValue, minY = Double.MaxValue, maxY = Double.MinValue;
            double maxError = 0.0;
            long demoSequence = 0;
            bool initialForwardIsUp = false;
            for (int i = 0; i < 1200; i++)
            {
                TelemetryFrame demoFrame = simulator.Step(0.1, ++demoSequence);
                TelemetrySample demoMapped = mapper.Map(demoFrame);
                demoFinite &= !Double.IsNaN(demoFrame.X) && !Double.IsInfinity(demoFrame.X) &&
                              !Double.IsNaN(demoFrame.Yaw) && !Double.IsInfinity(demoFrame.Yaw) &&
                              !Double.IsNaN(demoFrame.Vx) && !Double.IsInfinity(demoFrame.Vx);
                minX = Math.Min(minX, demoMapped.FieldXMm); maxX = Math.Max(maxX, demoMapped.FieldXMm);
                minY = Math.Min(minY, demoMapped.FieldYMm); maxY = Math.Max(maxY, demoMapped.FieldYMm);
                if (!initialForwardIsUp && demoFrame.Vx > 0.4 && Math.Abs(demoFrame.Yaw) < 0.03 &&
                    demoMapped.FieldYMm > 300.0)
                {
                    initialForwardIsUp = Math.Abs(demoMapped.FieldXMm - 300.0) < 1.0 &&
                                         Math.Abs(demoMapped.HeadingFieldDeg - 90.0) < 0.05;
                }
                if (i == 1199)
                {
                    try
                    {
                        TelemetryFrame parsed;
                        string parseError;
                        ok = TelemetryParser.TryParse(demoFrame.RawLine, out parsed, out parseError);
                        if (!ok) maxError = 999.0;
                        else
                        {
                            maxError = Math.Max(maxError, Math.Abs(parsed.X - demoFrame.X));
                            maxError = Math.Max(maxError, Math.Abs(parsed.Wz - demoFrame.Wz));
                        }
                    }
                    catch { maxError = 999.0; }
                }
            }
            check("demo remains finite", demoFinite, "");
            check("demo stays inside rotated field lanes", minX >= 290.0 && maxX <= 2110.0 && minY >= 290.0 && maxY <= 2110.0,
                minX.ToString("F2", CultureInfo.InvariantCulture) + ".." + maxX.ToString("F2", CultureInfo.InvariantCulture) + ", " +
                minY.ToString("F2", CultureInfo.InvariantCulture) + ".." + maxY.ToString("F2", CultureInfo.InvariantCulture));
            check("demo initial forward direction is up", initialForwardIsUp, "");
            check("demo raw frame round-trips", maxError < 0.00051, maxError.ToString("G6", CultureInfo.InvariantCulture));

            TelemetryFrame csvFrame = new TelemetryFrame();
            csvFrame.HostTime = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Local);
            csvFrame.Sequence = 42;
            csvFrame.X = -0.229;
            csvFrame.Y = 0.77;
            csvFrame.Yaw = -1.571;
            csvFrame.Vx = 0.12;
            csvFrame.Vy = -0.02;
            csvFrame.Wz = 0.5;
            string csv = CsvTelemetryLog.Format(csvFrame);
            TelemetryFrame csvParsed;
            ok = TelemetryParser.TryParseCsv(csv, out csvParsed);
            check("CSV format round-trips", ok && Math.Abs(csvParsed.X + 0.229) < 1e-12 && Math.Abs(csvParsed.Wz - 0.5) < 1e-12, csv);

            string samplePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "samples", "demo_route.log");
            int sampleLines = 0;
            int sampleValid = 0;
            if (File.Exists(samplePath))
            {
                foreach (string sampleLine in File.ReadAllLines(samplePath, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(sampleLine)) continue;
                    sampleLines++;
                    TelemetryFrame sampleFrame;
                    string sampleError;
                    if (TelemetryParser.TryParse(sampleLine, out sampleFrame, out sampleError)) sampleValid++;
                }
            }
            check("bundled replay sample parses", sampleLines > 0 && sampleValid == sampleLines,
                sampleValid.ToString(CultureInfo.InvariantCulture) + "/" + sampleLines.ToString(CultureInfo.InvariantCulture));

            string rawControl = TelemetryParser.PrintableRaw("Data:1,2\r\n\u0001A");
            check("raw data display escapes control bytes", rawControl == "Data:1,2\\x01A", rawControl);

            report.AppendLine();
            report.AppendLine(failures == 0 ? "RESULT: ALL TESTS PASSED" : "RESULT: " + failures.ToString(CultureInfo.InvariantCulture) + " TEST(S) FAILED");
            passed = failures == 0;
            return report.ToString();
        }
    }
}
