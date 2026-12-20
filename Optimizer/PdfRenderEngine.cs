using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// The only place that touches the native PDFium renderer
    /// (pdfium.dll, pinned build 161.0.8206, BSD-3-Clause/Apache-2.0;
    /// see tools/pdfium-release.json and LICENSES/PDFIUM-LICENSES.txt).
    /// PDFium is the "eyes" for the visual PDF editor: it renders pages
    /// to bitmaps. Writing stays in PdfEngine (PDFsharp); PDFium never
    /// modifies files. PDFium is not thread-safe, so every native call
    /// is serialized through one lock. If pdfium.dll is missing or the
    /// process is 32-bit, Open returns an honest error and the rest of
    /// the app is unaffected.
    /// </summary>
    internal static class PdfRenderEngine {
        static readonly object Gate = new object();
        static bool _initialized;
        static string _initError;

        internal sealed class Document : IDisposable {
            IntPtr _doc;
            GCHandle _pinned;
            internal int PageCount { get; private set; }
            internal string Error { get; private set; }

            internal Document(string path, string password)
            {
                lock (Gate)
                {
                    string initError = EnsureInitializedLocked();
                    if (initError != null) { Error = initError; return; }
                    byte[] bytes;
                    try { bytes = File.ReadAllBytes(path); }
                    catch (Exception ex) { Error = ex.Message; return; }
                    if (bytes.Length == 0)
                    {
                        Error = "The file is empty, not a PDF.";
                        return;
                    }
                    _pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                    byte[] passwordBytes = string.IsNullOrEmpty(password)
                        ? null
                        : Encoding.UTF8.GetBytes(password + "\0");
                    _doc = FPDF_LoadMemDocument64(
                        _pinned.AddrOfPinnedObject(),
                        (UIntPtr)bytes.Length, passwordBytes);
                    if (_doc == IntPtr.Zero)
                    {
                        uint code = FPDF_GetLastError();
                        Error = DescribeError(code);
                        NeedsPassword = code == 4; // FPDF_ERR_PASSWORD
                        FreePinned();
                        return;
                    }
                    PageCount = FPDF_GetPageCount(_doc);
                    if (PageCount <= 0)
                    {
                        Error = "The PDF contains no pages.";
                        CloseLocked();
                    }
                }
            }

            internal bool NeedsPassword { get; private set; }

            /// <summary>
            /// Renders a 0-based page at the given DPI, optionally with an
            /// extra clockwise view rotation (0/90/180/270) on top of the
            /// page's stored rotation. Returns null and sets error on
            /// failure. Caller owns and must dispose the bitmap.
            /// </summary>
            internal Bitmap RenderPage(int pageIndex, float dpi,
                int extraRotationDegrees, out string error)
            {
                error = null;
                if (_doc == IntPtr.Zero)
                {
                    error = Error ?? "No PDF is open.";
                    return null;
                }
                if (pageIndex < 0 || pageIndex >= PageCount)
                {
                    error = "Page is outside the document.";
                    return null;
                }
                int rotate = ((extraRotationDegrees % 360) + 360) % 360 / 90;
                lock (Gate)
                {
                    IntPtr page = FPDF_LoadPage(_doc, pageIndex);
                    if (page == IntPtr.Zero)
                    {
                        error = "Could not load page " + (pageIndex + 1) +
                            " (" + DescribeError(FPDF_GetLastError()) + ").";
                        return null;
                    }
                    try
                    {
                        // Width/height already reflect the page's stored
                        // /Rotate; only the extra view rotation swaps them.
                        float widthPt = FPDF_GetPageWidthF(page);
                        float heightPt = FPDF_GetPageHeightF(page);
                        if (widthPt <= 0 || heightPt <= 0)
                        {
                            error = "Page " + (pageIndex + 1) +
                                " has no readable size.";
                            return null;
                        }
                        float scale = dpi / 72f;
                        int width = Math.Max(1,
                            (int)Math.Round(widthPt * scale));
                        int height = Math.Max(1,
                            (int)Math.Round(heightPt * scale));
                        if (rotate == 1 || rotate == 3)
                        {
                            int swap = width; width = height; height = swap;
                        }
                        // Hard caps so a huge page at high zoom cannot
                        // request gigabytes: 8000 px per side, 40 MP total.
                        const int maxSide = 8000;
                        const long maxPixels = 40L * 1000 * 1000;
                        if (width > maxSide || height > maxSide ||
                            (long)width * height > maxPixels)
                        {
                            double shrink = Math.Min(
                                (double)maxSide / Math.Max(width, height),
                                Math.Sqrt((double)maxPixels /
                                    ((double)width * height)));
                            width = Math.Max(1, (int)(width * shrink));
                            height = Math.Max(1, (int)(height * shrink));
                        }
                        Bitmap bitmap = new Bitmap(width, height,
                            PixelFormat.Format32bppRgb);
                        BitmapData data = bitmap.LockBits(
                            new Rectangle(0, 0, width, height),
                            ImageLockMode.WriteOnly,
                            PixelFormat.Format32bppRgb);
                        IntPtr pdfBitmap = IntPtr.Zero;
                        try
                        {
                            // Format 3 = BGRx, matching Format32bppRgb.
                            pdfBitmap = FPDFBitmap_CreateEx(width, height, 3,
                                data.Scan0, data.Stride);
                            if (pdfBitmap == IntPtr.Zero)
                            {
                                error = "Not enough memory to render page " +
                                    (pageIndex + 1) + ".";
                                bitmap.Dispose();
                                return null;
                            }
                            FPDFBitmap_FillRect(pdfBitmap, 0, 0, width,
                                height, 0xFFFFFFFFu);
                            // rotate is the EXTRA view rotation only;
                            // PDFium already applies the stored /Rotate.
                            // Flag 0x01 = render annotations.
                            FPDF_RenderPageBitmap(pdfBitmap, page, 0, 0,
                                width, height, rotate, 0x01);
                        }
                        finally
                        {
                            if (pdfBitmap != IntPtr.Zero)
                                FPDFBitmap_Destroy(pdfBitmap);
                            bitmap.UnlockBits(data);
                        }
                        return bitmap;
                    }
                    catch (Exception ex)
                    {
                        error = ex.Message;
                        return null;
                    }
                    finally { FPDF_ClosePage(page); }
                }
            }

            /// <summary>Page size in points, display orientation.</summary>
            internal bool TryGetPageSize(int pageIndex,
                out float widthPt, out float heightPt)
            {
                widthPt = 0; heightPt = 0;
                if (_doc == IntPtr.Zero || pageIndex < 0 ||
                    pageIndex >= PageCount)
                    return false;
                lock (Gate)
                {
                    IntPtr page = FPDF_LoadPage(_doc, pageIndex);
                    if (page == IntPtr.Zero) return false;
                    try
                    {
                        widthPt = FPDF_GetPageWidthF(page);
                        heightPt = FPDF_GetPageHeightF(page);
                        return widthPt > 0 && heightPt > 0;
                    }
                    finally { FPDF_ClosePage(page); }
                }
            }

            void FreePinned()
            {
                if (_pinned.IsAllocated) _pinned.Free();
            }

            void CloseLocked()
            {
                if (_doc != IntPtr.Zero)
                {
                    FPDF_CloseDocument(_doc);
                    _doc = IntPtr.Zero;
                }
                FreePinned();
            }

            public void Dispose()
            {
                lock (Gate) { CloseLocked(); }
            }
        }

        static string EnsureInitializedLocked()
        {
            if (_initialized) return _initError;
            _initialized = true;
            if (!Environment.Is64BitProcess)
            {
                _initError = "The visual PDF editor needs 64-bit Windows " +
                    "(this process is running as 32-bit). All other PDF " +
                    "tools still work.";
                return _initError;
            }
            string dllPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "pdfium.dll");
            if (!File.Exists(dllPath))
            {
                _initError = "pdfium.dll was not found next to the app, " +
                    "so the visual PDF editor is unavailable. All other " +
                    "PDF tools still work.";
                return _initError;
            }
            try { FPDF_InitLibrary(); }
            catch (Exception ex)
            {
                _initError = "Could not load pdfium.dll: " + ex.Message +
                    " The visual PDF editor is unavailable; all other " +
                    "PDF tools still work.";
            }
            return _initError;
        }

        static string DescribeError(uint code)
        {
            switch (code)
            {
                case 0: return "No error.";
                case 2: return "File not found or could not be opened.";
                case 3: return "Not a PDF file, or the file is corrupted.";
                case 4: return "A password is required, or the password " +
                    "is incorrect.";
                case 5: return "Unsupported PDF security scheme.";
                case 6: return "Page not found or page content error.";
                default: return "PDFium error " + code + ".";
            }
        }

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern void FPDF_InitLibrary();

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr FPDF_LoadMemDocument64(IntPtr data,
            UIntPtr size, byte[] password);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern uint FPDF_GetLastError();

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int FPDF_GetPageCount(IntPtr document);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr FPDF_LoadPage(IntPtr document, int pageIndex);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern float FPDF_GetPageWidthF(IntPtr page);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern float FPDF_GetPageHeightF(IntPtr page);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page,
            int startX, int startY, int sizeX, int sizeY, int rotate,
            int flags);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr FPDFBitmap_CreateEx(int width, int height,
            int format, IntPtr firstScan, int stride);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int FPDFBitmap_FillRect(IntPtr bitmap, int left,
            int top, int width, int height, uint color);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern void FPDFBitmap_Destroy(IntPtr bitmap);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern void FPDF_ClosePage(IntPtr page);

        [DllImport("pdfium.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern void FPDF_CloseDocument(IntPtr document);
    }
}
