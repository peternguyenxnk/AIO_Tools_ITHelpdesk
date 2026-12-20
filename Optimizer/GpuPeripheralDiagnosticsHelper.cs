using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Management;
using System.Media;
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

        // ------------------------------------------------------------------ speaker test

        /// <summary>Which output channel(s) the speaker test drives.</summary>
        internal enum SpeakerChannel { Left, Right, Both }

        // 44.1 kHz 16-bit stereo PCM generated in memory (no assets, no
        // dependency). Peak amplitude 0.25 of full scale = about -12 dBFS,
        // so the tone stays well below clipping even with Windows/app
        // volume at maximum; it is still clearly audible at normal volume.
        // Each pulse has a 15 ms raised-cosine fade in/out so there is no
        // click at the edges. Channel identification is redundant on
        // purpose: Left = 440 Hz, two pulses; Right = 1 kHz, three
        // pulses; Both = 440 Hz then 1 kHz in both channels at once.
        // Frames are interleaved L,R,L,R...; the silent channel of a
        // Left/Right test is exactly zero. On a mono device or with mono
        // audio enabled in Windows, every channel is down-mixed to the
        // same speaker, so left/right cannot be separated there - the
        // panel status says so instead of claiming a channel result.
        const int SpeakerSampleRate = 44100;
        const double SpeakerPeakAmplitude = 0.25;
        const int SpeakerFadeMs = 15;

        static readonly object SpeakerLock = new object();
        static SoundPlayer _speakerPlayer;

        // Segment tables: { frequency Hz (0 = silence), duration ms }.
        static int[,] SpeakerSegments(SpeakerChannel channel)
        {
            if (channel == SpeakerChannel.Left)
                return new int[,] { { 440, 300 }, { 0, 180 }, { 440, 300 } };
            if (channel == SpeakerChannel.Right)
                return new int[,] { { 1000, 220 }, { 0, 140 }, { 1000, 220 },
                                    { 0, 140 }, { 1000, 220 } };
            return new int[,] { { 440, 350 }, { 0, 180 }, { 1000, 350 } };
        }

        internal static int SpeakerTestDurationMs(SpeakerChannel channel)
        {
            int[,] segments = SpeakerSegments(channel);
            int total = 0;
            for (int i = 0; i < segments.GetLength(0); i++) total += segments[i, 1];
            return total;
        }

        /// <summary>Builds the complete stereo WAV for one channel test.</summary>
        internal static byte[] BuildSpeakerTestWav(SpeakerChannel channel)
        {
            int[,] segments = SpeakerSegments(channel);
            int totalFrames = SpeakerTestDurationMs(channel) * SpeakerSampleRate / 1000;
            int dataBytes = totalFrames * 4; // 2 channels x 16 bit
            byte[] wav = new byte[44 + dataBytes];
            WriteAscii(wav, 0, "RIFF");
            WriteInt32(wav, 4, 36 + dataBytes);
            WriteAscii(wav, 8, "WAVEfmt ");
            WriteInt32(wav, 16, 16);                    // fmt chunk size
            WriteInt16(wav, 20, 1);                     // PCM
            WriteInt16(wav, 22, 2);                     // stereo
            WriteInt32(wav, 24, SpeakerSampleRate);
            WriteInt32(wav, 28, SpeakerSampleRate * 4); // byte rate
            WriteInt16(wav, 32, 4);                     // block align
            WriteInt16(wav, 34, 16);                    // bits per sample
            WriteAscii(wav, 36, "data");
            WriteInt32(wav, 40, dataBytes);

            int fadeFrames = SpeakerFadeMs * SpeakerSampleRate / 1000;
            int frame = 0;
            for (int seg = 0; seg < segments.GetLength(0); seg++)
            {
                int frequency = segments[seg, 0];
                int frames = segments[seg, 1] * SpeakerSampleRate / 1000;
                for (int i = 0; i < frames && frame < totalFrames; i++, frame++)
                {
                    short sample = 0;
                    if (frequency > 0)
                    {
                        double envelope = 1.0;
                        if (i < fadeFrames)
                            envelope = 0.5 - 0.5 * Math.Cos(Math.PI * i / fadeFrames);
                        else if (i >= frames - fadeFrames)
                            envelope = 0.5 - 0.5 * Math.Cos(
                                Math.PI * (frames - 1 - i) / fadeFrames);
                        double value = SpeakerPeakAmplitude * envelope *
                            Math.Sin(2.0 * Math.PI * frequency * i / SpeakerSampleRate);
                        sample = (short)Math.Round(value * 32767.0);
                    }
                    short left = channel == SpeakerChannel.Right ? (short)0 : sample;
                    short right = channel == SpeakerChannel.Left ? (short)0 : sample;
                    int offset = 44 + frame * 4;
                    wav[offset] = (byte)(left & 0xFF);
                    wav[offset + 1] = (byte)((left >> 8) & 0xFF);
                    wav[offset + 2] = (byte)(right & 0xFF);
                    wav[offset + 3] = (byte)((right >> 8) & 0xFF);
                }
            }
            return wav;
        }

        static void WriteAscii(byte[] buffer, int offset, string text)
        {
            for (int i = 0; i < text.Length; i++) buffer[offset + i] = (byte)text[i];
        }

        static void WriteInt16(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        static void WriteInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        /// <summary>
        /// Starts one channel test on the default sound device without
        /// blocking. Returns null on success, otherwise the error message.
        /// Playback ends by itself after SpeakerTestDurationMs; call
        /// StopSpeakerTest to cut it short. Hearing the tone on the
        /// expected side is confirmed by the operator (guided pass/fail).
        /// </summary>
        internal static string StartSpeakerTest(SpeakerChannel channel)
        {
            lock (SpeakerLock)
            {
                try
                {
                    StopSpeakerPlayerLocked();
                    _speakerPlayer = new SoundPlayer(
                        new MemoryStream(BuildSpeakerTestWav(channel)));
                    _speakerPlayer.Load();
                    _speakerPlayer.Play();
                    return null;
                }
                catch (Exception ex)
                {
                    StopSpeakerPlayerLocked();
                    return ex.Message;
                }
            }
        }

        internal static void StopSpeakerTest()
        {
            lock (SpeakerLock) StopSpeakerPlayerLocked();
        }

        static void StopSpeakerPlayerLocked()
        {
            if (_speakerPlayer == null) return;
            try { _speakerPlayer.Stop(); } catch { }
            try { _speakerPlayer.Dispose(); } catch { }
            _speakerPlayer = null;
        }

        /// <summary>
        /// Plays the both-channels test tone and blocks until it ends
        /// (kept for existing callers; the panel uses StartSpeakerTest so
        /// it can offer Stop). Returns null on success, otherwise the
        /// error message.
        /// </summary>
        internal static string PlayTestTone()
        {
            string error = StartSpeakerTest(SpeakerChannel.Both);
            if (error != null) return error;
            Thread.Sleep(SpeakerTestDurationMs(SpeakerChannel.Both));
            return null;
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
