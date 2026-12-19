using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Management;
using System.Text;
using System.Threading;

namespace Optimizer {
    /// <summary>
    /// GPU inventory, honest 2D-render smoke, and peripheral-presence checks
    /// (Remaining-features Batch R1). Separated from HardwareDiagnosticsHelper
    /// so this newer, less-verified surface can be troubleshot on its own.
    ///
    /// Honesty contract (no invented sensor/test claims):
    ///  - GPU identity/driver/VRAM come from Win32_VideoController (WMI).
    ///    AdapterRAM is a uint32 in that class, so it can under-report or
    ///    wrap on cards with more than ~4 GiB; the row says so instead of
    ///    presenting it as exact dedicated VRAM.
    ///  - The render check is an offscreen GDI+ (System.Drawing) 2D drawing
    ///    benchmark on a Bitmap. It is labelled "2D render smoke" everywhere
    ///    and is NOT a GPU stress/compute test: GDI+ may run on CPU or GPU
    ///    depending on driver/OS, and no DirectX/DXGI load is generated.
    ///  - Peripherals are presence/status only (Win32_Keyboard,
    ///    Win32_PointingDevice, Win32_SoundDevice, Win32_Printer, and
    ///    Win32_PnPEntity PNPClass Camera/Image for cameras). Camera/mic
    ///    media is never captured, recorded, or stored; functional
    ///    keyboard/mouse/audio confirmation is guided in the panel UI.
    ///  - Fan speed / GPU utilization / GPU temperature have no documented
    ///    interface available to a .NET Framework 4.8 WinForms app without
    ///    vendor/kernel drivers, so SensorSummary reports them as N/A with
    ///    the reason instead of estimating.
    /// </summary>
    internal static class GpuPeripheralDiagnosticsHelper {

        static HardwareDiagnosticsHelper.DiagnosticResult Make(string category, string test,
            HardwareDiagnosticsHelper.Status status, string metric, string detail, Stopwatch watch)
        {
            return new HardwareDiagnosticsHelper.DiagnosticResult
            {
                Category = category,
                TestName = test,
                ResultStatus = status,
                Metric = metric ?? string.Empty,
                Detail = detail ?? string.Empty,
                Duration = watch == null ? TimeSpan.Zero : watch.Elapsed
            };
        }

        // ------------------------------------------------------------------ GPU inventory

