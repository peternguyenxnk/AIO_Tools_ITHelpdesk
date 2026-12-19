using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Screenshot capture + annotation primitives for the Utilities tab
    /// (v1.0.3 Preview). Capture uses Graphics.CopyFromScreen (Microsoft
    /// Learn, System.Drawing) over SystemInformation.VirtualScreen so
    /// multi-monitor layouts (including negative origins) are handled.
    /// The global hotkey is opt-in only and uses user32 RegisterHotKey /
    /// UnregisterHotKey with WM_HOTKEY (0x0312); registration failure
    /// (another app owns the combination) is reported, never forced.
    /// History thumbnails are local PNG files under the app-data folder;
    /// nothing is uploaded anywhere.
    /// </summary>
    internal static class ScreenshotHelper {
        internal const int WmHotkey = 0x0312;
        internal const int HotkeyId = 0xA101; // within 0x0000-0xBFFF application range
        const uint ModAlt = 0x0001;
        const uint ModControl = 0x0002;
        const uint ModShift = 0x0004;
        const uint ModNoRepeat = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetWindowRect(IntPtr hWnd, out NativeRect lpRect);

        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        internal sealed class HotkeyChoice {
            public string Label;
            public uint Modifiers;
            public Keys Key;
        }

        internal static HotkeyChoice[] HotkeyChoices()
        {
            return new[]
            {
                new HotkeyChoice { Label = "Ctrl + Shift + S",
                    Modifiers = ModControl | ModShift, Key = Keys.S },
                new HotkeyChoice { Label = "Ctrl + Alt + S",
                    Modifiers = ModControl | ModAlt, Key = Keys.S },
                new HotkeyChoice { Label = "Ctrl + Shift + P",
                    Modifiers = ModControl | ModShift, Key = Keys.P },
                new HotkeyChoice { Label = "Ctrl + Alt + P",
                    Modifiers = ModControl | ModAlt, Key = Keys.P },
            };
        }

        /// <summary>
        /// Registers the opt-in global hotkey on a window handle.
        /// Returns null on success, or a beginner-readable conflict message.
        /// </summary>
        internal static string TryRegisterHotkey(IntPtr handle, HotkeyChoice choice)
        {
            if (handle == IntPtr.Zero) return "Window is not ready yet; try again.";
            UnregisterHotKey(handle, HotkeyId);
            bool ok = RegisterHotKey(handle, HotkeyId,
                choice.Modifiers | ModNoRepeat, (uint)choice.Key);
            if (ok) return null;
            int error = Marshal.GetLastWin32Error();
            return "Could not register " + choice.Label + " (Windows error " +
                error.ToString(CultureInfo.InvariantCulture) +
                "). Another app probably already uses this combination - " +
                "pick a different one. Nothing was changed.";
        }

        internal static void UnregisterHotkey(IntPtr handle)
        {
            if (handle != IntPtr.Zero) UnregisterHotKey(handle, HotkeyId);
        }

        /// <summary>Captures a screen rectangle (virtual-screen coordinates). Caller disposes.</summary>
        internal static Bitmap CaptureRectangle(Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                throw new ArgumentException("Capture area is empty.");
            Bitmap bmp = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size,
                    CopyPixelOperation.SourceCopy);
            }
            return bmp;
        }

        /// <summary>Captures all monitors (the whole virtual screen). Caller disposes.</summary>
        internal static Bitmap CaptureFullScreen()
        {
            return CaptureRectangle(SystemInformation.VirtualScreen);
        }

        /// <summary>
        /// Captures the current foreground window rectangle. With a delay the
        /// user can switch to the target window first. Caller disposes;
        /// returns null + error when no usable window is in front.
        /// </summary>
        internal static Bitmap CaptureForegroundWindow(out string error)
        {
            error = null;
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
            {
                error = "No foreground window found. Click the target window, then capture again.";
                return null;
            }
            NativeRect rect;
            if (!GetWindowRect(hwnd, out rect))
            {
                error = "Could not read the foreground window position.";
                return null;
            }
            Rectangle bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            bounds.Intersect(SystemInformation.VirtualScreen);
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                error = "The foreground window is outside the visible screen area.";
                return null;
            }
            return CaptureRectangle(bounds);
        }

        /// <summary>
        /// Pixelates (mosaic-blurs) a rectangle in place - the safe way to
        /// hide passwords, keys and personal data before sharing a
        /// screenshot. Downscale then upscale with nearest-neighbour so the
        /// original pixels are destroyed, not just covered.
        /// </summary>
        internal static void Pixelate(Bitmap bitmap, Rectangle area, int blockSize)
        {
            Rectangle clipped = Rectangle.Intersect(area,
                new Rectangle(0, 0, bitmap.Width, bitmap.Height));
            if (clipped.Width <= 0 || clipped.Height <= 0) return;
            int smallW = Math.Max(1, clipped.Width / Math.Max(2, blockSize));
            int smallH = Math.Max(1, clipped.Height / Math.Max(2, blockSize));
            using (Bitmap small = new Bitmap(smallW, smallH, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(small))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(bitmap,
                        new Rectangle(0, 0, smallW, smallH), clipped, GraphicsUnit.Pixel);
                }
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(small, clipped,
                        new Rectangle(0, 0, smallW, smallH), GraphicsUnit.Pixel);
                }
            }
        }

        /// <summary>Saves PNG or JPEG (quality 92). Never overwrites: returns the unique path used.</summary>
        internal static string SaveImage(Bitmap bitmap, string desiredPath)
        {
            string path = PdfToolsHelper.UniquePath(desiredPath);
            string ext = (Path.GetExtension(path) ?? string.Empty).ToLowerInvariant();
            if (ext == ".jpg" || ext == ".jpeg")
            {
                byte[] jpeg = ImageCompressionHelper.EncodeBitmapAsJpeg(bitmap, 92);
                File.WriteAllBytes(path, jpeg);
            }
            else
            {
                bitmap.Save(path, ImageFormat.Png);
            }
            return path;
        }

        // ------------------------------------------------------------------
        // Local history (thumbnails + full PNGs, app-data only)
        // ------------------------------------------------------------------

        internal static string HistoryFolder
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "screenshots"); }
        }

        /// <summary>Adds a capture to local history, keeping the newest 30. Returns the file path.</summary>
        internal static string AddToHistory(Bitmap bitmap)
        {
            Directory.CreateDirectory(HistoryFolder);
            string name = "capture_" +
                DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".png";
            string path = PdfToolsHelper.UniquePath(Path.Combine(HistoryFolder, name));
            bitmap.Save(path, ImageFormat.Png);
            TrimHistory(30);
            return path;
        }

        static void TrimHistory(int keep)
        {
            try
            {
                string[] files = Directory.GetFiles(HistoryFolder, "capture_*.png");
                if (files.Length <= keep) return;
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Length - keep; i++)
                {
                    try { File.Delete(files[i]); }
                    catch (IOException) { /* a locked history file is kept */ }
                    catch (UnauthorizedAccessException) { /* kept */ }
                }
            }
            catch (IOException) { /* history trimming is best-effort */ }
            catch (UnauthorizedAccessException) { /* best-effort */ }
        }

        /// <summary>Deletes every local history capture. Returns
        /// (deleted, failed) so the UI can report honestly.</summary>
        internal static int[] ClearHistory()
        {
            int deleted = 0, failed = 0;
            try
            {
                if (Directory.Exists(HistoryFolder))
                {
                    foreach (string f in Directory.GetFiles(HistoryFolder, "capture_*.png"))
                    {
                        try { File.Delete(f); deleted++; }
                        catch { failed++; }
                    }
                }
            }
            catch { failed++; }
            return new[] { deleted, failed };
        }

        /// <summary>Newest-first history file paths (local only).</summary>
        internal static List<string> HistoryFiles()
        {
            List<string> files = new List<string>();
            try
            {
                if (!Directory.Exists(HistoryFolder)) return files;
                files.AddRange(Directory.GetFiles(HistoryFolder, "capture_*.png"));
                files.Sort(StringComparer.OrdinalIgnoreCase);
                files.Reverse();
            }
            catch (IOException) { /* return what we have */ }
            catch (UnauthorizedAccessException) { /* return what we have */ }
            return files;
        }
    }
}
