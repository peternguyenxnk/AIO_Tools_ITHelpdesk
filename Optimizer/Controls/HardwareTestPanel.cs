using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Management;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Interactive hardware test workspace (About first per the
    /// standing rule, then keyboard / display / speaker note /
    /// microphone / webcam / mouse-touchpad / summary; Keyboard is
    /// the default tab) with per-card spec loading.
    /// Spec cards load independently with a timeout: one slow WMI query can
    /// never leave every card stuck on "Loading..." (owner screenshot
    /// 2026-12-20); a failed card shows its own honest error + Retry.
    /// Speaker left/right/both lives in its own change; this panel only
    /// records the guided result to avoid duplicating that work.
    /// Media is captured only while the operator explicitly starts a test,
    /// stays local, and is never uploaded.
    /// </summary>
    internal sealed class HardwareTestPanel : UserControl, IThemeable {
        sealed class SpecCard {
            public string Key;
            public Label Value;
            public FluentButton Retry;
            public Func<string> Load;
            public int Generation;
        }

        readonly List<SpecCard> _cards = new List<SpecCard>();
        readonly Dictionary<string, string> _verdicts = new Dictionary<string, string>();
        readonly Dictionary<string, Label> _verdictLabels = new Dictionary<string, Label>();
        Label _status;

        // Keyboard state
        readonly Dictionary<string, Label> _keyLabels = new Dictionary<string, Label>();
        readonly HashSet<string> _keysSeen = new HashSet<string>();
        readonly Dictionary<string, int> _keyRepeats = new Dictionary<string, int>();
        readonly Dictionary<string, DateTime> _keyDownAt = new Dictionary<string, DateTime>();
        readonly List<string> _stuckKeys = new List<string>();
        Label _keyStatus;
        Form _hookedForm;
        System.Windows.Forms.Timer _stuckTimer;

        // Microphone state
        Label _micStatus;
        Panel _micMeterFill;
        Panel _micMeterTrack;
        IntPtr _waveIn;
        WaveInProc _waveProc;
        byte[] _micBuffer;
        GCHandle _micPin;
        IntPtr _micHeader;
        volatile int _micPeak;
        string _micWavPath;
        readonly List<byte> _micPcm = new List<byte>();
        bool _micRecording;

        // Webcam state
        Panel _camHost;
        Label _camStatus;
        IntPtr _camWindow;

        // Mouse state
        Label _mouseStatus;
        int _clickL, _clickR, _clickM, _doubleClicks, _scrollNotches;
        Point _dragStart;
        int _dragPixels;

        internal HardwareTestPanel()
        {
            Dock = DockStyle.Fill;
            DoubleBuffered = true;
            foreach (string c in Components) _verdicts[c] = "Untested";
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            HandleCreated += delegate { LoadAllCards(); HookKeyboard(); };
            HandleDestroyed += delegate { UnhookKeyboard(); StopMic(); StopCam(); };
        }

        static readonly string[] Components =
            { "Keyboard", "Display", "Speaker", "Microphone", "Webcam", "Mouse / Touchpad" };

        void BuildUi()
        {
            TableLayoutPanel root = PanelUi.Rows(92, 0, 28);
            root.Controls.Add(BuildSpecCards(), 0, 0);
            TabPage keyboardPage = Page(I18n.T("Keyboard"), BuildKeyboardTab());
            MoonTabs tabs = PanelUi.Tabs(
                Page(I18n.T("About"), BuildAboutTab()),
                keyboardPage,
                Page(I18n.T("Display"), BuildDisplayTab()),
                Page(I18n.T("Speaker"), BuildSpeakerTab()),
                Page(I18n.T("Microphone"), BuildMicTab()),
                Page(I18n.T("Webcam"), BuildCamTab()),
                Page(I18n.T("Mouse / Touchpad"), BuildMouseTab()),
                Page(I18n.T("Summary"), BuildSummaryTab()));
            // About first but never the landing tab.
            tabs.SelectedTab = keyboardPage;
            root.Controls.Add(tabs, 0, 1);
            _status = PanelUi.Label(I18n.T("Spec cards load independently; a failed card can be retried without reloading the rest."),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 2);
            Controls.Add(root);
        }

        static TabPage Page(string title, Control content)
        {
            TabPage page = new TabPage(title) { Padding = new Padding(Draw.SI(8)) };
            content.Dock = DockStyle.Fill;
            page.Controls.Add(content);
            return page;
        }

        // ------------------------------------------------------------ spec cards

        Control BuildSpecCards()
        {
            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 6,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, Draw.SI(6))
            };
            for (int i = 0; i < 6; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6f));
            AddCard(grid, 0, "Machine", LoadMachine);
            AddCard(grid, 1, "CPU", LoadCpu);
            AddCard(grid, 2, "RAM", LoadRam);
            AddCard(grid, 3, "Disk", LoadDisk);
            AddCard(grid, 4, "GPU", LoadGpu);
            AddCard(grid, 5, "Battery", LoadBattery);
            return grid;
        }

        void AddCard(TableLayoutPanel grid, int column, string key, Func<string> load)
        {
            TableLayoutPanel card = PanelUi.Rows(20, 0, 30);
            card.Margin = new Padding(column == 0 ? 0 : Draw.SI(4), 0,
                column == 5 ? 0 : Draw.SI(4), 0);
            card.Padding = new Padding(Draw.SI(10), Draw.SI(6), Draw.SI(10), Draw.SI(6));
            Label title = PanelUi.Label(I18n.T(key).ToUpperInvariant(), 8.5f,
                Typography.Weight.Semibold, true);
            card.Controls.Add(title, 0, 0);
            Label value = PanelUi.Label(I18n.T("Loading..."), 10f,
                Typography.Weight.Semibold, false);
            value.AutoSize = false;
            value.Dock = DockStyle.Fill;
            card.Controls.Add(value, 0, 1);
            SpecCard spec = new SpecCard { Key = key, Value = value, Load = load };
            FluentButton retry = PanelUi.Button(I18n.T("Retry"), 70, ButtonKind.Subtle,
                delegate { LoadCard(spec); });
            retry.Visible = false;
            spec.Retry = retry;
            card.Controls.Add(retry, 0, 2);
            _cards.Add(spec);
            grid.Controls.Add(card, column, 0);
        }

        void LoadAllCards()
        {
            foreach (SpecCard card in _cards) LoadCard(card);
        }

        void LoadCard(SpecCard card)
        {
            int generation = ++card.Generation;
            card.Value.Text = I18n.T("Loading...");
            card.Retry.Visible = false;
            Task<string> work = Task.Run(card.Load);
            Task.WhenAny(work, Task.Delay(8000)).ContinueWith(delegate(Task<Task> done)
            {
                PanelUi.Ui(this, delegate
                {
                    if (IsDisposed || generation != card.Generation) return;
                    if (done.Result != work)
                    {
                        card.Value.Text = I18n.T("Timed out reading this item. Press Retry.");
                        card.Retry.Visible = true;
                        AppLog.Warn("hardware-test", card.Key + " spec card timed out");
                        return;
                    }
                    if (work.IsFaulted)
                    {
                        string message = work.Exception != null && work.Exception.InnerException != null
                            ? work.Exception.InnerException.Message : "unknown error";
                        card.Value.Text = I18n.T("Could not read: ") + message;
                        card.Retry.Visible = true;
                        AppLog.Warn("hardware-test", card.Key + " spec card failed: " + message);
                        return;
                    }
                    card.Value.Text = string.IsNullOrWhiteSpace(work.Result)
                        ? I18n.T("Not exposed by firmware/OS") : work.Result;
                });
            });
        }

        static string WmiFirst(string query, string property)
        {
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
            foreach (ManagementBaseObject mo in searcher.Get())
            {
                object value = mo[property];
                if (value != null && value.ToString().Trim().Length > 0)
                    return value.ToString().Trim();
            }
            return null;
        }

        static string LoadMachine()
        {
            string model = WmiFirst("SELECT Model FROM Win32_ComputerSystem", "Model");
            return Environment.MachineName + (model == null ? string.Empty : "\n" + model);
        }

        static string LoadCpu()
        {
            string name = WmiFirst("SELECT Name FROM Win32_Processor", "Name");
            return (name ?? "Not exposed") + "\n" + Environment.ProcessorCount + " threads";
        }

        static string LoadRam()
        {
            string total = WmiFirst(
                "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", "TotalPhysicalMemory");
            long bytes;
            if (total == null || !long.TryParse(total, out bytes)) return null;
            return (bytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " GiB";
        }

        static string LoadDisk()
        {
            string model = WmiFirst("SELECT Model FROM Win32_DiskDrive", "Model");
            string size = WmiFirst("SELECT Size FROM Win32_DiskDrive", "Size");
            long bytes;
            string capacity = size != null && long.TryParse(size, out bytes)
                ? "\n" + (bytes / 1000000000.0).ToString("0", CultureInfo.InvariantCulture) + " GB"
                : string.Empty;
            return (model ?? "Not exposed") + capacity;
        }

        static string LoadGpu()
        {
            return WmiFirst("SELECT Name FROM Win32_VideoController", "Name");
        }

        static string LoadBattery()
        {
            if (SystemInformation.PowerStatus.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery)
                return "No battery (desktop / VM)";
            int percent = (int)Math.Round(SystemInformation.PowerStatus.BatteryLifePercent * 100);
            return percent + "%" + (SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online
                ? " · charging / AC" : " · on battery");
        }

        // ------------------------------------------------------------ verdicts

        Control VerdictBar(string component)
        {
            FlowLayoutPanel bar = PanelUi.Toolbar();
            Label state = PanelUi.Label(VerdictText(component), 9.5f,
                Typography.Weight.Semibold, false);
            _verdictLabels[component] = state;
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Mark Pass"), 110, ButtonKind.Primary,
                    delegate { SetVerdict(component, "Pass"); }),
                PanelUi.Button(I18n.T("Mark Fail"), 110, ButtonKind.Standard,
                    delegate { SetVerdict(component, "Fail"); }),
                PanelUi.Button(I18n.T("Mark Untested"), 130, ButtonKind.Subtle,
                    delegate { SetVerdict(component, "Untested"); }),
                state
            });
            return bar;
        }

        string VerdictText(string component)
        {
            return I18n.T(component) + ": " + I18n.T(_verdicts[component]);
        }

        void SetVerdict(string component, string verdict)
        {
            _verdicts[component] = verdict;
            Label label;
            if (_verdictLabels.TryGetValue(component, out label))
                label.Text = VerdictText(component);
            _status.Text = VerdictText(component);
        }

        // ------------------------------------------------------------ keyboard

        static readonly string[][] KeyRows =
        {
            new[] { "Esc","F1","F2","F3","F4","F5","F6","F7","F8","F9","F10","F11","F12","PrtSc","ScrLk","Pause" },
            new[] { "`","1","2","3","4","5","6","7","8","9","0","-","=","Backspace","Insert","Home","PgUp","NumLock","Num/","Num*","Num-" },
            new[] { "Tab","Q","W","E","R","T","Y","U","I","O","P","[","]","\\","Delete","End","PgDn","Num7","Num8","Num9","Num+" },
            new[] { "Caps","A","S","D","F","G","H","J","K","L",";","'","Enter","Num4","Num5","Num6" },
            new[] { "LShift","Z","X","C","V","B","N","M",",",".","/","RShift","Up","Num1","Num2","Num3","NumEnter" },
            new[] { "LCtrl","LWin","LAlt","Space","RAlt","RWin","Menu","RCtrl","Left","Down","Right","Num0","Num." }
        };

        Control BuildKeyboardTab()
        {
            TableLayoutPanel root = PanelUi.Rows(44, 0, 40, 40);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Click this tab, then press each key. Tested keys turn green; left/right modifiers are tracked separately. A key held over 3 seconds or repeating abnormally is flagged."),
                9.5f, Typography.Weight.Regular, true), 0, 0);
            FlowLayoutPanel keys = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true
            };
            foreach (string[] row in KeyRows)
            {
                FlowLayoutPanel line = new FlowLayoutPanel
                {
                    AutoSize = true,
                    WrapContents = false,
                    Margin = new Padding(0, 0, 0, Draw.SI(4))
                };
                foreach (string key in row)
                {
                    Label label = new Label
                    {
                        Text = key,
                        TextAlign = ContentAlignment.MiddleCenter,
                        BorderStyle = BorderStyle.FixedSingle,
                        Font = Typography.Get(9f, Typography.Weight.Semibold),
                        Width = Draw.SI(key == "Space" ? 220 : key.Length > 4 ? 76 : 52),
                        Height = Draw.SI(38),
                        Margin = new Padding(0, 0, Draw.SI(4), 0)
                    };
                    _keyLabels[key] = label;
                    line.Controls.Add(label);
                }
                keys.Controls.Add(line);
            }
            root.Controls.Add(keys, 0, 1);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Reset Keyboard Test"), 180, ButtonKind.Subtle, ResetKeyboard),
                PanelUi.Button(I18n.T("Export Keyboard Result..."), 215, ButtonKind.Standard,
                    ExportKeyboardResult)
            });
            root.Controls.Add(bar, 0, 2);
            TableLayoutPanel bottom = PanelUi.Rows(40);
            bottom.ColumnCount = 2;
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _keyStatus = PanelUi.Label(I18n.T("Last key: -"), 9.5f,
                Typography.Weight.Regular, true);
            bottom.Controls.Add(_keyStatus, 0, 0);
            bottom.Controls.Add(VerdictBar("Keyboard"), 1, 0);
            root.Controls.Add(bottom, 0, 3);
            return root;
        }

        void HookKeyboard()
        {
            _hookedForm = FindForm();
            if (_hookedForm == null) return;
            _hookedForm.KeyPreview = true;
            _hookedForm.KeyDown += OnFormKeyDown;
            _hookedForm.KeyUp += OnFormKeyUp;
            _stuckTimer = new System.Windows.Forms.Timer { Interval = 500 };
            _stuckTimer.Tick += delegate { CheckStuckKeys(); };
            _stuckTimer.Start();
        }

        void UnhookKeyboard()
        {
            if (_hookedForm != null)
            {
                _hookedForm.KeyDown -= OnFormKeyDown;
                _hookedForm.KeyUp -= OnFormKeyUp;
                _hookedForm = null;
            }
            if (_stuckTimer != null) { _stuckTimer.Stop(); _stuckTimer.Dispose(); _stuckTimer = null; }
        }

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int virtualKey);

        static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        string NormalizeKey(Keys key)
        {
            switch (key)
            {
                case Keys.ShiftKey: return Down(0xA1) ? "RShift" : "LShift";
                case Keys.ControlKey: return Down(0xA3) ? "RCtrl" : "LCtrl";
                case Keys.Menu: return Down(0xA5) ? "RAlt" : "LAlt";
                case Keys.LWin: return "LWin";
                case Keys.RWin: return "RWin";
                case Keys.Apps: return "Menu";
                case Keys.Capital: return "Caps";
                case Keys.Return: return "Enter";
                case Keys.Back: return "Backspace";
                case Keys.Escape: return "Esc";
                case Keys.Space: return "Space";
                case Keys.Oemtilde: return "`";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.PrintScreen: return "PrtSc";
                case Keys.Scroll: return "ScrLk";
                case Keys.Prior: return "PgUp";
                case Keys.Next: return "PgDn";
                case Keys.NumLock: return "NumLock";
                case Keys.Divide: return "Num/";
                case Keys.Multiply: return "Num*";
                case Keys.Subtract: return "Num-";
                case Keys.Add: return "Num+";
                case Keys.Decimal: return "Num.";
                default:
                    string name = key.ToString();
                    if (name.StartsWith("NumPad", StringComparison.Ordinal))
                        return "Num" + name.Substring(6);
                    if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
                        return name[1].ToString();
                    return name;
            }
        }

        void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (!Visible) return;
            string key = NormalizeKey(e.KeyCode);
            if (!_keyLabels.ContainsKey(key)) return;
            if (_keyDownAt.ContainsKey(key))
            {
                int repeats;
                _keyRepeats.TryGetValue(key, out repeats);
                _keyRepeats[key] = repeats + 1;
            }
            else _keyDownAt[key] = DateTime.Now;
            _keysSeen.Add(key);
            _keyLabels[key].BackColor = Color.FromArgb(34, 197, 94);
            _keyLabels[key].ForeColor = Color.White;
            _keyStatus.Text = I18n.T("Last key: ") + key + " · " +
                _keysSeen.Count + "/" + _keyLabels.Count + " " + I18n.T("keys tested");
        }

        void OnFormKeyUp(object sender, KeyEventArgs e)
        {
            _keyDownAt.Remove(NormalizeKey(e.KeyCode));
        }

        void CheckStuckKeys()
        {
            foreach (KeyValuePair<string, DateTime> pair in _keyDownAt)
            {
                if ((DateTime.Now - pair.Value).TotalSeconds > 3 &&
                    !_stuckKeys.Contains(pair.Key))
                {
                    _stuckKeys.Add(pair.Key);
                    _keyStatus.Text = I18n.T("Possible stuck key (held over 3 seconds): ") + pair.Key;
                }
            }
        }

        void ResetKeyboard()
        {
            _keysSeen.Clear();
            _keyRepeats.Clear();
            _keyDownAt.Clear();
            _stuckKeys.Clear();
            foreach (Label label in _keyLabels.Values)
            {
                label.BackColor = ThemeManager.Current.Layer1;
                label.ForeColor = ThemeManager.Current.TextPrimary;
            }
            _keyStatus.Text = I18n.T("Last key: -");
        }

        string KeyboardReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Keyboard test - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Tested " + _keysSeen.Count + "/" + _keyLabels.Count + " keys");
            List<string> missing = new List<string>();
            foreach (string key in _keyLabels.Keys)
                if (!_keysSeen.Contains(key)) missing.Add(key);
            sb.AppendLine("Not tested: " + (missing.Count == 0 ? "none" : string.Join(", ", missing.ToArray())));
            sb.AppendLine("Possible stuck keys: " +
                (_stuckKeys.Count == 0 ? "none" : string.Join(", ", _stuckKeys.ToArray())));
            foreach (KeyValuePair<string, int> pair in _keyRepeats)
                if (pair.Value > 20)
                    sb.AppendLine("High repeat count: " + pair.Key + " x" + pair.Value);
            sb.AppendLine("Verdict: " + _verdicts["Keyboard"]);
            return sb.ToString();
        }

        void ExportKeyboardResult()
        {
            SaveText(KeyboardReport(), "keyboard-test.txt");
        }

        void SaveText(string content, string fileName)
        {
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "Text file (*.txt)|*.txt",
                FileName = fileName
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName, content, Encoding.UTF8);
                    _status.Text = I18n.T("Saved ") + dialog.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, I18n.T("Hardware Test"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ------------------------------------------------------------ display

        Control BuildDisplayTab()
        {
            TableLayoutPanel root = PanelUi.Rows(52, 40, 0, 40);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Full-screen patterns reveal dead/stuck pixels, backlight bleed, banding and text sharpness. Click or press Space for the next pattern, Esc to exit."),
                9.5f, Typography.Weight.Regular, true), 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Solid Colors"), 140, ButtonKind.Primary,
                    delegate { ShowPattern(0); }),
                PanelUi.Button(I18n.T("Gradient"), 120, ButtonKind.Standard,
                    delegate { ShowPattern(1); }),
                PanelUi.Button(I18n.T("Text Sharpness"), 160, ButtonKind.Standard,
                    delegate { ShowPattern(2); }),
                PanelUi.Button(I18n.T("Checkerboard"), 150, ButtonKind.Standard,
                    delegate { ShowPattern(3); })
            });
            root.Controls.Add(bar, 0, 1);
            Label info = PanelUi.Label(
                I18n.T("Check each solid color for pixels that stay dark, bright or the wrong color. On the gradient, smooth transitions should not show harsh bands. On text, edges should be crisp at the native resolution."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(info, 0, 2);
            root.Controls.Add(VerdictBar("Display"), 0, 3);
            return root;
        }

        void ShowPattern(int kind)
        {
            using (Form form = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                WindowState = FormWindowState.Maximized,
                BackColor = Color.Black,
                KeyPreview = true,
                Cursor = Cursors.Hand
            })
            {
                int step = 0;
                Color[] colors = { Color.Black, Color.White, Color.Red, Color.Green, Color.Blue, Color.Gray };
                form.Paint += delegate(object sender, PaintEventArgs e)
                {
                    Rectangle r = form.ClientRectangle;
                    if (kind == 0)
                    {
                        using (SolidBrush brush = new SolidBrush(colors[step % colors.Length]))
                            e.Graphics.FillRectangle(brush, r);
                    }
                    else if (kind == 1)
                    {
                        for (int x = 0; x < r.Width; x += 4)
                        {
                            int level = r.Width == 0 ? 0 : x * 255 / r.Width;
                            using (SolidBrush brush = new SolidBrush(Color.FromArgb(level, level, level)))
                                e.Graphics.FillRectangle(brush, x, 0, 4, r.Height);
                        }
                    }
                    else if (kind == 2)
                    {
                        e.Graphics.Clear(Color.White);
                        float[] sizes = { 8f, 10f, 12f, 16f, 24f };
                        int y = 30;
                        foreach (float size in sizes)
                        {
                            using (Font font = new Font("Segoe UI", size))
                                e.Graphics.DrawString(
                                    "The quick brown fox 0123456789 - Tieng Viet khong dau / Sharp text test",
                                    font, Brushes.Black, 30, y);
                            y += (int)(size * 2.2f);
                        }
                    }
                    else
                    {
                        int cell = 32;
                        for (int y = 0; y < r.Height; y += cell)
                            for (int x = 0; x < r.Width; x += cell)
                            {
                                bool dark = ((x / cell) + (y / cell)) % 2 == 0;
                                using (SolidBrush brush = new SolidBrush(dark ? Color.Black : Color.White))
                                    e.Graphics.FillRectangle(brush, x, y, cell, cell);
                            }
                    }
                };
                form.Click += delegate { step++; form.Invalidate(); };
                form.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape) form.Close();
                    else { step++; form.Invalidate(); }
                };
                form.ShowDialog(this);
            }
        }

        // ------------------------------------------------------------ speaker

        Control BuildSpeakerTab()
        {
            TableLayoutPanel root = PanelUi.Rows(64, 0, 40);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Left / Right / Both speaker test tones are provided by the dedicated speaker test in Peripherals. Use headphones or stereo speakers; a mono VM audio device cannot prove channel separation."),
                9.5f, Typography.Weight.Regular, true), 0, 0);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Record the result here after listening: left only, right only, then both channels at a safe volume."),
                9.5f, Typography.Weight.Regular, true), 0, 1);
            root.Controls.Add(VerdictBar("Speaker"), 0, 2);
            return root;
        }

        // ------------------------------------------------------------ microphone

        [StructLayout(LayoutKind.Sequential)]
        struct WaveFormatEx
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WaveHdr
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        delegate void WaveInProc(IntPtr hwi, uint msg, IntPtr instance, IntPtr param1, IntPtr param2);

        [DllImport("winmm.dll")]
        static extern uint waveInOpen(out IntPtr hwi, uint deviceId, ref WaveFormatEx format,
            WaveInProc callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")]
        static extern uint waveInPrepareHeader(IntPtr hwi, IntPtr header, uint size);
        [DllImport("winmm.dll")]
        static extern uint waveInAddBuffer(IntPtr hwi, IntPtr header, uint size);
        [DllImport("winmm.dll")]
        static extern uint waveInStart(IntPtr hwi);
        [DllImport("winmm.dll")]
        static extern uint waveInStop(IntPtr hwi);
        [DllImport("winmm.dll")]
        static extern uint waveInReset(IntPtr hwi);
        [DllImport("winmm.dll")]
        static extern uint waveInUnprepareHeader(IntPtr hwi, IntPtr header, uint size);
        [DllImport("winmm.dll")]
        static extern uint waveInClose(IntPtr hwi);
        [DllImport("winmm.dll")]
        static extern uint waveInGetNumDevs();

        Control BuildMicTab()
        {
            TableLayoutPanel root = PanelUi.Rows(52, 40, 34, 40, 40);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Start the level meter and speak. Then record a short clip and play it back. Audio stays on this machine and is never uploaded."),
                9.5f, Typography.Weight.Regular, true), 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Start Mic Test"), 150, ButtonKind.Primary, StartMic),
                PanelUi.Button(I18n.T("Stop"), 90, ButtonKind.Standard, StopMic),
                PanelUi.Button(I18n.T("Record 3 Seconds"), 175, ButtonKind.Standard, RecordMic),
                PanelUi.Button(I18n.T("Play Recording"), 160, ButtonKind.Standard, PlayMic)
            });
            root.Controls.Add(bar, 0, 1);
            _micMeterTrack = new Panel
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, Draw.SI(6), 0, Draw.SI(6))
            };
            _micMeterFill = new Panel { Dock = DockStyle.Left, Width = 0, BackColor = Color.FromArgb(34, 197, 94) };
            _micMeterTrack.Controls.Add(_micMeterFill);
            root.Controls.Add(_micMeterTrack, 0, 2);
            _micStatus = PanelUi.Label(I18n.T("Microphone idle."), 9.5f,
                Typography.Weight.Regular, true);
            root.Controls.Add(_micStatus, 0, 3);
            root.Controls.Add(VerdictBar("Microphone"), 0, 4);
            System.Windows.Forms.Timer meter = new System.Windows.Forms.Timer { Interval = 80 };
            meter.Tick += delegate
            {
                if (_micMeterTrack == null || _micMeterTrack.Width == 0) return;
                int peak = _micPeak;
                _micPeak = 0;
                _micMeterFill.Width = Math.Min(_micMeterTrack.Width,
                    peak * _micMeterTrack.Width / 32768);
                _micMeterFill.BackColor = peak > 30000 ? Color.FromArgb(220, 38, 38)
                    : peak > 20000 ? Color.FromArgb(245, 158, 11)
                    : Color.FromArgb(34, 197, 94);
            };
            meter.Start();
            Disposed += delegate { meter.Stop(); meter.Dispose(); };
            return root;
        }

        void StartMic()
        {
            if (_waveIn != IntPtr.Zero) return;
            if (waveInGetNumDevs() == 0)
            {
                _micStatus.Text = I18n.T("No microphone device found (common in a VM without audio passthrough).");
                return;
            }
            WaveFormatEx format = new WaveFormatEx
            {
                wFormatTag = 1,
                nChannels = 1,
                nSamplesPerSec = 16000,
                wBitsPerSample = 16,
                nBlockAlign = 2,
                nAvgBytesPerSec = 32000,
                cbSize = 0
            };
            _micBuffer = new byte[32000];
            _micPin = GCHandle.Alloc(_micBuffer, GCHandleType.Pinned);
            _waveProc = OnWaveData;
            uint result = waveInOpen(out _waveIn, 0xFFFFFFFF, ref format, _waveProc, IntPtr.Zero, 0x00030000);
            if (result != 0)
            {
                _micPin.Free();
                _waveIn = IntPtr.Zero;
                _micStatus.Text = I18n.T("Could not open microphone (error ") + result +
                    I18n.T("). Check Windows microphone privacy settings.");
                return;
            }
            WaveHdr header = new WaveHdr
            {
                lpData = _micPin.AddrOfPinnedObject(),
                dwBufferLength = (uint)_micBuffer.Length
            };
            _micHeader = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WaveHdr)));
            Marshal.StructureToPtr(header, _micHeader, false);
            waveInPrepareHeader(_waveIn, _micHeader, (uint)Marshal.SizeOf(typeof(WaveHdr)));
            waveInAddBuffer(_waveIn, _micHeader, (uint)Marshal.SizeOf(typeof(WaveHdr)));
            waveInStart(_waveIn);
            _micStatus.Text = I18n.T("Listening... speak now and watch the level meter.");
        }

        void OnWaveData(IntPtr hwi, uint msg, IntPtr instance, IntPtr param1, IntPtr param2)
        {
            const uint WIM_DATA = 0x3C0;
            if (msg != WIM_DATA || _waveIn == IntPtr.Zero) return;
            WaveHdr header = (WaveHdr)Marshal.PtrToStructure(param1, typeof(WaveHdr));
            int recorded = (int)Math.Min(header.dwBytesRecorded, (uint)_micBuffer.Length);
            int peak = 0;
            for (int i = 0; i + 1 < recorded; i += 2)
            {
                short sample = BitConverter.ToInt16(_micBuffer, i);
                int level = Math.Abs((int)sample);
                if (level > peak) peak = level;
            }
            if (peak > _micPeak) _micPeak = peak;
            if (_micRecording)
            {
                lock (_micPcm)
                {
                    for (int i = 0; i < recorded; i++) _micPcm.Add(_micBuffer[i]);
                }
            }
            waveInAddBuffer(_waveIn, param1, (uint)Marshal.SizeOf(typeof(WaveHdr)));
        }

        void StopMic()
        {
            if (_waveIn == IntPtr.Zero) return;
            IntPtr handle = _waveIn;
            _waveIn = IntPtr.Zero;
            waveInStop(handle);
            waveInReset(handle);
            if (_micHeader != IntPtr.Zero)
            {
                waveInUnprepareHeader(handle, _micHeader, (uint)Marshal.SizeOf(typeof(WaveHdr)));
                Marshal.FreeHGlobal(_micHeader);
                _micHeader = IntPtr.Zero;
            }
            waveInClose(handle);
            if (_micPin.IsAllocated) _micPin.Free();
            _micRecording = false;
            if (_micStatus != null) _micStatus.Text = I18n.T("Microphone stopped.");
        }

        void RecordMic()
        {
            StartMic();
            if (_waveIn == IntPtr.Zero) return;
            lock (_micPcm) _micPcm.Clear();
            _micRecording = true;
            _micStatus.Text = I18n.T("Recording 3 seconds... speak now.");
            Task.Delay(3000).ContinueWith(delegate
            {
                PanelUi.Ui(this, delegate
                {
                    _micRecording = false;
                    byte[] pcm;
                    lock (_micPcm) pcm = _micPcm.ToArray();
                    if (pcm.Length == 0)
                    {
                        _micStatus.Text = I18n.T("No audio captured. Check the microphone and privacy settings.");
                        return;
                    }
                    _micWavPath = Path.Combine(Path.GetTempPath(), "aio-mic-test.wav");
                    WriteWav(_micWavPath, pcm, 16000);
                    _micStatus.Text = I18n.T("Recorded. Press Play Recording to listen.");
                });
            });
        }

        static void WriteWav(string path, byte[] pcm, int sampleRate)
        {
            using (FileStream stream = new FileStream(path, FileMode.Create))
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + pcm.Length);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(pcm.Length);
                writer.Write(pcm);
            }
        }

        void PlayMic()
        {
            if (string.IsNullOrEmpty(_micWavPath) || !File.Exists(_micWavPath))
            {
                _micStatus.Text = I18n.T("Record a clip first.");
                return;
            }
            try
            {
                using (SoundPlayer player = new SoundPlayer(_micWavPath)) player.Play();
                _micStatus.Text = I18n.T("Playing recording...");
            }
            catch (Exception ex) { _micStatus.Text = ex.Message; }
        }

        // ------------------------------------------------------------ webcam

        [DllImport("avicap32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr capCreateCaptureWindow(string title, int style, int x, int y,
            int width, int height, IntPtr parent, int id);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        static extern bool DestroyWindow(IntPtr hWnd);

        Control BuildCamTab()
        {
            TableLayoutPanel root = PanelUi.Rows(52, 40, 0, 40, 40);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Preview stays local. Start the camera only when ready; stop it when done so the camera light turns off."),
                9.5f, Typography.Weight.Regular, true), 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Start Camera"), 145, ButtonKind.Primary, StartCam),
                PanelUi.Button(I18n.T("Stop Camera"), 145, ButtonKind.Standard, StopCam),
                PanelUi.Button(I18n.T("Save Snapshot..."), 175, ButtonKind.Standard, SaveSnapshot)
            });
            root.Controls.Add(bar, 0, 1);
            _camHost = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
            root.Controls.Add(_camHost, 0, 2);
            _camStatus = PanelUi.Label(I18n.T("Camera idle."), 9.5f,
                Typography.Weight.Regular, true);
            root.Controls.Add(_camStatus, 0, 3);
            root.Controls.Add(VerdictBar("Webcam"), 0, 4);
            return root;
        }

        void StartCam()
        {
            if (_camWindow != IntPtr.Zero) return;
            const int WS_CHILD = 0x40000000;
            const int WS_VISIBLE = 0x10000000;
            _camWindow = capCreateCaptureWindow("AIO Webcam Test", WS_CHILD | WS_VISIBLE,
                0, 0, Math.Max(320, _camHost.Width), Math.Max(240, _camHost.Height),
                _camHost.Handle, 0);
            if (_camWindow == IntPtr.Zero)
            {
                _camStatus.Text = I18n.T("No camera available (common in a VM without camera passthrough).");
                return;
            }
            const int WM_CAP_DRIVER_CONNECT = 0x40A;
            const int WM_CAP_SET_PREVIEW = 0x432;
            const int WM_CAP_SET_PREVIEWRATE = 0x434;
            const int WM_CAP_SET_SCALE = 0x435;
            if (SendMessage(_camWindow, WM_CAP_DRIVER_CONNECT, 0, 0) == IntPtr.Zero)
            {
                DestroyWindow(_camWindow);
                _camWindow = IntPtr.Zero;
                _camStatus.Text = I18n.T("Camera found but could not connect. Check Windows camera privacy settings and whether another app is using it.");
                return;
            }
            SendMessage(_camWindow, WM_CAP_SET_PREVIEWRATE, 66, 0);
            SendMessage(_camWindow, WM_CAP_SET_SCALE, 1, 0);
            SendMessage(_camWindow, WM_CAP_SET_PREVIEW, 1, 0);
            _camStatus.Text = I18n.T("Camera preview running. Check focus, color and framing.");
        }

        void StopCam()
        {
            if (_camWindow == IntPtr.Zero) return;
            const int WM_CAP_DRIVER_DISCONNECT = 0x40B;
            SendMessage(_camWindow, WM_CAP_DRIVER_DISCONNECT, 0, 0);
            DestroyWindow(_camWindow);
            _camWindow = IntPtr.Zero;
            if (_camStatus != null) _camStatus.Text = I18n.T("Camera stopped.");
        }

        void SaveSnapshot()
        {
            if (_camWindow == IntPtr.Zero)
            {
                _camStatus.Text = I18n.T("Start the camera first.");
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "Bitmap image (*.bmp)|*.bmp",
                FileName = "webcam-snapshot.bmp"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                const int WM_CAP_FILE_SAVEDIB = 0x419;
                IntPtr path = Marshal.StringToHGlobalUni(dialog.FileName);
                try
                {
                    SendMessage(_camWindow, WM_CAP_FILE_SAVEDIB, 0, path);
                    _camStatus.Text = File.Exists(dialog.FileName)
                        ? I18n.T("Saved ") + dialog.FileName
                        : I18n.T("Snapshot could not be saved by this camera driver.");
                }
                finally { Marshal.FreeHGlobal(path); }
            }
        }

        // ------------------------------------------------------------ mouse

        Control BuildMouseTab()
        {
            TableLayoutPanel root = PanelUi.Rows(52, 0, 40, 40);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Click, double-click, scroll and drag inside the test area. Touchpad gestures are configured in Windows Settings; this panel verifies buttons, wheel and movement, and reports the pointing device Windows sees."),
                9.5f, Typography.Weight.Regular, true), 0, 0);
            Panel area = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
            Label hint = PanelUi.Label(
                I18n.T("Mouse / touchpad test area - left, right, middle, double-click, scroll, drag"),
                11f, Typography.Weight.Semibold, true);
            hint.AutoSize = false;
            hint.Dock = DockStyle.Fill;
            hint.TextAlign = ContentAlignment.MiddleCenter;
            area.Controls.Add(hint);
            area.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) _clickL++;
                else if (e.Button == MouseButtons.Right) _clickR++;
                else if (e.Button == MouseButtons.Middle) _clickM++;
                _dragStart = e.Location;
                area.Focus();
                UpdateMouseStatus();
            };
            area.DoubleClick += delegate { _doubleClicks++; UpdateMouseStatus(); };
            area.MouseWheel += delegate(object sender, MouseEventArgs e)
            {
                _scrollNotches += Math.Abs(e.Delta) / 120;
                UpdateMouseStatus();
            };
            area.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    _dragPixels += Math.Abs(e.X - _dragStart.X) + Math.Abs(e.Y - _dragStart.Y);
                    _dragStart = e.Location;
                    UpdateMouseStatus();
                }
            };
            hint.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                area.Focus();
                if (e.Button == MouseButtons.Left) _clickL++;
                else if (e.Button == MouseButtons.Right) _clickR++;
                else if (e.Button == MouseButtons.Middle) _clickM++;
                UpdateMouseStatus();
            };
            hint.DoubleClick += delegate { _doubleClicks++; UpdateMouseStatus(); };
            hint.MouseWheel += delegate(object sender, MouseEventArgs e)
            {
                _scrollNotches += Math.Abs(e.Delta) / 120;
                UpdateMouseStatus();
            };
            root.Controls.Add(area, 0, 1);
            _mouseStatus = PanelUi.Label(I18n.T("No mouse input yet."), 9.5f,
                Typography.Weight.Regular, true);
            root.Controls.Add(_mouseStatus, 0, 2);
            FlowLayoutPanel bottom = PanelUi.Toolbar();
            bottom.Controls.Add(PanelUi.Button(I18n.T("Reset Mouse Test"), 175,
                ButtonKind.Subtle, delegate
                {
                    _clickL = _clickR = _clickM = _doubleClicks = _scrollNotches = _dragPixels = 0;
                    UpdateMouseStatus();
                }));
            bottom.Controls.Add(VerdictBar("Mouse / Touchpad"));
            root.Controls.Add(bottom, 0, 3);
            return root;
        }

        void UpdateMouseStatus()
        {
            _mouseStatus.Text = "Left " + _clickL + " · Right " + _clickR +
                " · Middle " + _clickM + " · Double " + _doubleClicks +
                " · Scroll " + _scrollNotches + " · Drag " + _dragPixels + " px";
        }

        // ------------------------------------------------------------ summary / about

        Control BuildSummaryTab()
        {
            TableLayoutPanel root = PanelUi.Rows(52, 0, 40);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Mark each component Pass, Fail or Untested in its tab, then export one summary for the ticket or asset record."),
                9.5f, Typography.Weight.Regular, true), 0, 0);
            TextBox preview = PanelUi.LogBox(SummaryReport());
            preview.ReadOnly = true;
            root.Controls.Add(preview, 0, 1);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Refresh Summary"), 170, ButtonKind.Standard,
                    delegate { preview.Text = SummaryReport(); }),
                PanelUi.Button(I18n.T("Export Summary..."), 180, ButtonKind.Primary,
                    delegate { SaveText(SummaryReport(), "hardware-test-summary.txt"); })
            });
            root.Controls.Add(bar, 0, 2);
            return root;
        }

        string SummaryReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Hardware Test Summary - " + Environment.MachineName);
            sb.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();
            foreach (string component in Components)
                sb.AppendLine(component + ": " + _verdicts[component]);
            sb.AppendLine();
            sb.AppendLine(KeyboardReport());
            sb.AppendLine("Mouse: Left " + _clickL + ", Right " + _clickR +
                ", Middle " + _clickM + ", Double " + _doubleClicks +
                ", Scroll " + _scrollNotches + ", Drag " + _dragPixels + " px");
            sb.AppendLine("Note: Pass/Fail is the operator's guided verdict, not an automated measurement.");
            return sb.ToString();
        }

        Control BuildAboutTab()
        {
            TextBox about = PanelUi.LogBox(I18n.T(
                "About Hardware Test\n\n" +
                "Keyboard: each physical key should register once; left/right Shift, Ctrl and Alt are separate switches. A key that never lights up, repeats by itself, or stays active after release points to a faulty switch, debris, or a stuck modifier.\n\n" +
                "Display: solid colors expose dead pixels (always dark), stuck pixels (always bright) and wrong-color subpixels. Gradients reveal banding from limited color depth. Text patterns check native-resolution sharpness and scaling.\n\n" +
                "Speaker: left and right channels are separate signals; mono devices cannot prove separation. Test at a safe volume.\n\n" +
                "Microphone: the meter shows input level in dBFS terms - aim for peaks below clipping. Recording and playback confirm the full path: capsule, driver, Windows privacy permission and output device.\n\n" +
                "Webcam: preview confirms sensor, focus, exposure and driver. Windows camera privacy settings or another app can block access.\n\n" +
                "Mouse / Touchpad: buttons, wheel encoder, double-click timing and drag tracking are separate mechanisms; one can fail while others work. Precision touchpad gestures are handled by Windows and configured in Settings.\n\n" +
                "Spec cards read WMI/firmware independently with a timeout, so one slow query never blocks the rest. Values firmware does not expose are shown honestly instead of invented."));
            about.ReadOnly = true;
            about.Dock = DockStyle.Fill;
            return about;
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;
            PanelUi.ApplyTheme(this, palette);
            foreach (SpecCard card in _cards)
                if (card.Value.Parent != null) card.Value.Parent.BackColor = palette.Layer1;
            foreach (KeyValuePair<string, Label> pair in _keyLabels)
            {
                if (_keysSeen.Contains(pair.Key)) continue;
                pair.Value.BackColor = palette.Layer1;
                pair.Value.ForeColor = palette.TextPrimary;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UnhookKeyboard();
                StopMic();
                StopCam();
            }
            base.Dispose(disposing);
        }
    }
}