        internal static List<HardwareDiagnosticsHelper.DiagnosticResult> GpuInventory()
        {
            List<HardwareDiagnosticsHelper.DiagnosticResult> results =
                new List<HardwareDiagnosticsHelper.DiagnosticResult>();
            Stopwatch watch = Stopwatch.StartNew();
            bool any = false;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, Status, DriverVersion, DriverDate, AdapterRAM, " +
                    "CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate, " +
                    "ConfigManagerErrorCode FROM Win32_VideoController"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            any = true;
                            string name = SafeString(row["Name"]);
                            string statusText = SafeString(row["Status"]);
                            int errorCode = SafeInt(row["ConfigManagerErrorCode"], 0);
                            long adapterRam = SafeLong(row["AdapterRAM"], -1);
                            int width = SafeInt(row["CurrentHorizontalResolution"], 0);
                            int height = SafeInt(row["CurrentVerticalResolution"], 0);
                            int refresh = SafeInt(row["CurrentRefreshRate"], 0);
                            HardwareDiagnosticsHelper.Status status =
                                errorCode != 0 ? HardwareDiagnosticsHelper.Status.Warn
                                : statusText.Equals("OK", StringComparison.OrdinalIgnoreCase)
                                    ? HardwareDiagnosticsHelper.Status.Pass
                                    : HardwareDiagnosticsHelper.Status.Info;
                            StringBuilder detail = new StringBuilder();
                            detail.Append(string.IsNullOrEmpty(name) ? "Display adapter" : name);
                            detail.Append(" · driver ").Append(OrUnknown(SafeString(row["DriverVersion"])));
                            detail.Append(" (").Append(FormatWmiDate(SafeString(row["DriverDate"]))).Append(")");
                            detail.Append(" · reported AdapterRAM ");
                            detail.Append(adapterRam > 0
                                ? HardwareDiagnosticsHelper.GiB(adapterRam)
                                : "not exposed");
                            detail.Append(" (Win32_VideoController AdapterRAM is uint32 and may " +
                                "under-report/wrap above ~4 GiB or include shared memory; " +
                                "use Task Manager/dxdiag for exact dedicated VRAM)");
                            if (width > 0 && height > 0)
                            {
                                detail.Append(" · mode ").Append(width).Append("x").Append(height);
                                if (refresh > 0) detail.Append(" @ ").Append(refresh).Append(" Hz");
                            }
                            if (errorCode != 0)
                                detail.Append(" · Device Manager problem code ").Append(errorCode);
                            results.Add(Make("GPU", "GPU inventory / driver", status,
                                string.IsNullOrEmpty(statusText) ? "unknown" : statusText,
                                detail.ToString(), watch));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                results.Add(Make("GPU", "GPU inventory / driver",
                    HardwareDiagnosticsHelper.Status.Info, "not available",
                    "Win32_VideoController query failed: " + ex.Message, watch));
            }
            if (!any && results.Count == 0)
            {
                results.Add(Make("GPU", "GPU inventory / driver",
                    HardwareDiagnosticsHelper.Status.Info, "not exposed",
                    "Win32_VideoController returned no display adapter (possible in a VM " +
                    "without a display device). This is not by itself a failure.", watch));
            }
            watch.Stop();
            return results;
        }

        // ------------------------------------------------------------------ 2D render smoke

