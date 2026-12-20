using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// DiagnosticsPanel — Hardware / Core Diagnostics category.
    /// Tabs classify the tests so a technician can jump straight to the failing subsystem:
    ///  1 Profiles (Quick / Full / Stress) · 2 CPU &amp; RAM Stress ·
    ///  3 Disk &amp; SMART · 4 Network &amp; Battery · 5 GPU &amp; 2D Render ·
    ///  6 Peripherals (presence + guided keyboard/mouse/audio confirmation).
    /// Every finished suite is recorded to the unified scan-history timeline
    /// (Dashboard &amp; History tab 3) via ScanHistoryStore.
    /// Results land in one shared, classified results table. UI only: every test lives in
    /// HardwareDiagnosticsHelper and is bounded + cancellable.
    /// </summary>
    public sealed class DiagnosticsPanel : UserControl, IThemeable {
        MoonTabs _tabs;
        PanelUi.BufferedListView _lvResults;
        TextBox _log;
        Label _status;
        FluentButton _cancelBtn;
        CancellationTokenSource _cancellation;
        bool _running;

        // Stress tab inputs
        ComboBox _stressDurationCombo;
        NumericUpDown _ramSizeNum;

        // Disk tab inputs
        TextBox _diskFolderBox;
        NumericUpDown _diskSizeNum;

        // Peripherals tab interactive state (guided confirmation only;
        // nothing typed/clicked here is stored or sent anywhere).
        TextBox _keyTestBox;
        Label _mouseTestLabel;
        Label _peripheralStatus;
        FluentButton _playToneBtn;
        FluentButton _speakerLeftBtn;
        FluentButton _speakerRightBtn;
        FluentButton _speakerBothBtn;
        FluentButton _speakerStopBtn;
        bool _speakerPlaying;
        int _speakerGeneration;
        int _keyPressCount;
        int _mouseClickCount;
        string _lastKeyName = string.Empty;

        readonly List<HardwareDiagnosticsHelper.DiagnosticResult> _results =
            new List<HardwareDiagnosticsHelper.DiagnosticResult>();

        public DiagnosticsPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            Disposed += (sender, e) => GpuPeripheralDiagnosticsHelper.StopSpeakerTest();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(74, 0, 38, 0, 84);
            root.Controls.Add(PanelUi.Header(
                I18n.T("HARDWARE / CORE DIAGNOSTICS"),
                I18n.T("Core Hardware Diagnostics"),
                I18n.T("Quick / Full / Stress profiles plus classified tests: CPU, RAM, disk SMART + speed, network, battery, GPU inventory + 2D render smoke, and peripherals.")), 0, 0);

            _tabs = PanelUi.Tabs(BuildQuickTab(), BuildStressTab(), BuildDiskTab(), BuildNetworkBatteryTab(),
                BuildGpuTab(), BuildPeripheralsTab(), BuildHardwareTestTab(), BuildRamGuidanceTab(),
                BuildTroubleshootCommandsTab(), BuildErrorCatalogTab());
            root.Controls.Add(_tabs, 0, 1);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _cancelBtn = PanelUi.Button(I18n.T("Cancel Running Test"), 170, ButtonKind.Standard, CancelRunning);
            _cancelBtn.Enabled = false;
            bar.Controls.AddRange(new Control[]
            {
                _cancelBtn,
                PanelUi.Button(I18n.T("Export Results CSV…"), 175, ButtonKind.Standard, ExportCsv),
                PanelUi.Button(I18n.T("Clear Results"), 125, ButtonKind.Subtle, ClearResults)
            });
            root.Controls.Add(bar, 0, 2);

            _lvResults = PanelUi.ListView(
                new[] { I18n.T("Category"), I18n.T("Test"), I18n.T("Status"), I18n.T("Metric"), I18n.T("Detail") },
                new[] { 110, 220, 90, 210, 560 });
            root.Controls.Add(_lvResults, 0, 3);

            TableLayoutPanel logArea = PanelUi.Rows(56, 28);
            _log = PanelUi.LogBox(
                I18n.T("Start with Quick Test for a 1-minute health sweep. Stress tests load the machine on purpose — " +
                "run them only when the user is not working, and watch temperatures on laptops."));
            _status = PanelUi.Label(I18n.T("Ready."), 9f, Typography.Weight.Regular, true);
            logArea.Controls.Add(_log, 0, 0);
            logArea.Controls.Add(_status, 0, 1);
            root.Controls.Add(logArea, 0, 4);

            Controls.Add(root);
        }

        // Ctrl+K deep links by position in the strip built above
        // (0 Quick, 3 Network & Battery, 5 Peripherals/speaker,
        // 6 Hardware Test); About injection may prepend a page, so
        // match by the leading number in the tab title instead.
        internal void SelectDiagnosticsSubTab(int number)
        {
            if (_tabs == null) return;
            string prefix = number.ToString() + " \u00b7";
            foreach (TabPage page in _tabs.TabPages)
                if (page.Text != null && page.Text.StartsWith(prefix))
                { _tabs.SelectedTab = page; return; }
        }

        TabPage BuildQuickTab()
        {
            TabPage page = new TabPage(I18n.T("1 · Profiles: Quick / Full / Stress"));
            TableLayoutPanel root = PanelUi.Rows(52, 40, 0);
            Label profileGuide = PanelUi.Label(
                I18n.T("Quick (~1 min): CPU, RAM, disk SMART + speed, network, battery.  " +
                "Full (several min): everything in Quick, longer, plus GPU inventory + 2D render smoke and peripheral presence.  " +
                "Stress: sustained CPU + larger RAM + disk load with a thermal warning - cancel any time with Cancel Running Test. " +
                "Results are classified PASS/WARN/FAIL/INFO/SKIPPED below and each run is added to the scan-history timeline."),
                9.5f, Typography.Weight.Regular, true);
            profileGuide.AutoSize = false;
            profileGuide.Dock = DockStyle.Fill;
            root.Controls.Add(profileGuide, 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Run Quick Profile"), 175, ButtonKind.Primary, RunQuickTest),
                PanelUi.Button(I18n.T("Run Full Profile"), 175, ButtonKind.Primary, RunFullProfile),
                PanelUi.Button(I18n.T("Run Stress Profile"), 185, ButtonKind.Standard, RunStressProfile)
            });
            root.Controls.Add(bar, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildStressTab()
        {
            TabPage page = new TabPage(I18n.T("2 · CPU & RAM Stress"));
            TableLayoutPanel root = PanelUi.Rows(28, 40, 0);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Sustained load with result verification. A verified pass under stress is strong evidence the CPU/RAM path is stable."),
                9.5f, Typography.Weight.Regular, true), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _stressDurationCombo = PanelUi.Combo(new[] { I18n.T("30 seconds"), I18n.T("60 seconds"), I18n.T("120 seconds") }, 1, 130);
            _ramSizeNum = MakeNumeric(256, 8192, 1024);
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Label(I18n.T("CPU stress"), 9.5f, Typography.Weight.Regular, true), _stressDurationCombo,
                PanelUi.Button(I18n.T("Run CPU Stress"), 145, ButtonKind.Primary, RunCpuStress),
                PanelUi.Label(I18n.T("RAM test MB"), 9.5f, Typography.Weight.Regular, true), _ramSizeNum,
                PanelUi.Button(I18n.T("Run RAM Test"), 135, ButtonKind.Primary, RunRamTest)
            });
            root.Controls.Add(bar, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildDiskTab()
        {
            TabPage page = new TabPage(I18n.T("3 · Disk & SMART"));
            TableLayoutPanel root = PanelUi.Rows(28, 40, 0);
            root.Controls.Add(PanelUi.Label(
                I18n.T("SMART/health is read-only WMI. The speed test writes one temp file in the chosen folder, verifies it, then deletes it."),
                9.5f, Typography.Weight.Regular, true), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _diskFolderBox = new TextBox
            {
                Text = Path.GetTempPath(),
                Width = Draw.SI(300),
                Font = Typography.GetMono(9f, FontStyle.Regular),
                Margin = new Padding(0, Draw.SI(3), Draw.SI(8), Draw.SI(4))
            };
            _diskSizeNum = MakeNumeric(16, 2048, 256);
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Check SMART / Health"), 185, ButtonKind.Primary, RunDiskSmart),
                PanelUi.Label(I18n.T("Test folder"), 9.5f, Typography.Weight.Regular, true), _diskFolderBox,
                PanelUi.Button(I18n.T("Browse…"), 90, ButtonKind.Standard, BrowseDiskFolder),
                PanelUi.Label(I18n.T("Size MB"), 9.5f, Typography.Weight.Regular, true), _diskSizeNum,
                PanelUi.Button(I18n.T("Run Speed Test"), 145, ButtonKind.Primary, RunDiskSpeed)
            });
            root.Controls.Add(bar, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildNetworkBatteryTab()
        {
            TabPage page = new TabPage(I18n.T("4 · Network & Battery"));
            TableLayoutPanel root = PanelUi.Rows(28, 40, 0);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Gateway + internet latency and DNS timing separate local NIC faults from WAN/DNS faults. Battery wear compares design vs full-charge capacity."),
                9.5f, Typography.Weight.Regular, true), 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Run Network Latency Test"), 225, ButtonKind.Primary, RunNetwork),
                PanelUi.Button(I18n.T("Check Battery Wear"), 175, ButtonKind.Primary, RunBattery)
            });
            root.Controls.Add(bar, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildGpuTab()
        {
            TabPage page = new TabPage(I18n.T("5 · GPU & 2D Render"));
            TableLayoutPanel root = PanelUi.Rows(52, 40, 0);
            Label gpuGuide = PanelUi.Label(
                I18n.T("GPU inventory reads name/driver/reported AdapterRAM from Win32_VideoController " +
                "(AdapterRAM is uint32 and can under-report above ~4 GiB - see result detail). " +
                "The render check is a bounded offscreen GDI+ 2D drawing smoke test, explicitly NOT a GPU stress/compute test."),
                9.5f, Typography.Weight.Regular, true);
            gpuGuide.AutoSize = false;
            gpuGuide.Dock = DockStyle.Fill;
            root.Controls.Add(gpuGuide, 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Check GPU Inventory / Driver"), 250, ButtonKind.Primary, RunGpuInventory),
                PanelUi.Button(I18n.T("Run 2D Render Smoke (5 s)"), 235, ButtonKind.Primary, RunRenderSmoke)
            });
            root.Controls.Add(bar, 0, 1);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildPeripheralsTab()
        {
            TabPage page = new TabPage(I18n.T("6 · Peripherals"));
            TableLayoutPanel root = PanelUi.Rows(52, 40, 40, 44, 64, 40, 52);
            Label peripheralGuide = PanelUi.Label(
                I18n.T("Presence checks read keyboard/mouse/audio/printer/camera status from WMI/PnP only - " +
                "camera and microphone media is never captured. Then confirm function yourself: type in the box, " +
                "click the mouse area, play the tone, and record the guided result."),
                9.5f, Typography.Weight.Regular, true);
            peripheralGuide.AutoSize = false;
            peripheralGuide.Dock = DockStyle.Fill;
            root.Controls.Add(peripheralGuide, 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _playToneBtn = PanelUi.Button(I18n.T("Play Audio Test Tone"), 195,
                ButtonKind.Standard, PlayTone);
            bar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Check Peripheral Presence"), 235, ButtonKind.Primary, RunPeripheralPresence),
                _playToneBtn,
                PanelUi.Button(I18n.T("Tone Heard (Pass)"), 165, ButtonKind.Standard,
                    () => RecordGuided("Audio tone (guided)", true)),
                PanelUi.Button(I18n.T("Tone Not Heard (Fail)"), 185, ButtonKind.Standard,
                    () => RecordGuided("Audio tone (guided)", false))
            });
            root.Controls.Add(bar, 0, 1);

            // Speaker channel test: its own wrapping toolbar row, so the
            // buttons grow/wrap instead of overlapping at high DPI or in
            // longer translations (PanelUi.Rows makes 40px rows AutoSize).
            FlowLayoutPanel speakerBar = PanelUi.Toolbar();
            _speakerLeftBtn = PanelUi.Button(I18n.T("Speaker test: Left"), 150,
                ButtonKind.Standard,
                () => PlaySpeaker(GpuPeripheralDiagnosticsHelper.SpeakerChannel.Left));
            _speakerRightBtn = PanelUi.Button(I18n.T("Speaker test: Right"), 150,
                ButtonKind.Standard,
                () => PlaySpeaker(GpuPeripheralDiagnosticsHelper.SpeakerChannel.Right));
            _speakerBothBtn = PanelUi.Button(I18n.T("Speaker test: Both"), 150,
                ButtonKind.Standard,
                () => PlaySpeaker(GpuPeripheralDiagnosticsHelper.SpeakerChannel.Both));
            _speakerStopBtn = PanelUi.Button(I18n.T("Speaker test: Stop"), 130,
                ButtonKind.Subtle, StopSpeaker);
            _speakerStopBtn.Enabled = false;
            speakerBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label(I18n.T("Speaker test:"), 9.5f,
                    Typography.Weight.Semibold, false),
                _speakerLeftBtn, _speakerRightBtn, _speakerBothBtn, _speakerStopBtn
            });
            root.Controls.Add(speakerBar, 0, 2);

            _keyTestBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(4))
            };
            _keyTestBox.KeyDown += (sender, e) =>
            {
                _keyPressCount++;
                _lastKeyName = e.KeyCode.ToString();
                UpdatePeripheralStatus();
            };
            root.Controls.Add(_keyTestBox, 0, 3);

            _mouseTestLabel = PanelUi.Label(
                I18n.T("Mouse test area: click here (left/right/middle) - clicks are counted locally only."),
                10f, Typography.Weight.Regular, true);
            _mouseTestLabel.AutoSize = false;
            _mouseTestLabel.Dock = DockStyle.Fill;
            _mouseTestLabel.BorderStyle = BorderStyle.FixedSingle;
            _mouseTestLabel.TextAlign = ContentAlignment.MiddleCenter;
            _mouseTestLabel.MouseDown += (sender, e) =>
            {
                _mouseClickCount++;
                UpdatePeripheralStatus();
            };
            root.Controls.Add(_mouseTestLabel, 0, 4);

            FlowLayoutPanel recordBar = PanelUi.Toolbar();
            recordBar.Controls.AddRange(new Control[]
            {
                PanelUi.Button(I18n.T("Record Keyboard / Mouse Result"), 270, ButtonKind.Primary,
                    RecordKeyboardMouse),
                PanelUi.Button(I18n.T("Reset Interactive Counts"), 220, ButtonKind.Subtle, () =>
                {
                    _keyPressCount = 0;
                    _mouseClickCount = 0;
                    _lastKeyName = string.Empty;
                    _keyTestBox.Clear();
                    UpdatePeripheralStatus();
                })
            });
            root.Controls.Add(recordBar, 0, 5);
            _peripheralStatus = PanelUi.Label(
                I18n.T("Keyboard: 0 key(s). Mouse: 0 click(s). Click the text box and type to start."),
                9f, Typography.Weight.Regular, true);
            // Long speaker-test status (incl. the mono note) wraps inside
            // its own row instead of running past the panel edge.
            _peripheralStatus.AutoSize = false;
            _peripheralStatus.Dock = DockStyle.Fill;
            root.Controls.Add(_peripheralStatus, 0, 6);
            page.Controls.Add(root);
            return page;
        }

        TabPage _ramGuidancePage;

        TabPage BuildRamGuidanceTab()
        {
            _ramGuidancePage = new TabPage(RecoveryDiskHelper.L(
                "8 \u00b7 RAM Test Guidance", "8 \u00b7 Hướng dẫn test RAM",
                "8 \u00b7 内存测试指南"));
            _ramGuidancePage.Controls.Add(new RamGuidancePanel());
            return _ramGuidancePage;
        }

        // Ctrl+K deep link to the RAM guidance tab.
        internal void SelectRamGuidance()
        {
            if (_tabs != null && _ramGuidancePage != null)
                _tabs.SelectedTab = _ramGuidancePage;
        }

        TabPage BuildHardwareTestTab()
        {
            TabPage page = new TabPage(I18n.T("7 · Hardware Test"));
            HardwareTestPanel panel = new HardwareTestPanel();
            page.Controls.Add(panel);
            return page;
        }

        TroubleshootPanel _commandsPanel;
        TroubleshootPanel _errorsPanel;
        TabPage _commandsPage;
        TabPage _errorsPage;

        TabPage BuildTroubleshootCommandsTab()
        {
            _commandsPage = new TabPage(AboutContent.Pick(
                "9 · Troubleshoot Commands", "9 · Lệnh xử lý sự cố", "9 · 故障排查命令"));
            _commandsPanel = new TroubleshootPanel(false);
            _commandsPage.Controls.Add(_commandsPanel);
            return _commandsPage;
        }

        TabPage BuildErrorCatalogTab()
        {
            _errorsPage = new TabPage(AboutContent.Pick(
                "10 · Error Catalog", "10 · Thông báo lỗi & Khắc phục", "10 · 错误目录"));
            _errorsPanel = new TroubleshootPanel(true);
            _errorsPanel.RelatedCommandsRequested += query =>
            {
                if (_commandsPage != null) _tabs.SelectedTab = _commandsPage;
                if (_commandsPanel != null) _commandsPanel.SetSearch(query);
            };
            _errorsPage.Controls.Add(_errorsPanel);
            return _errorsPage;
        }

        // Ctrl+K deep link target.
        internal void SelectTroubleshootTab(bool errors, string query)
        {
            TabPage page = errors ? _errorsPage : _commandsPage;
            if (page != null && _tabs != null) _tabs.SelectedTab = page;
            TroubleshootPanel panel = errors ? _errorsPanel : _commandsPanel;
            if (panel != null && !string.IsNullOrEmpty(query)) panel.SetSearch(query);
        }

        void UpdatePeripheralStatus()
        {
            _peripheralStatus.Text = "Keyboard: " + _keyPressCount + " key(s)" +
                (_lastKeyName.Length > 0 ? " (last: " + _lastKeyName + ")" : string.Empty) +
                ". Mouse: " + _mouseClickCount + " click(s).";
            _mouseTestLabel.Text = "Mouse test area: " + _mouseClickCount +
                " click(s) counted. Click again to keep testing.";
        }

        static NumericUpDown MakeNumeric(int min, int max, int value)
        {
            return new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = value,
                Width = Draw.SI(84),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(12), Draw.SI(4))
            };
        }

        // ------------------------------------------------------------------ test runners

        void RunQuickTest()
        {
            string diskFolder = _diskFolderBox.Text;
            RunSuite("Quick Test", token =>
            {
                List<HardwareDiagnosticsHelper.DiagnosticResult> results =
                    new List<HardwareDiagnosticsHelper.DiagnosticResult>();
                results.Add(HardwareDiagnosticsHelper.CpuTest(3, Environment.ProcessorCount, token));
                results.Add(HardwareDiagnosticsHelper.RamTest(512, 1, token));
                results.AddRange(HardwareDiagnosticsHelper.DiskSmart());
                results.Add(HardwareDiagnosticsHelper.DiskSpeed(diskFolder, 128, token));
                results.AddRange(HardwareDiagnosticsHelper.NetworkLatency(token));
                results.AddRange(HardwareDiagnosticsHelper.BatteryHealth());
                return results;
            });
        }

        void RunFullProfile()
        {
            string diskFolder = _diskFolderBox.Text;
            RunSuite("Full Profile", token =>
            {
                List<HardwareDiagnosticsHelper.DiagnosticResult> results =
                    new List<HardwareDiagnosticsHelper.DiagnosticResult>();
                results.Add(HardwareDiagnosticsHelper.CpuTest(10, Environment.ProcessorCount, token));
                results.Add(HardwareDiagnosticsHelper.RamTest(1024, 2, token));
                results.AddRange(HardwareDiagnosticsHelper.DiskSmart());
                results.Add(HardwareDiagnosticsHelper.DiskSpeed(diskFolder, 256, token));
                results.AddRange(HardwareDiagnosticsHelper.NetworkLatency(token));
                results.AddRange(HardwareDiagnosticsHelper.BatteryHealth());
                results.AddRange(GpuPeripheralDiagnosticsHelper.GpuInventory());
                results.Add(GpuPeripheralDiagnosticsHelper.Render2DSmoke(5, token));
                results.AddRange(GpuPeripheralDiagnosticsHelper.PeripheralPresence());
                return results;
            });
        }

        void RunStressProfile()
        {
            string diskFolder = _diskFolderBox.Text;
            if (MessageBox.Show(this,
                "Stress Profile loads all " + Environment.ProcessorCount +
                " logical processors for 60 seconds, then tests 2 GiB of RAM (3 passes) " +
                "and a 512 MiB disk write/read. Fans will spin up and the machine will " +
                "get hot and slow; on a laptop keep it plugged in, ventilated, and do " +
                "not run this on a machine with known cooling problems. " +
                "You can cancel at any time.\n\nContinue?",
                "Stress Profile - thermal/load warning",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            RunSuite("Stress Profile", token =>
            {
                List<HardwareDiagnosticsHelper.DiagnosticResult> results =
                    new List<HardwareDiagnosticsHelper.DiagnosticResult>();
                results.Add(HardwareDiagnosticsHelper.CpuTest(60, Environment.ProcessorCount, token));
                if (!token.IsCancellationRequested)
                    results.Add(HardwareDiagnosticsHelper.RamTest(2048, 3, token));
                if (!token.IsCancellationRequested)
                    results.Add(HardwareDiagnosticsHelper.DiskSpeed(diskFolder, 512, token));
                return results;
            });
        }

        void RunGpuInventory()
        {
            RunSuite("GPU Inventory", token => GpuPeripheralDiagnosticsHelper.GpuInventory());
        }

        void RunRenderSmoke()
        {
            RunSuite("2D Render Smoke", token => new List<HardwareDiagnosticsHelper.DiagnosticResult>
            {
                GpuPeripheralDiagnosticsHelper.Render2DSmoke(5, token)
            });
        }

        void RunPeripheralPresence()
        {
            RunSuite("Peripheral Presence",
                token => GpuPeripheralDiagnosticsHelper.PeripheralPresence());
        }

        // Existing entry point: same button, now plays the both-channels
        // pattern (440 Hz then 1 kHz) instead of one 880 Hz beep.
        void PlayTone()
        {
            PlaySpeaker(GpuPeripheralDiagnosticsHelper.SpeakerChannel.Both);
        }

        void PlaySpeaker(GpuPeripheralDiagnosticsHelper.SpeakerChannel channel)
        {
            if (_speakerPlaying) return;
            _speakerPlaying = true;
            int generation = ++_speakerGeneration;
            SetSpeakerButtonsEnabled();
            _peripheralStatus.Text = I18n.T(
                channel == GpuPeripheralDiagnosticsHelper.SpeakerChannel.Left
                    ? "Speaker test: playing left channel only (440 Hz, two pulses)..."
                    : channel == GpuPeripheralDiagnosticsHelper.SpeakerChannel.Right
                        ? "Speaker test: playing right channel only (1 kHz, three pulses)..."
                        : "Speaker test: playing both channels (440 Hz, then 1 kHz)...");
            string error = GpuPeripheralDiagnosticsHelper.StartSpeakerTest(channel);
            if (error != null)
            {
                _speakerPlaying = false;
                SetSpeakerButtonsEnabled();
                _peripheralStatus.Text = string.Format(
                    I18n.T("Speaker test: could not play: {0} Press Tone Not Heard (Fail) to record it, then check the audio driver/service and default output device."),
                    error);
                return;
            }
            int waitMs = GpuPeripheralDiagnosticsHelper.SpeakerTestDurationMs(channel) + 150;
            Task.Run(() =>
            {
                Thread.Sleep(waitMs);
                PanelUi.Ui(this, () =>
                {
                    // A Stop (or a newer test) bumped the generation.
                    if (IsDisposed || generation != _speakerGeneration) return;
                    _speakerPlaying = false;
                    SetSpeakerButtonsEnabled();
                    _peripheralStatus.Text = I18n.T(
                        "Speaker test: done. If you heard it on the expected side, press Tone Heard (Pass); otherwise Tone Not Heard (Fail). Note: a mono speaker or mono audio setting plays every channel through the same speaker, so left/right cannot be separated there.");
                });
            });
        }

        void StopSpeaker()
        {
            if (!_speakerPlaying) return;
            _speakerGeneration++;
            GpuPeripheralDiagnosticsHelper.StopSpeakerTest();
            _speakerPlaying = false;
            SetSpeakerButtonsEnabled();
            _peripheralStatus.Text = I18n.T("Speaker test: stopped.");
        }

        void SetSpeakerButtonsEnabled()
        {
            if (_playToneBtn != null) _playToneBtn.Enabled = !_speakerPlaying;
            if (_speakerLeftBtn != null) _speakerLeftBtn.Enabled = !_speakerPlaying;
            if (_speakerRightBtn != null) _speakerRightBtn.Enabled = !_speakerPlaying;
            if (_speakerBothBtn != null) _speakerBothBtn.Enabled = !_speakerPlaying;
            if (_speakerStopBtn != null) _speakerStopBtn.Enabled = _speakerPlaying;
        }

        void RecordGuided(string testName, bool passed)
        {
            AddResults(new List<HardwareDiagnosticsHelper.DiagnosticResult>
            {
                new HardwareDiagnosticsHelper.DiagnosticResult
                {
                    Category = "Peripherals",
                    TestName = testName,
                    ResultStatus = passed
                        ? HardwareDiagnosticsHelper.Status.Pass
                        : HardwareDiagnosticsHelper.Status.Fail,
                    Metric = passed ? "operator confirmed" : "operator reported failure",
                    Detail = passed
                        ? "Operator confirmed the guided check worked. This is a human " +
                          "confirmation, not an automated measurement."
                        : "Operator reported the guided check did not work. Check the " +
                          "device, cable/port, driver, and Windows privacy/service settings.",
                    Duration = TimeSpan.Zero
                }
            });
            ScanHistoryStore.Record("Diagnostic", testName,
                passed ? "PASS (guided)" : "FAIL (guided)",
                "Guided peripheral confirmation recorded by operator.");
            _status.Text = testName + " recorded: " + (passed ? "PASS" : "FAIL") + ".";
        }

        void RecordKeyboardMouse()
        {
            AddResults(new List<HardwareDiagnosticsHelper.DiagnosticResult>
            {
                new HardwareDiagnosticsHelper.DiagnosticResult
                {
                    Category = "Peripherals",
                    TestName = "Keyboard input (guided)",
                    ResultStatus = _keyPressCount > 0
                        ? HardwareDiagnosticsHelper.Status.Pass
                        : HardwareDiagnosticsHelper.Status.Info,
                    Metric = _keyPressCount + " key(s)",
                    Detail = _keyPressCount > 0
                        ? "Keys reached the test box (last: " + _lastKeyName +
                          "). Typed content was not stored."
                        : "No keys were pressed in the test box, so the keyboard was not " +
                          "functionally confirmed (INFO, not a failure).",
                    Duration = TimeSpan.Zero
                },
                new HardwareDiagnosticsHelper.DiagnosticResult
                {
                    Category = "Peripherals",
                    TestName = "Mouse click (guided)",
                    ResultStatus = _mouseClickCount > 0
                        ? HardwareDiagnosticsHelper.Status.Pass
                        : HardwareDiagnosticsHelper.Status.Info,
                    Metric = _mouseClickCount + " click(s)",
                    Detail = _mouseClickCount > 0
                        ? "Clicks reached the mouse test area."
                        : "No clicks were made in the test area, so the mouse was not " +
                          "functionally confirmed (INFO, not a failure).",
                    Duration = TimeSpan.Zero
                }
            });
            ScanHistoryStore.Record("Diagnostic", "Keyboard / mouse (guided)",
                _keyPressCount + " key(s), " + _mouseClickCount + " click(s)",
                "Guided interactive peripheral confirmation.");
            _status.Text = I18n.T("Keyboard / mouse guided result recorded.");
        }

        void RunCpuStress()
        {
            int seconds = _stressDurationCombo.SelectedIndex == 0 ? 30
                : _stressDurationCombo.SelectedIndex == 2 ? 120 : 60;
            if (MessageBox.Show(this,
                "CPU stress will load all " + Environment.ProcessorCount + " logical processors for " +
                seconds + " seconds. Fans will spin up; on a laptop keep it plugged in and ventilated.\n\nContinue?",
                "CPU Stress Test", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            RunSuite("CPU Stress", token => new List<HardwareDiagnosticsHelper.DiagnosticResult>
            {
                HardwareDiagnosticsHelper.CpuTest(seconds, Environment.ProcessorCount, token)
            });
        }

        void RunRamTest()
        {
            int megabytes = (int)_ramSizeNum.Value;
            RunSuite("RAM Test", token => new List<HardwareDiagnosticsHelper.DiagnosticResult>
            {
                HardwareDiagnosticsHelper.RamTest(megabytes, 2, token)
            });
        }

        void RunDiskSmart()
        {
            RunSuite("Disk SMART / Health", token => HardwareDiagnosticsHelper.DiskSmart());
        }

        void RunDiskSpeed()
        {
            string folder = _diskFolderBox.Text;
            int megabytes = (int)_diskSizeNum.Value;
            RunSuite("Disk Speed", token => new List<HardwareDiagnosticsHelper.DiagnosticResult>
            {
                HardwareDiagnosticsHelper.DiskSpeed(folder, megabytes, token)
            });
        }

        void RunNetwork()
        {
            RunSuite("Network Latency", token => HardwareDiagnosticsHelper.NetworkLatency(token));
        }

        void RunBattery()
        {
            RunSuite("Battery Wear", token => HardwareDiagnosticsHelper.BatteryHealth());
        }

        void BrowseDiskFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog
            {
                Description = "Folder for the disk speed test temp file (choose the drive you want to measure)"
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    _diskFolderBox.Text = dialog.SelectedPath;
            }
        }

        /// <summary>Runs one suite off the UI thread; only one suite at a time, always cancellable.</summary>
        void RunSuite(string suiteName,
            Func<CancellationToken, List<HardwareDiagnosticsHelper.DiagnosticResult>> work)
        {
            if (_running)
            {
                MessageBox.Show(this, "A diagnostic suite is already running. Cancel it or wait for it to finish.",
                    "Diagnostics", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _running = true;
            _cancellation = new CancellationTokenSource();
            CancellationToken token = _cancellation.Token;
            _cancelBtn.Enabled = true;
            AppLog.Info("diagnostics", "suite start " + suiteName);
            _status.Text = "Running " + suiteName + "…";
            PanelUi.AppendLog(_log, suiteName + " started.");

            Task.Run(() =>
            {
                List<HardwareDiagnosticsHelper.DiagnosticResult> results;
                try { results = work(token); }
                catch (Exception ex)
                {
                    results = new List<HardwareDiagnosticsHelper.DiagnosticResult>
                    {
                        new HardwareDiagnosticsHelper.DiagnosticResult
                        {
                            Category = suiteName,
                            TestName = suiteName,
                            ResultStatus = HardwareDiagnosticsHelper.Status.Fail,
                            Metric = ex.GetType().Name,
                            Detail = ex.Message
                        }
                    };
                }
                // Count + record on the background thread: PanelUi.Ui can
                // drop its callback if the panel has no handle, and the
                // timeline entry must not be lost with it.
                int pass = 0, warn = 0, fail = 0;
                foreach (HardwareDiagnosticsHelper.DiagnosticResult r in results)
                {
                    if (r.ResultStatus == HardwareDiagnosticsHelper.Status.Pass) pass++;
                    else if (r.ResultStatus == HardwareDiagnosticsHelper.Status.Warn) warn++;
                    else if (r.ResultStatus == HardwareDiagnosticsHelper.Status.Fail) fail++;
                }
                AppLog.Info("diagnostics", "suite finish " + suiteName + " pass=" + pass + " warn=" + warn + " fail=" + fail);
                ScanHistoryStore.Record("Diagnostic", suiteName,
                    pass + " pass, " + warn + " warn, " + fail + " fail",
                    results.Count + " classified result(s). See Hardware Diagnostics " +
                    "results table / CSV export for detail.");
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _running = false;
                    _cancelBtn.Enabled = false;
                    AddResults(results);
                    _status.Text = suiteName + " finished: " + pass + " pass · " + warn +
                                   " warn · " + fail + " fail.";
                    PanelUi.AppendLog(_log, _status.Text);
                });
            });
        }

        void CancelRunning()
        {
            if (_cancellation != null) _cancellation.Cancel();
            _status.Text = I18n.T("Cancelling…");
        }

        void AddResults(List<HardwareDiagnosticsHelper.DiagnosticResult> results)
        {
            _lvResults.BeginUpdate();
            try
            {
                foreach (HardwareDiagnosticsHelper.DiagnosticResult result in results)
                {
                    _results.Add(result);
                    ListViewItem item = new ListViewItem(result.Category) { Tag = result };
                    item.SubItems.Add(result.TestName);
                    item.SubItems.Add(result.StatusText);
                    item.SubItems.Add(result.Metric);
                    item.SubItems.Add(result.Detail);
                    _lvResults.Items.Add(item);
                }
            }
            finally { _lvResults.EndUpdate(); }
            if (_lvResults.Items.Count > 0)
                _lvResults.EnsureVisible(_lvResults.Items.Count - 1);
        }

        void ClearResults()
        {
            _results.Clear();
            _lvResults.Items.Clear();
            _status.Text = I18n.T("Results cleared.");
        }

        void ExportCsv()
        {
            if (_results.Count == 0)
            {
                MessageBox.Show(this, "Run a diagnostic first, then export its results.",
                    "Diagnostics", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = "diagnostics-" + Environment.MachineName + "-" +
                           DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".csv"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Category,Test,Status,Metric,Detail,DurationSeconds");
                foreach (HardwareDiagnosticsHelper.DiagnosticResult r in _results)
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        PanelUi.CsvEscape(r.Category),
                        PanelUi.CsvEscape(r.TestName),
                        PanelUi.CsvEscape(r.StatusText),
                        PanelUi.CsvEscape(r.Metric),
                        PanelUi.CsvEscape(r.Detail),
                        r.Duration.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture)
                    }));
                }
                try
                {
                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
                    _status.Text = "Exported " + _results.Count + " result(s) to " + dialog.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Export failed: " + ex.Message, "Diagnostics",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _cancellation != null)
            {
                _cancellation.Cancel();
                _cancellation.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
