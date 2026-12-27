using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace WuliuMonitor
{
    public enum SourceMode
    {
        None,
        Serial,
        Demo,
        Replay
    }

    public enum LogLevel
    {
        Info,
        Success,
        Warning,
        Error
    }

    public sealed class LogEntry
    {
        public DateTime Time;
        public LogLevel Level;
        public string Message;

        public LogEntry(DateTime time, LogLevel level, string message)
        {
            Time = time;
            Level = level;
            Message = message;
        }
    }

    public sealed class RawLineEntry
    {
        public DateTime Time;
        public string Text;
        public bool Valid;

        public RawLineEntry(DateTime time, string text, bool valid)
        {
            Time = time;
            Text = text ?? "";
            Valid = valid;
        }
    }

    public sealed class TelemetryFrame
    {
        public DateTime HostTime;
        public long Sequence;
        public double X;
        public double Y;
        public double Yaw;
        public double Vx;
        public double Vy;
        public double Wz;
        public string RawLine;
    }

    public sealed class TelemetrySample
    {
        public DateTime HostTime;
        public double XRawM;
        public double YRawM;
        public double YawRad;
        public double YawDeg;
        public double HeadingFieldDeg;
        public double Vx;
        public double Vy;
        public double Wz;
        public double Speed;
        public double FieldXMm;
        public double FieldYMm;
    }

    public sealed class MappingSettings
    {
        public double OffsetXMm = 0.0;
        public double OffsetYMm = 0.0;
        public double RotationDeg = 180.0;
        public double ScaleMmPerUnit = 1000.0;
        public double YawOffsetDeg = 90.0;

        public MappingSettings Clone()
        {
            MappingSettings copy = new MappingSettings();
            copy.OffsetXMm = OffsetXMm;
            copy.OffsetYMm = OffsetYMm;
            copy.RotationDeg = RotationDeg;
            copy.ScaleMmPerUnit = ScaleMmPerUnit;
            copy.YawOffsetDeg = YawOffsetDeg;
            return copy;
        }

        public static MappingSettings CreateInferredDefault()
        {
            return new MappingSettings();
        }
    }

    public sealed class TelemetryMapper
    {
        public MappingSettings Settings { get; private set; }

        public TelemetryMapper(MappingSettings settings)
        {
            Settings = settings != null ? settings.Clone() : MappingSettings.CreateInferredDefault();
        }

        public void Update(MappingSettings settings)
        {
            Settings = settings != null ? settings.Clone() : MappingSettings.CreateInferredDefault();
        }

        public TelemetrySample Map(TelemetryFrame frame)
        {
            TelemetrySample sample = new TelemetrySample();
            sample.HostTime = frame.HostTime;
            sample.XRawM = frame.X;
            sample.YRawM = frame.Y;
            sample.YawRad = frame.Yaw;
            sample.YawDeg = NormalizeDeg(AngleMath.RadToDeg(frame.Yaw));
            sample.HeadingFieldDeg = NormalizeDeg0To360(sample.YawDeg + Settings.YawOffsetDeg);
            sample.Vx = frame.Vx;
            sample.Vy = frame.Vy;
            sample.Wz = frame.Wz;
            sample.Speed = Math.Sqrt(frame.Vx * frame.Vx + frame.Vy * frame.Vy);

            double rotation = AngleMath.DegToRad(Settings.RotationDeg);
            double cos = Math.Cos(rotation);
            double sin = Math.Sin(rotation);
            sample.FieldXMm = Settings.ScaleMmPerUnit * (cos * frame.X - sin * frame.Y) + Settings.OffsetXMm;
            sample.FieldYMm = Settings.ScaleMmPerUnit * (sin * frame.X + cos * frame.Y) + Settings.OffsetYMm;
            return sample;
        }

        public static double NormalizeDeg(double degrees)
        {
            double value = degrees % 360.0;
            if (value > 180.0) value -= 360.0;
            if (value <= -180.0) value += 360.0;
            return value;
        }

        public static double NormalizeDeg0To360(double degrees)
        {
            double value = degrees % 360.0;
            if (value < 0.0) value += 360.0;
            return value;
        }
    }

    public static class AngleMath
    {
        public const double Pi = Math.PI;

        public static double DegToRad(double degrees)
        {
            return degrees * Pi / 180.0;
        }

        public static double RadToDeg(double radians)
        {
            return radians * 180.0 / Pi;
        }

        public static double WrapPi(double radians)
        {
            double twoPi = 2.0 * Pi;
            double value = radians % twoPi;
            if (value > Pi) value -= twoPi;
            if (value <= -Pi) value += twoPi;
            return value;
        }
    }

    public sealed class DemoSimulator
    {
        private readonly double[,] waypoints = new double[,]
        {
            // New field frame: start zone 2 at bottom-left, X+ right, Y+ up.
            // The first leg starts at yaw=0 and drives upward along the left lane.
            { 0.30, 0.30 },
            { 0.30, 2.10 },
            { 2.10, 2.10 },
            { 2.10, 0.30 }
        };
        private int targetIndex;
        private double fieldX;
        private double fieldY;
        private double yawRad;
        private double speedMps;
        private double angularSpeedRad;
        private double settleRemaining;
        private int phase;

        public DemoSimulator()
        {
            Reset();
        }

        public void Reset()
        {
            fieldX = waypoints[0, 0];
            fieldY = waypoints[0, 1];
            yawRad = 0.0;
            targetIndex = 1;
            speedMps = 0.0;
            angularSpeedRad = 0.0;
            settleRemaining = 0.25;
            phase = 0;
        }

        public TelemetryFrame Step(double dtSeconds, long sequence)
        {
            if (dtSeconds <= 0.0) dtSeconds = 0.05;
            if (dtSeconds > 0.5) dtSeconds = 0.5;

            const double cruiseSpeed = 0.42;
            const double turnRate = 1.10;
            double targetX = waypoints[targetIndex, 0];
            double targetY = waypoints[targetIndex, 1];

            if (phase == 0)
            {
                speedMps = 0.0;
                angularSpeedRad = 0.0;
                settleRemaining -= dtSeconds;
                if (settleRemaining <= 0.0)
                {
                    double desiredHeading = Math.Atan2(targetY - fieldY, targetX - fieldX);
                    double desiredYaw = AngleMath.WrapPi(desiredHeading - AngleMath.DegToRad(90.0));
                    double error = AngleMath.WrapPi(desiredYaw - yawRad);
                    if (Math.Abs(error) < 0.018)
                    {
                        yawRad = desiredYaw;
                        phase = 1;
                    }
                    else
                    {
                        phase = 2;
                    }
                }
            }
            else if (phase == 2)
            {
                speedMps = 0.0;
                double desiredHeading = Math.Atan2(targetY - fieldY, targetX - fieldX);
                double desiredYaw = AngleMath.WrapPi(desiredHeading - AngleMath.DegToRad(90.0));
                double error = AngleMath.WrapPi(desiredYaw - yawRad);
                double step = Math.Max(-turnRate * dtSeconds, Math.Min(turnRate * dtSeconds, error));
                yawRad = AngleMath.WrapPi(yawRad + step);
                angularSpeedRad = dtSeconds > 1e-6 ? step / dtSeconds : 0.0;
                if (Math.Abs(error) < 0.02)
                {
                    yawRad = desiredYaw;
                    angularSpeedRad = 0.0;
                    phase = 1;
                }
            }
            else
            {
                angularSpeedRad = 0.0;
                double dx = targetX - fieldX;
                double dy = targetY - fieldY;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                double stepDistance = cruiseSpeed * dtSeconds;
                if (distance <= stepDistance || distance < 1e-6)
                {
                    fieldX = targetX;
                    fieldY = targetY;
                    speedMps = 0.0;
                    settleRemaining = 0.16;
                    phase = 0;
                    targetIndex = (targetIndex + 1) % waypoints.GetLength(0);
                }
                else
                {
                    double heading = Math.Atan2(dy, dx);
                    yawRad = AngleMath.WrapPi(heading - AngleMath.DegToRad(90.0));
                    fieldX += dx / distance * stepDistance;
                    fieldY += dy / distance * stepDistance;
                    speedMps = cruiseSpeed;
                }
            }

            // The OPS planar axes are opposite to the corrected field frame: raw -> -raw is required
            // for forward/back and left/right motion to agree with the already-correct heading arrow.
            double rawX = -fieldX;
            double rawY = -fieldY;
            double vx = speedMps;
            TelemetryFrame frame = new TelemetryFrame();
            frame.HostTime = DateTime.Now;
            frame.Sequence = sequence;
            frame.X = rawX;
            frame.Y = rawY;
            frame.Yaw = yawRad;
            frame.Vx = vx;
            frame.Vy = 0.0;
            frame.Wz = angularSpeedRad;
            frame.RawLine = string.Format(
                CultureInfo.InvariantCulture,
                "Data:{0:F3},{1:F3},{2:F3},{3:F3},{4:F3},{5:F3}\r\n",
                frame.X, frame.Y, frame.Yaw, frame.Vx, frame.Vy, frame.Wz);
            return frame;
        }
    }

    public sealed class AppSettings
    {
        public string PortName = "";
        public int BaudRate = 115200;
        public bool DarkTheme = true;
        public MappingSettings Mapping = MappingSettings.CreateInferredDefault();
        public bool[] RightPanelCollapsed = new bool[] { false, false, false };
        public double[] RightPanelWeights = new double[] { 0.55, 0.20, 0.25 };

        public static string SettingsPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "monitor.ini"); }
        }

        public static AppSettings Load()
        {
            AppSettings settings = new AppSettings();
            try
            {
                if (!File.Exists(SettingsPath)) return settings;
                string[] lines = File.ReadAllLines(SettingsPath, Encoding.UTF8);
                bool loadedMapping = false;
                int mappingVersion = 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    int split = line.IndexOf('=');
                    if (split <= 0) continue;
                    string key = line.Substring(0, split).Trim();
                    string value = line.Substring(split + 1).Trim();
                    double number;
                    int numberInt;
                    if (key == "port") settings.PortName = value;
                    else if (key == "theme") settings.DarkTheme = !string.Equals(value, "day", StringComparison.OrdinalIgnoreCase);
                    else if (key == "mapping_version" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out numberInt))
                        mappingVersion = numberInt;
                    else if (key == "panel_collapsed")
                    {
                        string[] parts = value.Split(',');
                        for (int p = 0; p < parts.Length && p < 3; p++)
                        {
                            int flag;
                            if (int.TryParse(parts[p].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out flag))
                                settings.RightPanelCollapsed[p] = flag != 0;
                        }
                    }
                    else if (key == "panel_weights")
                    {
                        string[] parts = value.Split(',');
                        for (int p = 0; p < parts.Length && p < 3; p++)
                        {
                            double weight;
                            if (TryDouble(parts[p].Trim(), out weight) && weight > 0.01)
                                settings.RightPanelWeights[p] = weight;
                        }
                    }
                    else if (key == "baud_rate" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out numberInt) && numberInt >= 300 && numberInt <= 4000000)
                        settings.BaudRate = numberInt;
                    else if (key == "offset_x_mm" && TryDouble(value, out number)) { settings.Mapping.OffsetXMm = number; loadedMapping = true; }
                    else if (key == "offset_y_mm" && TryDouble(value, out number)) { settings.Mapping.OffsetYMm = number; loadedMapping = true; }
                    else if (key == "rotation_deg" && TryDouble(value, out number)) { settings.Mapping.RotationDeg = number; loadedMapping = true; }
                    else if (key == "scale_mm_per_unit" && TryDouble(value, out number) && number > 0.001) { settings.Mapping.ScaleMmPerUnit = number; loadedMapping = true; }
                    else if (key == "yaw_offset_deg" && TryDouble(value, out number)) { settings.Mapping.YawOffsetDeg = number; loadedMapping = true; }
                }
                if (loadedMapping && mappingVersion < 2)
                {
                    // v0.10.1 and older used the competition-brief orientation (origin at old lower-left).
                    // Rotate the caller's whole mapping clockwise by 90 degrees around the 2.4 m square:
                    // newX = oldY, newY = 2400 - oldX.
                    MappingSettings old = settings.Mapping.Clone();
                    MappingSettings rotated = new MappingSettings();
                    rotated.ScaleMmPerUnit = old.ScaleMmPerUnit;
                    rotated.RotationDeg = old.RotationDeg - 90.0;
                    rotated.OffsetXMm = old.OffsetYMm;
                    rotated.OffsetYMm = 2400.0 - old.OffsetXMm;
                    rotated.YawOffsetDeg = old.YawOffsetDeg - 90.0;
                    settings.Mapping = rotated;
                }
                if (loadedMapping && mappingVersion < 3)
                {
                    // The first rotated build also rotated the vehicle frame, which made yaw=0 point right.
                    // Keep the rotated map but express OPS axes in the new field frame: X+ right, Y+ up,
                    // and restore the firmware convention yaw=0 -> forward -> screen up.
                    MappingSettings previous = settings.Mapping.Clone();
                    MappingSettings corrected = new MappingSettings();
                    corrected.ScaleMmPerUnit = previous.ScaleMmPerUnit;
                    corrected.RotationDeg = previous.RotationDeg + 90.0;
                    corrected.OffsetXMm = -previous.OffsetYMm;
                    corrected.OffsetYMm = previous.OffsetXMm;
                    corrected.YawOffsetDeg = previous.YawOffsetDeg + 90.0;
                    settings.Mapping = corrected;
                }
                if (loadedMapping && mappingVersion < 4)
                {
                    // OPS reports both planar axes opposite to the new field frame. Keep the heading
                    // offset unchanged (the vehicle arrow already points correctly), but invert X/Y.
                    MappingSettings previous = settings.Mapping.Clone();
                    MappingSettings flipped = new MappingSettings();
                    flipped.ScaleMmPerUnit = previous.ScaleMmPerUnit;
                    flipped.RotationDeg = previous.RotationDeg + 180.0;
                    flipped.OffsetXMm = -previous.OffsetXMm;
                    flipped.OffsetYMm = -previous.OffsetYMm;
                    flipped.YawOffsetDeg = previous.YawOffsetDeg;
                    settings.Mapping = flipped;
                }
            }
            catch
            {
                // A read-only installation still works with the inferred defaults.
            }
            return settings;
        }

        public void Save()
        {
            try
            {
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("# WuliuMonitor v0.10.6 settings");
                builder.AppendLine("mapping_version=4");
                builder.AppendLine("port=" + (PortName ?? ""));
                builder.AppendLine("baud_rate=" + BaudRate.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine("theme=" + (DarkTheme ? "night" : "day"));
                builder.AppendLine("panel_collapsed=" + (RightPanelCollapsed[0] ? "1" : "0") + "," +
                    (RightPanelCollapsed[1] ? "1" : "0") + "," + (RightPanelCollapsed[2] ? "1" : "0"));
                builder.AppendLine("panel_weights=" + RightPanelWeights[0].ToString("G9", CultureInfo.InvariantCulture) + "," +
                    RightPanelWeights[1].ToString("G9", CultureInfo.InvariantCulture) + "," +
                    RightPanelWeights[2].ToString("G9", CultureInfo.InvariantCulture));
                builder.AppendLine("offset_x_mm=" + Mapping.OffsetXMm.ToString("G17", CultureInfo.InvariantCulture));
                builder.AppendLine("offset_y_mm=" + Mapping.OffsetYMm.ToString("G17", CultureInfo.InvariantCulture));
                builder.AppendLine("rotation_deg=" + Mapping.RotationDeg.ToString("G17", CultureInfo.InvariantCulture));
                builder.AppendLine("scale_mm_per_unit=" + Mapping.ScaleMmPerUnit.ToString("G17", CultureInfo.InvariantCulture));
                builder.AppendLine("yaw_offset_deg=" + Mapping.YawOffsetDeg.ToString("G17", CultureInfo.InvariantCulture));
                File.WriteAllText(SettingsPath, builder.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // Settings persistence is optional and must never interrupt telemetry.
            }
        }

        private static bool TryDouble(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