        /// <summary>
        /// Bounded offscreen GDI+ drawing benchmark. This exercises the
        /// System.Drawing 2D pipeline only; it must never be described as a
        /// GPU stress or compute test.
        /// </summary>
        internal static HardwareDiagnosticsHelper.DiagnosticResult Render2DSmoke(
            int seconds, CancellationToken cancellationToken)
        {
            Stopwatch watch = Stopwatch.StartNew();
            seconds = Math.Max(1, Math.Min(15, seconds));
            long frames = 0;
            try
            {
                using (Bitmap bitmap = new Bitmap(640, 360))
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    DateTime deadlineUtc = DateTime.UtcNow.AddSeconds(seconds);
                    int tick = 0;
                    while (DateTime.UtcNow < deadlineUtc &&
                           !cancellationToken.IsCancellationRequested)
                    {
                        graphics.Clear(Color.FromArgb(20, 23, 31));
                        for (int i = 0; i < 64; i++)
                        {
                            int x = (tick * 7 + i * 37) % 600;
                            int y = (tick * 5 + i * 23) % 320;
                            using (SolidBrush brush = new SolidBrush(
                                Color.FromArgb(120, 56 + (i % 8) * 24, 189, 248)))
                            {
                                graphics.FillEllipse(brush, x, y, 40, 40);
                            }
                            using (Pen pen = new Pen(Color.FromArgb(160, 167, 139, 250), 2f))
                            {
                                graphics.DrawRectangle(pen, x, y, 40, 40);
                            }
                        }
                        frames++;
                        tick++;
                    }
                    // Force the final surface to be materialised/read back so
                    // a silently deferred draw cannot fake a pass.
                    Color probe = bitmap.GetPixel(10, 10);
                    if (probe.A == 0 && frames == 0)
                        throw new InvalidOperationException("Offscreen bitmap stayed empty.");
                }
            }
            catch (Exception ex)
            {
                watch.Stop();
                return Make("GPU", "2D render smoke (GDI+, not GPU stress)",
                    HardwareDiagnosticsHelper.Status.Fail, ex.GetType().Name,
                    "Offscreen GDI+ rendering failed: " + ex.Message, watch);
            }
            watch.Stop();
            if (cancellationToken.IsCancellationRequested)
            {
                return Make("GPU", "2D render smoke (GDI+, not GPU stress)",
                    HardwareDiagnosticsHelper.Status.Skipped, "cancelled",
                    "Test cancelled by operator.", watch);
            }
            double fps = frames / Math.Max(0.001, watch.Elapsed.TotalSeconds);
            // Any-fps PASS was fake: a slideshow is not a healthy GPU.
            HardwareDiagnosticsHelper.Status smokeStatus =
                fps < 5 ? HardwareDiagnosticsHelper.Status.Fail :
                fps < 15 ? HardwareDiagnosticsHelper.Status.Warn :
                HardwareDiagnosticsHelper.Status.Pass;
            return Make("GPU", "2D render smoke (GDI+, not GPU stress)",
                smokeStatus,
                fps.ToString("0", CultureInfo.InvariantCulture) + " frames/s (640x360 offscreen; <5 FAIL, <15 WARN - 2D smoke only, not a GPU benchmark)",
                frames.ToString("N0", CultureInfo.InvariantCulture) +
                " GDI+ frames drawn to an offscreen Bitmap in " +
                watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) +
                " s. This verifies the 2D drawing pipeline only; it is NOT a GPU " +
                "stress/compute test and says nothing about 3D, thermals, or VRAM health.",
                watch);
        }

        // ------------------------------------------------------------------ peripherals presence

        internal static List<HardwareDiagnosticsHelper.DiagnosticResult> PeripheralPresence()
        {
            List<HardwareDiagnosticsHelper.DiagnosticResult> results =
                new List<HardwareDiagnosticsHelper.DiagnosticResult>();
            Stopwatch watch = Stopwatch.StartNew();
            results.Add(PresenceRow("Peripherals", "Keyboard presence",
                "SELECT Name, Status FROM Win32_Keyboard", watch,
                "No keyboard reported by Win32_Keyboard. On a laptop this can mean a " +
                "driver/ribbon fault; on a headless/VM host it may be expected."));
            results.Add(PresenceRow("Peripherals", "Mouse / pointing device presence",
                "SELECT Name, Status FROM Win32_PointingDevice", watch,
                "No pointing device reported by Win32_PointingDevice."));
            results.Add(PresenceRow("Peripherals", "Audio device presence",
                "SELECT Name, Status FROM Win32_SoundDevice", watch,
                "No sound device reported by Win32_SoundDevice. Check the audio driver " +
                "and Windows Audio service; presence here does not prove speakers work - " +
                "use the guided tone test in this tab."));
            results.Add(PresenceRow("Peripherals", "Printer presence",
                "SELECT Name, PrinterStatus FROM Win32_Printer", watch,
                "No printer reported by Win32_Printer (normal if none is installed). " +
                "Presence does not prove paper/ink/network reachability."));
            results.Add(CameraPresence(watch));
            watch.Stop();
            return results;
        }

        static HardwareDiagnosticsHelper.DiagnosticResult PresenceRow(
            string category, string test, string query, Stopwatch watch, string noneDetail)
        {
            List<string> names = new List<string>();
            bool anyError = false;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            string name = SafeString(row["Name"]);
                            if (!string.IsNullOrEmpty(name) && !names.Contains(name))
                                names.Add(name);
                            // Status exists on keyboard/pointing/sound rows;
                            // Win32_Printer uses PrinterStatus instead, so a
                            // missing property must not throw the row away.
                            string statusText = string.Empty;
                            try { statusText = SafeString(row["Status"]); }
                            catch { statusText = string.Empty; }
                            if (!string.IsNullOrEmpty(statusText) &&
                                !statusText.Equals("OK", StringComparison.OrdinalIgnoreCase))
                                anyError = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                return Make(category, test, HardwareDiagnosticsHelper.Status.Info,
                    "not available", "WMI query failed: " + ex.Message, watch);
            }
            if (names.Count == 0)
            {
                return Make(category, test, HardwareDiagnosticsHelper.Status.Info,
                    "none reported", noneDetail, watch);
            }
            return Make(category, test,
                anyError ? HardwareDiagnosticsHelper.Status.Warn
                         : HardwareDiagnosticsHelper.Status.Info,
                names.Count + " device(s)",
                string.Join("; ", names.ToArray()) +
                (anyError ? " · at least one device reports a non-OK status - check Device Manager."
                          : string.Empty),
                watch);
        }

        static HardwareDiagnosticsHelper.DiagnosticResult CameraPresence(Stopwatch watch)
        {
            List<string> names = new List<string>();
            bool anyError = false;
            try
            {
                // Presence only: PNPClass Camera (Windows 10 1709+ camera
                // class) or Image (legacy imaging/still-image class). No
                // capture API is called and no media is accessed.
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, Status, PNPClass, ConfigManagerErrorCode FROM Win32_PnPEntity " +
                    "WHERE PNPClass = 'Camera' OR PNPClass = 'Image'"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            string name = SafeString(row["Name"]);
                            if (!string.IsNullOrEmpty(name) && !names.Contains(name))
                                names.Add(name);
                            if (SafeInt(row["ConfigManagerErrorCode"], 0) != 0)
                                anyError = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                return Make("Peripherals", "Camera presence (no capture)",
                    HardwareDiagnosticsHelper.Status.Info, "not available",
                    "Win32_PnPEntity camera query failed: " + ex.Message, watch);
            }
            if (names.Count == 0)
            {
                return Make("Peripherals", "Camera presence (no capture)",
                    HardwareDiagnosticsHelper.Status.Info, "none reported",
                    "No Camera/Image-class PnP device reported. The camera may be " +
                    "disabled in firmware/privacy settings, absent, or exposed under " +
                    "another class. No image was captured by this check.", watch);
            }
            return Make("Peripherals", "Camera presence (no capture)",
                anyError ? HardwareDiagnosticsHelper.Status.Warn
                         : HardwareDiagnosticsHelper.Status.Info,
                names.Count + " device(s)",
                string.Join("; ", names.ToArray()) +
                " · presence/status only - no photo or video was captured. " +
                "Confirm the picture in the Windows Camera app with the user's consent." +
                (anyError ? " At least one device has a Device Manager problem code." : string.Empty),
                watch);
        }

        /// <summary>
        /// Plays one short test tone through the default sound device.
        /// Console.Beep(frequency, duration) is documented for .NET
        /// Framework; from Windows 7 it depends on the default sound device.
        /// Blocks for the tone duration, so callers run it off the UI thread.
        /// Returns null on success, otherwise the error message. Hearing the
        /// tone is confirmed by the operator in the panel (guided pass/fail).
        /// </summary>
        internal static string PlayTestTone()
        {
            try
            {
                Console.Beep(880, 350);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        // ------------------------------------------------------------------ sensor summary (Dashboard strip)

        /// <summary>
        /// One-line honest sensor summary for the Dashboard live tab.
        /// GPU identity comes from Win32_VideoController; battery reuses the
        /// existing BatteryHealth probe; fan/GPU-utilization/GPU-temperature
        /// are N/A with reasons (no documented interface for this app type).
        /// CPU/disk temperature, when firmware exposes it, already lives on
        /// the Overview tab - this strip points there instead of duplicating
        /// a second, possibly contradictory probe.
        /// </summary>
        /// <summary>One compact hardware chip for the Dashboard:
        /// short label + short value on the chip itself; the full
        /// technical explanation lives ONLY in the hover tooltip
        /// (owner screenshot: long red hardware text wrapped over
        /// the dashboard). Values are real probe results or honest
        /// N/A - never estimated.</summary>
        internal sealed class SensorChip {
            public string Label { get; set; }
            public string Value { get; set; }
            public string Tooltip { get; set; }
        }

        internal static List<SensorChip> SensorChips()
        {
            string gpuValue = "N/A";
            string gpuTip = "GPU: not exposed by Win32_VideoController on this machine.";
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, DriverVersion FROM Win32_VideoController"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            string name = SafeString(row["Name"]);
                            if (!string.IsNullOrEmpty(name))
                            {
                                gpuValue = Shorten(name, 30);
                                gpuTip = "GPU: " + name + " \u00b7 driver " +
                                    OrUnknown(SafeString(row["DriverVersion"])) +
                                    " (Win32_VideoController). GPU utilization/temperature: " +
                                    "N/A - no documented interface for a .NET 4.8 app " +
                                    "without vendor/kernel drivers; never estimated.";
                                break;
                            }
                        }
                    }
                }
            }
            catch
            {
                gpuTip = "GPU query failed (see Diagnostics > GPU tab for detail).";
            }

            string batteryValue = "N/A";
            string batteryTip = "Battery: no battery / not exposed on this machine " +
                "(desktop or VM). Charge and wear come from the existing BatteryHealth probe.";
            try
            {
                foreach (HardwareDiagnosticsHelper.DiagnosticResult r in
                         HardwareDiagnosticsHelper.BatteryHealth())
                {
                    if (r.TestName == "Current charge" &&
                        !string.IsNullOrEmpty(r.Metric))
                    {
                        batteryValue = Shorten(r.Metric, 14);
                        batteryTip = "Battery charge: " + r.Metric +
                            ". See Hardware tab for wear/health detail.";
                        break;
                    }
                    if (r.TestName == "Battery wear" &&
                        r.ResultStatus != HardwareDiagnosticsHelper.Status.Info &&
                        !string.IsNullOrEmpty(r.Metric))
                    {
                        batteryValue = Shorten(r.Metric, 14);
                        batteryTip = "Battery: " + r.Metric +
                            ". See Hardware tab for charge/health detail.";
                    }
                }
            }
            catch
            {
                batteryTip = "Battery query failed; see Hardware tab for detail.";
            }

            return new List<SensorChip>
            {
                new SensorChip { Label = "GPU", Value = gpuValue, Tooltip = gpuTip },
                new SensorChip { Label = "Battery", Value = batteryValue, Tooltip = batteryTip },
                new SensorChip
                {
                    Label = "Temp", Value = "N/A",
                    Tooltip = "Temperature: see the Overview tab (disk/ACPI sensor " +
                        "when firmware exposes it, otherwise N/A - never estimated)."
                },
                new SensorChip
                {
                    Label = "Fan", Value = "N/A",
                    Tooltip = "Fan: N/A - no documented fan interface for a .NET 4.8 " +
                        "app without vendor/kernel drivers; never estimated."
                }
            };
        }

        static string Shorten(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return "N/A";
            string t = text.Replace("\r", " ").Replace("\n", " ").Trim();
            return t.Length <= max ? t : t.Substring(0, Math.Max(1, max - 1)) + "\u2026";
        }

        /// <summary>Short one-line summary kept for any existing
        /// caller; the Dashboard itself renders SensorChips().</summary>
        internal static string SensorSummary()
        {
            List<string> parts = new List<string>();
            foreach (SensorChip chip in SensorChips())
                parts.Add(chip.Label + ": " + chip.Value);
            return string.Join("  |  ", parts.ToArray());
        }

        // ------------------------------------------------------------------ shared helpers

        static string OrUnknown(string value)
        {
            return string.IsNullOrEmpty(value) ? "unknown" : value;
        }

        static string FormatWmiDate(string value)
        {
            if (string.IsNullOrEmpty(value)) return "date unknown";
            try
            {
                DateTime parsed = ManagementDateTimeConverter.ToDateTime(value);
                return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            catch { return value; }
        }

        static string SafeString(object value)
        {
            return value == null ? string.Empty
                : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        static int SafeInt(object value, int fallback)
        {
            try { return value == null ? fallback : Convert.ToInt32(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        static long SafeLong(object value, long fallback)
        {
            try { return value == null ? fallback : Convert.ToInt64(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }
    }
}
