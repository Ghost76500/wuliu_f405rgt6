using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace WuliuMonitor
{
    public static class TelemetryParser
    {
        public const string LegacyPrefix = "Data:";

        public static bool TryParse(string line, out TelemetryFrame frame, out string error)
        {
            frame = null;
            error = "";
            if (string.IsNullOrEmpty(line))
            {
                error = "空行";
                return false;
            }

            string cleaned = line.Trim('\0', '\r', '\n', ' ', '\t');
            int prefix = cleaned.IndexOf(LegacyPrefix, StringComparison.Ordinal);
            if (prefix < 0)
            {
                error = "未找到 Data: 前缀";
                return false;
            }
            string rawLine = cleaned;
            cleaned = cleaned.Substring(prefix + LegacyPrefix.Length);
            int lineBreak = cleaned.IndexOfAny(new char[] { '\r', '\n' });
            if (lineBreak >= 0) cleaned = cleaned.Substring(0, lineBreak);
            string[] parts = cleaned.Split(',');
            if (parts.Length != 6)
            {
                error = "字段数量不是 6";
                return false;
            }

            double[] values = new double[6];
            for (int i = 0; i < 6; i++)
            {
                string token = parts[i].Trim();
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]) ||
                    double.IsNaN(values[i]) || double.IsInfinity(values[i]))
                {
                    error = "第 " + (i + 1).ToString(CultureInfo.InvariantCulture) + " 项不是有限数值";
                    return false;
                }
            }

            // Reject values far outside anything the robot can physically report.
            // This catches accidental locale conversions or corrupted serial text early.
            if (Math.Abs(values[0]) > 1000.0 || Math.Abs(values[1]) > 1000.0 ||
                Math.Abs(values[2]) > 100.0 || Math.Abs(values[3]) > 100.0 ||
                Math.Abs(values[4]) > 100.0 || Math.Abs(values[5]) > 100.0)
            {
                error = "数值超出合理范围";
                return false;
            }

            frame = new TelemetryFrame();
            frame.HostTime = DateTime.Now;
            frame.X = values[0];
            frame.Y = values[1];
            frame.Yaw = values[2];
            frame.Vx = values[3];
            frame.Vy = values[4];
            frame.Wz = values[5];
            frame.RawLine = rawLine;
            return true;
        }

        public static bool TryParseCsv(string line, out TelemetryFrame frame)
        {
            frame = null;
            if (string.IsNullOrEmpty(line)) return false;
            string[] parts = line.Split(',');
            if (parts.Length < 8) return false;
            double[] values = new double[6];
            for (int i = 0; i < 6; i++)
            {
                if (!double.TryParse(parts[i + 2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]) ||
                    double.IsNaN(values[i]) || double.IsInfinity(values[i]))
                {
                    return false;
                }
            }
            frame = new TelemetryFrame();
            frame.HostTime = DateTime.Now;
            frame.X = values[0];
            frame.Y = values[1];
            frame.Yaw = values[2];
            frame.Vx = values[3];
            frame.Vy = values[4];
            frame.Wz = values[5];
            frame.RawLine = string.Format(
                CultureInfo.InvariantCulture,
                "Data:{0:F3},{1:F3},{2:F3},{3:F3},{4:F3},{5:F3}",
                frame.X, frame.Y, frame.Yaw, frame.Vx, frame.Vy, frame.Wz);
            return true;
        }

        public static string PrintableRaw(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            StringBuilder builder = new StringBuilder(Math.Min(text.Length, 4096));
            int limit = Math.Min(text.Length, 4096);
            for (int i = 0; i < limit; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n' || c == '\0') continue;
                if (c >= ' ' && c <= '~')
                {
                    builder.Append(c);
                }
                else
                {
                    builder.Append("\\x");
                    builder.Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
                }
            }
            if (text.Length > limit) builder.Append("…");
            return builder.ToString();
        }
    }

    public sealed class LineAccumulator
    {
        private readonly StringBuilder buffer = new StringBuilder();
        private readonly object gate = new object();

        public void Append(string chunk)
        {
            if (string.IsNullOrEmpty(chunk)) return;
            lock (gate)
            {
                buffer.Append(chunk);
                if (buffer.Length > 16384)
                {
                    // No newline for a long time: discard garbage but retain a possible partial tail.
                    buffer.Remove(0, buffer.Length - 1024);
                }
            }
        }

        public List<string> DrainLines()
        {
            List<string> lines = new List<string>();
            lock (gate)
            {
                while (true)
                {
                    int newline = -1;
                    for (int i = 0; i < buffer.Length; i++)
                    {
                        if (buffer[i] == '\n')
                        {
                            newline = i;
                            break;
                        }
                    }
                    if (newline < 0) break;
                    string line = buffer.ToString(0, newline);
                    buffer.Remove(0, newline + 1);
                    lines.Add(line);
                }
            }
            return lines;
        }

        public void Clear()
        {
            lock (gate)
            {
                buffer.Length = 0;
            }
        }
    }

    public static class CsvTelemetryLog
    {
        public const string Header = "host_time,sequence,x_m,y_m,yaw_rad,vx_m_s,vy_m_s,wz_rad_s";

        public static string Format(TelemetryFrame frame)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:o},{1},{2:G17},{3:G17},{4:G17},{5:G17},{6:G17},{7:G17}",
                frame.HostTime, frame.Sequence, frame.X, frame.Y, frame.Yaw, frame.Vx, frame.Vy, frame.Wz);
        }
    }
}
