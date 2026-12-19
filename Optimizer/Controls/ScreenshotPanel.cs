using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Screenshot / Capture sub-tab (Utilities, v1.0.3 Preview).
    /// Capture: full screen (all monitors), foreground window, or a region
    /// picked on a dimmed overlay with live dimensions. Annotate: pen,
    /// arrow, rectangle, text, highlighter, pixelate-blur (destroys pixels
    /// under the mosaic - for hiding passwords/keys), with undo.
    /// Copy to clipboard, save PNG/JPG (never overwrites), optional delay,
    /// local history thumbnails, and an opt-in configurable global hotkey
    /// (default OFF; conflict is reported, never forced).
    /// Logic lives in ScreenshotHelper; this file is UI + canvas only.
    /// </summary>
    public sealed class ScreenshotPanel : UserControl, IThemeable {
        enum Tool { Pen, Arrow, Rectangle, Text, Highlight, Pixelate }

        readonly ToolTip _toolTip = new ToolTip();
        readonly Stack<Bitmap> _undo = new Stack<Bitmap>();
        Bitmap _image;
        Canvas _canvas;
        Label _status;
        ComboBox _delayCombo;
        ComboBox _toolCombo;
        ComboBox _colorCombo;
        TextBox _textBox;
        CheckBox _hotkeyCheck;
        ComboBox _hotkeyCombo;
        FlowLayoutPanel _historyBar;
        CheckBox _historyOptIn;
        bool _capturing;

        public ScreenshotPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            RefreshHistory();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(42, 42, 42, 0, 92, 30);

            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            FluentButton fullBtn = PanelUi.Button(I18n.T("Capture Full Screen"), 210,
                ButtonKind.Primary, () => CaptureAsync("full"));
            FluentButton windowBtn = PanelUi.Button(I18n.T("Capture Active Window"), 230,
                ButtonKind.Standard, () => CaptureAsync("window"));
            FluentButton regionBtn = PanelUi.Button(I18n.T("Capture Region..."), 200,
                ButtonKind.Standard, () => CaptureAsync("region"));
            bar1.Controls.Add(PanelUi.Label(I18n.T("Delay:"), 9.5f, Typography.Weight.Regular, true));
            _delayCombo = PanelUi.Combo(
                new[] { I18n.T("No delay"), I18n.T("2 seconds"), I18n.T("5 seconds"), I18n.T("10 seconds") }, 0, 140);
            Hover(fullBtn,
                "What it does: photographs every monitor at once. This app window is hidden during the shot, then restored.\n" +
                "Caution: everything visible is captured, including notifications - check before sharing.",
                "Chụp toàn bộ màn hình mọi màn hình phụ. Cửa sổ app sẽ ẩn trong lúc chụp rồi hiện lại. Kiểm tra thông báo nhạy cảm trước khi chia sẻ.");
            Hover(windowBtn,
                "What it does: captures the window that is in front when the delay ends. Use a delay, click the target window, and wait.\n" +
                "Caution: with no delay the front window is this app itself.",
                "Chụp cửa sổ đang ở phía trước khi hết thời gian chờ. Hãy chọn độ trễ, bấm vào cửa sổ đích rồi chờ.");
            Hover(regionBtn,
                "What it does: dims the screen so you can drag a rectangle; its pixel size is shown while you drag. Esc cancels, Enter confirms.\n" +
                "Caution: the picture is taken before the overlay appears, so the dimming is never in your screenshot.",
                "Làm mờ màn hình để kéo chọn vùng; kích thước pixel hiện khi kéo. Esc hủy, Enter xác nhận.");
            Hover(_delayCombo,
                "What it does: waits before capturing so you can open a menu or switch windows.",
                "Chờ trước khi chụp để mở menu hoặc chuyển cửa sổ.");
            bar1.Controls.AddRange(new Control[] { fullBtn, windowBtn, regionBtn, _delayCombo });
            root.Controls.Add(bar1, 0, 0);

            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            bar2.Controls.Add(PanelUi.Label(I18n.T("Tool:"), 9.5f, Typography.Weight.Regular, true));
            _toolCombo = PanelUi.Combo(new[]
            {
                I18n.T("Pen (freehand)"), I18n.T("Arrow"), I18n.T("Rectangle"), I18n.T("Text (click to place)"),
                I18n.T("Highlighter"), I18n.T("Pixelate / blur (hide secrets)")
            }, 0, 250);
            bar2.Controls.Add(_toolCombo);
            bar2.Controls.Add(PanelUi.Label(I18n.T("Color:"), 9.5f, Typography.Weight.Regular, true));
            _colorCombo = PanelUi.Combo(
                new[] { I18n.T("Red"), I18n.T("Blue"), I18n.T("Green"), I18n.T("Orange"), I18n.T("Black"), I18n.T("White") }, 0, 120);
            bar2.Controls.Add(_colorCombo);
            _textBox = new TextBox
            {
                Width = Draw.SI(220),
                Height = Draw.SI(30),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            bar2.Controls.Add(_textBox);
            FluentButton undoBtn = PanelUi.Button(I18n.T("Undo"), 100, ButtonKind.Standard, Undo);
            bar2.Controls.Add(undoBtn);
            Hover(_toolCombo,
                "What it does: chooses how dragging on the picture annotates it. Pixelate destroys the pixels under the mosaic - use it over passwords, keys and personal data before sharing.\n" +
                "Caution: annotation edits the captured copy only; Undo steps back one stroke at a time.",
                "Chọn cách chú thích khi kéo trên ảnh. Pixelate phá hủy pixel bên dưới - dùng để che mật khẩu, khóa, dữ liệu cá nhân trước khi chia sẻ.");
            Hover(_textBox,
                "What it does: type the label here, choose the Text tool, then click on the picture to place it.",
                "Nhập nhãn tại đây, chọn công cụ Text, rồi bấm lên ảnh để đặt nhãn.");
            Hover(undoBtn,
                "What it does: removes the last annotation stroke (up to 20 steps).",
                "Hoàn tác nét chú thích gần nhất (tối đa 20 bước).");
            root.Controls.Add(bar2, 0, 1);

            FlowLayoutPanel bar3 = PanelUi.Toolbar();
            FluentButton copyBtn = PanelUi.Button(I18n.T("Copy to Clipboard"), 210,
                ButtonKind.Standard, CopyToClipboard);
            FluentButton savePngBtn = PanelUi.Button(I18n.T("Save PNG..."), 150,
                ButtonKind.Primary, () => SaveAs(".png"));
            FluentButton saveJpgBtn = PanelUi.Button(I18n.T("Save JPG..."), 150,
                ButtonKind.Standard, () => SaveAs(".jpg"));
            _hotkeyCheck = PanelUi.Check(I18n.T("Global hotkey (opt-in)"), false);
            _hotkeyCheck.CheckedChanged += (s, e) => UpdateHotkey();
            string[] hotkeyLabels = new string[ScreenshotHelper.HotkeyChoices().Length];
            for (int i = 0; i < hotkeyLabels.Length; i++)
                hotkeyLabels[i] = ScreenshotHelper.HotkeyChoices()[i].Label;
            _hotkeyCombo = PanelUi.Combo(hotkeyLabels, 0, 170);
            _hotkeyCombo.SelectedIndexChanged += (s, e) =>
            {
                if (_hotkeyCheck.Checked) UpdateHotkey();
            };
            Hover(copyBtn,
                "What it does: copies the annotated picture so you can paste it into a ticket, chat or document (Ctrl+V).",
                "Sao chép ảnh đã chú thích để dán vào ticket, chat hoặc tài liệu (Ctrl+V).");
            Hover(savePngBtn,
                "What it does: saves a PNG (best for text/screenshots). An existing file is never overwritten - a numbered copy is created instead.",
                "Lưu PNG (tốt cho chữ/ảnh chụp màn hình). Không ghi đè tệp cũ.");
            Hover(saveJpgBtn,
                "What it does: saves a JPG quality 92 (smaller, best for photos). An existing file is never overwritten.",
                "Lưu JPG chất lượng 92 (nhỏ hơn, tốt cho ảnh). Không ghi đè tệp cũ.");
            Hover(_hotkeyCheck,
                "What it does: when ON, the chosen key combination starts a region capture from anywhere in Windows, even when this app is not focused.\n" +
                "When OFF (default): no global key is reserved. Caution: if another app already owns the combination, Windows refuses and you will be told - pick a different one.",
                "Khi BẬT, phím tắt đã chọn sẽ chụp vùng từ bất cứ đâu trong Windows. Mặc định TẮT. Nếu app khác đã dùng tổ hợp này, Windows sẽ từ chối và báo cho bạn.");
            _historyOptIn = PanelUi.Check(I18n.T("Save captures to local history (opt-in)"), false);
            FluentButton clearHistoryBtn = PanelUi.Button(I18n.T("Clear History"), 140,
                ButtonKind.Standard, () =>
                {
                    int[] r = ScreenshotHelper.ClearHistory();
                    RefreshHistory();
                    _status.Text = r[1] == 0
                        ? "Local screenshot history cleared (" + r[0] + " file(s) deleted)."
                        : "History clear partial: " + r[0] + " deleted, " + r[1] + " could not be deleted (in use?).";
                });
            Hover(_historyOptIn,
                "What it does: when ON, each capture is also saved as a PNG in the local app-data history (newest 30) so you can reopen it below.\n" +
                "When OFF (default): captures exist only in memory until you copy/save them - nothing is written to history. Caution: history files can contain anything that was on screen; use Clear History to delete them.",
                "Khi BẬT, mỗi ảnh chụp được lưu thêm vào lịch sử cục bộ (30 ảnh mới nhất). Mặc định TẮT: ảnh chỉ ở trong bộ nhớ tới khi bạn sao chép/lưu. Dùng Xóa lịch sử để xóa các tệp này.");
            Hover(clearHistoryBtn,
                "What it does: permanently deletes every PNG in the local screenshot history folder. Saved copies elsewhere are not touched.",
                "Xóa vĩnh viễn mọi PNG trong thư mục lịch sử ảnh chụp cục bộ. Bản đã lưu nơi khác không bị ảnh hưởng.");
            bar3.Controls.AddRange(new Control[]
                { copyBtn, savePngBtn, saveJpgBtn, _hotkeyCheck, _hotkeyCombo, _historyOptIn, clearHistoryBtn });
            root.Controls.Add(bar3, 0, 2);

            _canvas = new Canvas();
            _canvas.StrokeStarted += PushUndo;
            _canvas.StrokeFinished += () =>
            {
                _status.Text = I18n.T("Annotation applied. Undo is available; copy or save when ready.");
            };
            _canvas.PlaceText += point =>
            {
                string text = _textBox.Text.Trim();
                if (text.Length == 0)
                {
                    _status.Text = I18n.T("Type the label text first, then click on the picture.");
                    return;
                }
                PushUndo();
                _canvas.DrawTextAt(point, text, CurrentColor());
            };
            root.Controls.Add(_canvas, 0, 3);

            _historyBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true,
                Margin = new Padding(0)
            };
            root.Controls.Add(_historyBar, 0, 4);

            _status = PanelUi.Label(
                I18n.T("Ready. History is opt-in (off by default): captures stay in memory until you copy/save, unless you tick Save to local history."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 5);
            Controls.Add(root);
            SyncCanvasTool();
            _toolCombo.SelectedIndexChanged += (s, e) => SyncCanvasTool();
            _colorCombo.SelectedIndexChanged += (s, e) => SyncCanvasTool();
        }

        void Hover(Control control, string english, string vietnamese)
        {
            bool vn = OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            _toolTip.SetToolTip(control, I18n.Pick(english, vietnamese));
        }

        Tool CurrentTool()
        {
            switch (_toolCombo.SelectedIndex)
            {
                case 1: return Tool.Arrow;
                case 2: return Tool.Rectangle;
                case 3: return Tool.Text;
                case 4: return Tool.Highlight;
                case 5: return Tool.Pixelate;
                default: return Tool.Pen;
            }
        }

        Color CurrentColor()
        {
            switch (_colorCombo.SelectedIndex)
            {
                case 1: return Color.FromArgb(30, 100, 220);
                case 2: return Color.FromArgb(20, 160, 70);
                case 3: return Color.FromArgb(240, 130, 20);
                case 4: return Color.Black;
                case 5: return Color.White;
                default: return Color.FromArgb(220, 40, 40);
            }
        }

        void SyncCanvasTool()
        {
            _canvas.ToolKind = CurrentTool();
            _canvas.StrokeColor = CurrentColor();
        }

        int DelayMs()
        {
            switch (_delayCombo.SelectedIndex)
            {
                case 1: return 2000;
                case 2: return 5000;
                case 3: return 10000;
                default: return 0;
            }
        }

        async void CaptureAsync(string mode)
        {
            if (_capturing) return;
            AppLog.Info("utilities", "screenshot capture start mode=" + mode);
            _capturing = true;
            Form host = FindForm();
            try
            {
                int delay = DelayMs();
                if (host != null)
                {
                    // Region too: the frozen photo behind the overlay must
                    // not contain this app window.
                    _status.Text = delay > 0
                        ? "Hiding this window; capturing in " + (delay / 1000) + "s - switch to the target now."
                        : "Capturing...";
                    host.Hide();
                    // Let the window actually disappear before the shot.
                    await Task.Delay(Math.Max(250, delay));
                }
                else if (delay > 0)
                {
                    await Task.Delay(delay);
                }

                Bitmap captured = null;
                string error = null;
                if (mode == "full")
                {
                    captured = ScreenshotHelper.CaptureFullScreen();
                }
                else if (mode == "window")
                {
                    captured = ScreenshotHelper.CaptureForegroundWindow(out error);
                }
                else
                {
                    captured = CaptureRegionWithOverlay(out error);
                }

                if (host != null && !host.IsDisposed)
                {
                    host.Show();
                    host.Activate();
                }
                if (captured == null)
                {
                    _status.Text = error ?? "Capture cancelled.";
                    return;
                }
                SetImage(captured);
                string historyNote = "not saved to history (opt-in off)";
                if (_historyOptIn != null && _historyOptIn.Checked)
                {
                    string historyPath = ScreenshotHelper.AddToHistory(_image);
                    historyNote = "local history: " + Path.GetFileName(historyPath);
                }
                AuditChainHelper.Append("ScreenshotCapture",
                    "Captured " + mode + " screenshot " + _image.Width + "x" + _image.Height +
                    " (" + historyNote + ")");
                RefreshHistory();
                _status.Text = "Captured " + _image.Width + "x" + _image.Height +
                    " px. Annotate, pixelate secrets, then copy or save.";
            }
            catch (Exception ex)
            {
                if (host != null && !host.IsDisposed) host.Show();
                _status.Text = "Capture failed: " + ex.Message;
            }
            finally { _capturing = false; }
        }

        /// <summary>
        /// Region pick: photograph first, then show that photo dimmed on a
        /// borderless overlay covering the virtual screen; the chosen
        /// rectangle is cropped from the original photo, so the overlay
        /// itself can never appear in the result.
        /// </summary>
        Bitmap CaptureRegionWithOverlay(out string error)
        {
            error = null;
            Rectangle virtualScreen = SystemInformation.VirtualScreen;
            using (Bitmap full = ScreenshotHelper.CaptureRectangle(virtualScreen))
            using (RegionOverlayForm overlay = new RegionOverlayForm(full, virtualScreen))
            {
                DialogResult overlayResult = overlay.ShowDialog(FindForm());
                Rectangle selectedRegion = overlay.SelectedRegion;
                if (overlayResult != DialogResult.OK ||
                    selectedRegion.Width <= 0 || selectedRegion.Height <= 0)
                {
                    error = "Region capture cancelled.";
                    return null;
                }
                // Overlay client pixels may differ from bitmap pixels under
                // DPI scaling; map the selection back to image coordinates.
                double scaleX = (double)full.Width / Math.Max(1, overlay.ClientSize.Width);
                double scaleY = (double)full.Height / Math.Max(1, overlay.ClientSize.Height);
                Rectangle sel = overlay.SelectedRegion;
                Rectangle crop = new Rectangle(
                    (int)Math.Round(sel.X * scaleX), (int)Math.Round(sel.Y * scaleY),
                    Math.Max(1, (int)Math.Round(sel.Width * scaleX)),
                    Math.Max(1, (int)Math.Round(sel.Height * scaleY)));
                crop.Intersect(new Rectangle(0, 0, full.Width, full.Height));
                if (crop.Width <= 0 || crop.Height <= 0)
                {
                    error = "Region capture cancelled.";
                    return null;
                }
                Bitmap result = new Bitmap(crop.Width, crop.Height);
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.DrawImage(full, new Rectangle(0, 0, crop.Width, crop.Height),
                        crop, GraphicsUnit.Pixel);
                }
                return result;
            }
        }

        void SetImage(Bitmap bitmap)
        {
            ClearUndo();
            if (_image != null) _image.Dispose();
            _image = bitmap;
            _canvas.Image = _image;
            _canvas.Invalidate();
        }

        void PushUndo()
        {
            if (_image == null) return;
            _undo.Push((Bitmap)_image.Clone());
            while (_undo.Count > 20)
            {
                // Stack has no RemoveAt; rebuild keeping the newest 20.
                Bitmap[] all = _undo.ToArray();
                _undo.Clear();
                for (int i = Math.Min(20, all.Length) - 1; i >= 0; i--)
                    _undo.Push(all[i]);
                for (int i = 20; i < all.Length; i++)
                    all[i].Dispose();
            }
        }

        void ClearUndo()
        {
            while (_undo.Count > 0) _undo.Pop().Dispose();
        }

        void Undo()
        {
            if (_undo.Count == 0)
            {
                _status.Text = I18n.T("Nothing to undo.");
                return;
            }
            Bitmap previous = _undo.Pop();
            if (_image != null) _image.Dispose();
            _image = previous;
            _canvas.Image = _image;
            _canvas.Invalidate();
            _status.Text = "Undone. " + _undo.Count + " undo step(s) left.";
        }

        void CopyToClipboard()
        {
            if (_image == null)
            {
                _status.Text = I18n.T("Capture or open a screenshot first.");
                return;
            }
            try
            {
                Clipboard.SetImage(_image);
                _status.Text = I18n.T("Copied to clipboard - paste with Ctrl+V.");
            }
            catch (Exception ex)
            {
                _status.Text = "Clipboard copy failed: " + ex.Message;
            }
        }

        void SaveAs(string extension)
        {
            if (_image == null)
            {
                _status.Text = I18n.T("Capture or open a screenshot first.");
                return;
            }
            using (SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = extension == ".png"
                    ? "PNG image (*.png)|*.png"
                    : "JPEG image (*.jpg)|*.jpg",
                Title = "Save screenshot (existing files are never overwritten)",
                FileName = "screenshot_" +
                    DateTime.Now.ToString("yyyyMMdd_HHmmss",
                        System.Globalization.CultureInfo.InvariantCulture) + extension
            })
            {
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string saved = ScreenshotHelper.SaveImage(_image, sfd.FileName);
                    AuditChainHelper.Append("ScreenshotSave",
                        "Saved screenshot: " + Path.GetFileName(saved));
                    _status.Text = "Saved: " + saved;
                }
                catch (Exception ex)
                {
                    _status.Text = "Save failed: " + ex.Message;
                }
            }
        }

        void RefreshHistory()
        {
            foreach (Control c in _historyBar.Controls)
            {
                PictureBox old = c as PictureBox;
                if (old != null && old.Image != null) old.Image.Dispose();
                c.Dispose();
            }
            _historyBar.Controls.Clear();
            List<string> files = ScreenshotHelper.HistoryFiles();
            if (files.Count == 0)
            {
                _historyBar.Controls.Add(PanelUi.Label(
                    I18n.T("History: no captures saved (opt-in; stored locally only)."),
                    9.5f, Typography.Weight.Regular, true));
                return;
            }
            foreach (string file in files)
            {
                PictureBox thumb = new PictureBox
                {
                    Width = Draw.SI(128),
                    Height = Draw.SI(80),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Margin = new Padding(0, Draw.SI(4), Draw.SI(8), Draw.SI(4)),
                    Cursor = Cursors.Hand,
                    Tag = file
                };
                Bitmap preview = ImageCompressionHelper.MakeThumbnail(file, 256);
                if (preview != null) thumb.Image = preview;
                _toolTip.SetToolTip(thumb,
                    Path.GetFileName(file) + "\nClick to reopen for annotation.");
                thumb.Click += (s, e) => OpenHistoryFile((string)((PictureBox)s).Tag);
                _historyBar.Controls.Add(thumb);
            }
        }

        void OpenHistoryFile(string path)
        {
            try
            {
                SetImage(ImageCompressionHelper.LoadBitmapCopy(path));
                _status.Text = "Reopened " + Path.GetFileName(path) +
                    " (" + _image.Width + "x" + _image.Height + " px).";
            }
            catch (Exception ex)
            {
                _status.Text = "Could not open history image: " + ex.Message;
            }
        }

        // ------------------------------------------------------------------
        // Opt-in global hotkey (default OFF)
        // ------------------------------------------------------------------

        void UpdateHotkey()
        {
            if (!IsHandleCreated) return;
            if (!_hotkeyCheck.Checked)
            {
                ScreenshotHelper.UnregisterHotkey(Handle);
                _status.Text = I18n.T("Global hotkey OFF. No key combination is reserved.");
                return;
            }
            ScreenshotHelper.HotkeyChoice choice =
                ScreenshotHelper.HotkeyChoices()[Math.Max(0, _hotkeyCombo.SelectedIndex)];
            string error = ScreenshotHelper.TryRegisterHotkey(Handle, choice);
            if (error != null)
            {
                _hotkeyCheck.Checked = false;
                _status.Text = error;
                FluentMessageBox.Show(this, error, "Screenshot hotkey",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                _status.Text = "Global hotkey ON: " + choice.Label +
                    " starts a region capture from anywhere. Untick to release it.";
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (_hotkeyCheck != null && _hotkeyCheck.Checked) UpdateHotkey();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            ScreenshotHelper.UnregisterHotkey(Handle);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ScreenshotHelper.WmHotkey &&
                m.WParam.ToInt32() == ScreenshotHelper.HotkeyId)
            {
                CaptureAsync("region");
                return;
            }
            base.WndProc(ref m);
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            if (_canvas != null) _canvas.BackColor = palette.Layer1;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (IsHandleCreated) ScreenshotHelper.UnregisterHotkey(Handle);
                ClearUndo();
                if (_image != null) { _image.Dispose(); _image = null; }
                foreach (Control c in _historyBar.Controls)
                {
                    PictureBox thumb = c as PictureBox;
                    if (thumb != null && thumb.Image != null) thumb.Image.Dispose();
                }
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------------
        // Annotation canvas: shows the bitmap fitted, maps mouse points back
        // to image pixels, draws strokes directly into the bitmap.
        // ------------------------------------------------------------------
        sealed class Canvas : Control {
            Point? _last;
            Point? _start;
            Point? _current;
            public Bitmap Image;
            public Tool ToolKind;
            public Color StrokeColor = Color.Red;
            public event Action StrokeStarted;
            public event Action StrokeFinished;
            public event Action<Point> PlaceText;

            public Canvas()
            {
                DoubleBuffered = true;
                Dock = DockStyle.Fill;
                Cursor = Cursors.Cross;
            }

            Rectangle ImageRect()
            {
                if (Image == null) return Rectangle.Empty;
                double scale = Math.Min(
                    (double)ClientSize.Width / Image.Width,
                    (double)ClientSize.Height / Image.Height);
                if (scale <= 0) scale = 1;
                int w = Math.Max(1, (int)(Image.Width * scale));
                int h = Math.Max(1, (int)(Image.Height * scale));
                return new Rectangle((ClientSize.Width - w) / 2,
                    (ClientSize.Height - h) / 2, w, h);
            }

            Point ToImagePoint(Point client)
            {
                Rectangle r = ImageRect();
                if (r.Width == 0 || Image == null) return Point.Empty;
                int x = (int)((client.X - r.X) * (double)Image.Width / r.Width);
                int y = (int)((client.Y - r.Y) * (double)Image.Height / r.Height);
                x = Math.Max(0, Math.Min(Image.Width - 1, x));
                y = Math.Max(0, Math.Min(Image.Height - 1, y));
                return new Point(x, y);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Image == null)
                {
                    TextRenderer.DrawText(e.Graphics,
                        "No screenshot yet - capture full screen, a window, or a region above.",
                        Typography.Get(10.5f, Typography.Weight.Regular),
                        ClientRectangle, ThemeManager.Current.TextSecondary,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.WordBreak);
                    return;
                }
                Rectangle r = ImageRect();
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(Image, r);
                using (Pen border = new Pen(ThemeManager.Current.Stroke))
                    e.Graphics.DrawRectangle(border, r.X, r.Y,
                        Math.Max(0, r.Width - 1), Math.Max(0, r.Height - 1));
                if (_start.HasValue && _current.HasValue &&
                    (ToolKind == Tool.Rectangle || ToolKind == Tool.Pixelate ||
                     ToolKind == Tool.Arrow))
                {
                    Point a = ToClientPoint(_start.Value);
                    Point b = ToClientPoint(_current.Value);
                    using (Pen preview = new Pen(StrokeColor, 2f))
                    {
                        preview.DashStyle = DashStyle.Dash;
                        if (ToolKind == Tool.Arrow)
                            e.Graphics.DrawLine(preview, a, b);
                        else
                            e.Graphics.DrawRectangle(preview,
                                Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y),
                                    Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)));
                    }
                }
            }

            Point ToClientPoint(Point imagePoint)
            {
                Rectangle r = ImageRect();
                if (Image == null || r.Width == 0) return Point.Empty;
                int x = r.X + (int)(imagePoint.X * (double)r.Width / Image.Width);
                int y = r.Y + (int)(imagePoint.Y * (double)r.Height / Image.Height);
                return new Point(x, y);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (Image == null || e.Button != MouseButtons.Left) return;
                Point p = ToImagePoint(e.Location);
                if (ToolKind == Tool.Text)
                {
                    if (PlaceText != null) PlaceText(p);
                    return;
                }
                if (StrokeStarted != null) StrokeStarted();
                _start = p;
                _current = p;
                _last = p;
                if (ToolKind == Tool.Pen || ToolKind == Tool.Highlight)
                    DrawSegment(p, p);
                Invalidate();
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (Image == null || !_start.HasValue) return;
                Point p = ToImagePoint(e.Location);
                _current = p;
                if ((ToolKind == Tool.Pen || ToolKind == Tool.Highlight) && _last.HasValue)
                {
                    DrawSegment(_last.Value, p);
                    _last = p;
                }
                Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (Image == null || !_start.HasValue) return;
                Point end = ToImagePoint(e.Location);
                Point start = _start.Value;
                if (ToolKind == Tool.Arrow) DrawArrow(start, end);
                else if (ToolKind == Tool.Rectangle) DrawRect(start, end);
                else if (ToolKind == Tool.Pixelate)
                {
                    Rectangle area = Rectangle.FromLTRB(
                        Math.Min(start.X, end.X), Math.Min(start.Y, end.Y),
                        Math.Max(start.X, end.X), Math.Max(start.Y, end.Y));
                    ScreenshotHelper.Pixelate(Image, area, 14);
                }
                _start = null;
                _current = null;
                _last = null;
                Invalidate();
                if (StrokeFinished != null) StrokeFinished();
            }

            int StrokeWidth()
            {
                return Math.Max(2, Image.Width / 480);
            }

            void DrawSegment(Point a, Point b)
            {
                using (Graphics g = Graphics.FromImage(Image))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Color color = ToolKind == Tool.Highlight
                        ? Color.FromArgb(110, 255, 220, 40)
                        : StrokeColor;
                    float width = ToolKind == Tool.Highlight
                        ? StrokeWidth() * 6f
                        : StrokeWidth();
                    using (Pen pen = new Pen(color, width))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        g.DrawLine(pen, a, b);
                    }
                }
            }

            void DrawArrow(Point a, Point b)
            {
                using (Graphics g = Graphics.FromImage(Image))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Pen pen = new Pen(StrokeColor, StrokeWidth()))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        g.DrawLine(pen, a, b);
                        double angle = Math.Atan2(b.Y - a.Y, b.X - a.X);
                        double head = Math.Max(14, StrokeWidth() * 6);
                        PointF left = new PointF(
                            (float)(b.X - head * Math.Cos(angle - Math.PI / 7)),
                            (float)(b.Y - head * Math.Sin(angle - Math.PI / 7)));
                        PointF right = new PointF(
                            (float)(b.X - head * Math.Cos(angle + Math.PI / 7)),
                            (float)(b.Y - head * Math.Sin(angle + Math.PI / 7)));
                        g.DrawLine(pen, b, left);
                        g.DrawLine(pen, b, right);
                    }
                }
            }

            void DrawRect(Point a, Point b)
            {
                Rectangle rect = Rectangle.FromLTRB(
                    Math.Min(a.X, b.X), Math.Min(a.Y, b.Y),
                    Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
                using (Graphics g = Graphics.FromImage(Image))
                using (Pen pen = new Pen(StrokeColor, StrokeWidth()))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawRectangle(pen, rect);
                }
            }

            public void DrawTextAt(Point point, string text, Color color)
            {
                if (Image == null) return;
                float size = Math.Max(14f, Image.Width / 64f);
                using (Graphics g = Graphics.FromImage(Image))
                using (Font font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    SizeF measured = g.MeasureString(text, font);
                    RectangleF bg = new RectangleF(point.X - 4, point.Y - 2,
                        measured.Width + 8, measured.Height + 4);
                    using (SolidBrush back = new SolidBrush(Color.FromArgb(200, Color.White)))
                        g.FillRectangle(back, bg);
                    using (SolidBrush fore = new SolidBrush(color))
                        g.DrawString(text, font, fore, point);
                }
                Invalidate();
            }
        }

        // ------------------------------------------------------------------
        // Region overlay: dimmed frozen screen, drag to select.
        // ------------------------------------------------------------------
        sealed class RegionOverlayForm : Form {
            readonly Bitmap _dimmed;
            Point? _start;
            Point? _current;
            public Rectangle SelectedRegion;

            public RegionOverlayForm(Bitmap fullScreen, Rectangle virtualScreen)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                TopMost = true;
                StartPosition = FormStartPosition.Manual;
                Location = virtualScreen.Location;
                Size = virtualScreen.Size;
                DoubleBuffered = true;
                Cursor = Cursors.Cross;
                KeyPreview = true;
                _dimmed = new Bitmap(fullScreen.Width, fullScreen.Height);
                using (Graphics g = Graphics.FromImage(_dimmed))
                {
                    g.DrawImage(fullScreen, 0, 0, fullScreen.Width, fullScreen.Height);
                    using (SolidBrush shade = new SolidBrush(Color.FromArgb(120, Color.Black)))
                        g.FillRectangle(shade, 0, 0, _dimmed.Width, _dimmed.Height);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.DrawImage(_dimmed, 0, 0, ClientSize.Width, ClientSize.Height);
                string hint = "Drag to select a region - Esc cancels, Enter confirms";
                Font font = Typography.Get(12f, Typography.Weight.Semibold); // cached font: never dispose
                {
                    Size textSize = TextRenderer.MeasureText(hint, font);
                    Rectangle box = new Rectangle(
                        (ClientSize.Width - textSize.Width) / 2 - 12, 16,
                        textSize.Width + 24, textSize.Height + 12);
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(210, Color.Black)))
                        e.Graphics.FillRectangle(bg, box);
                    TextRenderer.DrawText(e.Graphics, hint, font, box, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                if (_start.HasValue && _current.HasValue)
                {
                    Rectangle rect = Rectangle.FromLTRB(
                        Math.Min(_start.Value.X, _current.Value.X),
                        Math.Min(_start.Value.Y, _current.Value.Y),
                        Math.Max(_start.Value.X, _current.Value.X),
                        Math.Max(_start.Value.Y, _current.Value.Y));
                    using (Pen pen = new Pen(Color.FromArgb(255, 190, 40), 2f))
                        e.Graphics.DrawRectangle(pen, rect);
                    string dims = rect.Width + " x " + rect.Height + " px";
                    Font dimsFont = Typography.Get(11f, Typography.Weight.Semibold); // cached
                    {
                        Size size = TextRenderer.MeasureText(dims, dimsFont);
                        Rectangle label = new Rectangle(rect.X,
                            Math.Max(0, rect.Y - size.Height - 10),
                            size.Width + 16, size.Height + 8);
                        using (SolidBrush bg = new SolidBrush(Color.FromArgb(220, Color.Black)))
                            e.Graphics.FillRectangle(bg, label);
                        TextRenderer.DrawText(e.Graphics, dims, dimsFont, label, Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left)
                {
                    _start = e.Location;
                    _current = e.Location;
                }
                else if (e.Button == MouseButtons.Right)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (_start.HasValue)
                {
                    _current = e.Location;
                    Invalidate();
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (!_start.HasValue) return;
                _current = e.Location;
                Confirm();
            }

            void Confirm()
            {
                if (!_start.HasValue || !_current.HasValue) return;
                SelectedRegion = Rectangle.FromLTRB(
                    Math.Min(_start.Value.X, _current.Value.X),
                    Math.Min(_start.Value.Y, _current.Value.Y),
                    Math.Max(_start.Value.X, _current.Value.X),
                    Math.Max(_start.Value.Y, _current.Value.Y));
                if (SelectedRegion.Width < 4 || SelectedRegion.Height < 4)
                {
                    _start = null;
                    _current = null;
                    Invalidate();
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    Confirm();
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _dimmed != null) _dimmed.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
