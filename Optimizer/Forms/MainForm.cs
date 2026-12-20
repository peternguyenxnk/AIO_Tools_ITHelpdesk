using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    public sealed partial class MainForm : Form {
        Dictionary<string, string> translationList;

        // Execution Control tab
        TabPage executionControlTab;
        ExecutionControlPanel _executionControlPanel;

        // Application Config & ISO 27001 Reporting tab
        TabPage applicationConfigTab;
        ApplicationConfigPanel _applicationConfigPanel;

        // Network Monitor & Diagnostics tab
        TabPage networkMonitorTab;
        NetworkMonitorPanel _networkMonitorPanel;

        // CIS Benchmark Win11 & Restore Defaults tab
        TabPage cisBenchmarkTab;
        CisBenchmarkPanel _cisBenchmarkPanel;

        // Device, Driver, Wi-Fi Backup & Health tab
        TabPage deviceDriverTab;
        DeviceDriverPanel _deviceDriverPanel;

        // Phase 2: Security Triage / Hardware Diagnostics tabs.
        // dashboardTab is the System & Scan History subtab of the
        // History & Recovery host (see MainForm.HistoryRecovery.cs);
        // the field name is kept for the moved page.
        TabPage dashboardTab;
        DashboardPanel _dashboardPanel;
        TabPage yaraScannerTab;
        YaraScannerPanel _yaraScannerPanel;
        TabPage diagnosticsTab;
        DiagnosticsPanel _diagnosticsPanel;

        // Safety: History & Recovery host page (internal name
        // restoreUndoTab): System & Scan History + Restore & Undo
        // (Global Restore Default / undo + restore points).
        TabPage restoreUndoTab;
        RestoreUndoPanel _restoreUndoPanel;

        // Security: Browser-extension audit + MFA/account posture (v1.0.3 Batch 3)
        TabPage browserAccountTab;
        BrowserAccountSecurityPanel _browserAccountPanel;

        // Security: Secure Erase / Media Sanitization NIST SP 800-88 (v1.0.3 Batch 4)
        TabPage secureEraseTab;
        SecureErasePanel _secureErasePanel;

        // Home: Modern Overview dashboard (v1.0.3 Batch 5) - first tab
        TabPage overviewTab;
        TabPage _projectAboutTab;
        OverviewPanel _overviewPanel;
        ToggleCatalogSection _catalogGeneral;
        ToggleCatalogSection _catalogWindows;
        // Windows Features sections moved into the single General tab
        // (owner combine, 2026-12-19); kept for OS-version visibility.
        readonly List<Control> _windowsFeatureSections = new List<Control>();

        // Remaining R2: alerts/audit, software/license, playbooks
        TabPage alertsAuditTab;
        NotificationAuditPanel _alertsAuditPanel;
        TabPage softwareLicenseTab;
        SoftwareLicensePanel _softwareLicensePanel;
        TabPage playbooksTab;
        PlaybooksPanel _playbooksPanel;

        // Remaining R3: cloud readiness (local only, no server, disabled default)
        TabPage cloudTab;
        CloudReadinessPanel _cloudPanel;

        // Utilities: PDF Tools / Screenshot / File Compression (amber module)
        TabPage utilitiesTab;
        UtilitiesPanel _utilitiesPanel;

        // Portable Apps catalog (Utilities group, before Options)
        TabPage portableAppsTab;
        PortableAppsPanel _portableAppsPanel;
        System.Windows.Forms.Timer _alertTimer;
        bool _alertChecksStarted;
        DateTime _lastAlertCheckUtc = DateTime.MinValue;
        readonly Dictionary<string, ToggleCard> _tweakCardsById = new Dictionary<string, ToggleCard>();
        readonly Dictionary<string, bool> _tweakLastKnownState = new Dictionary<string, bool>();
        bool _suppressTweakUndoRecording;

        // Bottom single-line system status bar
        BottomStatusBar _bottomStatusBar;

        sealed class BottomStatusBar : Panel, IThemeable {
            readonly Label _left;
            readonly Label _right;
            readonly Panel _adminBadge;

            public BottomStatusBar()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                DoubleBuffered = true;
                Dock = DockStyle.Bottom;
                Height = Draw.SI(32);
                Padding = new Padding(Draw.SI(14), 0, Draw.SI(14), 0);

                _left = new Label
                {
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    Font = Typography.GetMono(9f)
                };

                _right = new Label
                {
                    Dock = DockStyle.Right,
                    Width = Draw.SI(240),
                    TextAlign = ContentAlignment.MiddleRight,
                    AutoEllipsis = true,
                    Font = Typography.GetMono(9f)
                };

                _adminBadge = new Panel
                {
                    Dock = DockStyle.Right,
                    Width = Draw.SI(88),
                    Margin = new Padding(Draw.SI(8), 0, 0, 0)
                };
                _adminBadge.Paint += AdminBadge_Paint;

                Controls.Add(_left);
                Controls.Add(_right);
                Controls.Add(_adminBadge);
            }

            void AdminBadge_Paint(object sender, PaintEventArgs e)
            {
                Palette p = ThemeManager.Current;
                Graphics g = e.Graphics;
                g.Clear(p.Sidebar);
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color bg = p.IsDark ? Color.FromArgb(16, 43, 34) : Color.FromArgb(220, 252, 231);
                Color border = p.IsDark ? Color.FromArgb(27, 77, 59) : Color.FromArgb(187, 247, 208);
                Color fg = p.Success;

                int badgeH = Draw.SI(20);
                int badgeW = _adminBadge.Width - Draw.SI(8);
                int bx = Draw.SI(8);
                int by = (_adminBadge.Height - badgeH) / 2;
                RectangleF rect = new RectangleF(bx, by, badgeW - 1, badgeH - 1);

                using (GraphicsPath path = Draw.RoundedRect(rect, Draw.S(6)))
                {
                    using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, path);
                    using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
                }

                float dot = Draw.S(5.5f);
                float dotX = bx + Draw.S(8);
                float dotY = by + (badgeH - dot) / 2f;
                using (SolidBrush db = new SolidBrush(fg))
                    g.FillEllipse(db, dotX, dotY, dot, dot);

                Rectangle textRect = new Rectangle((int)(dotX + dot + Draw.S(5)), by, Math.Max(0, badgeW - (int)(dot + Draw.S(16))), badgeH);
                TextRenderer.DrawText(g, "ADMIN", Typography.GetMono(8.5f, FontStyle.Bold), textRect, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }

            public void SetInfo(string leftText, string rightText)
            {
                // Strip trailing " • Administrator" since it is rendered as a dedicated semantic badge
                if (!string.IsNullOrEmpty(leftText))
                {
                    leftText = leftText.Replace("  •  Administrator", string.Empty)
                                       .Replace(" • Administrator", string.Empty);
                }
                _left.Text = leftText;
                _right.Text = rightText;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                using (Pen border = new Pen(ThemeManager.Current.Stroke))
                {
                    e.Graphics.DrawLine(border, 0, 0, Width, 0);
                }
            }

            public void ApplyTheme(Palette palette)
            {
                BackColor = palette.Sidebar;
                _left.BackColor = palette.Sidebar;
                _left.ForeColor = palette.TextSecondary;
                _right.BackColor = palette.Sidebar;
                _right.ForeColor = palette.TextSecondary;
                _adminBadge.BackColor = palette.Sidebar;
                _adminBadge.Invalidate();
                Invalidate();
            }
        }

        List<StartupItem> _startUpItems = new List<StartupItem>();
        List<BackupStartupItem> _backupItems = new List<BackupStartupItem>();

        List<string> _hostsEntries = new List<string>();
        List<string> _customCommands = new List<string>();
        List<string> _desktopItems = new List<string>();
        int _modernAppsLoad;
        int _startupItemsLoad;
        int _availableFontsLoad;

        bool _trayMenu = false;

        List<PingReply> _pingResults;
        string _shodanIP = string.Empty;

        //NetworkMonitor _networkMonitor;
        //double uploadSpeed = 0;
        //double downloadSpeed = 0;
        //bool _networkMonitoringSupported = true;

        DesktopItemType _desktopItemType = DesktopItemType.Program;
        DesktopTypePosition _desktopItemPosition = DesktopTypePosition.Top;

        public List<AppInfo> AppsFromFeed = new List<AppInfo>();
        readonly string _feedLink = "https://raw.githubusercontent.com/peternguyenxnk/AIO_Tools_ITHelpdesk/main/feed.json";
        readonly string _feedImages = "https://raw.githubusercontent.com/peternguyenxnk/AIO_Tools_ITHelpdesk/main/images/feed.zip";

        readonly string _licenseLink = "https://www.gnu.org/licenses/gpl-3.0.en.html";
        readonly string _discordLink = "https://discord.gg/RmHYWMxWfJ";
        readonly string _githubProjectLink = Constants.GITHUB_REPO;
        readonly string _paypalSupportLink = "https://www.paypal.com/paypalme/nguyenthephuong";

        readonly string _latestVersionLink = "https://raw.githubusercontent.com/peternguyenxnk/AIO_Tools_ITHelpdesk/main/version.txt";
        readonly string _changelogRawLink = "https://raw.githubusercontent.com/peternguyenxnk/AIO_Tools_ITHelpdesk/main/CHANGELOG.md";
        readonly string _faqSectionLink = "https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk/blob/main/FAQ.md";

        readonly string _bugReportLink = "https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk/issues/new?assignees=&labels=&projects=&template=bug_report.md&title=";
        readonly string _featureRequestLink = "https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk/issues/new?assignees=&labels=&projects=&template=feature_request.md&title=";

        string _noNewVersionMessage = "You already have the latest version!";
        string _betaVersionMessage = "You are using an experimental version!";
        string _newVersionMessage = "A new version is available. Open the GitHub Releases page to download the ZIP manually?\n(This app does not auto-download or replace itself: releases ship as a ZIP with no published hash to verify against.)";

        readonly string _blockedIP = "0.0.0.0";

        string _restartMessage = "Restart to apply changes?";
        string _removeStartupItemsMessage = "Are you sure you want to delete these startup items?\n\n";
        string _removeHostsEntriesMessage = "Are you sure you want to delete all hosts entries?";
        string _removeDesktopItemsMessage = "Are you sure you want to delete all desktop items?";
        string _removeModernAppsMessage = "Are you sure you want to uninstall the following app(s)?";
        string _errorModernAppsMessage = "The following app(s) couldn't be uninstalled:\n";
        string _repairMessage = "Reset this app's own data and restart?\n\nThis permanently deletes the app data folder (ProgramData\\Optimizer, legacy internal folder name kept for compatibility): settings/preferences, app logs, extracted icons, ready-made menu/script files, and startup-item backups.\n\nIt does NOT undo Windows tweaks already applied, does not remove registry/context-menu entries Integrator created, and does not touch your documents or other programs.";
        string _flushDNSMessage = "Are you sure you wish to flush the DNS cache of Windows?\n\nThis will cause internet disconnection for a moment and it may be needed a restart to function properly.";
        string _uwpRestoreMessage = "Are you sure you want to do this?";
        string _reinforcePoliciesMessage = "Are you sure you want to re-apply your current active policies?";

        string _byteSizeNullString = " b";
        string _primaryItemTag = "_primary";

        bool _skipOneDrive = false;
        bool _skipSystemRestore = false;

        string[] _currentDNS;
        string[] _availableFonts = new string[0];
        List<string> _systemVariables = new List<string>();

        ColorOverrider _colorOverrider;

        List<TreeNode> _hwDetailed;
        TreeNode[] _hwSummarized;

        bool _cleanSelectAll = true;

        UpdateForm _updateForm;
        ToolTip _updateToolTip;

        bool _disableIndicium;
        bool _disableAppsTool;
        bool _disableHostsEditor;
        bool _disableUWPApps;
        bool _disableStartupTool;
        bool _disableCleaner;
        bool _disableIntegrator;
        bool _disablePinger;

        private int GetItemPadding()
        {
            return Program.DPI_PREFERENCE / 2;
        }

        private string NewDownloadLink(string latestVersion, string executableName)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk/releases/download/{0}/{1}",
                Uri.EscapeDataString(latestVersion), Uri.EscapeDataString(executableName));
        }

        private static Version NormalizeReleaseVersion(Version version)
        {
            return new Version(version.Major, version.Minor,
                Math.Max(0, version.Build), Math.Max(0, version.Revision));
        }

        private static bool TryParseReleaseVersion(string value, out Version version)
        {
            Version parsed;
            if (!Version.TryParse((value ?? string.Empty).Trim(), out parsed))
            {
                version = null;
                return false;
            }

            version = NormalizeReleaseVersion(parsed);
            return true;
        }

        private static Version GetCurrentReleaseVersion()
        {
            Version version;
            if (!TryParseReleaseVersion(Program.GetCurrentVersionTostring(), out version))
            {
                throw new InvalidOperationException("AIO Tools IT Helpdesk current version is invalid.");
            }

            return version;
        }

        private static bool IsHttpNotFound(WebException exception)
        {
            WebResponse response = exception.Response;
            if (response == null) return false;

            try
            {
                HttpWebResponse httpResponse = response as HttpWebResponse;
                return httpResponse != null && httpResponse.StatusCode == HttpStatusCode.NotFound;
            }
            finally
            {
                response.Close();
            }
        }

        private static string GetWebExceptionMessage(string operation, WebException exception, string requestUrl = null)
        {
            WebResponse response = exception.Response;
            HttpWebResponse httpResponse = response as HttpWebResponse;

            try
            {
                if (string.IsNullOrWhiteSpace(requestUrl) && response != null && response.ResponseUri != null)
                {
                    requestUrl = response.ResponseUri.GetLeftPart(UriPartial.Path);
                }

                string target = string.IsNullOrWhiteSpace(requestUrl) ? string.Empty : " URL: " + requestUrl + ".";
                if (httpResponse != null)
                {
                    return string.Format(CultureInfo.InvariantCulture,
                        "{0}. The server returned HTTP {1} ({2}). Network status: {3}.{4}",
                        operation, (int)httpResponse.StatusCode, httpResponse.StatusCode, exception.Status, target);
                }

                string hint;
                switch (exception.Status)
                {
                    case WebExceptionStatus.SecureChannelFailure:
                        hint = " The TLS handshake could not be completed. Check Windows date/time, Windows updates, system TLS settings, and HTTPS inspection by any proxy or firewall. Certificate validation remains enabled.";
                        break;
                    case WebExceptionStatus.TrustFailure:
                        hint = " TLS certificate validation failed. Check Windows date/time and the trusted root certificate store. Certificate validation has not been bypassed.";
                        break;
                    case WebExceptionStatus.NameResolutionFailure:
                    case WebExceptionStatus.ProxyNameResolutionFailure:
                        hint = " Check DNS resolution and the configured proxy.";
                        break;
                    case WebExceptionStatus.ConnectFailure:
                        hint = " The connection could not be established. Check network access, proxy settings, and firewall rules.";
                        break;
                    case WebExceptionStatus.Timeout:
                        hint = " The request timed out. Check network connectivity and proxy availability.";
                        break;
                    default:
                        hint = string.Empty;
                        break;
                }

                string details = exception.Message;
                if (exception.InnerException != null)
                {
                    details += " Details: " + exception.InnerException.GetBaseException().Message;
                }

                return string.Format(CultureInfo.InvariantCulture,
                    "{0}. {1} (network status: {2}).{3}{4}",
                    operation, details, exception.Status, hint, target);
            }
            finally
            {
                if (response != null) response.Close();
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        private static void ValidateDownloadedExecutable(string path)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] dosHeader = new byte[64];
                if (stream.Read(dosHeader, 0, dosHeader.Length) != dosHeader.Length ||
                    dosHeader[0] != 0x4D || dosHeader[1] != 0x5A)
                {
                    throw new InvalidDataException("The downloaded update is not a valid Windows executable.");
                }

                int peHeaderOffset = BitConverter.ToInt32(dosHeader, 0x3C);
                if (peHeaderOffset < dosHeader.Length || peHeaderOffset > stream.Length - 4)
                {
                    throw new InvalidDataException("The downloaded update has an invalid PE header.");
                }

                stream.Position = peHeaderOffset;
                byte[] peSignature = new byte[4];
                if (stream.Read(peSignature, 0, peSignature.Length) != peSignature.Length ||
                    peSignature[0] != 0x50 || peSignature[1] != 0x45 ||
                    peSignature[2] != 0 || peSignature[3] != 0)
                {
                    throw new InvalidDataException("The downloaded update has an invalid PE signature.");
                }
            }
        }

        private void DownloadUpdateAsset(string latestVersion, string executableName, string destination)
        {
            string downloadUrl = NewDownloadLink(latestVersion, executableName);
            try
            {
                using (WebClient downloader = new UpdateWebClient())
                {
                    downloader.DownloadFile(downloadUrl, destination);
                }
            }
            catch (WebException ex)
            {
                ex.Data["RequestUrl"] = downloadUrl;
                throw;
            }

            ValidateDownloadedExecutable(destination);
        }

        private void DownloadUpdateExecutable(string latestVersion, string destination)
        {
            string preferredName = "AIOToolsITHelpdesk.exe";
            string fallbackName = "AIOToolsITHelpdesk-" + latestVersion + ".exe";

            try
            {
                try
                {
                    DownloadUpdateAsset(latestVersion, preferredName, destination);
                    return;
                }
                catch (WebException ex)
                {
                    if (!IsHttpNotFound(ex)) throw;
                    TryDeleteFile(destination);
                }

                try
                {
                    DownloadUpdateAsset(latestVersion, fallbackName, destination);
                }
                catch (WebException ex)
                {
                    bool notFound = IsHttpNotFound(ex);
                    TryDeleteFile(destination);
                    if (notFound)
                    {
                        throw new FileNotFoundException(
                            string.Format(CultureInfo.InvariantCulture,
                                "The {0} release contains neither AIOToolsITHelpdesk.exe nor {1}.", latestVersion, fallbackName), ex);
                    }
                    throw;
                }
            }
            catch
            {
                TryDeleteFile(destination);
                throw;
            }
        }

        private async void CheckForUpdate(bool silentCheck = false)
        {
            string latestVersion;
            try
            {
                latestVersion = await Task.Run(() =>
                {
                    using (WebClient client = new UpdateWebClient { Encoding = Encoding.UTF8 })
                        return client.DownloadString(_latestVersionLink).Trim();
                });
            }
            catch (WebException ex)
            {
                string message = GetWebExceptionMessage("Could not check for updates", ex, _latestVersionLink);
                Logger.LogError("MainForm.CheckForUpdate", message, ex.StackTrace);
                if (!silentCheck)
                {
                    FluentMessageBox.Show(message, Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.CheckForUpdate", ex.Message, ex.StackTrace);
                if (!silentCheck)
                {
                    FluentMessageBox.Show(ex.Message, Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            if (string.IsNullOrWhiteSpace(latestVersion)) return;

            Version latestVersionValue;
            if (!TryParseReleaseVersion(latestVersion, out latestVersionValue))
            {
                const string message = "The update service returned an invalid version number.";
                Logger.LogError("MainForm.CheckForUpdate", message + " Value: " + latestVersion, string.Empty);
                if (!silentCheck)
                {
                    FluentMessageBox.Show(message, Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            int versionComparison = latestVersionValue.CompareTo(GetCurrentReleaseVersion());
            if (versionComparison > 0)
            {
                if (silentCheck)
                {
                    SetUpdateAvailableIndicatorVisible(true);
                    return;
                }

                _updateForm = new UpdateForm(_newVersionMessage, true, ParseChangelog(), latestVersion);
                if (_updateForm.ShowDialog() == DialogResult.Yes)
                {
                    // Honest notify-only: the release asset is
                    // AIO_Helpdesk_Tools_<Version>.zip and no hash is published, so
                    // this app must not download/replace itself. Open the
                    // official Releases page for a manual, verifiable update.
                    try
                    {
                        System.Diagnostics.Process.Start(
                            "https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk/releases");
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError("MainForm.CheckForUpdate.OpenReleases", ex.Message, ex.StackTrace);
                        FluentMessageBox.Show(I18n.T("Could not open the Releases page. Visit github.com/peternguyenxnk/AIO_Tools_ITHelpdesk/releases manually."));
                    }
                }
            }
            else if (versionComparison == 0)
            {
                if (!silentCheck)
                {
                    _updateForm = new UpdateForm(_noNewVersionMessage, false, string.Empty, latestVersion);
                    _updateForm.ShowDialog();
                }
            }
            else
            {
                if (!silentCheck)
                {
                    _updateForm = new UpdateForm(_betaVersionMessage, false, string.Empty, latestVersion);
                    _updateForm.ShowDialog();
                }
            }
        }

        private void EnableToggleEvents()
        {
            officeTelemetrySw.ToggleClicked += new EventHandler(toggleSwitch12_Click);
            telemetryTasksSw.ToggleClicked += new EventHandler(toggleSwitch11_Click);
            defenderTelemetrySw.ToggleClicked += new EventHandler(DefenderTelemetrySw_ToggleClicked);
            superfetchSw.ToggleClicked += new EventHandler(toggleSwitch10_Click);
            homegroupSw.ToggleClicked += new EventHandler(toggleSwitch9_Click);
            reportingSw.ToggleClicked += new EventHandler(toggleSwitch8_Click);
            mediaSharingSw.ToggleClicked += new EventHandler(toggleSwitch6_Click);
            printSw.ToggleClicked += new EventHandler(toggleSwitch5_Click);
            systemRestoreSw.ToggleClicked += new EventHandler(toggleSwitch4_Click);
            performanceSw.ToggleClicked += new EventHandler(toggleSwitch1_Click);
            noMenuDelaySw.ToggleClicked += new EventHandler(NoMenuDelaySw_ToggleClicked);
            allTrayIconsSw.ToggleClicked += new EventHandler(AllTrayIconsSw_ToggleClicked);
            networkSw.ToggleClicked += new EventHandler(toggleSwitch2_Click);
            spellSw.ToggleClicked += new EventHandler(toggleSwitch28_Click);
            inkSw.ToggleClicked += new EventHandler(toggleSwitch29_Click);
            driversSw.ToggleClicked += new EventHandler(toggleSwitch30_Click);
            sensorSw.ToggleClicked += new EventHandler(toggleSwitch20_Click);
            privacySw.ToggleClicked += new EventHandler(toggleSwitch21_Click);
            telemetryServicesSw.ToggleClicked += new EventHandler(toggleSwitch23_Click);
            autoUpdatesSw.ToggleClicked += new EventHandler(toggleSwitch24_Click);
            peopleSw.ToggleClicked += new EventHandler(toggleSwitch25_Click);
            adsSw.ToggleClicked += new EventHandler(toggleSwitch26_Click);
            xboxSw.ToggleClicked += new EventHandler(toggleSwitch17_Click);
            cortanaSw.ToggleClicked += new EventHandler(toggleSwitch16_Click);
            edgeAiSw.ToggleClicked += new EventHandler(EdgeAiSw_ToggleClicked);
            edgeTelemetrySw.ToggleClicked += new EventHandler(EdgeTelemetrySw_ToggleClicked);
            gameBarSw.ToggleClicked += new EventHandler(toggleSwitch15_Click);
            uODSw.ToggleClicked += new EventHandler(toggleSwitch14_Click);
            oldMixerSw.ToggleClicked += new EventHandler(toggleSwitch13_Click);
            disableOneDriveSw.ToggleClicked += new EventHandler(toggleSwitch31_Click);
            oldExplorerSw.ToggleClicked += new EventHandler(toggleSwitch18_Click);
            compatSw.ToggleClicked += new EventHandler(toggleSwitch32_Click);
            faxSw.ToggleClicked += new EventHandler(ToggleSwitch33_Click);
            insiderSw.ToggleClicked += new EventHandler(ToggleSwitch34_Click);
            storeUpdatesSw.ToggleClicked += new EventHandler(ToggleSwitch35_Click);
            smartScreenSw.ToggleClicked += new EventHandler(ToggleSwitch36_Click);
            ccSw.ToggleClicked += new EventHandler(ToggleSwitch37_Click);
            stickySw.ToggleClicked += new EventHandler(ToggleSwitch38_Click);
            longPathsSw.ToggleClicked += new EventHandler(ToggleSwitch39_Click);
            castSw.ToggleClicked += new EventHandler(ToggleSwitch40_Click);
            leftTaskbarSw.ToggleClicked += new EventHandler(LeftTaskbarSw_Click);
            snapAssistSw.ToggleClicked += new EventHandler(SnapAssistSw_Click);
            widgetsSw.ToggleClicked += new EventHandler(WidgetsSw_Click);
            chatSw.ToggleClicked += new EventHandler(chatSw_Click);
            stickersSw.ToggleClicked += new EventHandler(StickersSw_ToggleClicked);
            classicContextSw.ToggleClicked += new EventHandler(ClassicContextSw_Click);
            ffTelemetrySw.ToggleClicked += new EventHandler(FfTelemetrySw_ToggleClicked);
            chromeTelemetrySw.ToggleClicked += new EventHandler(ChromeTelemetrySw_ToggleClicked);
            vsSw.ToggleClicked += new EventHandler(VsSw_ToggleClicked);
            gameModeSw.ToggleClicked += new EventHandler(GameModeSw_ToggleClicked);
            compactModeSw.ToggleClicked += CompactModeSw_ToggleClicked;
            tpmSw.ToggleClicked += TpmSw_ToggleClicked;
            hibernateSw.ToggleClicked += HibernateSw_ToggleClicked;
            smb1Sw.ToggleClicked += Smb1Sw_ToggleClicked;
            smb2Sw.ToggleClicked += Smb2Sw_ToggleClicked;
            ntfsStampSw.ToggleClicked += NtfsStampSw_ToggleClicked;
            winSearchSw.ToggleClicked += WinSearchSw_ToggleClicked;
            nvidiaTelemetrySw.ToggleClicked += NvidiaTelemetrySw_ToggleClicked;
            vbsSw.ToggleClicked += VbsSw_ToggleClicked;
            hpetSw.ToggleClicked += HpetSw_ToggleClicked;
            loginVerboseSw.ToggleClicked += LoginVerboseSw_ToggleClicked;
            classicPhotoViewerSw.ToggleClicked += ClassicPhotoViewerSw_ToggleClicked;
            copilotSw.ToggleClicked += CopilotSw_ToggleClicked;
            hideWeatherSw.ToggleClicked += HideWeatherSw_ToggleClicked;
            hideSearchSw.ToggleClicked += HideSearchSw_ToggleClicked;
            modernStandbySw.ToggleClicked += ModernStandbySw_ToggleClicked;
            newsInterestsSw.ToggleClicked += NewsInterestsSw_ToggleClicked;
            enableUtcSw.ToggleClicked += EnableUtcSw_ToggleClicked;
            regBackupSw.ToggleClicked += RegBackupSw_ToggleClicked;

            // Record tweak changes for Restore & Undo (subscribed after the
            // tweak handlers above on purpose; see RegisterTweakUndoCards).
            RegisterTweakUndoCards();

            PMB.ToggleClicked += PMB_ToggleClicked;
            SSB.ToggleClicked += SSB_ToggleClicked;
            WAB.ToggleClicked += WAB_ToggleClicked;
            STB.ToggleClicked += STB_ToggleClicked;
            DSB.ToggleClicked += DSB_ToggleClicked;
            AddCMDB.ToggleClicked += AddCMDB_ToggleClicked;
            AddOwnerB.ToggleClicked += AddOwnerB_ToggleClicked;
        }

        // ===== Global Restore Default / undo (v1.0.3 Batch 1) =====
        // The recorder is subscribed AFTER each tweak's own handler in
        // EnableToggleEvents, and compares against the last known state. That
        // ordering matters: handlers that ask first and revert the switch when
        // the user says No (System Restore, Uninstall OneDrive) end back at the
        // last known state, so no false change is recorded. Undo replays the
        // existing inverse handler by setting the switch back; there is no
        // second copy of tweak logic. Only toggle state is recorded, because
        // that is what this mechanism exposes (see TweakUndoHelper).
        void RegisterTweakUndoCards()
        {
            ToggleCard[] cards = new ToggleCard[]
            {
                officeTelemetrySw, telemetryTasksSw, defenderTelemetrySw, superfetchSw,
                homegroupSw, reportingSw, mediaSharingSw, printSw,
                systemRestoreSw, performanceSw, noMenuDelaySw, allTrayIconsSw,
                networkSw, spellSw, inkSw, driversSw,
                sensorSw, privacySw, telemetryServicesSw, autoUpdatesSw,
                peopleSw, adsSw, xboxSw, cortanaSw,
                edgeAiSw, edgeTelemetrySw, gameBarSw, uODSw,
                oldMixerSw, disableOneDriveSw, oldExplorerSw, compatSw,
                faxSw, insiderSw, storeUpdatesSw, smartScreenSw,
                ccSw, stickySw, longPathsSw, castSw,
                leftTaskbarSw, snapAssistSw, widgetsSw, chatSw,
                stickersSw, classicContextSw, ffTelemetrySw, chromeTelemetrySw,
                vsSw, gameModeSw, compactModeSw, tpmSw,
                hibernateSw, smb1Sw, smb2Sw, ntfsStampSw,
                winSearchSw, nvidiaTelemetrySw, vbsSw, hpetSw,
                loginVerboseSw, classicPhotoViewerSw, copilotSw, hideWeatherSw,
                hideSearchSw, modernStandbySw, newsInterestsSw, enableUtcSw,
                regBackupSw
            };
            foreach (ToggleCard card in cards)
            {
                if (card == null || string.IsNullOrEmpty(card.Name)) continue;
                ToggleCard captured = card;
                _tweakCardsById[captured.Name] = captured;
                _tweakLastKnownState[captured.Name] = captured.ToggleChecked;
                captured.ToggleClicked += (s, e) => RecordTweakToggleChange(captured);
            }
            MarkObsoleteLegacyTweaks();
        }

        // Legacy 69 switches load from saved Options, not live Windows
        // state (unlike the Toggle Catalog). Obsolete features are
        // disabled + labelled instead of pretending to work; the rest
        // carry the saved-state honesty note in their hover (see
        // FeatureDescriptions) and in Restore & Undo / docs.
        void MarkObsoleteLegacyTweaks()
        {
            int build = 0;
            try
            {
                object v = Microsoft.Win32.Registry.GetValue(
                    @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion",
                    "CurrentBuild", null);
                if (v != null) int.TryParse(v.ToString(), out build);
            }
            catch { }
            bool win11 = Utilities.CurrentWindowsVersion == WindowsVersion.Windows11 || build >= 22000;
            // HomeGroup removed in Windows 10 1803 (build 17134).
            if (build >= 17134) DisableObsolete(homegroupSw, "HomeGroup was removed from Windows 10 1803+; this switch has no effect.");
            // My People removed in Windows 11.
            if (win11) DisableObsolete(peopleSw, "My People was removed from Windows 11; this switch has no effect.");
            // Cortana app removed / unsupported on Windows 11 24H2+.
            if (build >= 26100) DisableObsolete(cortanaSw, "Cortana was removed from Windows 11 24H2+; this switch has no effect.");
            // Chat (Teams consumer) taskbar icon removed in Windows 11 23H2 (22631)+.
            if (build >= 22631) DisableObsolete(chatSw, "The Chat taskbar icon was removed in Windows 11 23H2+; this switch has no effect.");
            // News & Interests is Windows 10 only; Windows 11 uses Widgets.
            if (win11) DisableObsolete(newsInterestsSw, "News & Interests is Windows 10 only; Windows 11 uses Widgets instead.");
        }

        void DisableObsolete(ToggleCard card, string reason)
        {
            if (card == null) return;
            // Switch disabled + OBSOLETE pill + name suffix, but the
            // card stays enabled so hover/click still explains why.
            // SetObsolete survives Translate() (the old code appended
            // the suffix to LabelText, which translation overwrote,
            // and disabled the whole card, killing the hover).
            bool vnObsolete = OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            card.SetObsolete(vnObsolete
                ? "Tính năng đã bị gỡ khỏi Windows này; công tắc không còn tác dụng. Giữ hiển thị để tra cứu; xem ghi chú Lịch sử & Khôi phục > Khôi phục & Hoàn tác / Global Restore."
                : reason + " Kept visible for history; use History & Recovery > Restore & Undo / Global Restore notes.");
        }

        // General standard sizing (owner 2026-12-19: previous pass
        // overdone - huge rows, duplicate OFF pill, switch clipped).
        // Logical specs: page padding 20, column/section gap 20,
        // row 52, row gap 8, header 12pt. Values set in the ctor are
        // LOGICAL px: form AutoScale (Dpi) scales them once, so
        // Draw.SI here double-scaled rows/padding at 150/200%.
        void InitGeneralDesign()
        {
            universalTabLayout.Padding = new Padding(20);
            universalTabLayout.Gap = 20;
            universalTabLayout.MinColumnWidth = 400;
            StyleGeneralControl(universalTabLayout);
            AppLog.Info("ui", "General standard sizing: pad20 gap20 row52 gap8 integrated switch");
        }

        void StyleGeneralControl(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                ToggleCard card = child as ToggleCard;
                if (card != null)
                {
                    card.Height = 52;
                    card.Margin = new Padding(0, 0, 0, 8);
                    card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                    continue;
                }
                Label header = child as Label;
                if (header != null && parent is StackPanel)
                {
                    header.Font = Typography.Get(12f, Typography.Weight.Semibold);
                    header.Margin = new Padding(0, 0, 0, 8);
                    header.ForeColor = ThemeManager.Current.TextPrimary;
                    header.BackColor = ThemeManager.Current.WindowBg;
                    ThemeManager.SetRole(header, TextRole.Primary);
                    continue;
                }
                FluentButton button = child as FluentButton;
                if (button != null)
                {
                    if (button.Height < 36) button.Height = 36;
                    button.Font = Typography.Get(10.5f, Typography.Weight.Semibold);
                    continue;
                }
                if (child is StackPanel)
                    child.Margin = new Padding(0);
                StyleGeneralControl(child);
            }
        }

        void RefreshGeneralToggleLanguage(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                ToggleCard card = child as ToggleCard;
                if (card != null) card.RefreshLanguage();
                else RefreshGeneralToggleLanguage(child);
            }
        }

        static string TweakCategory(ToggleCard card)
        {
            Control parent = card.Parent;
            while (parent != null)
            {
                TabPage page = parent as TabPage;
                if (page != null && !string.IsNullOrWhiteSpace(page.Text)) return page.Text;
                parent = parent.Parent;
            }
            return "Tweaks";
        }

        void RecordTweakToggleChange(ToggleCard card)
        {
            if (_suppressTweakUndoRecording || card == null) return;
            bool lastKnown;
            if (!_tweakLastKnownState.TryGetValue(card.Name, out lastKnown)) return;
            bool current = card.ToggleChecked;
            if (current == lastKnown) return;
            _tweakLastKnownState[card.Name] = current;
            bool recorded = TweakUndoHelper.RecordChange(
                card.Name, card.LabelText, TweakCategory(card), lastKnown, current);
            if (!recorded)
            {
                Logger.LogError("MainForm.RecordTweakToggleChange",
                    "Tweak change applied but could not be recorded for undo: " + card.Name,
                    TweakUndoHelper.StorePath);
            }
        }

        bool SetTweakChecked(ToggleCard card, bool state)
        {
            _suppressTweakUndoRecording = true;
            try
            {
                card.ToggleChecked = state;
            }
            finally
            {
                _suppressTweakUndoRecording = false;
            }
            _tweakLastKnownState[card.Name] = card.ToggleChecked;
            return card.ToggleChecked == state;
        }

        bool UndoTweakEntry(TweakUndoEntry entry, out string message)
        {
            // App-language only; stored history names may be in the
            // language active at change time, so display names are
            // re-localized by stable id (records never rewritten).
            bool vn = IsVietnameseUi();
            if (entry == null || !entry.OldState.HasValue || string.IsNullOrEmpty(entry.TweakId))
            {
                message = vn
                    ? "Mục lịch sử này không có trạng thái trước đã ghi, nên không thể hoàn tác."
                    : "This history entry has no recorded before-state, so it cannot be undone.";
                return false;
            }
            if (entry.TweakId.StartsWith("catalog:", StringComparison.Ordinal))
            {
                string catalogId = entry.TweakId.Substring("catalog:".Length);
                ToggleDefinition def = null;
                foreach (ToggleDefinition candidate in ToggleCatalog.All)
                    if (candidate.Id == catalogId) def = candidate;
                if (def == null || def.GuidanceOnly)
                {
                    message = vn
                        ? "Công tắc catalog '" + catalogId + "' không thể hoàn tác tại đây."
                        : "Catalog toggle '" + catalogId + "' cannot be undone here.";
                    return false;
                }
                string applyMessage;
                bool appliedCatalog = ToggleStateReader.Apply(def, entry.OldState.Value, out applyMessage);
                message = appliedCatalog
                    ? (vn ? "Đã hoàn tác: '" + def.NameVn + "' đã khôi phục từ trạng thái Windows thật."
                          : "Undone: '" + def.NameEn + "' restored from live Windows state.")
                    : applyMessage;
                if (_catalogGeneral != null) _catalogGeneral.RefreshStates();
                if (_catalogWindows != null) _catalogWindows.RefreshStates();
                return appliedCatalog;
            }
            ToggleCard card;
            if (!_tweakCardsById.TryGetValue(entry.TweakId, out card) || card == null)
            {
                message = vn
                    ? "Tinh chỉnh '" + entry.TweakId + "' không khả dụng trong phiên này " +
                      "(có thể thuộc phiên bản Windows khác), nên không thể hoàn tác tại đây. " +
                      "Mục vẫn được giữ đã ghi."
                    : "The tweak '" + entry.TweakId + "' is not available in this session " +
                      "(it may belong to another Windows version), so it cannot be undone here. " +
                      "The entry stays recorded.";
                return false;
            }
            string name = TweakUndoHelper.DisplayName(entry, vn);
            if (card.ToggleChecked == entry.OldState.Value)
            {
                _tweakLastKnownState[card.Name] = card.ToggleChecked;
                message = vn
                    ? "'" + name + "' đã ở trạng thái " + TweakUndoHelper.StateText(entry.OldState, true) +
                      ", nên không có gì để thay đổi."
                    : "'" + name + "' is already " + TweakUndoHelper.StateText(entry.OldState) +
                      ", so there was nothing to change.";
                return true;
            }
            bool applied = SetTweakChecked(card, entry.OldState.Value);
            OptionsHelper.SaveSettings();
            if (!applied)
            {
                message = vn
                    ? "'" + name + "' không thể đưa về " +
                      TweakUndoHelper.StateText(entry.OldState, true) +
                      " (công tắc vẫn " + TweakUndoHelper.StateText(card.ToggleChecked, true) +
                      ", ví dụ vì xác nhận bị từ chối). Mục vẫn được giữ đã ghi."
                    : "'" + name + "' could not be set back to " +
                      TweakUndoHelper.StateText(entry.OldState) +
                      " (the switch stayed " + TweakUndoHelper.StateText(card.ToggleChecked) +
                      ", for example because a confirmation was declined). The entry stays recorded.";
                return false;
            }
            // Switch position alone is not proof the tweak reverted:
            // handlers write Options + registry/services. At minimum the
            // saved option must agree with the switch; live Windows state
            // for these 69 legacy tweaks is not individually re-probed,
            // and the message must say so instead of claiming verified.
            message = vn
                ? "Công tắc đã đưa về: '" + name + "' đang " + TweakUndoHelper.StateText(entry.OldState, true) +
                  " và trình xử lý của nó đã chạy. Trạng thái tinh chỉnh cũ dựa trên cài đặt đã lưu và chưa được " +
                  "dò lại trực tiếp từ Windows; một số tinh chỉnh cần khởi động lại/đăng xuất để áp dụng đầy đủ. " +
                  "Nếu tính năng vẫn hoạt động như trước, hãy kiểm tra tab tinh chỉnh / Cài đặt Windows."
                : "Switch set back: '" + name + "' is " + TweakUndoHelper.StateText(entry.OldState) +
                  " and its handler ran. Legacy tweak state is saved-settings based and was not " +
                  "re-probed live from Windows; some tweaks need a restart/sign-out to fully apply. " +
                  "If the feature still behaves as before, check the tweak tab / Windows Settings.";
            return true;
        }

        // Legacy switch OFF is not always the Windows default (some
        // switches are "enable X" features whose default is ON, e.g.
        // Game Mode / Long Paths). Global restore therefore turns OFF
        // the "disable"-style tweaks and lists enable-style ones as
        // kept, instead of claiming OFF == default for all 69.
        static readonly HashSet<string> EnableStyleTweaks = new HashSet<string>
        {
            "gameModeSw", "longPathsSw", "enableUtcSw", "regBackupSw",
            "loginVerboseSw", "classicPhotoViewerSw", "performanceSw"
        };

        List<string> PreviewGlobalRestoreDefaults()
        {
            bool vn = IsVietnameseUi();
            List<string> lines = new List<string>();
            foreach (ToggleCard card in _tweakCardsById.Values)
            {
                if (!card.ToggleChecked) continue;
                if (EnableStyleTweaks.Contains(card.Name))
                    lines.Add((vn ? "GIỮ (công tắc kiểu bật; TẮT không phải mặc định Windows): "
                                  : "KEPT (enable-style switch; OFF is not the Windows default): ") +
                              card.LabelText + " (" + TweakCategory(card) + ")");
                else
                    lines.Add(card.LabelText + " (" + TweakCategory(card) + ")");
            }
            // Catalog toggles were previously excluded entirely. List
            // live non-default catalog states too (read from Windows).
            foreach (ToggleDefinition def in ToggleCatalog.All)
            {
                if (!def.Render || def.GuidanceOnly) continue;
                ToggleReading reading = ToggleStateReader.Read(def);
                bool isOn = reading.State == ToggleLiveState.On ||
                    (reading.State == ToggleLiveState.Managed && reading.ForcedOn == true);
                bool isOff = reading.State == ToggleLiveState.Off ||
                    (reading.State == ToggleLiveState.Managed && reading.ForcedOn == false);
                // Only "disable-style" catalog entries are restored by
                // turning them ON again is wrong; catalog ON = feature
                // enabled, so restore means returning privacy/security
                // features that are OFF back ON is a user choice. To
                // avoid silently re-enabling risky features (RDP,
                // sharing), catalog items are listed for manual review
                // and never flipped by Global Restore.
                if (isOff)
                    lines.Add(vn
                        ? "CATALOG (xem thủ công, không tự lật): " + def.NameVn +
                          " đang TẮT [" + (def.Tab == "General" ? "Chung" : "Chung — Tính năng Windows") + "]"
                        : "CATALOG (manual review, not auto-flipped): " + def.NameEn +
                          " is OFF [" + def.Tab + "]");
                else if (!isOn)
                    lines.Add(vn
                        ? "CATALOG (trạng thái " + reading.State + ", không tự lật): " + def.NameVn
                        : "CATALOG (state " + reading.State + ", not auto-flipped): " + def.NameEn);
            }
            lines.Sort(StringComparer.CurrentCultureIgnoreCase);
            return lines;
        }

        List<string> ExecuteGlobalRestoreDefaults(bool includeCisDefaults, out int succeeded, out int failed)
        {
            bool vn = IsVietnameseUi();
            succeeded = 0;
            failed = 0;
            List<string> results = new List<string>();
            List<ToggleCard> onCards = new List<ToggleCard>();
            foreach (ToggleCard card in _tweakCardsById.Values)
            {
                if (card.ToggleChecked) onCards.Add(card);
            }
            int keptEnableStyle = 0;
            foreach (ToggleCard card in onCards)
            {
                if (EnableStyleTweaks.Contains(card.Name))
                {
                    keptEnableStyle++;
                    results.Add((vn ? "GIỮ BẬT (kiểu bật; TẮT không phải mặc định Windows): "
                                    : "KEPT ON (enable-style; OFF is not the Windows default): ") + card.LabelText);
                    continue;
                }
                // Bundle undo: record each flip as its own undoable entry
                // before flipping, so Global Restore can be undone item
                // by item from Undo History (previously suppressed).
                TweakUndoHelper.RecordChange(card.Name, card.LabelText,
                    TweakCategory(card) + " (Global Restore bundle)", true, false);
                if (SetTweakChecked(card, false))
                {
                    succeeded++;
                    results.Add((vn ? "Đã TẮT (trình xử lý đã chạy; trạng thái cũ chưa xác minh trực tiếp): "
                                    : "Set OFF (handler ran; legacy state not live-verified): ") + card.LabelText);
                }
                else
                {
                    failed++;
                    results.Add((vn ? "THẤT BẠI (vẫn BẬT): " : "FAILED (still ON): ") + card.LabelText);
                }
            }
            if (keptEnableStyle > 0)
                results.Add(vn
                    ? keptEnableStyle + " công tắc kiểu bật được giữ BẬT (xem Xem trước)."
                    : keptEnableStyle + " enable-style switch(es) kept ON (see Preview).");
            results.Add(vn
                ? "Công tắc catalog không bị Khôi phục toàn cục tự lật (tự bật lại RDP/chia sẻ/ghi hình sẽ không an toàn); " +
                  "Xem trước liệt kê mục catalog đang TẮT để xem thủ công trong tab Chung (phần Tính năng Windows)."
                : "Catalog toggles are not auto-flipped by Global Restore (re-enabling RDP/sharing/recording silently would be unsafe); " +
                  "Preview lists OFF catalog items for manual review in the General tab (Windows Features sections).");
            if (includeCisDefaults)
            {
                int cisRestored = 0;
                int cisFailed = 0;
                foreach (CisBenchmarkHelper.CisControl control in CisBenchmarkHelper.GetWindows11Controls())
                {
                    // Read-only status checks (Guest account,
                    // Credential Guard) are never restored: that
                    // would re-enable Guest / turn off Credential
                    // Guard. They are not counted as restored/failed.
                    if (control.IsReadOnly) continue;
                    string error;
                    if (CisBenchmarkHelper.RestoreControlDefault(control, out error)) cisRestored++;
                    else cisFailed++;
                }
                succeeded += cisRestored;
                failed += cisFailed;
                results.Add(string.Format(CultureInfo.InvariantCulture,
                    vn ? "Mặc định CIS Benchmark: {0} đã khôi phục, {1} thất bại."
                       : "CIS Benchmark defaults: {0} restored, {1} failed.", cisRestored, cisFailed));
            }
            OptionsHelper.SaveSettings();
            return results;
        }

        // Toggle Catalog (owner task 4): appended sections inside the
        // single General tab (General + Windows Features catalogs stay
        // separate classified sections). State is read live from
        // Windows on show/refresh, never from options.
        void InitToggleCatalog()
        {
            _catalogGeneral = new ToggleCatalogSection("General");
            universalTabLayout.Controls.Add(_catalogGeneral);
            _catalogWindows = new ToggleCatalogSection("WindowsFeatures");
            // Same OS gate the old Windows Features tab had: its
            // toggles do not exist on Windows 7/8 or unsupported OSes.
            _catalogWindows.Visible =
                Utilities.CurrentWindowsVersion == WindowsVersion.Windows10 ||
                Utilities.CurrentWindowsVersion == WindowsVersion.Windows11;
            universalTabLayout.Controls.Add(_catalogWindows);
            AppLog.Info("toggle", "catalog sections added to General tab: General=" +
                ToggleCatalog.ForTab("General").Count + " WindowsFeatures=" +
                ToggleCatalog.ForTab("WindowsFeatures").Count);
        }

        // Owner combine (2026-12-19): General + Windows Features are
        // ONE General tab. Every Windows Features section (System /
        // Privacy / Gaming / Touch / Windows Update / Taskbar /
        // Extras, incl. the Win11 panel) moves into the General
        // layout after the existing General sections, keeping its
        // own classified header and every toggle/handler unchanged.
        // The empty windows10Tab page is removed before navigation
        // setup, so the sidebar/menu never show it and every other
        // tab keeps its relative order. Runs before SetupNavigation.
        void CombineGeneralAndWindowsFeatures()
        {
            Control[] moved =
            {
                windows10TabSection1, windows10TabSection2,
                windows10TabSection3, windows10TabSection4,
                windows10TabSection5, panelWin11Tweaks
            };
            bool win10Or11 =
                Utilities.CurrentWindowsVersion == WindowsVersion.Windows10 ||
                Utilities.CurrentWindowsVersion == WindowsVersion.Windows11;
            foreach (Control section in moved)
            {
                windows10TabLayout.Controls.Remove(section);
                section.Visible = win10Or11;
                universalTabLayout.Controls.Add(section);
                _windowsFeatureSections.Add(section);
            }
            // Win11-only panel stays Win11-only inside General.
            panelWin11Tweaks.Visible =
                Utilities.CurrentWindowsVersion == WindowsVersion.Windows11;
            if (tabCollection.TabPages.Contains(windows10Tab))
                tabCollection.TabPages.Remove(windows10Tab);
            AppLog.Info("ui", "General + Windows Features combined into one General tab; sections moved=" +
                moved.Length + " visible=" + win10Or11);
        }

        // Shell dock order (header/menu overlap fix, 2026-12-19).
        // WinForms docks controls in reverse z-order: the LAST child
        // reserves its edge first. The menu bar and bottom status
        // bar used to BringToFront() after Controls.Add, which made
        // them dock LAST - after the Fill content panel had taken
        // the whole client area - so they painted OVER the header/
        // tab content and covered buttons (owner Execution Control
        // screenshot). Reserve edges in this order instead:
        // menu (Top) -> bottom status (Bottom) -> header (Top) ->
        // sidebar (Left) -> page title (Top) -> content (Fill).
        void ArrangeShellDockOrder()
        {
            Control[] order =
            {
                bpanel, lblPageTitle, sidebarNav, tpanel,
                _bottomStatusBar, _menuBar
            };
            int index = 0;
            foreach (Control control in order)
            {
                if (control != null && Controls.Contains(control))
                    Controls.SetChildIndex(control, index++);
            }
            PerformLayout();
        }

        private void RegBackupSw_ToggleClicked(object sender, EventArgs e)
        {
            if (regBackupSw.ToggleChecked)
            {
                OptimizeHelper.EnablePeriodicRegistryBackup();
            }
            else
            {
                OptimizeHelper.DisablePeriodicRegistryBackup();
            }
            OptionsHelper.CurrentOptions.EnableRegistryBackups = regBackupSw.ToggleChecked;
        }

        private void EnableUtcSw_ToggleClicked(object sender, EventArgs e)
        {
            if (enableUtcSw.ToggleChecked)
            {
                OptimizeHelper.EnableUTCTime();
            }
            else
            {
                OptimizeHelper.DisableUTCTime();
            }
            OptionsHelper.CurrentOptions.EnableUtcTime = enableUtcSw.ToggleChecked;
        }

        private void NewsInterestsSw_ToggleClicked(object sender, EventArgs e)
        {
            if (newsInterestsSw.ToggleChecked)
            {
                OptimizeHelper.DisableNewsInterests();
            }
            else
            {
                OptimizeHelper.EnableNewsInterests();
            }
            OptionsHelper.CurrentOptions.DisableNewsInterests = newsInterestsSw.ToggleChecked;
        }

        private void ModernStandbySw_ToggleClicked(object sender, EventArgs e)
        {
            if (modernStandbySw.ToggleChecked)
            {
                OptimizeHelper.DisableModernStandby();
            }
            else
            {
                OptimizeHelper.EnableModernStandby();
            }
            OptionsHelper.CurrentOptions.DisableModernStandby = modernStandbySw.ToggleChecked;
        }

        private void HideSearchSw_ToggleClicked(object sender, EventArgs e)
        {
            if (hideSearchSw.ToggleChecked)
            {
                OptimizeHelper.HideTaskbarSearch();
            }
            else
            {
                OptimizeHelper.ShowTaskbarSearch();
            }
            OptionsHelper.CurrentOptions.HideTaskbarSearch = hideSearchSw.ToggleChecked;
        }

        private void HideWeatherSw_ToggleClicked(object sender, EventArgs e)
        {
            if (hideWeatherSw.ToggleChecked)
            {
                OptimizeHelper.HideTaskbarWeather();
            }
            else
            {
                OptimizeHelper.ShowTaskbarWeather();
            }
            OptionsHelper.CurrentOptions.HideTaskbarWeather = hideWeatherSw.ToggleChecked;
        }

        private void AllTrayIconsSw_ToggleClicked(object sender, EventArgs e)
        {
            if (allTrayIconsSw.ToggleChecked)
            {
                OptimizeHelper.ShowAllTrayIcons();
            }
            else
            {
                OptimizeHelper.HideTrayIcons();
            }
            OptionsHelper.CurrentOptions.ShowAllTrayIcons = allTrayIconsSw.ToggleChecked;
        }

        private void NoMenuDelaySw_ToggleClicked(object sender, EventArgs e)
        {
            if (noMenuDelaySw.ToggleChecked)
            {
                OptimizeHelper.RemoveMenusDelay();
            }
            else
            {
                OptimizeHelper.RestoreMenusDelay();
            }
            OptionsHelper.CurrentOptions.RemoveMenusDelay = noMenuDelaySw.ToggleChecked;
        }

        private void CopilotSw_ToggleClicked(object sender, EventArgs e)
        {
            if (copilotSw.ToggleChecked)
            {
                OptimizeHelper.DisableCoPilotAI();
            }
            else
            {
                OptimizeHelper.EnableCoPilotAI();
            }
            OptionsHelper.CurrentOptions.DisableCoPilotAI = copilotSw.ToggleChecked;
        }

        private void ClassicPhotoViewerSw_ToggleClicked(object sender, EventArgs e)
        {
            if (classicPhotoViewerSw.ToggleChecked)
            {
                OptimizeHelper.RestoreClassicPhotoViewer();
            }
            else
            {
                OptimizeHelper.DisableClassicPhotoViewer();
            }
            OptionsHelper.CurrentOptions.RestoreClassicPhotoViewer = classicPhotoViewerSw.ToggleChecked;
        }

        private void LoginVerboseSw_ToggleClicked(object sender, EventArgs e)
        {
            if (loginVerboseSw.ToggleChecked)
            {
                Utilities.EnableLoginVerbose();
            }
            else
            {
                Utilities.DisableLoginVerbose();
            }
            OptionsHelper.CurrentOptions.EnableLoginVerbose = loginVerboseSw.ToggleChecked;
        }

        private void HpetSw_ToggleClicked(object sender, EventArgs e)
        {
            if (hpetSw.ToggleChecked)
            {
                Utilities.DisableHPET();
            }
            else
            {
                Utilities.EnableHPET();
            }
            OptionsHelper.CurrentOptions.DisableHPET = hpetSw.ToggleChecked;
        }

        private void EdgeTelemetrySw_ToggleClicked(object sender, EventArgs e)
        {
            if (edgeTelemetrySw.ToggleChecked)
            {
                OptimizeHelper.DisableEdgeTelemetry();
            }
            else
            {
                OptimizeHelper.EnableEdgeTelemetry();
            }
            OptionsHelper.CurrentOptions.DisableEdgeTelemetry = edgeTelemetrySw.ToggleChecked;
        }

        private void EdgeAiSw_ToggleClicked(object sender, EventArgs e)
        {
            if (edgeAiSw.ToggleChecked)
            {
                OptimizeHelper.DisableEdgeDiscoverBar();
            }
            else
            {
                OptimizeHelper.EnableEdgeDiscoverBar();
            }
            OptionsHelper.CurrentOptions.DisableEdgeDiscoverBar = edgeAiSw.ToggleChecked;
        }

        private void WinSearchSw_ToggleClicked(object sender, EventArgs e)
        {
            if (winSearchSw.ToggleChecked)
            {
                OptimizeHelper.DisableSearch();
            }
            else
            {
                OptimizeHelper.EnableSearch();
            }
            OptionsHelper.CurrentOptions.DisableSearch = winSearchSw.ToggleChecked;
        }

        private void VbsSw_ToggleClicked(object sender, EventArgs e)
        {
            if (vbsSw.ToggleChecked)
            {
                OptimizeHelper.DisableVirtualizationBasedSecurity();
            }
            else
            {
                OptimizeHelper.EnableVirtualizationBasedSecurity();
            }
            OptionsHelper.CurrentOptions.DisableVBS = vbsSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void NvidiaTelemetrySw_ToggleClicked(object sender, EventArgs e)
        {
            if (nvidiaTelemetrySw.ToggleChecked)
            {
                OptimizeHelper.DisableNvidiaTelemetry();
            }
            else
            {
                OptimizeHelper.EnableNvidiaTelemetry();
            }
            OptionsHelper.CurrentOptions.DisableNVIDIATelemetry = nvidiaTelemetrySw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void NtfsStampSw_ToggleClicked(object sender, EventArgs e)
        {
            if (ntfsStampSw.ToggleChecked)
            {
                OptimizeHelper.DisableNTFSTimeStamp();
            }
            else
            {
                OptimizeHelper.EnableNTFSTimeStamp();
            }
            OptionsHelper.CurrentOptions.DisableNTFSTimeStamp = ntfsStampSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void Smb2Sw_ToggleClicked(object sender, EventArgs e)
        {
            if (smb2Sw.ToggleChecked)
            {
                OptimizeHelper.DisableSMB("2");
            }
            else
            {
                OptimizeHelper.EnableSMB("2");
            }
            OptionsHelper.CurrentOptions.DisableSMB2 = smb2Sw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void Smb1Sw_ToggleClicked(object sender, EventArgs e)
        {
            if (smb1Sw.ToggleChecked)
            {
                OptimizeHelper.DisableSMB("1");
            }
            else
            {
                OptimizeHelper.EnableSMB("1");
            }
            OptionsHelper.CurrentOptions.DisableSMB1 = smb1Sw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void HibernateSw_ToggleClicked(object sender, EventArgs e)
        {
            if (hibernateSw.ToggleChecked)
            {
                Utilities.DisableHibernation();
            }
            else
            {
                Utilities.EnableHibernation();
            }
            OptionsHelper.CurrentOptions.DisableHibernation = hibernateSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void StickersSw_ToggleClicked(object sender, EventArgs e)
        {
            if (stickersSw.ToggleChecked)
            {
                OptimizeHelper.DisableStickers();
            }
            else
            {
                OptimizeHelper.EnableStickers();
            }
            OptionsHelper.CurrentOptions.DisableStickers = stickersSw.ToggleChecked;
        }

        private void TpmSw_ToggleClicked(object sender, EventArgs e)
        {
            if (tpmSw.ToggleChecked)
            {
                OptimizeHelper.DisableTPMCheck();
            }
            else
            {
                OptimizeHelper.EnableTPMCheck();
            }
            OptionsHelper.CurrentOptions.DisableTPMCheck = tpmSw.ToggleChecked;
        }

        private void CompactModeSw_ToggleClicked(object sender, EventArgs e)
        {
            if (compactModeSw.ToggleChecked)
            {
                OptimizeHelper.EnableFilesCompactMode();
            }
            else
            {
                OptimizeHelper.DisableFilesCompactMode();
            }
            OptionsHelper.CurrentOptions.CompactMode = compactModeSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void GameModeSw_ToggleClicked(object sender, EventArgs e)
        {
            if (gameModeSw.ToggleChecked)
            {
                OptimizeHelper.EnableGamingMode();
            }
            else
            {
                OptimizeHelper.DisableGamingMode();
            }
            OptionsHelper.CurrentOptions.EnableGamingMode = gameModeSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void VsSw_ToggleClicked(object sender, EventArgs e)
        {
            if (vsSw.ToggleChecked)
            {
                OptimizeHelper.DisableVisualStudioTelemetry();
            }
            else
            {
                OptimizeHelper.EnableVisualStudioTelemetry();
            }
            OptionsHelper.CurrentOptions.DisableVisualStudioTelemetry = vsSw.ToggleChecked;
        }

        private void ChromeTelemetrySw_ToggleClicked(object sender, EventArgs e)
        {
            if (chromeTelemetrySw.ToggleChecked)
            {
                OptimizeHelper.DisableChromeTelemetry();
            }
            else
            {
                OptimizeHelper.EnableChromeTelemetry();
            }
            OptionsHelper.CurrentOptions.DisableChromeTelemetry = chromeTelemetrySw.ToggleChecked;
        }

        private void FfTelemetrySw_ToggleClicked(object sender, EventArgs e)
        {
            if (ffTelemetrySw.ToggleChecked)
            {
                OptimizeHelper.DisableFirefoxTelemetry();
            }
            else
            {
                OptimizeHelper.EnableFirefoxTelemetry();
            }
            OptionsHelper.CurrentOptions.DisableFirefoxTemeletry = ffTelemetrySw.ToggleChecked;
        }

        private void ClassicContextSw_Click(object sender, EventArgs e)
        {
            if (classicContextSw.ToggleChecked)
            {
                OptimizeHelper.DisableShowMoreOptions();
            }
            else
            {
                OptimizeHelper.EnableShowMoreOptions();
            }
            OptionsHelper.CurrentOptions.ClassicMenu = classicContextSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void chatSw_Click(object sender, EventArgs e)
        {
            if (chatSw.ToggleChecked)
            {
                OptimizeHelper.DisableChat();
            }
            else
            {
                OptimizeHelper.EnableChat();
            }
            OptionsHelper.CurrentOptions.DisableChat = chatSw.ToggleChecked;
        }

        private void WidgetsSw_Click(object sender, EventArgs e)
        {
            if (widgetsSw.ToggleChecked)
            {
                OptimizeHelper.DisableWidgets();
            }
            else
            {
                OptimizeHelper.EnableWidgets();
            }
            OptionsHelper.CurrentOptions.DisableWidgets = widgetsSw.ToggleChecked;
        }

        private void SnapAssistSw_Click(object sender, EventArgs e)
        {
            if (snapAssistSw.ToggleChecked)
            {
                OptimizeHelper.DisableSnapAssist();
            }
            else
            {
                OptimizeHelper.EnableSnapAssist();
            }
            OptionsHelper.CurrentOptions.DisableSnapAssist = snapAssistSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void LeftTaskbarSw_Click(object sender, EventArgs e)
        {
            if (leftTaskbarSw.ToggleChecked)
            {
                OptimizeHelper.AlignTaskbarToLeft();
            }
            else
            {
                OptimizeHelper.AlignTaskbarToCenter();
            }
            OptionsHelper.CurrentOptions.TaskbarToLeft = leftTaskbarSw.ToggleChecked;
        }

        private void TranslateTips()
        {
            try
            {
                performanceSw.Label.Tag = OptionsHelper.TranslationList["performanceTip"].ToString();
                noMenuDelaySw.Label.Tag = OptionsHelper.TranslationList["noMenuDelaySw"].ToString();
                allTrayIconsSw.Label.Tag = OptionsHelper.TranslationList["allTrayIconsSw"].ToString();
                networkSw.Label.Tag = OptionsHelper.TranslationList["networkTip"].ToString();
                smartScreenSw.Label.Tag = OptionsHelper.TranslationList["smartScreenTip"].ToString();
                systemRestoreSw.Label.Tag = OptionsHelper.TranslationList["systemRestoreTip"].ToString();
                reportingSw.Label.Tag = OptionsHelper.TranslationList["reportingTip"].ToString();
                telemetryTasksSw.Label.Tag = OptionsHelper.TranslationList["telemetryTasksTip"].ToString();
                defenderTelemetrySw.Label.Tag = OptionsHelper.TranslationList["defenderTelemetryTip"].ToString();
                officeTelemetrySw.Label.Tag = OptionsHelper.TranslationList["officeTelemetryTip"].ToString();
                printSw.Label.Tag = OptionsHelper.TranslationList["printTip"].ToString();
                faxSw.Label.Tag = OptionsHelper.TranslationList["faxTip"].ToString();
                mediaSharingSw.Label.Tag = OptionsHelper.TranslationList["mediaSharingTip"].ToString();
                stickySw.Label.Tag = OptionsHelper.TranslationList["stickyTip"].ToString();
                homegroupSw.Label.Tag = OptionsHelper.TranslationList["homegroupTip"].ToString();
                superfetchSw.Label.Tag = OptionsHelper.TranslationList["superfetchTip"].ToString();
                compatSw.Label.Tag = OptionsHelper.TranslationList["compatTip"].ToString();
                disableOneDriveSw.Label.Tag = OptionsHelper.TranslationList["disableOneDriveTip"].ToString();
                oldMixerSw.Label.Tag = OptionsHelper.TranslationList["oldMixerTip"].ToString();
                oldExplorerSw.Label.Tag = OptionsHelper.TranslationList["oldExplorerTip"].ToString();
                adsSw.Label.Tag = OptionsHelper.TranslationList["adsTip"].ToString();
                uODSw.Label.Tag = OptionsHelper.TranslationList["uODTip"].ToString();
                peopleSw.Label.Tag = OptionsHelper.TranslationList["peopleTip"].ToString();
                longPathsSw.Label.Tag = OptionsHelper.TranslationList["longPathsTip"].ToString();
                inkSw.Label.Tag = OptionsHelper.TranslationList["inkTip"].ToString();
                spellSw.Label.Tag = OptionsHelper.TranslationList["spellTip"].ToString();
                xboxSw.Label.Tag = OptionsHelper.TranslationList["xboxTip"].ToString();
                autoUpdatesSw.Label.Tag = OptionsHelper.TranslationList["autoUpdatesTip"].ToString();
                driversSw.Label.Tag = OptionsHelper.TranslationList["driversTip"].ToString();
                telemetryServicesSw.Label.Tag = OptionsHelper.TranslationList["telemetryServicesTip"].ToString();
                privacySw.Label.Tag = OptionsHelper.TranslationList["privacyTip"].ToString();
                ccSw.Label.Tag = OptionsHelper.TranslationList["ccTip"].ToString();
                cortanaSw.Label.Tag = OptionsHelper.TranslationList["cortanaTip"].ToString();
                edgeAiSw.Label.Tag = OptionsHelper.TranslationList["edgeAiTip"].ToString();
                edgeTelemetrySw.Label.Tag = OptionsHelper.TranslationList["edgeTelemetryTip"].ToString();
                sensorSw.Label.Tag = OptionsHelper.TranslationList["sensorTip"].ToString();
                castSw.Label.Tag = OptionsHelper.TranslationList["castTip"].ToString();
                gameBarSw.Label.Tag = OptionsHelper.TranslationList["gameBarTip"].ToString();
                insiderSw.Label.Tag = OptionsHelper.TranslationList["insiderTip"].ToString();
                storeUpdatesSw.Label.Tag = OptionsHelper.TranslationList["storeUpdatesTip"].ToString();
                tpmSw.Label.Tag = OptionsHelper.TranslationList["tpmTip"].ToString();
                leftTaskbarSw.Label.Tag = OptionsHelper.TranslationList["leftTaskbarTip"].ToString();
                snapAssistSw.Label.Tag = OptionsHelper.TranslationList["snapAssistTip"].ToString();
                widgetsSw.Label.Tag = OptionsHelper.TranslationList["widgetsTip"].ToString();
                chatSw.Label.Tag = OptionsHelper.TranslationList["chatTip"].ToString();
                stickersSw.Label.Tag = OptionsHelper.TranslationList["stickersTip"].ToString();
                classicContextSw.Label.Tag = OptionsHelper.TranslationList["classicContextTip"].ToString();
                string updateAvailableText = OptionsHelper.TranslationList["linkUpdate"].ToString();
                lblUpdateAvailable.Text = updateAvailableText;
                lblUpdateAvailable.LinkArea = new LinkArea(0, updateAvailableText.Length);
                lblUpdateAvailable.AccessibleName = updateAvailableText;
                lblUpdateAvailable.AccessibleDescription = updateAvailableText;
                lblUpdateAvailable.Tag = updateAvailableText;
                picUpdate.Tag = updateAvailableText + "!";
                picUpdate.AccessibleName = updateAvailableText;
                picUpdate.AccessibleDescription = updateAvailableText;
                _updateToolTip.SetToolTip(picUpdate, updateAvailableText + "!");
                picLab.Tag = OptionsHelper.TranslationList["lblLab"].ToString();
                picRestartNeeded.Tag = OptionsHelper.TranslationList["restartAndApply"].ToString();
                ffTelemetrySw.Label.Tag = OptionsHelper.TranslationList["ffTelemetryTip"].ToString();
                vsSw.Label.Tag = OptionsHelper.TranslationList["vsTip"].ToString();
                chromeTelemetrySw.Label.Tag = OptionsHelper.TranslationList["chromeTelemetryTip"].ToString();
                gameModeSw.Label.Tag = OptionsHelper.TranslationList["gameModeTip"].ToString();
                compactModeSw.Label.Tag = OptionsHelper.TranslationList["compactModeTip"].ToString();
                hibernateSw.Label.Tag = OptionsHelper.TranslationList["hibernateTip"].ToString();
                winSearchSw.Label.Tag = OptionsHelper.TranslationList["winSearchTip"].ToString();
                smb1Sw.Label.Tag = OptionsHelper.TranslationList["smbTip"].ToString().Replace("{v}", "v1");
                smb2Sw.Label.Tag =
                    OptionsHelper.TranslationList["smbTip"].ToString().Replace("{v}", "v2") +
                    Environment.NewLine + Environment.NewLine +
                    OptionsHelper.TranslationList["smb2Warning"].ToString();
                ntfsStampSw.Label.Tag = OptionsHelper.TranslationList["ntfsStampTip"].ToString();
                nvidiaTelemetrySw.Label.Tag = OptionsHelper.TranslationList["nvidiaTelemetrySw"].ToString();
                vbsSw.Label.Tag = OptionsHelper.TranslationList["vbsTip"].ToString();
                hpetSw.Label.Tag = OptionsHelper.TranslationList["hpetSw"].ToString();
                loginVerboseSw.Label.Tag = OptionsHelper.TranslationList["loginVerboseSw"].ToString();
                classicPhotoViewerSw.Label.Tag = OptionsHelper.TranslationList["classicPhotoViewerSw"].ToString();
                copilotSw.Label.Tag = OptionsHelper.TranslationList["copilotTip"].ToString();
                hideWeatherSw.Label.Tag = OptionsHelper.TranslationList["hideWeatherSw"].ToString();
                modernStandbySw.Label.Tag = OptionsHelper.TranslationList["modernStandbySw"].ToString();
                hideSearchSw.Label.Tag = OptionsHelper.TranslationList["hideSearchSw"].ToString();
                newsInterestsSw.Label.Tag = OptionsHelper.TranslationList["newsInterestsSw"].ToString();
                enableUtcSw.Label.Tag = OptionsHelper.TranslationList["enableUtcSw"].ToString();
                regBackupSw.Label.Tag = OptionsHelper.TranslationList["regBackupSw"].ToString();
                // Detailed beginner hover explanations (What / When ON / When OFF / Caution)
                TweakDescriptions.Apply(this);
                // Detailed beginner hovers for non-tweak feature controls on all tabs
                FeatureDescriptions.Apply(this);
            }
            catch (Exception err)
            {
                FluentMessageBox.Show(err.Message);
            }
        }

        private void ToggleSwitch40_Click(object sender, EventArgs e)
        {
            if (castSw.ToggleChecked)
            {
                OptimizeHelper.RemoveCastToDevice();
            }
            else
            {
                OptimizeHelper.AddCastToDevice();
            }
            OptionsHelper.CurrentOptions.RemoveCastToDevice = castSw.ToggleChecked;
        }

        private void ToggleSwitch39_Click(object sender, EventArgs e)
        {
            if (longPathsSw.ToggleChecked)
            {
                OptimizeHelper.EnableLongPaths();
            }
            else
            {
                OptimizeHelper.DisableLongPaths();
            }
            OptionsHelper.CurrentOptions.EnableLongPaths = longPathsSw.ToggleChecked;
        }

        private void ToggleSwitch38_Click(object sender, EventArgs e)
        {
            if (stickySw.ToggleChecked)
            {
                OptimizeHelper.DisableStickyKeys();
            }
            else
            {
                OptimizeHelper.EnableStickyKeys();
            }
            OptionsHelper.CurrentOptions.DisableStickyKeys = stickySw.ToggleChecked;
        }

        private void ToggleSwitch37_Click(object sender, EventArgs e)
        {
            if (ccSw.ToggleChecked)
            {
                OptimizeHelper.DisableCloudClipboard();
            }
            else
            {
                OptimizeHelper.EnableCloudClipboard();
            }
            OptionsHelper.CurrentOptions.DisableCloudClipboard = ccSw.ToggleChecked;
        }

        private void ToggleSwitch36_Click(object sender, EventArgs e)
        {
            if (smartScreenSw.ToggleChecked)
            {
                OptimizeHelper.DisableSmartScreen();
            }
            else
            {
                OptimizeHelper.EnableSmartScreen();
            }
            OptionsHelper.CurrentOptions.DisableSmartScreen = smartScreenSw.ToggleChecked;
        }

        private void ToggleSwitch35_Click(object sender, EventArgs e)
        {
            if (storeUpdatesSw.ToggleChecked)
            {
                OptimizeHelper.DisableStoreUpdates();
            }
            else
            {
                OptimizeHelper.EnableStoreUpdates();
            }
            OptionsHelper.CurrentOptions.DisableStoreUpdates = storeUpdatesSw.ToggleChecked;
        }

        private void ToggleSwitch34_Click(object sender, EventArgs e)
        {
            if (insiderSw.ToggleChecked)
            {
                OptimizeHelper.DisableInsiderService();
            }
            else
            {
                OptimizeHelper.EnableInsiderService();
            }
            OptionsHelper.CurrentOptions.DisableInsiderService = insiderSw.ToggleChecked;
        }

        private void ToggleSwitch33_Click(object sender, EventArgs e)
        {
            if (faxSw.ToggleChecked)
            {
                OptimizeHelper.DisableFaxService();
            }
            else
            {
                OptimizeHelper.EnableFaxService();
            }
            OptionsHelper.CurrentOptions.DisableFaxService = faxSw.ToggleChecked;
        }

        readonly List<string> _initFailures = new List<string>();

        // One panel/phase must never kill startup (owner incident
        // 2026-12-19: ArgumentOutOfRangeException index -1 inside the
        // MainForm constructor, deterministic, no stack in the trace).
        // Every eager init runs isolated, is traced before/after so the
        // log names the exact culprit, and failures are logged with the
        // full stack trace while the rest of the app still opens.
        void SafeInit(string name, Action init)
        {
            AppLog.Trace("MainForm ctor: " + name + " start");
            try
            {
                init();
                AppLog.Trace("MainForm ctor: " + name + " ok");
            }
            catch (Exception ex)
            {
                _initFailures.Add(name);
                AppLog.Error("MainForm.SafeInit." + name, ex);
                AppLog.Trace("MainForm ctor: " + name + " FAILED (continuing): " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        //ROOT
        public MainForm(bool? disableIndicium = null, bool? disableHostsEditor = null, bool? disableCommonApps = null, bool? disableUWPApps = null, bool? disableStartups = null, bool? disableCleaner = null, bool? disableIntegrator = null, bool? disablePinger = null)
        {
            AppLog.Trace("MainForm ctor: InitializeComponent start");
            InitializeComponent();
            AppLog.Trace("MainForm ctor: InitializeComponent ok");
            _updateToolTip = new ToolTip(components)
            {
                InitialDelay = 400,
                ReshowDelay = 100,
                AutoPopDelay = 10000
            };
            // Combine first so navigation/menu only ever see the
            // single General tab (other tab order unchanged).
            SafeInit("CombineGeneralAndWindowsFeatures", CombineGeneralAndWindowsFeatures);
            SafeInit("InitGeneralDesign", InitGeneralDesign);
            // Selective re-apply (2026-12-19): classic menu bar +
            // version label only; every panel below stays eager and
            // in the pre-enhance order (no lazy loading).
            SafeInit("InitMenuBar", InitMenuBar);
            SetVersionLabel();
            // Palette must match saved theme BEFORE Overview/Options are
            // built; otherwise they are constructed with the default
            // dark palette and rely on a later tree walk to recolor
            // (white text on light background = blank tabs).
            SafeInit("SyncPalette", () => OptionsHelper.SyncPalette());
            SafeInit("InitOverviewTab", InitOverviewTab);
            SafeInit("InitModernTabs", InitModernTabs);
            SafeInit("InitUninstallSoftwareTab", InitUninstallSoftwareTab);
            // Merge Startup into the Apps & Startup host before
            // navigation setup, so the sidebar/menu only ever see
            // the single host entry (nav 31 -> 30).
            SafeInit("InitAppsStartupHost", InitAppsStartupHost);
            SafeInit("InitExecutionControlTab", InitExecutionControlTab);
            SafeInit("InitCisBenchmarkTab", InitCisBenchmarkTab);
            SafeInit("InitRestoreUndoTab", InitRestoreUndoTab);
            SafeInit("InitBrowserAccountTab", InitBrowserAccountTab);
            SafeInit("InitSecureEraseTab", InitSecureEraseTab);
            SafeInit("InitDeviceDriverTab", InitDeviceDriverTab);
            SafeInit("InitNetworkMonitorTab", InitNetworkMonitorTab);
            SafeInit("InitDashboardTab", InitDashboardTab);
            SafeInit("InitYaraScannerTab", InitYaraScannerTab);
            SafeInit("InitDiagnosticsTab", InitDiagnosticsTab);
            SafeInit("InitApplicationConfigTab", InitApplicationConfigTab);
            SafeInit("InitAlertsAuditTab", InitAlertsAuditTab);
            SafeInit("InitSoftwareLicenseTab", InitSoftwareLicenseTab);
            SafeInit("InitPlaybooksTab", InitPlaybooksTab);
            SafeInit("InitCloudTab", InitCloudTab);
            SafeInit("InitUtilitiesTab", InitUtilitiesTab);
            SafeInit("InitPortableAppsTab", InitPortableAppsTab);
            // Grouping runs only now that Secure Erase, Software
            // License, Utilities and Portable Apps all exist (it
            // used to run inside InitModernTabs, before them, so
            // the Apps group never formed and Secure Erase stayed
            // top-level). Still before SuppC, SetupNavigation and
            // About injection, which all expect the grouped hosts.
            // Phase B lazy sub-tabs (Printer / Microsoft 365 /
            // App Install Control): placeholder pages only, panels
            // build on first selection. Before grouping so the
            // Microsoft 365 page joins the Apps host.
            SafeInit("InitPhaseBSubTabs", InitPhaseBSubTabs);
            SafeInit("CombineNavigationWorkspaces", CombineNavigationWorkspaces);
            SafeInit("InitHardwarePanel", InitHardwarePanel);
            // Merge Hardware Diagnostics into the Hardware host
            // before navigation setup, so the sidebar/menu only
            // ever see the single host entry (nav 30 -> 29).
            SafeInit("InitHardwareHost", InitHardwareHost);
            // Merge Network Monitor + Hosts into the Network host
            // before navigation setup, so the sidebar/menu only
            // ever see the single host entry (nav 29 -> 27).
            SafeInit("InitNetworkHost", InitNetworkHost);
            // Merge Dashboard & History into the Restore & Undo
            // host before navigation setup, so the sidebar/menu
            // only ever see the single History & Recovery entry
            // (nav 27 -> 26). The Real-Time Dashboard live tab is
            // removed; System/Scan History and Restore & Undo are
            // preserved as subtabs.
            SafeInit("InitHistoryRecoveryHost", InitHistoryRecoveryHost);
            // Merge Alerts & Audit into the Report & Dispatch host
            // before navigation setup, so the sidebar/menu only
            // ever see the single Reports, Alerts & Audit entry
            // (nav 26 -> 25). Reports & Dispatch and Alerts &
            // Audit are preserved as subtabs; the background alert
            // timer is unaffected.
            SafeInit("InitReportsAlertsHost", InitReportsAlertsHost);

            CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("en-US");
            CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("en-US");

            CheckForIllegalCrossThreadCalls = false;

            boxLang.Items.AddRange(new string[]
            {
                Constants.ENGLISH,
                Constants.RUSSIAN,
                Constants.TURKISH,
                Constants.HELLENIC,
                Constants.GERMAN,
                Constants.PORTUGUESE,
                Constants.FRENCH,
                Constants.SPANISH,
                Constants.ITALIAN,
                Constants.CHINESE,
                Constants.TAIWANESE,
                Constants.CZECH,
                Constants.KOREAN,
                Constants.POLISH,
                Constants.ARABIC,
                Constants.KURDISH,
                Constants.HUNGARIAN,
                Constants.ROMANIAN,
                Constants.DUTCH,
                Constants.UKRAINIAN,
                Constants.JAPANESE,
                Constants.PERSIAN,
                Constants.NEPALI,
                Constants.BULGARIAN,
                Constants.VIETNAMESE,
                Constants.URDU,
                Constants.INDONESIAN,
                Constants.CROATIAN
            });

            // override tool launch configurations
            _disableStartupTool = (disableStartups.HasValue) ? disableStartups.Value : OptionsHelper.CurrentOptions.DisableStartupTool;
            _disableUWPApps = (disableUWPApps.HasValue) ? disableUWPApps.Value : OptionsHelper.CurrentOptions.DisableUWPApps;
            _disableAppsTool = (disableCommonApps.HasValue) ? disableCommonApps.Value : OptionsHelper.CurrentOptions.DisableAppsTool;
            _disablePinger = (disablePinger.HasValue) ? disablePinger.Value : OptionsHelper.CurrentOptions.DisablePinger;
            _disableCleaner = (disableCleaner.HasValue) ? disableCleaner.Value : OptionsHelper.CurrentOptions.DisableCleaner;
            _disableHostsEditor = (disableHostsEditor.HasValue) ? disableHostsEditor.Value : OptionsHelper.CurrentOptions.DisableHostsEditor;
            _disableIndicium = (disableIndicium.HasValue) ? disableIndicium.Value : OptionsHelper.CurrentOptions.DisableIndicium;
            _disableIntegrator = (disableIntegrator.HasValue) ? disableIntegrator.Value : OptionsHelper.CurrentOptions.DisableIntegrator;

            // theming
            SafeInit("ApplyTheme", () => OptionsHelper.ApplyTheme(this));
            LogoArt.Apply(pictureBox1);
            // the theme was just applied; only re-theme if the picker normalized the stored color
            colorPicker1.ColorChanged -= colorPicker1_ColorChanged;
            colorPicker1.Color = OptionsHelper.CurrentOptions.Theme;
            colorPicker1.ColorChanged += colorPicker1_ColorChanged;
            if (colorPicker1.Color.ToArgb() != OptionsHelper.CurrentOptions.Theme.ToArgb()) colorPicker1_ColorChanged(colorPicker1, EventArgs.Empty);

            TagMenuGlyphs();
            ThemeManager.ApplyMenu(launcherMenu);
            ThemeManager.ApplyMenu(indiciumMenu);
            // Supplementary batch C subtabs inside the regrouped
            // hosts (CombineNavigationWorkspaces ran after the
            // Secure Erase/License/Utilities/Portable tabs were
            // created), before About injection.
            SafeInit("InitSuppC", InitSuppC);
            // Approved 10-group navigation: group remaining
            // workspaces into Security / Utilities & Files /
            // Hardware & Diagnostics / Reports hosts. After SuppC
            // so every sub-tab exists; before navigation + About.
            SafeInit("CombineTenGroups", CombineTenGroups);
            SafeInit("InitProjectAboutTab", InitProjectAboutTab);
            SafeInit("SetupNavigation", SetupNavigation);
            // About tab in every workspace (standing rule): appended
            // beside existing sub-tabs, or content wrapped so About
            // sits next to it. Isolated per workspace inside.
            SafeInit("InitAboutTabs", InitAboutTabs);
            // Overview is the home/landing tab: land on it at launch.
            EnsureOverviewSelected("ctor after SetupNavigation");

            // quick access
            _trayMenu = OptionsHelper.CurrentOptions.EnableTray;
            quickAccessToggle.ToggleChecked = OptionsHelper.CurrentOptions.EnableTray;
            launcherIcon.Visible = OptionsHelper.CurrentOptions.EnableTray;
            autoStartToggle.ToggleChecked = OptionsHelper.CurrentOptions.AutoStart;
            autoUpdateToggle.ToggleChecked = OptionsHelper.CurrentOptions.UpdateOnLaunch;
            themeModeToggle.ToggleChecked = OptionsHelper.CurrentOptions.ThemeMode == ThemeMode.Dark;
            //telemetrySvcToggle.ToggleChecked = Options.CurrentOptions.DisableOptimizerTelemetry;

            //seperatorNetMon.Visible = Options.CurrentOptions.EnableTray;
            //trayDownSpeed.Visible = Options.CurrentOptions.EnableTray;
            //trayUpSpeed.Visible = Options.CurrentOptions.EnableTray;

            // initial states
            checkDefaultIcon.Checked = true;
            radioProgram.Checked = true;
            radioTop.Checked = true;
            disableOneDriveSw.Visible = false;
            c64.Checked = Environment.Is64BitOperatingSystem;
            c32.Checked = !Environment.Is64BitOperatingSystem;

            // Windows version, architecture, .NET Framework (displayed in clean single-line bottom status bar)
            txtOS.Text = Utilities.GetOS();
            txtBitness.Text = Utilities.GetBitness();
            txtNetFw.Text = ".NET Framework " + Utilities.GetNETFramework();
            InitBottomStatusBar();

            // system color overriding
            _colorOverrider = new ColorOverrider();
            ApplySystemColors();

            if (Utilities.CurrentWindowsVersion == WindowsVersion.Unsupported)
            {
                RemoveWorkspacePage(universalTab);
                RemoveInstalledAppsSubTab();
            }

            if (Utilities.CurrentWindowsVersion == WindowsVersion.Windows7)
            {
                LoadUniversalToggleStates();

                // Uninstall Software stays: desktop programs come from
                // the registry on Windows 7 too (no UWP packages there).
                if (!_disableUWPApps) chkOnlyRemovable.Checked = true;
                else RemoveInstalledAppsSubTab();
            }

            if (Utilities.CurrentWindowsVersion == WindowsVersion.Windows8)
            {
                LoadUniversalToggleStates();
                LoadWindows8ToggleStates();
                disableOneDriveSw.Visible = true;

                if (!_disableUWPApps)
                {
                    chkOnlyRemovable.Visible = false;
                    chkOnlyRemovable.Checked = true;
                }
                else
                {
                    RemoveInstalledAppsSubTab();
                }
            }

            if (Utilities.CurrentWindowsVersion == WindowsVersion.Windows10)
            {
                LoadUniversalToggleStates();
                LoadWindows10ToggleStates();
                vbsSw.Visible = false;
                oldMixerSw.Visible = true;
                // Win11 section inside General stays hidden on Win10
                // (was Controls.Remove on the form, which never
                // removed it from its layout panel).
                panelWin11Tweaks.Visible = false;

                if (!_disableUWPApps)
                {
                    chkOnlyRemovable.Checked = true;
                }
                else
                {
                    RemoveInstalledAppsSubTab();
                }

                txtOS.Text += string.Format(" ({0})", Utilities.GetWindows10Build());
            }

            if (Utilities.CurrentWindowsVersion == WindowsVersion.Windows11)
            {
                LoadUniversalToggleStates();
                LoadWindows10ToggleStates();
                LoadWindows11ToggleStates();

                vbsSw.Visible = true;
                panelWin11Tweaks.Visible = true;
                oldMixerSw.Visible = false;

                if (!_disableUWPApps)
                {
                    chkOnlyRemovable.Checked = true;
                }
                else
                {
                    RemoveInstalledAppsSubTab();
                }

                txtOS.Text += string.Format(" ({0})", Utilities.GetWindows10Build());
            }

            SafeInit("InitStartupUi", InitStartupUi);

            specsTree.ImageList = imagesHw;

            // STARTUP ITEMS are loaded after the first form frame so registry/folder scans do not delay launch.
            if (!_disableStartupTool)
            {
                panelStartup.EmptyText = "Loading startup items…";
            }
            else
            {
                RemoveStartupAppsSubTab();
                launcherMenu.Items.RemoveByKey("trayStartup");
            }

            // HOSTS EDITOR (Hosts subtab of the Network host;
            // disabling it never removes Toolbox/Monitor)
            if (!_disableHostsEditor)
            {
                GetHostsEntries();
            }
            else
            {
                RemoveHostsSubTab();
                launcherMenu.Items.RemoveByKey("trayHosts");
            }

            // INTEGRATOR
            if (!_disableIntegrator)
            {
                LoadReadyMenusState();
                GetDesktopItems();
                GetCustomCommands();
                LoadSystemVariables();
            }
            else
            {
                RemoveWorkspacePage(integratorTab);
            }

            // APPS DOWNLOADER
            if (!_disableAppsTool)
            {
                GetFeedAsync();
                txtDownloadFolder.ReadOnly = true;
            }
            else
            {
                RemoveWorkspacePage(appsTab);
                launcherMenu.Items.RemoveByKey("trayAD");
            }

            // CLEANER
            if (!_disableCleaner)
            {
                GetFootprint();
            }
            else
            {
                RemoveWorkspacePage(cleanerTab);
                launcherMenu.Items.RemoveByKey("trayCleaner");
            }

            // INDICIUM (Hardware Inventory subtab of the Hardware
            // host; disabling it never removes Diagnostics)
            if (!_disableIndicium)
            {
                LoadHardwareSpecsAsync();
            }
            else
            {
                RemoveHardwareInventorySubTab();
                launcherMenu.Items.RemoveByKey("trayHW");
            }

            // PINGER (Toolbox subtab of the Network host;
            // disabling it never removes Monitor/Hosts)
            if (!_disablePinger)
            {
                boxDNS.Items.AddRange(PingerHelper.DNSOptions);
                LoadPingerDNSConfig();
                DisplayCurrentDNS();
                boxAdapter.SelectedIndexChanged += boxAdapter_SelectedIndexChanged;
            }
            else
            {
                RemoveNetworkToolboxSubTab();
                launcherMenu.Items.RemoveByKey("trayPinger");
            }

            // ADVANCED
            if (Program.UNSAFE_MODE)
            {
                LoadAdvancedToggleStates();
            }
            else
            {
                RemoveWorkspacePage(advancedTab);
            }

            Program._MainForm = this;

            // if AppsFolder is a malformed or non-existent path, reset it to default
            if (!string.IsNullOrWhiteSpace(OptionsHelper.CurrentOptions.AppsFolder) && !Directory.Exists(OptionsHelper.CurrentOptions.AppsFolder))
            {
                OptionsHelper.CurrentOptions.AppsFolder = string.Empty;
                OptionsHelper.SaveSettings();
            }

            txtDownloadFolder.Text = OptionsHelper.CurrentOptions.AppsFolder ?? string.Empty;
            UpdateGoToDownloadsButtonState();

            if (OptionsHelper.CurrentOptions.UpdateOnLaunch)
            {
                if (!Program.EXPERIMENTAL_BUILD)
                {
                    CheckForUpdateOnLaunchAsync();
                }
            }

            if (Program.EXPERIMENTAL_BUILD)
            {
                btnUpdate.Enabled = false;
                picLab.Visible = true;
            }

            //InitNetworkMonitoring();
            // OS/disable removals above ran after SetupNavigation:
            // refresh the sidebar mirror and restore a valid landing
            // selection before translation touches tab texts.
            EnsureOverviewSelected("ctor after tab removals");
            SafeInit("LoadTranslation", LoadTranslation);
            SafeInit("VerifyNavigationComplete", VerifyNavigationComplete);
            SafeInit("EnableToggleEvents", EnableToggleEvents);
            SafeInit("InitToggleCatalog", InitToggleCatalog);

            if (_initFailures.Count > 0)
                AppLog.Warn("startup", _initFailures.Count + " init phase(s) failed and were skipped: " + string.Join(", ", _initFailures.ToArray()) + ". See app.log for stack traces.");
            AppLog.Trace("MainForm ctor: complete, initFailures=" + _initFailures.Count);
            WindowState = FormWindowState.Maximized;
        }

        private void LoadSystemVariables()
        {
            listSystemVariables.Items.Clear();
            _systemVariables = IntegratorHelper.GetPathSystemVariables().ToList();
            listSystemVariables.Items.AddRange(_systemVariables.ToArray());
            UpdateIntegratorCounts();
        }

        private async void LoadAvailableFontsAsync()
        {
            int load = ++_availableFontsLoad;
            string[] fonts;
            try
            {
                fonts = await Task.Run(() => FontHelper.GetAvailableFonts());
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.LoadAvailableFontsAsync", ex.Message, ex.StackTrace);
                fonts = new string[0];
            }

            if (load != _availableFontsLoad || IsDisposed || Disposing) return;

            _availableFonts = fonts;

            string currentFont = FontHelper.GetCurrentGlobalFont();
            lblCurrentFont.Text = !string.IsNullOrEmpty(currentFont) ? currentFont : "-";
            lblFontsNumber.Text = _availableFonts.Length.ToString();
            PopulateAvailableFonts();
        }

        private void PopulateAvailableFonts()
        {
            string query = txtSearchFonts.Text.Trim();
            string[] visibleFonts = string.IsNullOrEmpty(query)
                ? _availableFonts
                : _availableFonts.Where(x => x.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();

            listFonts.BeginUpdate();
            try
            {
                listFonts.Items.Clear();
                listFonts.Items.AddRange(visibleFonts);
            }
            finally
            {
                listFonts.EndUpdate();
            }

            UpdateIntegratorCounts();
        }

        private void FixTabHeaderWidth(TabControl tabControl)
        {
            if (tabControl == null) return;
            MoonTabs moon = tabControl as MoonTabs;
            if (moon != null) { moon.UpdateTabItemSize(); return; }
            int maxTextWidth = 0;
            for (int i = 0; i < tabControl.TabPages.Count; i++)
                maxTextWidth = Math.Max(maxTextWidth,
                    TextRenderer.MeasureText(tabControl.TabPages[i].Text, tabControl.Font).Width);
            tabControl.Multiline = true;
            tabControl.SizeMode = TabSizeMode.Fixed;
            tabControl.ItemSize = new Size(maxTextWidth + Draw.SI(34),
                Math.Max(Draw.SI(36), tabControl.Font.Height + Draw.SI(16)));
        }

        private void LoadReadyMenusState()
        {
            AddCMDB.ToggleChecked = IntegratorHelper.OpenWithCMDExists();
            AddOwnerB.ToggleChecked = IntegratorHelper.TakeOwnershipExists();
            DSB.ToggleChecked = IntegratorHelper.DesktopItemExists("DesktopShortcuts");
            PMB.ToggleChecked = IntegratorHelper.DesktopItemExists("Power Menu");
            SSB.ToggleChecked = IntegratorHelper.DesktopItemExists("SystemShortcuts");
            STB.ToggleChecked = IntegratorHelper.DesktopItemExists("SystemTools");
            WAB.ToggleChecked = IntegratorHelper.DesktopItemExists("WindowsApps");
        }

        private void LoadPingerDNSConfig()
        {
            NetworkInterface[] nics = PingerHelper.GetActiveNetworkAdapters();
            if (nics == null) return;
            if (nics.Length == 0) return;

            boxAdapter.Items.AddRange(nics.Select(z => z.Description).ToArray());
            if (boxAdapter.Items.Count > 0) boxAdapter.SelectedIndex = 0;

            linkDNSv4.LinkClicked += linkDNSIP_LinkClicked;
            linkDNSv4A.LinkClicked += linkDNSIP_LinkClicked;
            linkDNSv6.LinkClicked += linkDNSIP_LinkClicked;
            linkDNSv6A.LinkClicked += linkDNSIP_LinkClicked;

            LoadNetworkAdapterConfig();
        }

        private void LoadNetworkAdapterConfig()
        {
            if (boxAdapter.Items.Count <= 0) return;

            PingerHelper.GetActiveNetworkAdapters();
            if (PingerHelper.NetworkAdapters == null) return;
            if (PingerHelper.NetworkAdapters.Length == 0) return;
            if (boxAdapter.SelectedIndex < 0 || boxAdapter.SelectedIndex >= PingerHelper.NetworkAdapters.Length) return;

            _currentDNS = PingerHelper.GetDNSFromNetworkAdapter(PingerHelper.NetworkAdapters[boxAdapter.SelectedIndex]).ToArray();
            ShowCurrentDNS();
            if (_currentDNS == null || _currentDNS.Length == 0) return;

            string provider = MatchDnsProvider(_currentDNS);
            if (provider != null)
            {
                boxDNS.Text = provider;
                chkCustomDns.Checked = false;
                return;
            }

            boxDNS.Text = Constants.CustomDNS;
            chkCustomDns.Checked = true;
            string[] v4, v6;
            SplitDnsByFamily(_currentDNS, out v4, out v6);
            txtDns4A.Text = v4.Length > 0 ? v4[0] : string.Empty;
            txtDns4B.Text = v4.Length > 1 ? v4[1] : string.Empty;
            txtDns6A.Text = v6.Length > 0 ? v6[0] : string.Empty;
            txtDns6B.Text = v6.Length > 1 ? v6[1] : string.Empty;
        }

        internal static string MatchDnsProvider(string[] current)
        {
            foreach (KeyValuePair<string, string[]> p in new[]
            {
                new KeyValuePair<string, string[]>(Constants.CloudflareDNS, PingerHelper.CloudflareDNSv4),
                new KeyValuePair<string, string[]>(Constants.OpenDNS, PingerHelper.OpenDNSv4),
                new KeyValuePair<string, string[]>(Constants.Quad9DNS, PingerHelper.Quad9DNSv4),
                new KeyValuePair<string, string[]>(Constants.GoogleDNS, PingerHelper.GoogleDNSv4),
                new KeyValuePair<string, string[]>(Constants.AlternateDNS, PingerHelper.AlternateDNSv4),
                new KeyValuePair<string, string[]>(Constants.AdguardDNS, PingerHelper.AdguardDNSv4),
                new KeyValuePair<string, string[]>(Constants.CleanBrowsingDNS, PingerHelper.CleanBrowsingDNSv4),
                new KeyValuePair<string, string[]>(Constants.CleanBrowsingAdultFilterDNS, PingerHelper.CleanBrowsingAdultDNSv4),
            })
            {
                if (Array.Exists(p.Value, x => current.Contains(x))) return p.Key;
            }
            return null;
        }

        internal static void SplitDnsByFamily(string[] all, out string[] v4, out string[] v6)
        {
            List<string> a = new List<string>(), b = new List<string>();
            foreach (string s in all ?? new string[0])
            {
                IPAddress ip;
                if (!IPAddress.TryParse(s, out ip)) continue;
                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6) b.Add(s);
                else a.Add(s);
            }
            v4 = a.ToArray();
            v6 = b.ToArray();
        }

        private void ShowCurrentDNS()
        {
            string[] v4, v6;
            SplitDnsByFamily(_currentDNS, out v4, out v6);
            linkDNSv4.Text = v4.Length > 0 ? v4[0] : "-";
            linkDNSv4A.Text = v4.Length > 1 ? v4[1] : "-";
            linkDNSv6.Text = v6.Length > 0 ? v6[0] : "-";
            linkDNSv6A.Text = v6.Length > 1 ? v6[1] : "-";
            if (_dnsCurrentCard != null) LayoutDnsTab();
        }
        private void SetDNS(string[] v4, string[] v6)
        {
            string error = chkAllNics.Checked
                ? PingerHelper.SetDNSForAllNICs(v4, v6)
                : PingerHelper.SetDNS(PingerHelper.NetworkAdapters[boxAdapter.SelectedIndex].Name, v4, v6);
            PingerHelper.GetActiveNetworkAdapters();
            DisplayCurrentDNS();
            if (!string.IsNullOrEmpty(error))
                FluentMessageBox.Show("DNS was not fully applied:\n" + error,
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ResetDNS()
        {
            string error = chkAllNics.Checked
                ? PingerHelper.ResetDefaultDNSForAllNICs()
                : PingerHelper.ResetDefaultDNS(PingerHelper.NetworkAdapters[boxAdapter.SelectedIndex].Name);
            PingerHelper.GetActiveNetworkAdapters();
            DisplayCurrentDNS();
            if (!string.IsNullOrEmpty(error))
                FluentMessageBox.Show("DNS reset was not fully applied:\n" + error,
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ApplyCustomDNS()
        {
            string[] customDns4 =
            {
                txtDns4A.Text,
                txtDns4B.Text
            };
            string[] customDns6 =
            {
                txtDns6A.Text,
                txtDns6B.Text
            };

            string invalid = PingerHelper.ValidateDns(customDns4, customDns6);
            bool anyAddress = Array.Exists(customDns4, x => !string.IsNullOrWhiteSpace(x)) ||
                              Array.Exists(customDns6, x => !string.IsNullOrWhiteSpace(x));
            if (!anyAddress || !string.IsNullOrEmpty(invalid))
            {
                FluentMessageBox.Show(
                    !anyAddress ? "Enter at least one DNS address." : invalid,
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetDNS(customDns4, customDns6);

            txtDns4A.Text = string.Empty;
            txtDns4B.Text = string.Empty;
            txtDns6A.Text = string.Empty;
            txtDns6B.Text = string.Empty;
        }

        private void ApplySelectedDNS()
        {
            if (boxAdapter.Items.Count <= 0) return;
            if (boxAdapter.SelectedIndex <= -1) return;

            if (boxDNS.Text == Constants.AutomaticDNS)
            {
                ResetDNS();
                return;
            }
            else if (boxDNS.Text == Constants.CloudflareDNS)
            {
                SetDNS(PingerHelper.CloudflareDNSv4, PingerHelper.CloudflareDNSv6);
                return;
            }
            else if (boxDNS.Text == Constants.OpenDNS)
            {
                SetDNS(PingerHelper.OpenDNSv4, PingerHelper.OpenDNSv6);
                return;
            }
            else if (boxDNS.Text == Constants.Quad9DNS)
            {
                SetDNS(PingerHelper.Quad9DNSv4, PingerHelper.Quad9DNSv6);
                return;
            }
            else if (boxDNS.Text == Constants.GoogleDNS)
            {
                SetDNS(PingerHelper.GoogleDNSv4, PingerHelper.GoogleDNSv6);
                return;
            }
            else if (boxDNS.Text == Constants.AlternateDNS)
            {
                SetDNS(PingerHelper.AlternateDNSv4, PingerHelper.AlternateDNSv6);
                return;
            }
            else if (boxDNS.Text == Constants.AdguardDNS)
            {
                SetDNS(PingerHelper.AdguardDNSv4, PingerHelper.AdguardDNSv6);
                return;
            }
            else if (boxDNS.Text == Constants.CleanBrowsingDNS)
            {
                SetDNS(PingerHelper.CleanBrowsingDNSv4, PingerHelper.CleanBrowsingDNSv6);
                return;
            }
            else if (boxDNS.Text == Constants.CleanBrowsingAdultFilterDNS)
            {
                SetDNS(PingerHelper.CleanBrowsingAdultDNSv4, PingerHelper.CleanBrowsingAdultDNSv6);
                return;
            }
        }

        private void LoadTranslation()
        {
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.EN)
            {
                boxLang.Text = Constants.ENGLISH;
                Translate(true);
            }
            else
            {
                Translate();
            }

            // set default window size to fit content
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.RU)
            {
                boxLang.Text = Constants.RUSSIAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.TR)
            {
                boxLang.Text = Constants.TURKISH;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.EL)
            {
                boxLang.Text = Constants.HELLENIC;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.DE)
            {
                boxLang.Text = Constants.GERMAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.PT)
            {
                boxLang.Text = Constants.PORTUGUESE;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.FR)
            {
                boxLang.Text = Constants.FRENCH;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.ES)
            {
                boxLang.Text = Constants.SPANISH;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.IT)
            {
                boxLang.Text = Constants.ITALIAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.CN)
            {
                boxLang.Text = Constants.CHINESE;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.TW)
            {
                boxLang.Text = Constants.TAIWANESE;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.CZ)
            {
                boxLang.Text = Constants.CZECH;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.KO)
            {
                boxLang.Text = Constants.KOREAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.PL)
            {
                boxLang.Text = Constants.POLISH;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.AR)
            {
                boxLang.Text = Constants.ARABIC;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.KU)
            {
                boxLang.Text = Constants.KURDISH;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.HU)
            {
                boxLang.Text = Constants.HUNGARIAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.RO)
            {
                boxLang.Text = Constants.ROMANIAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.NL)
            {
                boxLang.Text = Constants.DUTCH;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.UA)
            {
                boxLang.Text = Constants.UKRAINIAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.JA)
            {
                boxLang.Text = Constants.JAPANESE;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.FA)
            {
                boxLang.Text = Constants.PERSIAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.NE)
            {
                boxLang.Text = Constants.NEPALI;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.BG)
            {
                boxLang.Text = Constants.BULGARIAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN)
            {
                boxLang.Text = Constants.VIETNAMESE;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.UR)
            {
                boxLang.Text = Constants.URDU;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.ID)
            {
                boxLang.Text = Constants.INDONESIAN;
            }
            if (OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.HR)
            {
                boxLang.Text = Constants.CROATIAN;
            }
        }

        private void BuildHardwareTree(HardwareSnapshot hw)
        {
            specsTree.BeginUpdate();
            GetCPUs(hw);
            GetRAM(hw);
            GetGPUs(hw);
            GetMotherboards(hw);
            GetStorage(hw);
            GetNetworkAdapters(hw);
            GetAudioDevices(hw);
            GetPeripherals(hw);
            GetOSInfo();

            _hwDetailed = specsTree.Nodes.Cast<TreeNode>().ToList();
            _hwSummarized = BuildHardwareSummaryNodes();

            specsTree.ExpandAll();
            if (specsTree.Nodes.Count > 0) specsTree.Nodes[0].EnsureVisible();
            specsTree.EndUpdate();

        }

        private TreeNode[] BuildHardwareSummaryNodes()
        {
            TreeNode osNode = new TreeNode("Operating System");
            osNode.Name = "os";
            osNode.Tag = _primaryItemTag;
            osNode.SelectedImageIndex = 8;
            HardwareSummary.OSInfo.ForEach(x => osNode.Nodes.Add(x));

            TreeNode cpuNode = new TreeNode("Processors");
            cpuNode.Name = "scpu";
            cpuNode.Tag = _primaryItemTag;
            cpuNode.SelectedImageIndex = 0;
            HardwareSummary.CPUs.ForEach(x => cpuNode.Nodes.Add(x));

            TreeNode ramNode = new TreeNode("Memory");
            ramNode.Name = "sram";
            ramNode.Tag = _primaryItemTag;
            ramNode.SelectedImageIndex = 1;
            ramNode.Nodes.Add(HardwareSummary.TotalRAM);

            TreeNode moboNode = new TreeNode("Motherboards");
            moboNode.Name = "smobo";
            moboNode.Tag = _primaryItemTag;
            moboNode.SelectedImageIndex = 3;
            HardwareSummary.Motherboards.ForEach(x => moboNode.Nodes.Add(x));

            TreeNode gpuNode = new TreeNode("Graphics");
            gpuNode.Name = "sgpu";
            gpuNode.Tag = _primaryItemTag;
            gpuNode.SelectedImageIndex = 2;
            HardwareSummary.GPUs.ForEach(x => gpuNode.Nodes.Add(x));

            TreeNode diskNode = new TreeNode("Disk Drives");
            diskNode.Name = "sdisk";
            diskNode.Tag = _primaryItemTag;
            diskNode.SelectedImageIndex = 4;
            HardwareSummary.Disks.ForEach(x => diskNode.Nodes.Add(x));

            TreeNode networkNode = new TreeNode("Network Adapters");
            networkNode.Name = "sinet";
            networkNode.Tag = _primaryItemTag;
            networkNode.SelectedImageIndex = 5;
            HardwareSummary.NetworkAdapters.ForEach(x => networkNode.Nodes.Add(x));

            TreeNode biosNode = new TreeNode("BIOS");
            biosNode.Tag = _primaryItemTag;
            biosNode.SelectedImageIndex = 3;
            HardwareSummary.BIOS.ForEach(x => biosNode.Nodes.Add(x));

            return new TreeNode[]
            {
                osNode, cpuNode, ramNode, moboNode, gpuNode, diskNode, networkNode, biosNode
            };
        }

        private void GetOSInfo()
        {
            HardwareSummary.OSInfo.Add($"{Utilities.GetOS()} ({(Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")})");
            if (SystemInformation.PowerStatus.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery)
            {
                HardwareSummary.OSInfo.Add($"Desktop ({Environment.MachineName})");
            }
            else
            {
                HardwareSummary.OSInfo.Add($"Laptop ({Environment.MachineName})");
            }
        }

        private void GetAudioDevices(HardwareSnapshot hw)
        {
            List<AudioDevice> audios = hw.Audio;

            if (audios.Count > 0)
            {
                foreach (AudioDevice device in audios)
                {
                    TreeNode node = new TreeNode(device.ProductName);

                    node.Tag = _primaryItemTag;
                    node.Nodes.Add("Manufacturer: " + device.Manufacturer);
                    node.Nodes.Add("Status: " + device.Status);
                    specsTree.Nodes["audio"].Nodes.Add(node);
                }
            }
        }

        private void GetPeripherals(HardwareSnapshot hw)
        {

            if (IndiciumHelper.Keyboards.Count > 0)
            {
                TreeNode kbNodes = new TreeNode("Keyboards");
                kbNodes.Name = "keyboards";

                foreach (Keyboard keyboard in IndiciumHelper.Keyboards)
                {
                    TreeNode node = new TreeNode(keyboard.Name);
                    node.Tag = _primaryItemTag;
                    node.Nodes.Add("Layout: " + keyboard.Layout);
                    node.Nodes.Add("Function Keys: " + keyboard.FunctionKeys);
                    node.Nodes.Add("Status: " + keyboard.Status);
                    node.Nodes.Add("Locked: " + keyboard.Locked);
                    kbNodes.Nodes.Add(node);
                }
                specsTree.Nodes["dev"].Nodes.Add(kbNodes);
            }

            if (IndiciumHelper.PointingDevices.Count > 0)
            {
                TreeNode pdNodes = new TreeNode("Pointing Devices");
                pdNodes.Name = "pointings";

                foreach (PointingDevice pointingDevice in IndiciumHelper.PointingDevices)
                {
                    TreeNode node = new TreeNode(pointingDevice.Name);
                    node.Tag = _primaryItemTag;
                    node.Nodes.Add("Manufacturer: " + pointingDevice.Manufacturer);
                    node.Nodes.Add("Buttons: " + pointingDevice.Buttons);
                    node.Nodes.Add("Pointing Type: " + pointingDevice.PointingType);
                    node.Nodes.Add("Device Interface: " + pointingDevice.DeviceInterface);
                    node.Nodes.Add("Hardware Type: " + pointingDevice.HardwareType);
                    node.Nodes.Add("Status: " + pointingDevice.Status);
                    node.Nodes.Add("Locked: " + pointingDevice.Locked);
                    pdNodes.Nodes.Add(node);
                }
                specsTree.Nodes["dev"].Nodes.Add(pdNodes);
            }
        }

        private void GetNetworkAdapters(HardwareSnapshot hw)
        {

            if (IndiciumHelper.PhysicalAdapters.Count > 0)
            {
                TreeNode physicalsNode = new TreeNode("Physical Adapters");
                physicalsNode.Name = "physicalAdapters";

                foreach (NetworkDevice adapter in IndiciumHelper.PhysicalAdapters)
                {
                    TreeNode node = new TreeNode(adapter.ProductName);
                    HardwareSummary.NetworkAdapters.Add(adapter.ProductName);

                    node.Tag = _primaryItemTag;
                    node.Nodes.Add("Manufacturer: " + adapter.Manufacturer);
                    node.Nodes.Add("Adapter Type: " + adapter.AdapterType);
                    node.Nodes.Add("MAC Address: " + adapter.MacAddress);
                    //node.Nodes.Add("Physical Adapter: " + adapter.PhysicalAdapter);
                    node.Nodes.Add("Service Name: " + adapter.ServiceName);
                    physicalsNode.Nodes.Add(node);
                }
                specsTree.Nodes["inet"].Nodes.Add(physicalsNode);
            }

            if (IndiciumHelper.VirtualAdapters.Count > 0)
            {
                TreeNode virtualsNode = new TreeNode("Virtual Adapters");
                virtualsNode.Name = "virtualAdapters";

                foreach (NetworkDevice adapter in IndiciumHelper.VirtualAdapters)
                {
                    TreeNode node = new TreeNode(adapter.ProductName);

                    node.Tag = _primaryItemTag;
                    node.Nodes.Add("Manufacturer: " + adapter.Manufacturer);
                    node.Nodes.Add("Adapter Type: " + adapter.AdapterType);
                    node.Nodes.Add("MAC Address: " + adapter.MacAddress);
                    //node.Nodes.Add("Physical Adapter: " + adapter.PhysicalAdapter);
                    node.Nodes.Add("Service Name: " + adapter.ServiceName);
                    virtualsNode.Nodes.Add(node);
                }
                specsTree.Nodes["inet"].Nodes.Add(virtualsNode);
            }
        }

        private void GetStorage(HardwareSnapshot hw)
        {
            List<Disk> disks = hw.Disks;

            if (disks.Count > 0)
            {
                TreeNode disksNode = new TreeNode("Disk Drives");
                disksNode.Name = "drives";

                foreach (Disk disk in disks)
                {
                    TreeNode node = new TreeNode(disk.Model);
                    node.Tag = _primaryItemTag;

                    if (disk.Capacity.ToString() != _byteSizeNullString)
                    {
                        node.Nodes.Add("Size: " + disk.Capacity);
                        HardwareSummary.Disks.Add($"{disk.Model} ({disk.Capacity})");
                    }
                    else
                    {
                        node.Nodes.Add("Size: -");
                    }
                    node.Nodes.Add("Firmware Revision: " + disk.FirmwareRevision);
                    node.Nodes.Add("Media Type: " + disk.MediaType);
                    node.Nodes.Add("Bytes/Sector: " + disk.BytesPerSector);

                    disksNode.Nodes.Add(node);
                }
                specsTree.Nodes["disk"].Nodes.Add(disksNode);
            }

            if (IndiciumHelper.Opticals.Count > 0)
            {
                TreeNode opticalsNode = new TreeNode("Optical Drives");
                opticalsNode.Name = "opticals";

                foreach (Volume optical in IndiciumHelper.Opticals)
                {
                    string tmp = string.Empty;
                    if (!string.IsNullOrEmpty(optical.DriveLetter))
                    {
                        tmp = " (" + optical.DriveLetter + ")";
                    }
                    else
                    {
                        tmp = "-";
                    }

                    TreeNode node = new TreeNode(optical.Label + tmp);
                    node.Tag = _primaryItemTag;
                    node.Nodes.Add("File System: " + optical.FileSystem);

                    if (optical.Capacity.ToString() != _byteSizeNullString)
                    {
                        node.Nodes.Add("Size: " + optical.Capacity);
                    }
                    else
                    {
                        node.Nodes.Add("Size: -");
                    }
                    if (optical.UsedSpace.ToString() != _byteSizeNullString)
                    {
                        node.Nodes.Add("Used Space: " + optical.UsedSpace);
                    }
                    else
                    {
                        node.Nodes.Add("Used Space: -");
                    }
                    if (optical.FreeSpace.ToString() != _byteSizeNullString)
                    {
                        node.Nodes.Add("Free Space: " + optical.FreeSpace);
                    }
                    else
                    {
                        node.Nodes.Add("Free Space: -");
                    }
                    node.Nodes.Add("Indexing: " + optical.Indexing);
                    node.Nodes.Add("Compressed: " + optical.Compressed);
                    node.Nodes.Add("Drive Type: " + optical.DriveType);
                    node.Nodes.Add("Block Size: " + optical.BlockSize);

                    opticalsNode.Nodes.Add(node);
                }
                specsTree.Nodes["disk"].Nodes.Add(opticalsNode);
            }

            if (IndiciumHelper.Volumes.Count > 0)
            {
                TreeNode volumesNode = new TreeNode("Partitions");
                volumesNode.Name = "volumes";

                foreach (Volume volume in IndiciumHelper.Volumes)
                {
                    string tmp = string.Empty;
                    if (!string.IsNullOrEmpty(volume.DriveLetter))
                    {
                        tmp = " (" + volume.DriveLetter + ")";
                    }
                    else
                    {
                        tmp = "-";
                    }

                    TreeNode node = new TreeNode(volume.Label + tmp);
                    node.Tag = _primaryItemTag;

                    node.Nodes.Add("File System: " + volume.FileSystem);
                    if (volume.Capacity.ToString() != _byteSizeNullString)
                    {
                        node.Nodes.Add("Size: " + volume.Capacity);
                    }
                    else
                    {
                        node.Nodes.Add("Size: -");
                    }
                    if (volume.UsedSpace.ToString() != _byteSizeNullString)
                    {
                        node.Nodes.Add("Used Space: " + volume.UsedSpace);
                    }
                    else
                    {
                        node.Nodes.Add("Used Space: -");
                    }
                    if (volume.FreeSpace.ToString() != _byteSizeNullString)
                    {
                        node.Nodes.Add("Free Space: " + volume.FreeSpace);
                    }
                    else
                    {
                        node.Nodes.Add("Free Space: -");
                    }
                    node.Nodes.Add("Indexing: " + volume.Indexing);
                    node.Nodes.Add("Compressed: " + volume.Compressed);
                    node.Nodes.Add("Drive Type: " + volume.DriveType);
                    node.Nodes.Add("Block Size: " + volume.BlockSize);

                    volumesNode.Nodes.Add(node);
                }
                specsTree.Nodes["disk"].Nodes.Add(volumesNode);

                if (IndiciumHelper.Removables.Count > 0)
                {
                    TreeNode removablesNode = new TreeNode("Removable Drives");
                    removablesNode.Name = "removables";

                    foreach (Volume removable in IndiciumHelper.Removables)
                    {
                        string tmp = string.Empty;
                        if (!string.IsNullOrEmpty(removable.DriveLetter))
                        {
                            tmp = " (" + removable.DriveLetter + ")";
                        }
                        else
                        {
                            tmp = "-";
                        }

                        TreeNode node = new TreeNode(removable.Label + tmp);

                        node.Tag = _primaryItemTag;

                        node.Nodes.Add("File System: " + removable.FileSystem);
                        if (removable.Capacity.ToString() != _byteSizeNullString)
                        {
                            node.Nodes.Add("Size: " + removable.Capacity);
                        }
                        else
                        {
                            node.Nodes.Add("Size: -");
                        }
                        if (removable.UsedSpace.ToString() != _byteSizeNullString)
                        {
                            node.Nodes.Add("Used Space: " + removable.UsedSpace);
                        }
                        else
                        {
                            node.Nodes.Add("Used Space: -");
                        }
                        if (removable.FreeSpace.ToString() != _byteSizeNullString)
                        {
                            node.Nodes.Add("Free Space: " + removable.FreeSpace);
                        }
                        else
                        {
                            node.Nodes.Add("Free Space: -");
                        }
                        node.Nodes.Add("Indexing: " + removable.Indexing);
                        node.Nodes.Add("Compressed: " + removable.Compressed);
                        node.Nodes.Add("Drive Type: " + removable.DriveType);
                        node.Nodes.Add("Block Size: " + removable.BlockSize);
                        removablesNode.Nodes.Add(node);
                    }
                    specsTree.Nodes["disk"].Nodes.Add(removablesNode);
                }
            }
        }

        private void GetCPUs(HardwareSnapshot hw)
        {
            List<CPU> cpus = hw.CPUs;

            if (cpus.Count > 0)
            {
                foreach (CPU cpu in cpus)
                {
                    TreeNode node = new TreeNode(cpu.Name);
                    node.Tag = _primaryItemTag;

                    HardwareSummary.CPUs.Add($"{cpu.Name} ({cpu.Cores} Cores, {cpu.LogicalCpus} Threads)");

                    node.Nodes.Add("Cores: " + cpu.Cores);
                    node.Nodes.Add("Threads: " + cpu.LogicalCpus);
                    node.Nodes.Add("Virtualization: " + cpu.Virtualization);
                    node.Nodes.Add("Data Execution Prevention: " + cpu.DataExecutionPrevention);
                    node.Nodes.Add("L2 Cache: " + cpu.L2CacheSize);
                    node.Nodes.Add("L3 Cache: " + cpu.L3CacheSize);
                    node.Nodes.Add("Stepping: " + cpu.Stepping);
                    node.Nodes.Add("Revision: " + cpu.Revision);

                    specsTree.Nodes["cpu"].Nodes.Add(node);
                }
            }
        }

        private void GetMotherboards(HardwareSnapshot hw)
        {
            List<Motherboard> mobos = hw.Motherboards;

            if (mobos.Count > 0)
            {
                foreach (Motherboard mobo in mobos)
                {
                    TreeNode node = new TreeNode(mobo.Manufacturer);
                    TreeNode node2 = new TreeNode("BIOS");
                    node.Tag = _primaryItemTag;
                    node2.Tag = _primaryItemTag;

                    HardwareSummary.Motherboards.Add($"{mobo.Manufacturer} ({mobo.SystemModel}) ({mobo.Product})");
                    HardwareSummary.BIOS.Add($"{mobo.BIOSManufacturer} {mobo.BIOSName}");

                    node.Nodes.Add("System: " + mobo.SystemModel);
                    node.Nodes.Add("Chipset: " + mobo.Chipset);
                    node.Nodes.Add("Product: " + mobo.Product);
                    node.Nodes.Add("Model: " + mobo.Model);
                    node.Nodes.Add("Version: " + mobo.Version);
                    node.Nodes.Add("Revision: " + mobo.Revision);

                    node2.Nodes.Add("Manufacturer: " + mobo.BIOSManufacturer);
                    node2.Nodes.Add("Manufacturer: " + mobo.BIOSName);
                    node2.Nodes.Add("Version: " + mobo.BIOSVersion);
                    node2.Nodes.Add("Build Number: " + mobo.BIOSBuildNumber);

                    specsTree.Nodes["mobo"].Nodes.Add(node);
                    specsTree.Nodes["mobo"].Nodes.Add(node2);
                }
            }
        }

        private void GetGPUs(HardwareSnapshot hw)
        {
            List<GPU> gpus = hw.GPUs;

            if (gpus.Count > 0)
            {
                foreach (GPU gpu in gpus)
                {
                    TreeNode node = new TreeNode(gpu.Name);
                    node.Tag = _primaryItemTag;

                    HardwareSummary.GPUs.Add($"{gpu.Name} ({gpu.Memory.ToString("GiB")})");

                    node.Nodes.Add("Video Memory: " + gpu.Memory.ToString("GiB"));
                    node.Nodes.Add("Video Memory Type: " + gpu.VideoMemoryType);
                    node.Nodes.Add("DAC Type: " + gpu.DACType);
                    node.Nodes.Add("Current Resolution: " + gpu.ResolutionX + " x " + gpu.ResolutionY);
                    node.Nodes.Add("Current Refresh Rate: " + gpu.RefreshRate + " Hz");

                    specsTree.Nodes["gpu"].Nodes.Add(node);
                }
            }
        }

        private void GetRAM(HardwareSnapshot hw)
        {
            List<RAM> ramInfo = hw.RAM;
            VirtualMemory vm = hw.VM;

            ByteSize totalRAM = new ByteSize(0);
            string memoryType = string.Empty;
            uint memorySpeed = 0;

            if (ramInfo.Count > 0)
            {
                foreach (RAM ram in ramInfo)
                {
                    TreeNode node = new TreeNode(ram.BankLabel.ToLowerInvariant().Replace("bank", "Module"));
                    node.Tag = _primaryItemTag;

                    totalRAM += ram.Capacity;
                    memorySpeed = ram.Speed;
                    memoryType = ram.MemoryType;

                    node.Nodes.Add("Manufacturer: " + ram.Manufacturer);
                    node.Nodes.Add("Size: " + ram.Capacity.ToString("GiB"));
                    node.Nodes.Add("Memory Type: " + ram.MemoryType);
                    node.Nodes.Add("Speed: " + ram.Speed + " MHz");
                    node.Nodes.Add("Form Factor: " + ram.FormFactor);

                    specsTree.Nodes["ram"].Nodes.Add(node);
                }

                HardwareSummary.TotalRAM = $"{totalRAM.ToString("GiB")} {memoryType} @ {memorySpeed} MHz";
            }

            if (vm != null)
            {
                TreeNode node = new TreeNode("Virtual Memory");
                node.Name = "vm";
                node.Tag = _primaryItemTag;

                node.Nodes.Add("Total: " + vm.TotalVirtualMemory.ToString("GiB"));
                node.Nodes.Add("Available : " + vm.AvailableVirtualMemory.ToString("GiB"));
                node.Nodes.Add("Used: " + vm.UsedVirtualMemory.ToString("GiB"));

                specsTree.Nodes["ram"].Nodes.Add(node);
            }
        }

        //private void InitNetworkMonitoring()
        //{
        //    try
        //    {
        //        _networkMonitor = new NetworkMonitor();

        //        if (Options.CurrentOptions.EnableTray)
        //        {
        //            _networkMonitor.StartMonitoring();
        //            _networkMonitoringSupported = true;
        //            NetworkLiveMonitoring();
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        _networkMonitoringSupported = false;
        //        DisposeNetworkMonitoring();
        //        ErrorLogger.LogError("MainForm.NETWORK-MONITORING", ex.Message, ex.StackTrace);
        //    }
        //    finally
        //    {
        //        seperatorNetMon.Visible = _networkMonitoringSupported;
        //        trayDownSpeed.Visible = _networkMonitoringSupported;
        //        trayUpSpeed.Visible = _networkMonitoringSupported;
        //    }
        //}

        //private void DisposeNetworkMonitoring()
        //{
        //    if (_networkMonitor != null) _networkMonitor.StopMonitoring();
        //}

        //private void NetworkLiveMonitoring()
        //{
        //    if (!_networkMonitoringSupported) return;

        //    Task.Factory.StartNew(() =>
        //    {
        //        while (Options.CurrentOptions.EnableTray)
        //        {
        //            // in BYTES
        //            downloadSpeed = 0;
        //            uploadSpeed = 0;

        //            foreach (NetworkAdapter adapter in _networkMonitor.Adapters)
        //            {
        //                //adapter.Refresh();
        //                downloadSpeed += Math.Round(adapter.DownloadSpeedKbps, 2);
        //                uploadSpeed += Math.Round(adapter.UploadSpeedKbps, 2);
        //            }

        //            this.Invoke(new Action(() =>
        //            {
        //                trayDownSpeed.Text = $"{downloadSpeed} KB/s";
        //                trayUpSpeed.Text = $"{uploadSpeed} KB/s";
        //            }));

        //            Thread.Sleep(1000);
        //        }
        //    });
        //}

        private void Translate(bool skipFull = false)
        {
            translationList = OptionsHelper.TranslationList.ToObject<Dictionary<string, string>>();

            if (Environment.Is64BitOperatingSystem)
            {
                translationList["txtBitness"] = translationList["txtBitness"].Replace("{BITS}", translationList["c64"]);
            }
            else
            {
                translationList["txtBitness"] = translationList["txtBitness"].Replace("{BITS}", translationList["c32"]);
            }

            TranslateTips();
            //TranslateIndicium();

            if (!skipFull)
            {
                _noNewVersionMessage = OptionsHelper.TranslationList["noNewVersion"];
                _betaVersionMessage = OptionsHelper.TranslationList["betaVersion"];
                _newVersionMessage = OptionsHelper.TranslationList["newVersion"];
                _restartMessage = OptionsHelper.TranslationList["restartAndApply"];
                _removeStartupItemsMessage = OptionsHelper.TranslationList["removeAllStartup"];
                _removeHostsEntriesMessage = OptionsHelper.TranslationList["removeAllHosts"];
                _removeDesktopItemsMessage = OptionsHelper.TranslationList["removeAllItems"];
                _removeModernAppsMessage = OptionsHelper.TranslationList["removeModernApps"];
                _errorModernAppsMessage = OptionsHelper.TranslationList["errorModernApps"];
                _repairMessage = OptionsHelper.TranslationList["resetMessage"];
                _uwpRestoreMessage = OptionsHelper.TranslationList["restoreUwpMessage"];
                _reinforcePoliciesMessage = OptionsHelper.TranslationList["msgReinforce"];
                _flushDNSMessage = OptionsHelper.TranslationList["flushDNSMessage"];

                _startupSortNames = new[] { translationList["startupItemName"], translationList["startupItemLocation"], translationList["startupItemType"] };
                ApplyStartupSortNames();
                chkStartupSelectAll.Text = translationList["chkSelectAllModernApps"];
                StartupCard.LocateFileText = translationList["locateFileB"];
                StartupCard.LocateKeyText = translationList["findInRegB"];
                StartupCard.DeleteText = translationList["removeStartupItemB"];
                LayoutStartupTab();
                RefreshModernTabStrings();

                trayStartup.Text = translationList["trayStartup"];
                trayCleaner.Text = translationList["trayCleaner"];
                trayPinger.Text = translationList["trayPinger"];
                trayHosts.Text = translationList["trayHosts"];
                trayAD.Text = translationList["trayAD"];
                trayUnlocker.Text = translationList["trayUnlocker"];
                trayOptions.Text = translationList["trayOptions"];
                trayRegistry.Text = translationList["trayRegistry"];
                trayRestartExplorer.Text = translationList["trayRestartExplorer"];
                trayExit.Text = translationList["trayExit"];
                trayHW.Text = translationList["trayHW"];

                toolHWCopy.Text = translationList["toolHWCopy"];
                toolHWDuck.Text = translationList["toolHWDuck"];
                toolHWGoogle.Text = translationList["toolHWGoogle"];

                label14s.Text = translationList["subSystem"];
                // Combined General tab: the former Windows Features
                // System/Privacy sections keep a classified suffix so
                // they are not confused with the General sections of
                // the same name above them.
                label14.Text = translationList["subSystem"] +
                    (IsVietnameseUi() ? " — Tính năng Windows" : " — Windows Features");
                label4a.Text = translationList["appsTab"];
                label13.Text = translationList["subPrivacy"];
                label16.Text = translationList["subPrivacy"] +
                    (IsVietnameseUi() ? " — Tính năng Windows" : " — Windows Features");
                label17.Text = translationList["subGaming"];
                label18.Text = translationList["subTouch"];
                label19.Text = translationList["subTaskbar"];
                label20.Text = translationList["subExtras"];

                Control element;
                foreach (var x in translationList)
                {
                    if (x.Key == null || x.Key == string.Empty) continue;
                    // Apps & Startup / Hardware / Network / History &
                    // Recovery hosts own these titles (the
                    // translation values are the old standalone
                    // "Uninstall Software" / "Startup" /
                    // "Hardware Diagnostics" / "Network Monitor" /
                    // "Restore & Undo" names);
                    // RefreshAppsStartupLanguage /
                    // RefreshHardwareLanguage /
                    // RefreshNetworkLanguage set them below.
                    if (x.Key == "modernAppsTab" || x.Key == "startupTab" ||
                        x.Key == "diagnosticsTab" ||
                        x.Key == "restoreUndoTab" || x.Key == "dashboardTab" ||
                        x.Key == "historyRecoveryTab" ||
                        x.Key == "historySubTab" ||
                        x.Key == "restoreUndoSubTab" ||
                        x.Key == "networkMonitorTab" ||
                        x.Key == "applicationConfigTab" ||
                        x.Key == "alertsAuditTab" ||
                        x.Key == "reportsAlertsAuditTab" ||
                        x.Key == "reportsDispatchSubTab" ||
                        x.Key == "alertsAuditSubTab" ||
                        x.Key == "networkToolboxSubTab" ||
                        x.Key == "networkMonitorSubTab" ||
                        x.Key == "hostsEditorSubTab") continue;
                    element = this.Controls.Find(x.Key, true).FirstOrDefault();

                    if (element == null) continue;

                    if (element is ToggleCard tc)
                    {
                        tc.LabelText = x.Value;
                        continue;
                    }

                    // A TabPage found by name may be detached/phantom;
                    // its Text setter throws index -1 and used to abort
                    // the whole translation (LoadTranslation failure).
                    TabPage tabPage = element as TabPage;
                    if (tabPage != null)
                    {
                        SafeSetTabText(tabPage, x.Value);
                        continue;
                    }

                    try { element.Text = x.Value; }
                    catch (Exception ex)
                    {
                        AppLog.Error("MainForm.Translate." + x.Key, ex);
                    }
                }
            }

            // Version label is set from the assembly version + build
            // stamp, never from the {VN} translation placeholder: if
            // translation threw before this line the header showed
            // the raw placeholder (owner report "[VN]").
            SetVersionLabel();
            RefreshMenuBarLanguage();
            RefreshUninstallSoftwareLanguage();
            RefreshAppsStartupLanguage();
            RefreshHardwareLanguage();
            RefreshNetworkLanguage();
            RefreshSuppCLanguage();
            RefreshHistoryRecoveryLanguage();
            RefreshReportsAlertsLanguage();
            if (_overviewPanel != null) _overviewPanel.RefreshLanguage();
            if (_catalogGeneral != null) _catalogGeneral.RefreshLanguage();
            if (_catalogWindows != null) _catalogWindows.RefreshLanguage();
            // ON/OFF pill + obsolete suffix follow the UI language;
            // translation above overwrote every card name.
            RefreshGeneralToggleLanguage(universalTabLayout);
            // Code-built panels snapshot their language at construction;
            // re-localize built controls (Overview subtree excluded) so a
            // language switch never leaves the previous language behind.
            I18n.Apply(this);
            FeatureDescriptions.Apply(this);
        }

        private void GetFootprint()
        {
            ByteSize footprint = CleanHelper.PreviewSizeToBeFreed;
            if (footprint > ByteSize.FromBytes(0)) lblFootprint.Text = footprint.ToString();
            else lblFootprint.Text = "-";
        }

        private void PopulateEmbeddedFeed()
        {
            // online feed unavailable: fall back to the copy embedded at build time
            try
            {
                var assembly = typeof(MainForm).Assembly;
                string feed;
                using (StreamReader reader = new StreamReader(assembly.GetManifestResourceStream(EmbeddedFeedResource), Encoding.UTF8))
                {
                    feed = reader.ReadToEnd();
                }
                PopulateFeed(feed, null);
            }
            catch (Exception ex)
            {
                _appsFeedAvailable = false;
                UpdateAppsOperationButtons();
                txtFeedError.Visible = true;
                LayoutAppsTab();

                Logger.LogError("MainForm.GetFeed-Embedded", ex.Message, ex.StackTrace);
            }
        }

        const string EmbeddedFeedResource = "Optimizer.Feed.feed.json";

        static Bitmap _placeholderAppIcon;

        // The embedded feed ships without icons; a white glyph lets GlyphTint recolor it per theme.
        static Bitmap PlaceholderAppIcon
        {
            get
            {
                if (_placeholderAppIcon == null)
                {
                    Bitmap bmp = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        SidebarNav.PaintGlyph(g, SidebarNav.Glyph.Apps, new Rectangle(8, 8, 48, 48), Color.White);
                    }
                    _placeholderAppIcon = bmp;
                }
                return _placeholderAppIcon;
            }
        }

        sealed class FeedWebClient : WebClient {
            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest request = base.GetWebRequest(address);
                request.Timeout = 15000;
                return request;
            }
        }

        sealed class UpdateWebClient : WebClient {
            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest request = base.GetWebRequest(address);
                request.Timeout = 30000;

                HttpWebRequest httpRequest = request as HttpWebRequest;
                if (httpRequest != null) httpRequest.ReadWriteTimeout = 60000;
                return request;
            }
        }

        private void ClearFeedGroup(Control group)
        {
            Control[] oldControls = group.Controls.Cast<Control>().ToArray();
            group.Controls.Clear();

            foreach (Control control in oldControls)
            {
                AppCard card = control as AppCard;
                if (card != null) GlyphTint.Release(card.appImage, card.OwnsImage);
                control.Dispose();
            }
        }

        private void PopulateFeed(string feed, Func<string, Stream> openImage)
        {
            AppsFromFeed = JsonConvert.DeserializeObject<List<AppInfo>>(feed);
            string tmpImageFileName;

            AppCard appCard;
            Control[] feedGroups = { groupSystemTools, groupInternet, groupCoding, groupSoundVideo };
            foreach (Control group in feedGroups) group.SuspendLayout();
            try
            {
                foreach (Control group in feedGroups) ClearFeedGroup(group);

                foreach (AppInfo x in AppsFromFeed)
                {
                    appCard = new AppCard();
                    appCard.AutoSize = true;
                    appCard.Anchor = AnchorStyles.None;
                    appCard.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                    appCard.appTitle.Text = x.Title;
                    appCard.appTitle.Name = x.Tag;
                    appCard.appImage.SizeMode = PictureBoxSizeMode.Zoom;
                    appCard.OwnsImage = openImage != null;

                    if (openImage == null)
                    {
                        appCard.appImage.Image = PlaceholderAppIcon;
                        GlyphTint.Apply(appCard.appImage, ThemeManager.Current);
                    }
                    else
                    {
                        tmpImageFileName = x.Image.Substring(x.Image.LastIndexOf("/") + 1, x.Image.Length - (x.Image.LastIndexOf("/") + 1));
                        using (Stream entry = openImage(tmpImageFileName))
                        using (Image loaded = Image.FromStream(entry))
                        {
                            appCard.appImage.Image = AppCard.CreateThemeAwareImage(loaded);
                        }
                    }

                    switch (x.Group)
                    {
                        case "SystemTools":
                            appCard.Location = new Point(0, groupSystemTools.Controls.Count * GetItemPadding());
                            groupSystemTools.Controls.Add(appCard);
                            break;
                        case "Internet":
                            appCard.Location = new Point(0, groupInternet.Controls.Count * GetItemPadding());
                            groupInternet.Controls.Add(appCard);
                            break;
                        case "Coding":
                            appCard.Location = new Point(0, groupCoding.Controls.Count * GetItemPadding());
                            groupCoding.Controls.Add(appCard);
                            break;
                        case "GraphicsSound":
                            appCard.Location = new Point(0, groupSoundVideo.Controls.Count * GetItemPadding());
                            groupSoundVideo.Controls.Add(appCard);
                            break;
                        default:
                            GlyphTint.Release(appCard.appImage, appCard.OwnsImage);
                            appCard.Dispose();
                            break;
                    }
                }
            }
            finally
            {
                foreach (Control group in feedGroups) group.ResumeLayout();
            }

            _appsFeedAvailable = true;
            UpdateAppsOperationButtons();
            txtFeedError.Visible = false;
            OnAppsFeedPopulated();
        }

        private bool FixRegistry()
        {
            bool changeDetected = false;

            try
            {
                if (checkFirewall.Checked)
                {
                    Utilities.EnableFirewall();
                    changeDetected = true;
                }
                if (checkCommandPrompt.Checked)
                {
                    Utilities.EnableCommandPrompt();
                    changeDetected = true;
                }
                if (checkControlPanel.Checked)
                {
                    Utilities.EnableControlPanel();
                    changeDetected = true;
                }
                if (checkFolderOptions.Checked)
                {
                    Utilities.EnableFolderOptions();
                    changeDetected = true;
                }
                if (checkRunDialog.Checked)
                {
                    Utilities.EnableRunDialog();
                    changeDetected = true;
                }
                if (checkContextMenu.Checked)
                {
                    Utilities.EnableContextMenu();
                    changeDetected = true;
                }
                if (checkTaskManager.Checked)
                {
                    Utilities.EnableTaskManager();
                    changeDetected = true;
                }
                if (checkRegistryEditor.Checked)
                {
                    Utilities.EnableRegistryEditor();
                    changeDetected = true;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.FixRegistry", ex.Message, ex.StackTrace);
            }

            return changeDetected;
        }

        private void LoadAdvancedToggleStates()
        {
            hpetSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableHPET;
            loginVerboseSw.ToggleChecked = OptionsHelper.CurrentOptions.EnableLoginVerbose;
            regBackupSw.ToggleChecked = OptionsHelper.CurrentOptions.EnableRegistryBackups;
        }

        private void LoadUniversalToggleStates()
        {
            performanceSw.ToggleChecked = OptionsHelper.CurrentOptions.EnablePerformanceTweaks;
            allTrayIconsSw.ToggleChecked = OptionsHelper.CurrentOptions.ShowAllTrayIcons;
            noMenuDelaySw.ToggleChecked = OptionsHelper.CurrentOptions.RemoveMenusDelay;
            networkSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableNetworkThrottling;
            systemRestoreSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableSystemRestore;
            printSw.ToggleChecked = OptionsHelper.CurrentOptions.DisablePrintService;
            mediaSharingSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableMediaPlayerSharing;
            reportingSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableErrorReporting;
            homegroupSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableHomeGroup;
            superfetchSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableSuperfetch;
            telemetryTasksSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableTelemetryTasks;
            defenderTelemetrySw.ToggleChecked = OptionsHelper.CurrentOptions.DisableDefenderTelemetry;
            officeTelemetrySw.ToggleChecked = OptionsHelper.CurrentOptions.DisableOffice2016Telemetry;
            compatSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableCompatibilityAssistant;
            faxSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableFaxService;
            smartScreenSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableSmartScreen;
            stickySw.ToggleChecked = OptionsHelper.CurrentOptions.DisableStickyKeys;
            hibernateSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableHibernation;
            smb1Sw.ToggleChecked = OptionsHelper.CurrentOptions.DisableSMB1;
            smb2Sw.ToggleChecked = OptionsHelper.CurrentOptions.DisableSMB2;
            ntfsStampSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableNTFSTimeStamp;
            winSearchSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableSearch;
            ffTelemetrySw.ToggleChecked = OptionsHelper.CurrentOptions.DisableFirefoxTemeletry;
            vsSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableVisualStudioTelemetry;
            chromeTelemetrySw.ToggleChecked = OptionsHelper.CurrentOptions.DisableChromeTelemetry;
            nvidiaTelemetrySw.ToggleChecked = OptionsHelper.CurrentOptions.DisableNVIDIATelemetry;
            enableUtcSw.ToggleChecked = OptionsHelper.CurrentOptions.EnableUtcTime;
        }

        private void LoadWindows8ToggleStates()
        {
            disableOneDriveSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableOneDrive;
        }

        private void LoadWindows10ToggleStates()
        {
            oldMixerSw.ToggleChecked = OptionsHelper.CurrentOptions.EnableLegacyVolumeSlider;
            uODSw.ToggleChecked = OptionsHelper.CurrentOptions.UninstallOneDrive;
            gameBarSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableGameBar;
            cortanaSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableCortana;
            edgeTelemetrySw.ToggleChecked = OptionsHelper.CurrentOptions.DisableEdgeTelemetry;
            edgeAiSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableEdgeDiscoverBar;
            xboxSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableXboxLive;
            oldExplorerSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableQuickAccessHistory;
            sensorSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableSensorServices;
            privacySw.ToggleChecked = OptionsHelper.CurrentOptions.DisablePrivacyOptions;
            telemetryServicesSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableTelemetryServices;
            autoUpdatesSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableAutomaticUpdates;
            peopleSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableMyPeople;
            adsSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableStartMenuAds;
            spellSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableSpellingTyping;
            inkSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableWindowsInk;
            driversSw.ToggleChecked = OptionsHelper.CurrentOptions.ExcludeDrivers;
            insiderSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableInsiderService;
            storeUpdatesSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableStoreUpdates;
            ccSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableCloudClipboard;
            longPathsSw.ToggleChecked = OptionsHelper.CurrentOptions.EnableLongPaths;
            castSw.ToggleChecked = OptionsHelper.CurrentOptions.RemoveCastToDevice;
            gameModeSw.ToggleChecked = OptionsHelper.CurrentOptions.EnableGamingMode;
            tpmSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableTPMCheck;
            classicPhotoViewerSw.ToggleChecked = OptionsHelper.CurrentOptions.RestoreClassicPhotoViewer;
            modernStandbySw.ToggleChecked = OptionsHelper.CurrentOptions.DisableModernStandby;
            hideWeatherSw.ToggleChecked = OptionsHelper.CurrentOptions.HideTaskbarWeather;
            hideSearchSw.ToggleChecked = OptionsHelper.CurrentOptions.HideTaskbarSearch;
            newsInterestsSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableNewsInterests;
        }

        private void LoadWindows11ToggleStates()
        {
            leftTaskbarSw.ToggleChecked = OptionsHelper.CurrentOptions.TaskbarToLeft;
            snapAssistSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableSnapAssist;
            widgetsSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableWidgets;
            chatSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableChat;
            stickersSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableStickers;
            classicContextSw.ToggleChecked = OptionsHelper.CurrentOptions.ClassicMenu;
            tpmSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableTPMCheck;
            compactModeSw.ToggleChecked = OptionsHelper.CurrentOptions.CompactMode;
            vbsSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableVBS;
            copilotSw.ToggleChecked = OptionsHelper.CurrentOptions.DisableCoPilotAI;
        }

        private void Main_Load(object sender, EventArgs e)
        {
            FixTabHeaderWidth(tabCollection);
            FixTabHeaderWidth(synapse);
            FixTabHeaderWidth(netTools);
            if (_appsStartupTabs != null && _appsStartupTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_appsStartupTabs);
            if (_hardwareTabs != null && _hardwareTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_hardwareTabs);
            if (_networkTabs != null && _networkTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_networkTabs);
            if (_historyRecoveryTabs != null && _historyRecoveryTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_historyRecoveryTabs);
            if (_reportsAlertsTabs != null && _reportsAlertsTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_reportsAlertsTabs);

            if (OptionsHelper.CurrentOptions.AutoStart && OptionsHelper.CurrentOptions.EnableTray)
            {
                this.Hide();
            }

            if (!_disableStartupTool) LoadStartupItemsAsync();
            if (!_disableIntegrator) LoadAvailableFontsAsync();

            //DebugHelper.FindDifferenceInTwoJsons();
        }

        // launch reveal: keep the window off-screen until its first themed frame is painted (no white flash)
        bool _revealPending = true, _launchCloaked, _launchFaded;

        protected override void OnHandleCreated(EventArgs e)
        {
            // the window is created already visible (Load fires later), so hide it as soon as the HWND exists
            if (_revealPending && !_launchCloaked && !_launchFaded)
            {
                _launchCloaked = WindowChrome.Cloak(this, true);
                if (!_launchCloaked)
                {
                    Opacity = 0;
                    _launchFaded = true;
                }
                // Failsafe: a cloaked/transparent window must never stay
                // invisible if Shown/reveal is missed (silent-startup bug).
                System.Windows.Forms.Timer revealFailsafe = new System.Windows.Forms.Timer();
                revealFailsafe.Interval = 3000;
                revealFailsafe.Tick += delegate
                {
                    revealFailsafe.Stop();
                    revealFailsafe.Dispose();
                    if (IsDisposed) return;
                    _revealPending = false;
                    try { WindowChrome.Cloak(this, false); } catch { }
                    Opacity = 1;
                    Program.Trace("reveal failsafe fired, window forced visible");
                };
                revealFailsafe.Start();
            }
            base.OnHandleCreated(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            // queued messages run before WM_PAINT, so this reveals right after the first real paint
            if (_revealPending && Visible && IsHandleCreated) BeginInvoke(new Action(RevealAfterFirstPaint));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            EnsureOverviewSelected("OnShown");
            if (_overviewPanel != null) _overviewPanel.EnsureReady();
            SetVersionLabel();
            RevealAfterFirstPaint();
            StartAlertChecks();
        }

        // R2 opt-in alerts: check on app start + periodically while the
        // app runs. No background service; nothing runs while closed.
        // Master switch defaults OFF, so this is a no-op until opt-in.
        void StartAlertChecks()
        {
            if (_alertChecksStarted) return;
            _alertChecksStarted = true;
            try
            {
                AlertSettings settings = AlertCenterHelper.LoadSettings();
                if (settings.Enabled)
                {
                    _lastAlertCheckUtc = DateTime.UtcNow;
                    RunAlertCheckAsync();
                }
                // Lightweight 15-minute tick even while disabled, so
                // opting in mid-session takes effect without a restart.
                // The tick itself does no threshold work while disabled.
                _alertTimer = new System.Windows.Forms.Timer();
                _alertTimer.Interval = 15 * 60 * 1000;
                _alertTimer.Tick += (s, e) =>
                {
                    AlertSettings current = AlertCenterHelper.LoadSettings();
                    if (!current.Enabled) return;
                    if ((DateTime.UtcNow - _lastAlertCheckUtc).TotalMinutes <
                        Math.Max(15, current.IntervalMinutes)) return;
                    _lastAlertCheckUtc = DateTime.UtcNow;
                    RunAlertCheckAsync();
                };
                _alertTimer.Start();
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.StartAlertChecks", ex.Message, ex.StackTrace);
            }
        }

        void RunAlertCheckAsync()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                AlertCheckResult result = AlertCenterHelper.RunChecks(false);
                if (result.NewAlerts <= 0) return;
                AlertSettings settings = AlertCenterHelper.LoadSettings();
                if (!settings.Balloon) return;
                UI(() =>
                {
                    // Tray balloon only (verified NotifyIcon.ShowBalloonTip,
                    // .NET Framework 4.8); in-app center is source of truth.
                    // Balloon needs the tray icon visible.
                    try
                    {
                        if (launcherIcon == null || !launcherIcon.Visible) return;
                        string title = "AIO Tools: " + result.NewAlerts +
                            " new alert(s)";
                        string text = result.Raised.Count > 0
                            ? result.Raised[0].Title
                            : "Open Reports, Alerts & Audit > Alerts & Audit to review.";
                        if (text.Length > 180) text = text.Substring(0, 180);
                        launcherIcon.ShowBalloonTip(10000, title, text,
                            ToolTipIcon.Warning);
                    }
                    catch (Exception)
                    {
                        // Balloon is best-effort; center already has the alert.
                    }
                });
            });
        }

        void RevealAfterFirstPaint()
        {
            if (!_revealPending || IsDisposed || !Visible) return;
            _revealPending = false;
            try
            {
                WindowChrome.PaintNow(this);
            }
            finally
            {
                if (_launchCloaked) WindowChrome.Cloak(this, false);
                if (_launchFaded) Opacity = 1;
            }
        }


        // -------------------------------------------------- menu bar
        // Classic top menu bar restored at owner request (2026-12-19,
        // selective re-apply): File / View / Tools / Help above the
        // header, in addition to the sidebar menu. Items reuse
        // existing tabs/handlers only and never reorder the
        // sidebar/tabs. Labels + beginner hover tips switch EN/VN
        // with the UI language (other languages show English here).
        MenuStrip _menuBar;
        readonly System.Collections.Generic.List<ToolStripMenuItem> _menuItems =
            new System.Collections.Generic.List<ToolStripMenuItem>();

        static bool IsVietnameseUi()
        {
            return OptionsHelper.CurrentOptions != null &&
                   OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
        }

        void InitMenuBar()
        {
            if (_menuBar != null) return;
            _menuBar = new MenuStrip
            {
                Dock = DockStyle.Top,
                GripStyle = ToolStripGripStyle.Hidden,
                ShowItemToolTips = true,
                BackColor = ThemeManager.Current.Sidebar,
                ForeColor = ThemeManager.Current.TextPrimary,
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Padding = new Padding(Draw.SI(8), Draw.SI(2), 0, Draw.SI(2))
            };
            ToolStripMenuItem file = MenuItem("File", "Tệp",
                "Open the log folder or exit the app.",
                "Mở thư mục log hoặc thoát ứng dụng.");
            file.DropDownItems.Add(MenuItem("Open logs folder", "Mở thư mục log",
                "What it does: Opens the folder with app.log, startup-trace.log and crash.log.\nWhat happens: File Explorer opens; nothing is changed.\nIf you don't: Logs stay on disk for troubleshooting later.",
                "Là gì: Mở thư mục chứa app.log, startup-trace.log và crash.log.\nKhi bấm: File Explorer mở ra; không có gì bị thay đổi.\nNếu không bấm: Log vẫn nằm trên đĩa để kiểm tra sau.",
                () => { try { System.Diagnostics.Process.Start(AppLog.LogDirectory); } catch { } }));
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(MenuItem("Exit", "Thoát",
                "Exits this app completely (even when minimize-to-tray is on; the window X only hides to tray). Settings already applied stay applied.",
                "Thoát hẳn ứng dụng (kể cả khi bật thu nhỏ xuống khay; nút X chỉ ẩn xuống khay). Các thiết lập đã áp dụng vẫn giữ nguyên.",
                () => exitItem_Click(this, EventArgs.Empty)));

            ToolStripMenuItem view = MenuItem("View", "Xem",
                "Jump to a main tab or show/hide the sidebar menu.",
                "Chuyển nhanh tới một tab chính hoặc hiện/ẩn menu bên.");
            view.DropDownItems.Add(MenuItem("Overview", "Tổng quan",
                "Opens the Overview home tab (health summary). Nothing is changed.",
                "Mở tab Tổng quan (tóm tắt tình trạng máy). Không có gì bị thay đổi.",
                () => SelectTab(overviewTab)));
            view.DropDownItems.Add(MenuItem("History & Recovery", "Lịch sử & Khôi phục",
                "Opens History & Recovery > System & Scan History: system history and the scan-history timeline. Restore & Undo (undo history, global restore, restore points) is the other subtab. Live gauges are on Overview.",
                "Mở Lịch sử & Khôi phục > Lịch sử hệ thống & quét: lịch sử hệ thống và dòng thời gian quét. Khôi phục & Hoàn tác (lịch sử hoàn tác, khôi phục mặc định, điểm khôi phục) là tab con còn lại. Đồng hồ đo trực tiếp nằm ở Tổng quan.",
                () => ShowSystemHistorySubTab()));
            view.DropDownItems.Add(MenuItem("General", "Chung",
                "Opens the General tab: general tweaks plus the Windows Features sections in one place. Items marked (Windows 11) only exist on Windows 11.",
                "Mở tab Chung: tinh chỉnh chung và các mục Tính năng Windows trong cùng một tab. Mục ghi (Windows 11) chỉ có trên Windows 11.",
                () => SelectTab(universalTab)));
            view.DropDownItems.Add(new ToolStripSeparator());
            view.DropDownItems.Add(MenuItem("Expand / collapse sidebar menu", "Mở rộng / thu gọn menu bên",
                "Makes the left sidebar wide (with names) or narrow (icons only). Tab order never changes.",
                "Làm menu bên trái rộng ra (có tên) hoặc thu hẹp (chỉ biểu tượng). Thứ tự tab không bao giờ thay đổi.",
                () => { sidebarNav.Visible = true; sidebarNav.Collapsed = !sidebarNav.Collapsed; }));

            ToolStripMenuItem tools = MenuItem("Tools", "Công cụ",
                "Jump to a tool tab. Opening a tab changes nothing by itself.",
                "Chuyển nhanh tới một tab công cụ. Mở tab tự nó không thay đổi gì.");
            tools.DropDownItems.Add(MenuItem("IT Quick Tools & Support Bundle...", "Tiện ích Nhanh IT & Gói Hỗ trợ...",
                "Opens safe IT Helpdesk Quick Tools: 1-Click Support Bundle (.zip), Print Spooler reset, DNS flush, Domain/GPO check & MS Teams cache cleanup.",
                "Mở bộ tiện ích IT Helpdesk an toàn: Xuất Gói Hỗ trợ (.zip), sửa kẹt máy in (Spooler), làm mới DNS, kiểm tra Domain/GPO & dọn cache MS Teams.",
                () => OpenHelpdeskQuickTools()));
            tools.DropDownItems.Add(MenuItem("Cleaner", "Dọn dẹp",
                "Opens Cleaner to preview and remove temporary/junk files.",
                "Mở Dọn dẹp để xem trước và xóa file tạm/file rác.",
                () => SelectTab(cleanerTab)));
            tools.DropDownItems.Add(MenuItem("Hardware Diagnostics", "Chẩn đoán phần cứng",
                "Opens Hardware > Diagnostics: hardware checks (disk, battery, GPU, peripherals).",
                "Mở Phần cứng > Chẩn đoán: kiểm tra phần cứng (ổ đĩa, pin, GPU, thiết bị ngoại vi).",
                () => ShowDiagnosticsSubTab()));
            tools.DropDownItems.Add(MenuItem(I18n.T("Network Toolbox"), "Hộp công cụ mạng",
                "Opens Network > Toolbox > Tools: traceroute, DNS lookup, port checker, quick fix, public IP, speed test, Wake-on-LAN and scan history. DNS switcher and Pinger are the other Toolbox pages.",
                "Mở Mạng > Hộp công cụ > Công cụ: traceroute, tra cứu DNS, kiểm tra cổng, sửa nhanh, IP công cộng, đo tốc độ, Wake-on-LAN và lịch sử quét. Đổi DNS và Ping là các trang còn lại của Hộp công cụ.",
                () => ShowNetworkToolboxSubTab(true)));
            tools.DropDownItems.Add(MenuItem("Network Monitor", "Giám sát mạng",
                "Opens Network > Monitor: adapters, live throughput, connections, listening ports, ARP, DNS cache, Wi-Fi analyzer and LAN scanner.",
                "Mở Mạng > Giám sát: adapter, lưu lượng trực tiếp, kết nối, cổng đang nghe, ARP, bộ nhớ đệm DNS, phân tích Wi-Fi và quét LAN.",
                () => ShowNetworkMonitorSubTab()));
            tools.DropDownItems.Add(MenuItem("Hosts Editor", "Trình chỉnh sửa Hosts",
                "Opens Network > Hosts: edit the Windows hosts file (a timestamped backup is made before overwrite).",
                "Mở Mạng > Hosts: sửa tệp hosts của Windows (có bản sao lưu theo thời gian trước khi ghi đè).",
                () => ShowHostsSubTab()));
            tools.DropDownItems.Add(MenuItem("YARA Scanner", "Quét YARA",
                "Opens the YARA malware-pattern scanner.",
                "Mở trình quét mẫu mã độc YARA.",
                () => SelectTab(yaraScannerTab)));
            tools.DropDownItems.Add(MenuItem("Reports & Dispatch", "Báo cáo & Gửi đi",
                "Opens Reports, Alerts & Audit > Reports & Dispatch: system report creation and sending (Teams/Slack/email/...). Alerts & Audit is the other subtab.",
                "Mở Báo cáo, Cảnh báo & Kiểm toán > Báo cáo & Gửi đi: tạo báo cáo hệ thống và gửi đi (Teams/Slack/email/...). Cảnh báo & Kiểm toán là tab con còn lại.",
                () => ShowReportsDispatchSubTab()));
            tools.DropDownItems.Add(MenuItem("Alerts & Audit", "Cảnh báo & Kiểm toán",
                "Opens Reports, Alerts & Audit > Alerts & Audit: alert center, alert settings and the audit chain. Reports & Dispatch is the other subtab.",
                "Mở Báo cáo, Cảnh báo & Kiểm toán > Cảnh báo & Kiểm toán: trung tâm cảnh báo, cài đặt cảnh báo và chuỗi kiểm toán. Báo cáo & Gửi đi là tab con còn lại.",
                () => ShowAlertsAuditSubTab()));
            tools.DropDownItems.Add(new ToolStripSeparator());
            tools.DropDownItems.Add(MenuItem("Options", "Tùy chọn",
                "Opens app options: language, theme and general settings.",
                "Mở tùy chọn ứng dụng: ngôn ngữ, giao diện và thiết lập chung.",
                () => SelectTab(optionsTab)));

            ToolStripMenuItem help = MenuItem("Help", "Trợ giúp",
                "Check for a newer version or see this version.",
                "Kiểm tra phiên bản mới hơn hoặc xem phiên bản hiện tại.");
            help.DropDownItems.Add(MenuItem("Check for update", "Kiểm tra cập nhật",
                "What it does: Asks online whether a newer version exists.\nWhat happens: The result is shown; downloading/installing is a separate confirmed step.\nIf you don't: You keep using this version.",
                "Là gì: Hỏi trực tuyến xem có phiên bản mới hơn không.\nKhi bấm: Kết quả được hiển thị; tải/cài là bước riêng có xác nhận.\nNếu không bấm: Bạn tiếp tục dùng phiên bản này.",
                () => CheckForUpdate()));
            help.DropDownItems.Add(MenuItem("About / version", "Giới thiệu / phiên bản",
                "Shows the app name, version and build time. Nothing is changed.",
                "Hiện tên ứng dụng, phiên bản và thời gian build. Không có gì bị thay đổi.",
                () =>
            {
                string build = Program.GetBuildStampString();
                FluentMessageBox.Show(
                    Constants.APP_NAME + "\nVersion: " + Program.GetCurrentVersionTostring() +
                    (build.Length > 0 ? "\nBuild: " + build : string.Empty),
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }));

            _menuBar.Items.AddRange(new ToolStripItem[] { file, view, tools, help });
            Controls.Add(_menuBar);
            MainMenuStrip = _menuBar;
            // Never BringToFront a docked shell bar: that docks it
            // last, over the Fill content (see ArrangeShellDockOrder).
            ArrangeShellDockOrder();
            RefreshMenuBarLanguage();
            AppLog.Info("ui", "menu bar restored (File/View/Tools/Help)");
        }

        ToolStripMenuItem MenuItem(string en, string vn, string tipEn, string tipVn, Action onClick = null)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(en);
            item.Tag = new string[] { en, vn, tipEn, tipVn };
            item.ForeColor = ThemeManager.Current.TextPrimary;
            if (onClick != null) item.Click += (s, e) => onClick();
            _menuItems.Add(item);
            return item;
        }

        void RefreshMenuBarLanguage()
        {
            if (_menuBar == null) return;
            bool vn = IsVietnameseUi();
            _menuBar.BackColor = ThemeManager.Current.Sidebar;
            _menuBar.ForeColor = ThemeManager.Current.TextPrimary;
            foreach (ToolStripMenuItem item in _menuItems)
            {
                string[] labels = item.Tag as string[];
                if (labels != null && labels.Length == 4)
                {
                    item.Text = vn ? labels[1] : labels[0];
                    item.ToolTipText = vn ? labels[3] : labels[2];
                }
                item.ForeColor = ThemeManager.Current.TextPrimary;
            }
            // Same Moon renderer/palette as the other menus so the
            // dropdowns match the dark/light theme.
            ThemeManager.ApplyMenu(_menuBar);
        }

        void SelectTab(TabPage page)
        {
            // Pages may live inside a 10-group host strip.
            SelectWorkspacePage(page);
        }

        // TabPage.Text/Image setters call TabPage.UpdateParent(), which
        // throws ArgumentOutOfRange index -1 when the page's Parent is
        // the TabControl but the page is not in its Controls/TabPages
        // (owner app.log 2026-12-19: InitOverviewTab, RefreshExecution-
        // ControlStrings, LoadTranslation). That phantom state came
        // from TabPages.Insert(0, overviewTab) before the handle
        // existed - Insert is broken pre-handle (see DiskActivity /
        // FileHandles comments); Add is not. Rules from now on:
        //  1. Never TabPages.Insert / RemoveAt+re-add pre-handle.
        //     Append with Add only; ReorderTabsForNavigation (Clear +
        //     Add in nav order) gives the final order.
        //  2. Set a new page's Text BEFORE adding it (Parent == null,
        //     setter only stores the value).
        //  3. Every later tab-text update goes through here: a page
        //     that is not a real member is skipped and logged, never
        //     thrown, so one detached page cannot abort a refresh.
        void SafeSetTabText(TabPage page, string text)
        {
            if (page == null) return;
            try
            {
                if (page.Parent == null)
                {
                    page.Text = text;
                    return;
                }
                TabControl parent = page.Parent as TabControl;
                int index = parent == null ? -1
                    : parent.TabPages.IndexOf(page);
                if (parent == null || index < 0 ||
                    !parent.Controls.Contains(page))
                {
                    AppLog.Warn("tabs", "SafeSetTabText skipped detached page " +
                        page.Name + " parent=" +
                        (page.Parent == null ? "null" : page.Parent.Name) +
                        " index=" + index);
                    return;
                }
                page.Text = text;
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.SafeSetTabText." + page.Name, ex);
            }
        }

        void LogTabMembership(string where)
        {
            try
            {
                List<string> names = new List<string>();
                foreach (Control c in tabCollection.Controls)
                {
                    TabPage page = c as TabPage;
                    if (page != null) names.Add(page.Name);
                }
                AppLog.Info("tabs", where + " tabPages=" +
                    tabCollection.TabPages.Count + " controls=" +
                    tabCollection.Controls.Count + " sidebarItems=" +
                    names.Count + " selected=" +
                    (tabCollection.SelectedTab == null ? "null"
                        : tabCollection.SelectedTab.Name) +
                    " selectedIndex=" + tabCollection.SelectedIndex +
                    " order=" + string.Join(",", names.ToArray()));
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.LogTabMembership", ex);
            }
        }

        // Default landing tab: Overview, selected + highlighted in the
        // sidebar (sidebar paints from SelectedTab), with membership
        // verified instead of assumed.
        void EnsureOverviewSelected(string where)
        {
            try
            {
                if (overviewTab != null &&
                    tabCollection.TabPages.Contains(overviewTab) &&
                    tabCollection.Controls.Contains(overviewTab))
                {
                    if (tabCollection.SelectedTab != overviewTab)
                        tabCollection.SelectedTab = overviewTab;
                }
                else
                {
                    AppLog.Warn("tabs", where +
                        ": overviewTab is not a tab member; selecting first page");
                    if (tabCollection.TabPages.Count > 0)
                        tabCollection.SelectedIndex = 0;
                }
                sidebarNav.RefreshItems();
                sidebarNav.Invalidate();
                LogTabMembership(where);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainForm.EnsureOverviewSelected", ex);
            }
        }

        // Header version under the logo: assembly version + build
        // stamp, independent of translation placeholder replacement.
        void SetVersionLabel()
        {
            try
            {
                string build = Program.GetBuildStampString();
                txtVersion.Text = (IsVietnameseUi() ? "Phiên bản: " : "Version: ") +
                    Program.GetCurrentVersionTostring() +
                    (build.Length > 0 ? "  •  Build " + build : string.Empty);
                UpdateBottomStatusBar();
            }
            catch { }
        }

        // Navigation completeness gate (owner incident 2026-12-19:
        // an I18n type-initialization failure made every code-built
        // panel init throw inside SafeInit, so the sidebar silently
        // showed only designer tabs). Log expected vs actual so a
        // missing tab is named in app.log, not found by screenshot.
        // advancedTab is expected only in UNSAFE_MODE.
        void VerifyNavigationComplete()
        {
            // Approved 10-group navigation: exactly ten sidebar
            // groups (Advanced lives inside Security, /unsafe only).
            string[] expected =
            {
                "overviewTab", "securityHostTab", "appsHostTab",
                "cleanupFilesHostTab", "pingerTab", "indiciumTab",
                "deviceDriverTab", "restoreUndoTab",
                "applicationConfigTab", "optionsTab", "projectAboutTab"
            };
            List<string> present = new List<string>();
            foreach (TabPage page in tabCollection.TabPages) present.Add(page.Name);
            List<string> missing = new List<string>();
            foreach (string name in expected)
            {
                if (!present.Contains(name)) missing.Add(name);
            }
            bool orphans = tabCollection.TabPages.Contains(registryFixerTab) ||
                tabCollection.TabPages.Contains(integratorTab) ||
                tabCollection.TabPages.Contains(universalTab) ||
                tabCollection.TabPages.Contains(appsTab) ||
                tabCollection.TabPages.Contains(modernAppsTab) ||
                tabCollection.TabPages.Contains(softwareLicenseTab) ||
                tabCollection.TabPages.Contains(portableAppsTab) ||
                tabCollection.TabPages.Contains(cleanerTab);
            if (missing.Count > 0 || orphans)
            {
                // Repair, never just log: a group host that exists
                // but fell off the main strip is re-attached; a host
                // that never formed is regrouped from its pages.
                // Production screenshot 2026-12-20 showed Security /
                // Apps / Utilities & Files missing while their pages
                // were stranded or orphaned.
                TabPage[] hosts = { _securityHostTab, _appsHostTab,
                    _cleanupFilesHostTab };
                foreach (TabPage host in hosts)
                    if (host != null && !tabCollection.TabPages.Contains(host))
                        tabCollection.TabPages.Add(host);
                if (_cleanupFilesHostTab != null &&
                    !tabCollection.TabPages.Contains(_cleanupFilesHostTab))
                    _cleanupFilesHostTab = null;
                if (_appsHostTab != null &&
                    !tabCollection.TabPages.Contains(_appsHostTab))
                    _appsHostTab = null;
                if (_securityHostTab != null &&
                    !tabCollection.TabPages.Contains(_securityHostTab))
                    _securityHostTab = null;
                try { CombineNavigationWorkspaces(); }
                catch (Exception ex)
                { AppLog.Error("MainForm.RegroupRepair", ex); }
                try { CombineTenGroups(); }
                catch (Exception ex)
                { AppLog.Error("MainForm.RegroupRepair10", ex); }
                ReorderTabsForNavigation();
                present.Clear();
                foreach (TabPage page in tabCollection.TabPages)
                    present.Add(page.Name);
                missing.Clear();
                foreach (string name in expected)
                    if (!present.Contains(name)) missing.Add(name);
            }
            // Translation may restore legacy group names; the
            // approved group titles win.
            RefreshTenGroupTitles();
            sidebarNav.RefreshItems();
            if (missing.Count == 0)
                AppLog.Info("tabs", "navigation complete: " + present.Count +
                    " workspaces, order=" + string.Join(",", present.ToArray()));
            else
                AppLog.Warn("tabs", "navigation INCOMPLETE: " + present.Count +
                    " present, missing=" + string.Join(",", missing.ToArray()) +
                    " (check SafeInit failures above / disable flags)");
        }

        // Sidebar groups (owner audit, 2026-12-19): EVERY nav tab is
        // classified explicitly - no default/orphan group. Order of
        // groups follows ReorderTabsForNavigation:
        // OVERVIEW | SYSTEM & HARDENING | SECURITY & AUDIT |
        // NETWORK & HARDWARE | APPS & MAINTENANCE |
        // REPORTING & CONFIG (Reports, Alerts & Audit + Cloud
        // Readiness) | UTILITIES & TOOLS (Utilities + Options last).
        static ModuleKind ModuleForTab(string name)
        {
            switch (name)
            {
                case "overviewTab":
                    return ModuleKind.Overview;
                case "appsHostTab":
                case "appsTab":
                case "modernAppsTab":
                case "softwareLicenseTab":
                case "portableAppsTab":
                    return ModuleKind.Maintenance;
                case "cleanupFilesHostTab":
                case "cleanerTab":
                case "fileHandlesTab":
                case "secureEraseTab":
                case "registryFixerTab":
                case "integratorTab":
                case "utilitiesTab":
                    return ModuleKind.Utilities;
                case "pingerTab":
                case "indiciumTab":
                case "diskActivityTab":
                case "deviceDriverTab":
                    return ModuleKind.Monitoring;
                case "securityHostTab":
                case "universalTab":
                case "advancedTab":
                case "executionControlTab":
                case "cisBenchmarkTab":
                case "browserAccountTab":
                case "yaraScannerTab":
                case "playbooksTab":
                    return ModuleKind.Security;
                case "restoreUndoTab":
                    return ModuleKind.Hardening;
                case "applicationConfigTab":
                case "cloudTab":
                    return ModuleKind.Reporting;
                case "projectAboutTab":
                    return ModuleKind.Reporting;
                case "optionsTab":
                    return ModuleKind.Utilities;
                default:
                    return ModuleKind.Utilities;
            }
        }

        // Designer order interleaved legacy tweak tabs with the newer security/reporting
        // modules appended at the end (after Options). Reorder once at startup by page
        // reference (handlers use fields, never indices); unknown pages keep their
        // relative order after the known list, Options stays last among known pages.
        void ReorderTabsForNavigation()
        {
            string[] order =
            {
                // Approved 10 groups; Security right after Overview.
                "overviewTab", "securityHostTab", "appsHostTab",
                "cleanupFilesHostTab", "pingerTab", "indiciumTab",
                "deviceDriverTab", "restoreUndoTab",
                "applicationConfigTab", "optionsTab", "projectAboutTab"
            };
            List<TabPage> current = new List<TabPage>();
            foreach (TabPage page in tabCollection.TabPages) current.Add(page);
            List<TabPage> sorted = new List<TabPage>();
            foreach (string name in order)
            {
                TabPage match = current.Find(page => page.Name == name);
                if (match != null && !sorted.Contains(match)) sorted.Add(match);
            }
            // Unknown/orphan pages (grouping fallback) go before
            // Options, never below Options or main About (last).
            List<TabPage> unknown = new List<TabPage>();
            foreach (TabPage page in current)
                if (!sorted.Contains(page)) unknown.Add(page);
            if (unknown.Count > 0)
            {
                int tail = sorted.FindIndex(page =>
                    page.Name == "optionsTab");
                if (tail < 0) sorted.AddRange(unknown);
                else sorted.InsertRange(tail, unknown);
            }
            if (sorted.Count != current.Count) return;
            bool same = true;
            for (int i = 0; i < sorted.Count; i++)
                if (!ReferenceEquals(sorted[i], current[i])) { same = false; break; }
            if (same) return;
            TabPage selectedBefore = tabCollection.SelectedTab;
            tabCollection.SuspendLayout();
            try
            {
                tabCollection.TabPages.Clear();
                foreach (TabPage page in sorted) tabCollection.TabPages.Add(page);
                // Clear() drops the selection (SelectedIndex becomes -1);
                // restore it explicitly instead of leaving -1 behind for
                // later index-based code (index -1 startup incident).
                if (selectedBefore != null && tabCollection.TabPages.Contains(selectedBefore))
                    tabCollection.SelectedTab = selectedBefore;
                else if (tabCollection.TabPages.Count > 0)
                    tabCollection.SelectedIndex = 0;
            }
            finally { tabCollection.ResumeLayout(false); }
            sidebarNav.RefreshItems();
            LogTabMembership("ReorderTabsForNavigation");
        }

        // Ctrl+K quick search: overlay over the existing tabs only;
        // navigation itself is untouched (SelectedTab + Utilities
        // sub-tab selection). Advanced appears only when its tab
        // exists, i.e. in /unsafe mode.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.K))
            {
                ShowCommandPalette();
                return true;
            }
            // Ctrl+/ opens the display-only keyboard shortcuts help.
            // No other handler uses OemQuestion, so nothing conflicts.
            if (keyData == (Keys.Control | Keys.OemQuestion))
            {
                ShowShortcutsHelp();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        static string PaletteKeywords(string tabName)
        {
            switch (tabName)
            {
                case "overviewTab": return "home health score tong quan trang chu suc khoe";
                case "universalTab": return "general tweaks privacy performance tinh chinh cai dat";
                case "advancedTab": return "advanced server policy nang cao may chu";
                case "executionControlTab": return "block script lolbin app install control msi store winget applocker chan script kiem soat thuc thi cai dat";
                case "cisBenchmarkTab": return "cis benchmark hardening score chuan bao mat";
                case "restoreUndoTab": return "history undo restore point create system protection lich su hoan tac khoi phuc diem khoi phuc tao diem";
                case "browserAccountTab": return "browser account password mfa trinh duyet tai khoan mat khau";
                case "yaraScannerTab": return "yara malware virus scan quet virus ma doc";
                case "secureEraseTab": return "secure erase wipe delete shred xoa an toan xoa vinh vien";
                case "pingerTab": return "network ping dns wifi hosts lan wake on lan mang kiem tra mang";
                case "diskActivityTab": return "folder disk activity usage thu muc o dia dung luong";
                case "indiciumTab": return "hardware diagnostics smart cpu ram gpu disk benchmark partition memtest phan cung chan doan do toc do phan vung";
                case "diagnosticsTab": return "diagnostics useful commands troubleshoot error catalog lenh huu ich lenh xu ly su co thong bao loi khac phuc cmd powershell";
                case "deviceDriverTab": return "device driver wifi profile backup restore export pnputil inf printer spooler thiet bi trinh dieu khien sao luu khoi phuc driver may in";
                case "appsTab": return "apps download install ung dung tai cai dat";
                case "modernAppsTab": return "installed apps uninstall startup export csv html xml excel group note inventory go cai dat khoi dong xuat danh sach nhom ghi chu";
                case "cleanerTab": return "cleaner cleanup temp don dep rac";
                case "fileHandlesTab": return "file handles locked process unlock tep bi khoa mo khoa";
                case "registryFixerTab": return "registry fix repair sua registry";
                case "integratorTab": return "integrator context menu take ownership menu chuot phai";
                case "softwareLicenseTab": return "software license windows activation edition channel office installed inventory ban quyen kich hoat phien ban kenh kiem ke phan mem";
                case "playbooksTab": return "playbooks guide incident huong dan xu ly su co";
                case "applicationConfigTab": return "reports alerts audit dispatch bao cao canh bao kiem toan";
                case "cloudTab": return "cloud readiness dam may";
                case "utilitiesTab": return "utilities tools pdf screenshot compression hash iso mount burn hex viewer tien ich cong cu gan iso ghi dia xem hex";
                case "portableAppsTab": return "portable apps unikey evkey 7zip pinyin rime ultraviewer rufus sumatrapdf notepad vlc everything cpu-z hwinfo malwarebytes eset macrium bo go tieng viet tieng hoa nen remote usb mac";
                case "projectAboutTab": return "about project features admin support readme gioi thieu tinh nang ho tro lien he";
                case "optionsTab": return "options settings language theme tuy chon ngon ngu giao dien";
                case "cleanupFilesHostTab": return "cleanup files utilities tools secure erase recovery recycle bin pdf compressor copy queue iso hex usb don dep tep tien ich cong cu xoa an toan khoi phuc thung rac 工具 清理 文件";
                case "appsHostTab": return "software phan mem 软件 apps winget installed startup software license portable official links microsoft 365 office outlook teams ung dung ban quyen danh muc link 应用";
                case "securityHostTab": return "security general advanced execution control cis browser account yara playbooks hardening bao mat chung nang cao kiem soat thuc thi trinh duyet tai khoan huong dan 安全 通用 高级";
                default: return string.Empty;
            }
        }

        void ShowCommandPalette()
        {
            List<CommandPaletteEntry> entries = new List<CommandPaletteEntry>();
            foreach (TabPage page in tabCollection.TabPages)
            {
                if (page.Name == "advancedTab" && !Program.UNSAFE_MODE) continue;
                TabPage target = page;
                entries.Add(new CommandPaletteEntry {
                    Title = page.Text,
                    Detail = string.Empty,
                    Keywords = PaletteKeywords(page.Name),
                    Go = () => { tabCollection.SelectedTab = target; }
                });
            }
            // Deep links to existing workspaces only (no orphan tabs):
            // restore point, installed-software export, driver backup.
            if (restoreUndoTab != null && tabCollection.TabPages.Contains(restoreUndoTab))
                entries.Add(new CommandPaletteEntry {
                    Title = I18n.T("Create Restore Point"),
                    Detail = I18n.T("History & Recovery"),
                    Keywords = "restore point create system protection diem khoi phuc tao diem bao ve he thong",
                    Go = () =>
                    {
                        if (ShowRestoreUndoSubTab() && _restoreUndoPanel != null)
                            _restoreUndoPanel.ShowRestorePointTab();
                    }
                });
            if (modernAppsTab != null)
                entries.Add(new CommandPaletteEntry {
                    Title = I18n.T("Export Installed Software List"),
                    Detail = NavL3("Software / Installed & Startup", "Phần mềm / Đã cài & Khởi động", "软件 / 已安装与启动"),
                    Keywords = "installed software export csv html xml excel group note xuat danh sach phan mem nhom ghi chu",
                    Go = () =>
                    {
                        if (_installedAppsSubTab != null)
                            SelectWorkspacePage(_installedAppsSubTab);
                        else SelectWorkspacePage(modernAppsTab);
                    }
                });
            if (deviceDriverTab != null && tabCollection.TabPages.Contains(deviceDriverTab))
                entries.Add(new CommandPaletteEntry {
                    Title = I18n.T("Driver Backup & Restore"),
                    Detail = NavL3("Devices & Driver", "Thiết bị & Driver", "设备与驱动"),
                    Keywords = "driver backup restore export pnputil inf sao luu khoi phuc driver",
                    Go = () =>
                    {
                        tabCollection.SelectedTab = deviceDriverTab;
                        if (_deviceDriverPanel != null)
                            _deviceDriverPanel.ShowDriversTab();
                    }
                });
            AddSuppPaletteEntries(entries);
            AddSuppCPaletteEntries(entries);
            AddPhaseBPaletteEntries(entries);
            if (softwareLicenseTab != null)
                entries.Add(new CommandPaletteEntry {
                    Title = I18n.T("Windows activation"),
                    Detail = NavL3("Software / License", "Phần mềm / Giấy phép", "软件 / 许可证"),
                    Keywords = "windows activation license channel edition kms mak oem retail kich hoat ban quyen",
                    Go = () => SelectWorkspacePage(softwareLicenseTab)
                });
            AddUtilityPaletteEntry(entries, "pdf", "PDF Tools",
                "pdf basic merge split extract delete rotate reorder metadata gop tach trich xoa xoay sap xep lai");
            AddUtilityPaletteEntry(entries, "compression", "File Compressor",
                "file compressor compress image pdf office zip tar gzip estimate nen file anh giam dung luong uoc luong");
            AddUtilityPaletteEntry(entries, "copy-queue", "Copy Queue",
                "copy queue schedule sync hang cho sao chep lich dong bo");
            AddUtilityPaletteEntry(entries, "usb-history", "USB Device History",
                "usb history device lich su usb thiet bi");
            AddUtilityPaletteEntry(entries, "screenshot", "Screenshot / Capture",
                "screenshot capture annotate chup man hinh");
            AddUtilityPaletteEntry(entries, "hash", "Hash & Duplicates",
                "hash sha256 md5 checksum duplicate trung lap kiem tra tep");
            AddUtilityPaletteEntry(entries, "iso", "ISO Mount & Burn",
                "iso mount eject burn disc image gan thao ghi dia");
            AddUtilityPaletteEntry(entries, "hex", "Hex Viewer (read-only)",
                "hex viewer bytes offset magic xem hex chi doc");
            entries.Add(new CommandPaletteEntry {
                Title = AboutContent.Pick("Useful Commands", "Lệnh hữu ích", "实用命令"),
                Detail = AboutContent.Pick("Diagnostics", "Chẩn đoán", "诊断"),
                Keywords = "useful commands troubleshoot cmd powershell admin lenh huu ich lenh xu ly su co mang driver o cung may in",
                Go = () => { SelectWorkspacePage(diagnosticsTab); if (_diagnosticsPanel != null) _diagnosticsPanel.SelectTroubleshootTab(false, null); }
            });
            entries.Add(new CommandPaletteEntry {
                Title = AboutContent.Pick("Error Catalog", "Thông báo lỗi & Khắc phục", "错误目录"),
                Detail = AboutContent.Pick("Diagnostics", "Chẩn đoán", "诊断"),
                Keywords = "error catalog code bsod thong bao loi khac phuc ma loi code 43 0x80070005",
                Go = () => { SelectWorkspacePage(diagnosticsTab); if (_diagnosticsPanel != null) _diagnosticsPanel.SelectTroubleshootTab(true, null); }
            });
            AddDeepPaletteEntries(entries);
            entries.Add(new CommandPaletteEntry {
                Title = I18n.T("Keyboard shortcuts"),
                Detail = "Ctrl + /",
                Keywords = "keyboard shortcuts help hotkeys phim tat ban phim tro giup",
                Go = () => ShowShortcutsHelp()
            });
            using (CommandPaletteForm palette = new CommandPaletteForm(entries))
            {
                int maxWidth = ClientSize.Width - Draw.SI(40);
                if (maxWidth > Draw.SI(320) && palette.Width > maxWidth)
                    palette.Width = maxWidth;
                palette.ShowDialog(this);
            }
        }

        void ShowShortcutsHelp()
        {
            using (ShortcutsHelpForm help = new ShortcutsHelpForm())
            {
                int maxWidth = ClientSize.Width - Draw.SI(40);
                if (maxWidth > Draw.SI(360) && help.Width > maxWidth)
                    help.Width = maxWidth;
                help.ShowDialog(this);
            }
        }

        void AddUtilityPaletteEntry(List<CommandPaletteEntry> entries, string key,
            string title, string keywords)
        {
            if (_utilitiesPanel == null) return;
            TabPage page = _utilitiesPanel.PageFor(key);
            if (page == null) return;
            entries.Add(new CommandPaletteEntry {
                Title = I18n.T(title),
                Detail = NavL3("Utilities & Files",
                    "Tiện ích & Tệp", "实用工具与文件"),
                Keywords = keywords + " utilities tien ich cong cu 工具",
                Go = () => SelectWorkspacePage(page)
            });
        }

        // Deep Ctrl+K entries (audit 2026-12-20): every entry routes
        // through SelectWorkspacePage so nested sub-tabs land on
        // host + sub-tab, never a dead top-level assignment.
        void AddDeepPaletteEntries(List<CommandPaletteEntry> entries)
        {
            Action<string, string, string, string, string, Action> add =
                (en, vi, zh, detail, keywords, go) =>
                entries.Add(new CommandPaletteEntry {
                    Title = AboutContent.Pick(en, vi, zh),
                    Detail = detail, Keywords = keywords, Go = go });
            string cleanup = NavL3("Utilities & Files", "Tiện ích & Tệp", "实用工具与文件");
            string diag = NavL3("Hardware / Diagnostics", "Phần cứng / Chẩn đoán", "硬件 / 诊断");
            if (cleanerTab != null)
                add("Cleanup", "Dọn dẹp", "清理", cleanup,
                    "cleanup cleaner temp don dep rac",
                    () => SelectWorkspacePage(cleanerTab));
            if (fileHandlesTab != null)
                add("File Unlock", "Mở khóa file", "解锁文件", cleanup,
                    "file unlock locked handle process mo khoa file tep bi khoa",
                    () => SelectWorkspacePage(fileHandlesTab));
            if (appsTab != null)
                add("Winget", "Winget", "Winget",
                    NavL3("Software", "Phần mềm", "软件"),
                    "winget install upgrade package cai dat nang cap ung dung",
                    () => { SelectWorkspacePage(appsTab); SetAppsWingetMode(true); });
            if (browserAccountTab != null && _browserAccountPanel != null)
            {
                add("Certificates", "Chứng chỉ", "证书",
                    NavL3("Browser & Account Security", "Bảo mật trình duyệt & tài khoản", "浏览器与账户安全"),
                    "certificate expiry ssl tls chung chi het han",
                    () => { SelectWorkspacePage(browserAccountTab);
                            _browserAccountPanel.SelectSecuritySubTab(true); });
                add("Browser Quick Inspection", "Kiểm tra nhanh trình duyệt", "浏览器快速检查",
                    NavL3("Security / Browser", "Bảo mật / Trình duyệt", "安全 / 浏览器"),
                    "browser quick inspection history domains downloads cookies startup search hijack bookmark url kiem tra nhanh trinh duyet lich su tai xuong chiem trang khoi dong",
                    () => { SelectWorkspacePage(browserAccountTab);
                            _browserAccountPanel.SelectQuickInspectionTab(); });
                add("BitLocker", "BitLocker", "BitLocker",
                    NavL3("Browser & Account Security", "Bảo mật trình duyệt & tài khoản", "浏览器与账户安全"),
                    "bitlocker encryption recovery key ma hoa o dia",
                    () => { SelectWorkspacePage(browserAccountTab);
                            _browserAccountPanel.SelectSecuritySubTab(false); });
            }
            if (diagnosticsTab != null && _diagnosticsPanel != null)
            {
                add("BSOD / Blue Screen", "BSOD / Màn hình xanh", "蓝屏 BSOD", diag,
                    "bsod blue screen crash stop code man hinh xanh treo may",
                    () => { SelectWorkspacePage(diagnosticsTab);
                            _diagnosticsPanel.SelectTroubleshootTab(true, "BSOD"); });
                add("Printer Troubleshooting", "Xử lý sự cố máy in", "打印机故障排查", diag,
                    "printer spooler print queue may in hang doi in",
                    () => { SelectWorkspacePage(diagnosticsTab);
                            _diagnosticsPanel.SelectTroubleshootTab(false, "printer"); });
                add("Windows Update Troubleshooting", "Xử lý sự cố Windows Update", "Windows 更新故障排查", diag,
                    "windows update wuauserv cap nhat loi update",
                    () => { SelectWorkspacePage(diagnosticsTab);
                            _diagnosticsPanel.SelectTroubleshootTab(false, "update"); });
                add("Hardware Test", "Kiểm phần cứng", "硬件测试", diag,
                    "hardware test keyboard mouse camera microphone kiem phan cung ban phim chuot",
                    () => { SelectWorkspacePage(diagnosticsTab);
                            _diagnosticsPanel.SelectDiagnosticsSubTab(7); });
                add("Battery Test", "Kiểm tra pin", "电池测试", diag,
                    "battery health charge pin suc khoe pin",
                    () => { SelectWorkspacePage(diagnosticsTab);
                            _diagnosticsPanel.SelectDiagnosticsSubTab(4); });
                add("Speaker Test (Left / Right)", "Test loa (trái / phải)", "扬声器测试（左/右）", diag,
                    "speaker audio sound left right loa am thanh trai phai",
                    () => { SelectWorkspacePage(diagnosticsTab);
                            _diagnosticsPanel.SelectDiagnosticsSubTab(6); });
            }
            if (_diskHealthSubTab != null)
                add("Disk Health", "Sức khỏe ổ cứng", "磁盘健康",
                    NavL3("Hardware & Diagnostics", "Phần cứng & Chẩn đoán", "硬件与诊断"),
                    "disk health smart ssd hdd wear suc khoe o cung",
                    () => SelectWorkspacePage(_diskHealthSubTab));
            add("Quick Report", "Báo cáo nhanh", "快速报告",
                NavL3("Reports", "Báo cáo", "报告"),
                "quick report export bao cao nhanh xuat",
                () => ShowReportsDispatchSubTab());
            add("CMDB Export (CSV/JSON)", "Xuất CMDB (CSV/JSON)", "CMDB 导出 (CSV/JSON)",
                NavL3("Reports", "Báo cáo", "报告"),
                "cmdb export csv json asset inventory xuat kiem ke tai san",
                () => ShowReportsDispatchSubTab());
            add("Diagnostic Bundle / Snapshots", "Gói chẩn đoán / Ảnh chụp", "诊断包 / 快照",
                NavL3("Reports", "Báo cáo", "报告"),
                "diagnostic bundle snapshot support package goi chan doan anh chup",
                () => { ShowAlertsAuditSubTab();
                        if (_alertsAuditPanel != null)
                            _alertsAuditPanel.SelectDiagnosticsSnapshots(); });
            string security = NavL3("Security", "Bảo mật", "安全");
            if (universalTab != null)
                add("General Tweaks", "Tinh chỉnh chung", "通用调整", security,
                    "general tweaks privacy performance tinh chinh chung cai dat",
                    () => SelectWorkspacePage(universalTab));
            if (advancedTab != null && Program.UNSAFE_MODE)
                add("Advanced Tweaks", "Tinh chỉnh nâng cao", "高级调整", security,
                    "advanced server policy nang cao may chu",
                    () => SelectWorkspacePage(advancedTab));
            if (executionControlTab != null)
                add("Execution Control", "Kiểm soát thực thi", "执行控制", security,
                    "execution control block script lolbin app install kiem soat thuc thi",
                    () => SelectWorkspacePage(executionControlTab));
            if (cisBenchmarkTab != null)
                add("CIS Benchmark", "CIS Benchmark", "CIS 基准", security,
                    "cis benchmark hardening score chuan bao mat",
                    () => SelectWorkspacePage(cisBenchmarkTab));
            if (yaraScannerTab != null)
                add("URL / File Check (offline)", "Kiểm tra URL / Tệp (offline)", "URL / 文件检查（离线）", security,
                    "url file check offline virus defender yara hash signature blocklist virustotal kiem tra url tep virus chu ky danh sach chan",
                    () => { SelectWorkspacePage(yaraScannerTab);
                            if (_yaraScannerPanel != null)
                                _yaraScannerPanel.SelectUrlFileCheckTab(); });
                add("YARA Scanner", "Quét YARA", "YARA 扫描", security,
                    "yara malware virus scan quet virus ma doc",
                    () => SelectWorkspacePage(yaraScannerTab));
            if (playbooksTab != null)
                add("Playbooks", "Hướng dẫn xử lý", "操作手册", security,
                    "playbooks guide incident huong dan xu ly su co",
                    () => SelectWorkspacePage(playbooksTab));
            if (registryFixerTab != null)
                add("Registry Fixer", "Sửa Registry", "注册表修复", cleanup,
                    "registry fix repair sua registry",
                    () => SelectWorkspacePage(registryFixerTab));
            if (integratorTab != null)
                add("Integrator", "Tích hợp Explorer", "资源管理器集成", cleanup,
                    "integrator context menu take ownership menu chuot phai",
                    () => SelectWorkspacePage(integratorTab));
            if (diskActivityTab != null)
                add("Folder Activity", "Hoạt động thư mục", "文件夹活动",
                    NavL3("Hardware & Diagnostics", "Phần cứng & Chẩn đoán", "硬件与诊断"),
                    "folder disk activity usage thu muc o dia dung luong",
                    () => SelectWorkspacePage(diskActivityTab));
            if (cloudTab != null)
                add("Cloud Readiness", "Sẵn sàng đám mây", "云就绪",
                    NavL3("Reports", "Báo cáo", "报告"),
                    "cloud readiness dam may",
                    () => SelectWorkspacePage(cloudTab));
            add("IT Quick Tools & Support Bundle", "Tiện ích Nhanh IT & Gói Hỗ trợ", "IT 快速工具与支持包",
                NavL3("Reports", "Báo cáo", "报告"),
                "quick tools support bundle golden profile baseline drift workbench goi ho tro tien ich nhanh",
                () => OpenHelpdeskQuickTools());
            if (optionsTab != null)
                add("Export / Import Settings", "Xuất / nhập cài đặt", "导出 / 导入设置",
                    NavL3("Options", "Tùy chọn", "选项"),
                    "export import settings backup config xuat nhap cai dat sao luu cau hinh",
                    () => SelectWorkspacePage(optionsTab));
        }

        void OpenHelpdeskQuickTools()
        {
            using (HelpdeskQuickToolsForm dlg = new HelpdeskQuickToolsForm())
            {
                dlg.ShowDialog(this);
            }
        }

        // Main About page: in-app README (all feature groups,
        // admin intro, support links), sidebar item LAST, below
        // Options (approved sample). Static text only;
        // building it cannot block startup.
        void InitProjectAboutTab()
        {
            if (_projectAboutTab != null) return;
            _projectAboutTab = new TabPage(
                AboutContent.Pick("About", "Giới thiệu", "关于"))
            {
                Name = "projectAboutTab",
                AutoScroll = false
            };
            _projectAboutTab.Controls.Add(new ProjectAboutPanel());
            tabCollection.TabPages.Add(_projectAboutTab);
        }

        private void SetupNavigation()
        {
            // Sidebar menu must always be present and expanded at
            // launch (owner: restore the menu as before). This does
            // not change sidebar/tab order in any way.
            sidebarNav.Visible = true;
            sidebarNav.ShowGroupHeaders = false;
            sidebarNav.Collapsed = false;
            sidebarNav.Width = Draw.SI(225); // approved sample sidebar
            sidebarNav.SetGlyph(overviewTab, SidebarNav.Glyph.Home);
            sidebarNav.SetGlyph(universalTab, SidebarNav.Glyph.Windows);
            sidebarNav.SetGlyph(advancedTab, SidebarNav.Glyph.Sliders);
            sidebarNav.SetGlyph(modernAppsTab, SidebarNav.Glyph.Apps);
            sidebarNav.SetGlyph(appsTab, SidebarNav.Glyph.Download);
            sidebarNav.SetGlyph(cleanerTab, SidebarNav.Glyph.Broom);
            sidebarNav.SetGlyph(fileHandlesTab, SidebarNav.Glyph.Lock);
            sidebarNav.SetGlyph(diskActivityTab, SidebarNav.Glyph.Activity);
            // Network host (pingerTab) also contains the Monitor
            // and Hosts subtabs; no separate sidebar glyphs.
            sidebarNav.SetGlyph(pingerTab, SidebarNav.Glyph.Network);
            sidebarNav.SetGlyph(registryFixerTab, SidebarNav.Glyph.Database);
            sidebarNav.SetGlyph(indiciumTab, SidebarNav.Glyph.Chip);
            sidebarNav.SetGlyph(integratorTab, SidebarNav.Glyph.Puzzle);
            sidebarNav.SetGlyph(_projectAboutTab, SidebarNav.Glyph.Book);
            sidebarNav.SetGlyph(optionsTab, SidebarNav.Glyph.Options);
            sidebarNav.SetGlyph(executionControlTab, SidebarNav.Glyph.Eye);
            sidebarNav.SetGlyph(cisBenchmarkTab, SidebarNav.Glyph.Checklist);
            // History & Recovery host (restoreUndoTab) also
            // contains the System & Scan History subtab; no
            // separate sidebar glyph.
            sidebarNav.SetGlyph(restoreUndoTab, SidebarNav.Glyph.History);
            sidebarNav.SetGlyph(browserAccountTab, SidebarNav.Glyph.Globe);
            sidebarNav.SetGlyph(secureEraseTab, SidebarNav.Glyph.Eraser);
            sidebarNav.SetGlyph(deviceDriverTab, SidebarNav.Glyph.Devices);
            sidebarNav.SetGlyph(yaraScannerTab, SidebarNav.Glyph.Bug);
            // Hardware host (indiciumTab, Chip above) also contains
            // the Diagnostics subtab; no separate sidebar glyph.
            // Reports, Alerts & Audit host (applicationConfigTab)
            // also contains the Alerts & Audit subtab; no separate
            // sidebar glyph.
            sidebarNav.SetGlyph(applicationConfigTab, SidebarNav.Glyph.Send);
            sidebarNav.SetGlyph(softwareLicenseTab, SidebarNav.Glyph.Key);
            sidebarNav.SetGlyph(playbooksTab, SidebarNav.Glyph.Book);
            sidebarNav.SetGlyph(cloudTab, SidebarNav.Glyph.Cloud);
            sidebarNav.SetGlyph(utilitiesTab, SidebarNav.Glyph.Toolbox);
            sidebarNav.SetGlyph(portableAppsTab, SidebarNav.Glyph.Download);
            // Grouped hosts (constituent glyphs above stay harmless
            // fallbacks if grouping ever fails).
            sidebarNav.SetGlyph(_cleanupFilesHostTab, SidebarNav.Glyph.Broom);
            sidebarNav.SetGlyph(_appsHostTab, SidebarNav.Glyph.Apps);
            sidebarNav.SetGlyph(_securityHostTab, SidebarNav.Glyph.Eye);

            // Feature-family accents (Palette.ModuleColor) + logical navigation order:
            // Overview -> Hardening -> Security -> Monitoring -> Maintenance -> Reporting -> Utilities (Options last).
            ReorderTabsForNavigation();
            foreach (TabPage page in tabCollection.TabPages)
                sidebarNav.SetModule(page, ModuleForTab(page.Name));

            foreach (TabPage page in tabCollection.TabPages)
            {
                page.TextChanged += (s, e) => UpdatePageTitle();
            }
            tabCollection.SelectedIndexChanged += (s, e) => { UpdatePageTitle(); TabPage opened = tabCollection.SelectedTab; if (opened != null) AppLog.Info("panel", "open " + opened.Name); if (opened == overviewTab && _overviewPanel != null) _overviewPanel.EnsureReady(); if (opened == optionsTab) EnsureOptionsReady(); };

            ThemeManager.SetRole(lblPageTitle, TextRole.Title);
            Typography.Pin(lblPageTitle, Typography.TitlePt, Typography.Weight.Display);
            // Compact measured title bar: height follows the actual
            // font/DPI so VN diacritics never clip, no fixed banner.
            lblPageTitle.Height = lblPageTitle.Font.Height + Draw.SI(16);
            lblPageTitle.ForeColor = ThemeManager.Current.TextPrimary;
            lblPageTitle.AutoEllipsis = true;
            _titleIconInset = lblPageTitle.Padding.Left;
            Padding titlePadding = lblPageTitle.Padding;
            titlePadding.Left = _titleIconInset + TitleBadgeSize + Draw.SI(14);
            lblPageTitle.Padding = titlePadding;
            lblPageTitle.Paint += LblPageTitle_Paint;

            InitGeneralQuickFilter();
            UpdatePageTitle();
        }

        private int _titleIconInset;
        private static int TitleBadgeSize { get { return Draw.SI(34); } }
        private static int TitleIconSize { get { return Draw.SI(18); } }
        private TextBox _generalFilterBox;
        private bool _generalFilterPlaceholder;
        private readonly HashSet<Control> _generalFilterHidden = new HashSet<Control>();

        private string GeneralFilterHint
        {
            get { return IsVietnameseUi() ? "Lọc tùy chọn..." : "Filter settings..."; }
        }

        private void InitGeneralQuickFilter()
        {
            if (_generalFilterBox != null) return;
            _generalFilterBox = new TextBox
            {
                BorderStyle = BorderStyle.FixedSingle,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Width = Draw.SI(220),
                Anchor = AnchorStyles.Right,
                Visible = false
            };
            SetGeneralFilterPlaceholder(true);
            _generalFilterBox.GotFocus += (s, e) =>
            {
                if (_generalFilterPlaceholder) SetGeneralFilterPlaceholder(false);
            };
            _generalFilterBox.LostFocus += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_generalFilterBox.Text)) SetGeneralFilterPlaceholder(true);
            };
            _generalFilterBox.TextChanged += (s, e) =>
            {
                if (_generalFilterPlaceholder) return;
                ApplyGeneralQuickFilter(_generalFilterBox.Text);
            };
            lblPageTitle.Controls.Add(_generalFilterBox);
            lblPageTitle.Resize += (s, e) => PositionGeneralQuickFilter();
            ThemeManager.ThemeChanged += (s, e) => RefreshGeneralFilterTheme();
            PositionGeneralQuickFilter();
            RefreshGeneralFilterTheme();
        }

        private void PositionGeneralQuickFilter()
        {
            if (_generalFilterBox == null) return;
            int w = Math.Min(Draw.SI(230), Math.Max(Draw.SI(120), lblPageTitle.Width / 3));
            _generalFilterBox.Width = w;
            _generalFilterBox.Location = new Point(
                Math.Max(Draw.SI(12), lblPageTitle.Width - w - Draw.SI(20)),
                (lblPageTitle.Height - _generalFilterBox.Height) / 2);
        }

        private void SetGeneralFilterPlaceholder(bool active)
        {
            if (_generalFilterBox == null) return;
            _generalFilterPlaceholder = active;
            if (active)
            {
                _generalFilterBox.Text = GeneralFilterHint;
                _generalFilterBox.ForeColor = ThemeManager.Current.TextDisabled;
            }
            else
            {
                _generalFilterBox.Text = string.Empty;
                _generalFilterBox.ForeColor = ThemeManager.Current.TextPrimary;
            }
        }

        private void RefreshGeneralFilterTheme()
        {
            if (_generalFilterBox == null || _generalFilterBox.IsDisposed) return;
            Palette p = ThemeManager.Current;
            _generalFilterBox.BackColor = p.InputFill;
            _generalFilterBox.ForeColor = _generalFilterPlaceholder ? p.TextDisabled : p.TextPrimary;
            if (_generalFilterPlaceholder) _generalFilterBox.Text = GeneralFilterHint;
            if (lblPageTitle != null && !lblPageTitle.IsDisposed)
                lblPageTitle.ForeColor = p.TextPrimary;
        }

        private void ApplyGeneralQuickFilter(string query)
        {
            if (universalTab == null || universalTab.IsDisposed) return;
            string q = (query ?? string.Empty).Trim();

            universalTab.SuspendLayout();
            try
            {
                foreach (Control c in _generalFilterHidden)
                {
                    if (c != null && !c.IsDisposed) c.Visible = true;
                }
                _generalFilterHidden.Clear();

                List<ToggleCatalogSection> catalogs = new List<ToggleCatalogSection>();
                List<StackPanel> stacks = new List<StackPanel>();
                CollectGeneralFilterTargets(universalTab, catalogs, stacks);

                foreach (ToggleCatalogSection catalog in catalogs)
                    catalog.ApplyVisualFilter(q);

                if (q.Length > 0)
                {
                    foreach (StackPanel stack in stacks)
                    {
                        bool hadToggleCards = false;
                        bool anyCardVisible = false;
                        foreach (Control child in stack.Controls)
                        {
                            ToggleCard card = child as ToggleCard;
                            if (card == null) continue;
                            if (!LayoutUtil.IsShown(card)) continue;
                            hadToggleCards = true;
                            bool match = (card.LabelText ?? string.Empty).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                            if (match)
                            {
                                anyCardVisible = true;
                            }
                            else
                            {
                                card.Visible = false;
                                _generalFilterHidden.Add(card);
                            }
                        }
                        if (hadToggleCards && !anyCardVisible && LayoutUtil.IsShown(stack))
                        {
                            stack.Visible = false;
                            _generalFilterHidden.Add(stack);
                        }
                    }
                }
            }
            finally
            {
                universalTab.ResumeLayout(true);
            }
        }

        private static void CollectGeneralFilterTargets(Control root, List<ToggleCatalogSection> catalogs, List<StackPanel> stacks)
        {
            foreach (Control child in root.Controls)
            {
                ToggleCatalogSection cat = child as ToggleCatalogSection;
                if (cat != null)
                {
                    catalogs.Add(cat);
                    continue;
                }
                StackPanel sp = child as StackPanel;
                if (sp != null) stacks.Add(sp);
                if (child.HasChildren) CollectGeneralFilterTargets(child, catalogs, stacks);
            }
        }

        private void LblPageTitle_Paint(object sender, PaintEventArgs e)
        {
            TabPage page = tabCollection.SelectedTab;
            if (page == null) return;

            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int badgeSize = TitleBadgeSize;
            int bx = _titleIconInset;
            int by = (lblPageTitle.Height - badgeSize) / 2;
            RectangleF badgeRect = new RectangleF(bx, by, badgeSize - 1, badgeSize - 1);
            Color accentColor = p.IsDark ? p.ToggleOnText : p.ToggleOn;
            Color borderColor = ColorMath.Blend(accentColor, p.Stroke, p.IsDark ? 0.55 : 0.65);

            using (GraphicsPath path = Draw.RoundedRect(badgeRect, Draw.S(8)))
            {
                using (SolidBrush b = new SolidBrush(p.Selection)) g.FillPath(b, path);
                using (Pen pen = new Pen(borderColor, 1f)) g.DrawPath(pen, path);
            }

            int iconSize = TitleIconSize;
            Rectangle iconBounds = new Rectangle(bx + (badgeSize - iconSize) / 2, by + (badgeSize - iconSize) / 2, iconSize, iconSize);
            SidebarNav.PaintGlyph(g, sidebarNav.GetGlyph(page), iconBounds, accentColor);

            using (Pen sep = new Pen(p.Stroke, 1f))
                g.DrawLine(sep, 0, lblPageTitle.Height - 1, lblPageTitle.Width, lblPageTitle.Height - 1);
        }

        private void UpdatePageTitle()
        {
            TabPage selected = tabCollection.SelectedTab;
            lblPageTitle.Text = selected != null ? selected.Text : string.Empty;
            Typography.Pin(lblPageTitle, Typography.TitlePt, Typography.Weight.Display);
            lblPageTitle.ForeColor = ThemeManager.Current.TextPrimary;
            if (_generalFilterBox != null)
            {
                bool showFilter = selected == universalTab ||
                    (selected == _securityHostTab &&
                     InnerTabsOf(_securityHostTab) != null &&
                     InnerTabsOf(_securityHostTab).SelectedTab == universalTab);
                _generalFilterBox.Visible = showFilter;
                if (showFilter)
                {
                    PositionGeneralQuickFilter();
                    RefreshGeneralFilterTheme();
                }
            }
            lblPageTitle.Invalidate();
        }

        private void TagMenuGlyphs()
        {
            trayStartup.Tag = SidebarNav.Glyph.Rocket;
            trayCleaner.Tag = SidebarNav.Glyph.Broom;
            trayPinger.Tag = SidebarNav.Glyph.Pulse;
            trayHosts.Tag = SidebarNav.Glyph.Globe;
            trayAD.Tag = SidebarNav.Glyph.Download;
            trayHW.Tag = SidebarNav.Glyph.Chip;
            trayRegistry.Tag = SidebarNav.Glyph.Wrench;
            trayOptions.Tag = SidebarNav.Glyph.Options;
            trayRestartExplorer.Tag = SidebarNav.Glyph.Refresh;
            trayUnlocker.Tag = SidebarNav.Glyph.Lock;
            trayExit.Tag = SidebarNav.Glyph.Power;
            // trayExecutionControl will be tagged when available in Designer
            toolHWCopy.Tag = SidebarNav.Glyph.Document;
            toolHWGoogle.Tag = SidebarNav.Glyph.Search;
            toolHWDuck.Tag = SidebarNav.Glyph.Search;

            toolStripSeparator1.BackColor = Color.Empty;
            toolStripSeparator2.BackColor = Color.Empty;
        }

        private void ApplySystemColors()
        {
            if (_colorOverrider == null) return;
            _colorOverrider.SetColor(KnownColor.Highlight, ThemeManager.Current.Selection.ToArgb());
            _colorOverrider.SetColor(KnownColor.HighlightText, ThemeManager.Current.TextPrimary.ToArgb());
        }

        private void RefreshTheme()
        {
            OptionsHelper.ApplyTheme(this);
            LogoArt.Apply(pictureBox1);
            ThemeManager.ApplyMenu(launcherMenu);
            ThemeManager.ApplyMenu(indiciumMenu);
            RefreshMenuBarLanguage();
            ApplySystemColors();
            // The bubble bakes its colors into a layered bitmap; reopen it fresh instead of re-theming it.
            TipBubble.CloseAll();

            Form[] openForms;
            try { openForms = Application.OpenForms.Cast<Form>().ToArray(); }
            catch (InvalidOperationException) { openForms = new Form[0]; }

            foreach (Form form in openForms)
            {
                if (form == this || form.IsDisposed || form is TipBubble || form.InvokeRequired) continue;
                OptionsHelper.ApplyTheme(form);
            }
        }

        private void GetDesktopItems()
        {
            _desktopItems = IntegratorHelper.GetDesktopItems();
            listDesktopItems.BeginUpdate();
            listDesktopItems.Items.Clear();

            for (int i = 0; i < _desktopItems.Count; i++)
            {
                if (!string.IsNullOrEmpty(_desktopItems[i]))
                {
                    listDesktopItems.Items.Add(_desktopItems[i]);
                }
            }
            listDesktopItems.EndUpdate();

            if (listDesktopItems.Items.Count > 0) listDesktopItems.SelectedIndex = 0;
            UpdateIntegratorCounts();
        }

        private void GetHostsEntries()
        {
            ((Control)this.hostsEditorTab).Enabled = false;

            _hostsEntries = HostsHelper.GetHostsEntries();
            ApplyHostsFilter();

            chkReadOnly.Checked = HostsHelper.GetReadOnly();

            addHostB.Enabled = !chkReadOnly.Checked;
            removeAllHostsB.Enabled = !chkReadOnly.Checked;
            removeHostB.Enabled = !chkReadOnly.Checked;
            refreshHostsB.Enabled = !chkReadOnly.Checked;
            linkRestoreDefault.Enabled = !chkReadOnly.Checked;
            chkBlock.Enabled = !chkReadOnly.Checked;
            txtDomain.Enabled = !chkReadOnly.Checked;
            txtIP.Enabled = !chkReadOnly.Checked;

            ((Control)this.hostsEditorTab).Enabled = true;

            if (listHostEntries.Items.Count > 0) listHostEntries.SelectedIndex = 0;
        }

        private void GetStartupItems()
        {
            _startupItemsLoad++;
            _startUpItems = StartupHelper.GetStartupItems();
            panelStartup.EmptyText = "No startup items found";
            PopulateStartupCards();
        }

        private async void LoadStartupItemsAsync()
        {
            int load = ++_startupItemsLoad;
            try
            {
                List<StartupItem> items = await Task.Run(() => StartupHelper.GetStartupItems());
                if (load != _startupItemsLoad || IsDisposed || Disposing) return;

                _startUpItems = items;
                panelStartup.EmptyText = "No startup items found";
                PopulateStartupCards();
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.LoadStartupItemsAsync", ex.Message, ex.StackTrace);
                if (load != _startupItemsLoad || IsDisposed || Disposing) return;

                panelStartup.EmptyText = "Unable to load startup items";
                panelStartup.Invalidate();
            }
        }

        #region Startup tab UI

        static class StartupNative {
            internal const int EM_SETCUEBANNER = 0x1501;

            [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        }

        readonly List<StartupCard> _startupCards = new List<StartupCard>();
        readonly HashSet<string> _startupMissing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ToolTip _startupTips;
        string[] _startupSortNames = { "Name", "Location", "Type" };
        bool _startupSortDescending;
        bool _startupSyncingSelectAll;
        bool _startupBackupOpen;
        int _startupIconLoad;

        private void InitStartupUi()
        {
            _startupTips = new ToolTip { InitialDelay = 400, ReshowDelay = 100, AutoPopDelay = 10000 };

            cmbStartupFilter.Items.AddRange(new object[]
            {
                "All sources",
                "Current user (HKCU)",
                "Local machine (HKLM)",
                "Local machine 32-bit",
                "Startup folder (user)",
                "Startup folder (all users)"
            });
            cmbStartupFilter.SelectedIndex = 0;

            cmbStartupStatus.Items.AddRange(new object[] { "Any status", "Enabled", "Disabled" });
            cmbStartupStatus.SelectedIndex = 0;

            // Windows 7 has no per-item enable/disable state (StartupApproved), so the controls are hidden there
            bool toggles = StartupApproval.IsSupported;
            cmbStartupStatus.Visible = toggles;
            enableStartupB.Visible = toggles;
            disableStartupB.Visible = toggles;

            cmbStartupSort.Items.AddRange(_startupSortNames);
            cmbStartupSort.SelectedIndex = 0;
            UpdateStartupSortGlyph();

            txtStartupSearch.HandleCreated += (s, e) => SetStartupSearchCue();
            if (txtStartupSearch.IsHandleCreated) SetStartupSearchCue();

            panelStartup.EmptyText = "No startup items found";
            UpdateStartupFooter();
        }

        private void SetStartupSearchCue()
        {
            StartupNative.SendMessage(txtStartupSearch.Handle, StartupNative.EM_SETCUEBANNER, (IntPtr)1, "Search startup items");
        }

        private void ApplyStartupSortNames()
        {
            if (cmbStartupSort.Items.Count != _startupSortNames.Length) return;

            int selected = cmbStartupSort.SelectedIndex;
            for (int i = 0; i < _startupSortNames.Length; i++)
            {
                cmbStartupSort.Items[i] = _startupSortNames[i];
            }
            cmbStartupSort.SelectedIndex = selected;
        }

        private void UpdateStartupSortGlyph()
        {
            sortDirStartupB.Text = _startupSortDescending ? "\u2193" : "\u2191";
            _startupTips.SetToolTip(sortDirStartupB, _startupSortDescending ? "Descending" : "Ascending");
        }

        private void PopulateStartupCards()
        {
            panelStartup.SuspendLayout();
            try
            {
                foreach (StartupCard old in _startupCards)
                {
                    old.CheckedChanged -= StartupCard_CheckedChanged;
                    old.ActionInvoked -= StartupCard_ActionInvoked;
                    _startupTips.SetToolTip(old, null);
                    old.Dispose();
                }
                _startupCards.Clear();
                panelStartup.Controls.Clear();

                StartupCard[] cards = new StartupCard[_startUpItems.Count];
                for (int i = 0; i < _startUpItems.Count; i++)
                {
                    StartupCard card = new StartupCard(_startUpItems[i]) { Tips = _startupTips };
                    card.CheckedChanged += StartupCard_CheckedChanged;
                    card.ActionInvoked += StartupCard_ActionInvoked;
                    cards[i] = card;
                }
                _startupCards.AddRange(cards);
                panelStartup.Controls.AddRange(cards);

                if (ThemeManager.Current != null)
                {
                    foreach (StartupCard card in cards) card.ApplyTheme(ThemeManager.Current);
                }
            }
            finally
            {
                panelStartup.ResumeLayout(false);
            }

            panelStartup.AutoScrollPosition = Point.Empty;
            ApplyStartupView();
            LoadStartupIcons();
        }

        private sealed class StartupIconBatch
        {
            internal readonly Dictionary<StartupCard, string> Paths = new Dictionary<StartupCard, string>();
            internal readonly List<StartupIcons.Result> Results = new List<StartupIcons.Result>();
        }

        private void LoadStartupIcons()
        {
            int load = ++_startupIconLoad;
            if (_startupCards.Count == 0) return;

            if (SynchronizationContext.Current == null)
            {
                if (!IsHandleCreated)
                {
                    EventHandler onHandle = null;
                    onHandle = (s, e) => { HandleCreated -= onHandle; if (load == _startupIconLoad) LoadStartupIcons(); };
                    HandleCreated += onHandle;
                    return;
                }
                BeginInvoke(new Action(() => { if (load == _startupIconLoad) LoadStartupIcons(); }));
                return;
            }

            StartupCard[] cards = _startupCards.ToArray();
            Task.Run(() =>
            {
                StartupIconBatch batch = new StartupIconBatch();
                HashSet<string> requested = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, string> resolvedPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                // Resolving command lines can involve PATH probing and file-system access; keep it off the UI thread.
                foreach (StartupCard card in cards)
                {
                    string source = card.Item.FileLocation;
                    FolderStartupItem folder = card.Item as FolderStartupItem;
                    if (string.IsNullOrWhiteSpace(source) && folder != null) source = folder.Shortcut;

                    string path = null;
                    if (!string.IsNullOrWhiteSpace(source) && !resolvedPaths.TryGetValue(source, out path))
                    {
                        path = StartupIcons.ResolvePath(card.Item);
                        resolvedPaths.Add(source, path);
                    }

                    batch.Paths.Add(card, path);
                    if (path == null || !requested.Add(path)) continue;

                    Image cached;
                    if (!StartupIcons.TryGetCached(path, out cached))
                    {
                        StartupIcons.Result result = StartupIcons.Load(path);
                        StartupIcons.Store(result.Path, result.Icon);
                        result.Icon = null; // ownership was transferred to the shared cache
                        batch.Results.Add(result);
                    }
                }

                return batch;
            }).ContinueWith(t =>
            {
                if (t.Status != TaskStatus.RanToCompletion)
                {
                    if (t.Exception != null) Logger.LogError("MainForm.LoadStartupIcons", t.Exception.GetBaseException().Message, t.Exception.GetBaseException().StackTrace);
                    return;
                }

                StartupIconBatch batch = t.Result;
                if (IsDisposed || Disposing) return;

                foreach (StartupIcons.Result result in batch.Results)
                {
                    if (result.Missing) _startupMissing.Add(result.Path);
                    else _startupMissing.Remove(result.Path);
                }

                if (load != _startupIconLoad) return;
                foreach (KeyValuePair<StartupCard, string> entry in batch.Paths)
                {
                    if (entry.Value == null || entry.Key.IsDisposed) continue;

                    Image icon = null;
                    try { icon = StartupIcons.LoadCopy(entry.Value); }
                    catch (Exception ex) { Logger.LogError("MainForm.LoadStartupIcons", ex.Message, ex.StackTrace); }
                    entry.Key.SetIcon(icon, _startupMissing.Contains(entry.Value));
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private bool StartupMatchesFilter(StartupItem item)
        {
            if (StartupApproval.IsSupported)
            {
                bool enabled = !item.CanToggle || item.Enabled;
                if (cmbStartupStatus.SelectedIndex == 1 && !enabled) return false;
                if (cmbStartupStatus.SelectedIndex == 2 && enabled) return false;
            }

            switch (cmbStartupFilter.SelectedIndex)
            {
                case 1: return item.RegistryLocation == StartupItemLocation.HKCU;
                case 2: return item.RegistryLocation == StartupItemLocation.HKLM;
                case 3: return item.RegistryLocation == StartupItemLocation.HKLMWoW;
                case 4: return item.RegistryLocation == StartupItemLocation.CUStartupFolder;
                case 5: return item.RegistryLocation == StartupItemLocation.LMStartupFolder;
                default: return true;
            }
        }

        private static bool ContainsText(string haystack, string needle)
        {
            return !string.IsNullOrEmpty(haystack) && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ApplyStartupView()
        {
            string query = txtStartupSearch.Text.Trim();
            bool searching = query.Length > 0;
            int sort = cmbStartupSort.SelectedIndex;

            Func<StartupCard, string> key;
            if (sort == 1) key = c => c.Item.FileLocation ?? string.Empty;
            else if (sort == 2) key = c => c.Badge;
            else key = c => c.Item.Name ?? string.Empty;

            IEnumerable<StartupCard> ordered = _startupSortDescending
                ? _startupCards.OrderByDescending(key, StringComparer.CurrentCultureIgnoreCase)
                : _startupCards.OrderBy(key, StringComparer.CurrentCultureIgnoreCase);
            if (sort != 0)
            {
                ordered = ((IOrderedEnumerable<StartupCard>)ordered).ThenBy(c => c.Item.Name ?? string.Empty, StringComparer.CurrentCultureIgnoreCase);
            }
            List<StartupCard> order = ordered.ToList();

            panelStartup.SuspendLayout();
            foreach (StartupCard card in order)
            {
                StartupItem item = card.Item;
                bool visible = StartupMatchesFilter(item)
                    && (!searching || ContainsText(item.Name, query) || ContainsText(item.FileLocation, query) || ContainsText(card.Badge, query)
                        || (!card.IsItemEnabled && ContainsText(StartupCard.DisabledText, query)));
                card.Visible = visible;
            }
            panelStartup.ResumeLayout(false);

            panelStartup.EmptyText = (searching || cmbStartupFilter.SelectedIndex > 0 || cmbStartupStatus.SelectedIndex > 0) && _startupCards.Count > 0
                ? "No items match your search"
                : "No startup items found";
            panelStartup.SetOrder(order.Cast<Control>());
            UpdateStartupFooter();
        }

        private void UpdateStartupFooter()
        {
            int visible = 0, checkedVisible = 0, checkedTotal = 0, disabledVisible = 0, checkedOn = 0, checkedOff = 0;
            foreach (StartupCard card in _startupCards)
            {
                bool shown = LayoutUtil.IsShown(card);
                if (shown)
                {
                    visible++;
                    if (!card.IsItemEnabled) disabledVisible++;
                }
                if (card.Checked)
                {
                    checkedTotal++;
                    if (shown) checkedVisible++;
                    if (card.CanToggle)
                    {
                        if (card.Item.Enabled) checkedOn++;
                        else checkedOff++;
                    }
                }
            }

            string text = checkedTotal > 0
                ? string.Format(checkedTotal > checkedVisible ? "{0} selected ({1} hidden by filter)" : "{0} selected", checkedTotal, checkedTotal - checkedVisible)
                : string.Format(visible == 1 ? "{0} item" : "{0} items", visible);
            if (checkedTotal == 0 && disabledVisible > 0) text += string.Format("  \u00b7  {0} disabled", disabledVisible);
            lblStartupSelected.Text = text;
            removeStartupItemB.Enabled = checkedTotal > 0;
            clearStartupSelB.Visible = checkedTotal > 0;

            if (StartupApproval.IsSupported)
            {
                bool anyToggleable = checkedOn + checkedOff > 0;
                enableStartupB.Visible = anyToggleable;
                disableStartupB.Visible = anyToggleable;
                enableStartupB.Enabled = checkedOff > 0;
                disableStartupB.Enabled = checkedOn > 0;
            }
            chkStartupSelectAll.Enabled = visible > 0;

            _startupSyncingSelectAll = true;
            chkStartupSelectAll.Checked = visible > 0 && checkedVisible == visible;
            _startupSyncingSelectAll = false;

            LayoutStartupFooter();
        }

        private List<StartupCard> CheckedStartupCards()
        {
            return _startupCards.Where(c => c.Checked).ToList();
        }

        private void StartupCard_CheckedChanged(object sender, EventArgs e)
        {
            if (!_startupSyncingSelectAll) UpdateStartupFooter();
        }

        private void StartupCard_ActionInvoked(object sender, StartupCardActionEventArgs e)
        {
            StartupCard card = sender as StartupCard;
            if (card == null) return;

            switch (e.Action)
            {
                case StartupCardAction.LocateFile:
                    card.Item.LocateFile();
                    break;
                case StartupCardAction.LocateKey:
                    card.Item.LocateKey();
                    break;
                case StartupCardAction.Toggle:
                    SetStartupEnabled(new[] { card }, !card.Item.Enabled);
                    break;
                case StartupCardAction.Delete:
                    if (FluentMessageBox.Show(_removeStartupItemsMessage + Environment.NewLine + Environment.NewLine + card.Item.Name + Environment.NewLine, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        card.Item.Remove();
                        GetStartupItems();
                    }
                    break;
            }
        }

        /// <summary>
        /// Writes the Task Manager enabled/disabled state for the given cards, then re-reads it so the UI
        /// always reflects what Windows actually stored.
        /// </summary>
        private void SetStartupEnabled(IEnumerable<StartupCard> cards, bool enabled)
        {
            int failed = 0;
            foreach (StartupCard card in cards)
            {
                if (!card.CanToggle || card.Item.Enabled == enabled) continue;
                if (!StartupApproval.SetEnabled(card.Item, enabled)) failed++;
                StartupApproval.Refresh(card.Item);
                card.RefreshState();
            }

            if (cmbStartupStatus.SelectedIndex > 0 || txtStartupSearch.TextLength > 0) ApplyStartupView();
            else UpdateStartupFooter();

            if (failed > 0)
            {
                FluentMessageBox.Show(string.Format("Could not change the state of {0} item(s). See the error log for details.", failed),
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void enableStartupB_Click(object sender, EventArgs e)
        {
            SetStartupEnabled(CheckedStartupCards(), true);
        }

        private void disableStartupB_Click(object sender, EventArgs e)
        {
            SetStartupEnabled(CheckedStartupCards(), false);
        }

        private void cmbStartupStatus_SelectedIndexChanged(object sender, EventArgs e)
        {
            ApplyStartupView();
        }

        private void chkStartupSelectAll_Click(object sender, EventArgs e)
        {
            if (_startupSyncingSelectAll) return;

            bool check = chkStartupSelectAll.Checked;
            _startupSyncingSelectAll = true;
            foreach (StartupCard card in _startupCards)
            {
                if (LayoutUtil.IsShown(card)) card.Checked = check;
            }
            _startupSyncingSelectAll = false;
            UpdateStartupFooter();
        }

        private void clearStartupSelB_Click(object sender, EventArgs e)
        {
            _startupSyncingSelectAll = true;
            foreach (StartupCard card in _startupCards) card.Checked = false;
            _startupSyncingSelectAll = false;
            UpdateStartupFooter();
        }

        private void txtStartupSearch_TextChanged(object sender, EventArgs e)
        {
            ApplyStartupView();
        }

        private void txtStartupSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && txtStartupSearch.TextLength > 0)
            {
                txtStartupSearch.Clear();
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        private void cmbStartupFilter_SelectedIndexChanged(object sender, EventArgs e)
        {
            ApplyStartupView();
        }

        private void cmbStartupSort_SelectedIndexChanged(object sender, EventArgs e)
        {
            ApplyStartupView();
        }

        private void sortDirStartupB_Click(object sender, EventArgs e)
        {
            _startupSortDescending = !_startupSortDescending;
            UpdateStartupSortGlyph();
            ApplyStartupView();
        }

        private void txtBackupTitle_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                button13_Click(doBackup, EventArgs.Empty);
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                HideBackupConfirm();
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        private void startupTab_Layout(object sender, LayoutEventArgs e)
        {
            LayoutStartupTab();
        }

        private static int ButtonWidth(Control b, int min)
        {
            return Math.Max(min, TextRenderer.MeasureText(b.Text, b.Font).Width + Draw.SI(36));
        }

        private void LayoutStartupTab()
        {
            Size area = startupTab.ClientSize;
            if (area.Width <= 0 || area.Height <= 0) return;

            int margin = Draw.SI(16), gap = Draw.SI(8), rowH = Draw.SI(36);
            int left = margin, right = area.Width - margin;
            int top = startupTitle.Bottom + Draw.SI(14);

            int x = right;
            foreach (Control b in new Control[] { backupStartupB, restoreStartupB, refreshStartupB })
            {
                int w = ButtonWidth(b, Draw.SI(96));
                x -= w;
                b.SetBounds(x, top, w, rowH);
                x -= gap;
            }

            int toolsRight = x - Draw.SI(16);
            bool status = StartupApproval.IsSupported;
            int filterW = Draw.SI(210), statusW = status ? Draw.SI(140) : 0, sortW = Draw.SI(150), dirW = rowH;
            int gaps = gap * (status ? 4 : 3);
            int searchW = toolsRight - left - filterW - statusW - sortW - dirW - gaps;
            if (searchW < Draw.SI(140))
            {
                int deficit = Draw.SI(140) - searchW;
                filterW = Math.Max(Draw.SI(140), filterW - deficit);
                searchW = Math.Max(Draw.SI(100), toolsRight - left - filterW - statusW - sortW - dirW - gaps);
            }

            txtStartupSearch.SetBounds(left, top + (rowH - txtStartupSearch.Height) / 2, searchW, txtStartupSearch.Height);
            x = left + searchW + gap;
            cmbStartupFilter.SetBounds(x, top + (rowH - cmbStartupFilter.Height) / 2, filterW, cmbStartupFilter.Height);
            x += filterW + gap;
            if (status)
            {
                cmbStartupStatus.SetBounds(x, top + (rowH - cmbStartupStatus.Height) / 2, statusW, cmbStartupStatus.Height);
                x += statusW + gap;
            }
            cmbStartupSort.SetBounds(x, top + (rowH - cmbStartupSort.Height) / 2, sortW, cmbStartupSort.Height);
            x += sortW + gap;
            sortDirStartupB.SetBounds(x, top, dirW, rowH);

            int y = top + rowH + Draw.SI(14);

            if (_startupBackupOpen)
            {
                int stripH = Draw.SI(56);
                startupBackupStrip.SetBounds(left, y, right - left, stripH);
                LayoutStartupBackupStrip();
                y += stripH + gap;
            }

            int footerH = Draw.SI(56);
            int footerTop = area.Height - margin - footerH;
            startupFooter.SetBounds(left, footerTop, right - left, footerH);
            LayoutStartupFooter();

            panelStartup.SetBounds(left, y, right - left, Math.Max(Draw.SI(60), footerTop - gap - y));
        }

        private void LayoutStartupBackupStrip()
        {
            Size s = startupBackupStrip.ClientSize;
            int pad = Draw.SI(16), gap = Draw.SI(10), btnH = Draw.SI(36);
            int mid = s.Height / 2;

            lblBackupTitle.Location = new Point(pad, mid - lblBackupTitle.Height / 2);
            int x = lblBackupTitle.Right + Draw.SI(12);

            int cancelW = ButtonWidth(cancelBackup, Draw.SI(96));
            int okW = ButtonWidth(doBackup, Draw.SI(96));
            int txtW = Math.Max(Draw.SI(140), Math.Min(Draw.SI(380), s.Width - x - okW - cancelW - gap * 2 - pad));

            txtBackupTitle.SetBounds(x, mid - txtBackupTitle.Height / 2, txtW, txtBackupTitle.Height);
            x += txtW + gap;
            doBackup.SetBounds(x, mid - btnH / 2, okW, btnH);
            x += okW + gap;
            cancelBackup.SetBounds(x, mid - btnH / 2, cancelW, btnH);
        }

        private void LayoutStartupFooter()
        {
            Size s = startupFooter.ClientSize;
            if (s.Width <= 0) return;

            int pad = Draw.SI(16), gap = Draw.SI(8), btnH = Draw.SI(36);
            int mid = s.Height / 2;

            chkStartupSelectAll.Location = new Point(pad, mid - chkStartupSelectAll.Height / 2);
            lblStartupSelected.Location = new Point(chkStartupSelectAll.Right + Draw.SI(20), mid - lblStartupSelected.Height / 2);

            int x = s.Width - pad;
            int delW = ButtonWidth(removeStartupItemB, Draw.SI(110));
            x -= delW;
            removeStartupItemB.SetBounds(x, mid - btnH / 2, delW, btnH);

            int clearW = ButtonWidth(clearStartupSelB, Draw.SI(88));
            x -= gap + clearW;
            clearStartupSelB.SetBounds(x, mid - btnH / 2, clearW, btnH);

            // Enable/Disable sit apart from the destructive actions
            x -= Draw.SI(20);
            foreach (Control b in new Control[] { disableStartupB, enableStartupB })
            {
                int w = ButtonWidth(b, Draw.SI(96));
                x -= w;
                b.SetBounds(x, mid - btnH / 2, w, btnH);
                x -= gap;
            }
        }

        #endregion

        private void GetCustomCommands()
        {
            _customCommands = IntegratorHelper.GetCustomCommands();
            listCustomCommands.BeginUpdate();
            listCustomCommands.Items.Clear();

            foreach (string s in _customCommands)
            {
                listCustomCommands.Items.Add(s);
            }
            listCustomCommands.EndUpdate();

            if (listCustomCommands.Items.Count > 0) listCustomCommands.SelectedIndex = 0;
            UpdateIntegratorCounts();
        }

        private void Main_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_trayMenu)
            {
                e.Cancel = true;
                this.Hide();
            }
            else
            {
                OptionsHelper.CurrentOptions.AppsFolder = txtDownloadFolder.Text;
                OptionsHelper.SaveSettings();
            }
        }

        private void button32_Click(object sender, EventArgs e)
        {
            List<StartupCard> selected = CheckedStartupCards();
            if (selected.Count <= 0) return;

            string report = string.Empty;

            foreach (StartupCard card in selected)
            {
                report += card.Item.Name + Environment.NewLine;
            }
            if (FluentMessageBox.Show(_removeStartupItemsMessage + Environment.NewLine + Environment.NewLine + report, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                foreach (StartupCard card in selected)
                {
                    card.Item.Remove();
                }

                GetStartupItems();
            }
        }

        internal void RemoveAllStartupItems()
        {
            foreach (StartupItem item in _startUpItems)
            {
                item.Remove();
            }

            GetStartupItems();
        }

        private void checkEnableAll_CheckedChanged(object sender, EventArgs e)
        {
            checkTaskManager.Checked = checkEnableAll.Checked;
            checkCommandPrompt.Checked = checkEnableAll.Checked;
            checkControlPanel.Checked = checkEnableAll.Checked;
            checkFolderOptions.Checked = checkEnableAll.Checked;
            checkRunDialog.Checked = checkEnableAll.Checked;
            checkContextMenu.Checked = checkEnableAll.Checked;
            checkFirewall.Checked = checkEnableAll.Checked;
            checkRegistryEditor.Checked = checkEnableAll.Checked;
        }

        private void button33_Click(object sender, EventArgs e)
        {
            bool flag = FixRegistry();

            if (flag)
            {
                panel2.Enabled = false;
                regFixB.Enabled = false;

                if (checkRestartExplorer.Checked)
                {
                    Utilities.RestartExplorer();
                }

                panel2.Enabled = true;
                regFixB.Enabled = true;
            }
        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {
            AboutForm f = new AboutForm();
            f.ShowDialog(this);
        }

        private void button37_Click(object sender, EventArgs e)
        {
            GetStartupItems();
        }

        private void linkLabel2_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            HostsHelper.LocateHosts();
        }

        private void linkLabel3_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            HostsEditorForm f = new HostsEditorForm();
            f.ShowDialog(this);
            GetHostsEntries();
        }

        private void linkLabel4_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            bool vn = OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            string confirm = vn
                ? "Khôi phục tệp hosts về mặc định? Mọi mục tùy chỉnh sẽ bị xóa. Một bản sao lưu có dấu thời gian sẽ được tạo cạnh tệp hosts trước."
                : "Restore the hosts file to default? All custom entries will be removed. A timestamped backup is written beside the hosts file first.";
            if (FluentMessageBox.Show(confirm, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            try
            {
                string backup = HostsHelper.RestoreDefaultHosts();
                GetHostsEntries();
                FluentMessageBox.Show(vn
                    ? "Đã khôi phục hosts mặc định." + (backup == null ? string.Empty : "\nBản sao lưu: " + backup)
                    : "Default hosts restored." + (backup == null ? string.Empty : "\nBackup: " + backup),
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.RestoreDefaultHosts", ex.Message, ex.StackTrace);
                FluentMessageBox.Show((vn ? "Không khôi phục được hosts (bản sao lưu hoặc ghi tệp thất bại): " : "Hosts restore failed (backup or write failed; hosts was not overwritten without a backup): ") + ex.Message,
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void button47_Click(object sender, EventArgs e)
        {
            if ((txtIP.Text != string.Empty) && (txtDomain.Text != string.Empty))
            {
                string ip = txtIP.Text.Trim();
                string domain = txtDomain.Text.Trim();
                if (!ValidateHostsInput(ip, domain)) return;

                HostsHelper.AddEntry(HostsHelper.SanitizeEntry(ip) + " " + HostsHelper.SanitizeEntry(domain));
                if (chkIncludeWww.Checked)
                {
                    domain = $"www.{domain}";
                    HostsHelper.AddEntry(HostsHelper.SanitizeEntry(ip) + " " + HostsHelper.SanitizeEntry(domain));
                }

                GetHostsEntries();

                txtIP.Clear();
                txtDomain.Clear();

                chkBlock.Checked = false;
            }
        }

        private void button41_Click(object sender, EventArgs e)
        {
            GetHostsEntries();
        }

        private void button42_Click(object sender, EventArgs e)
        {
            if (listHostEntries.SelectedItems.Count == 1)
            {
                HostsHelper.RemoveEntry(listHostEntries.SelectedItem.ToString().Replace(" : ", " "));
                GetHostsEntries();
            }
            else if (listHostEntries.SelectedItems.Count > 1)
            {
                List<string> selected = listHostEntries.SelectedItems.Cast<object>().Select(x => x.ToString().Replace(" : ", " ")).ToList();
                string msg = string.Format(T("hostsRemoveSelected", "Remove {0} selected entries from the hosts file?"), selected.Count);
                if (FluentMessageBox.Show(this, msg, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                HostsHelper.RemoveAllEntries(selected);
                GetHostsEntries();
            }
        }

        private void button46_Click(object sender, EventArgs e)
        {
            if (listHostEntries.Items.Count > 0)
            {
                HelperForm r = new HelperForm(this, MessageType.Hosts, _removeHostsEntriesMessage);
                r.ShowDialog(this);
            }
        }

        internal void RemoveAllHostsEntries()
        {
            List<string> collection = new List<string>();

            foreach (string item in _hostsEntries)
            {
                collection.Add(item.Replace(" : ", " "));
            }

            HostsHelper.RemoveAllEntries(collection);
            GetHostsEntries();
        }

        private void aio_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (NetworkPageIsSelected(hostsEditorTab)) txtIP.Focus();

            if (NetworkPageIsSelected(_networkToolboxSubTab ?? pingerTab)) txtPingInput.Focus();
        }

        private void button48_Click(object sender, EventArgs e)
        {
            defineCommandDialog.ShowDialog();
        }

        private void button50_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(txtRunFile.Text) && !string.IsNullOrEmpty(txtRunKeyword.Text))
            {
                IntegratorHelper.CreateCustomCommand(txtRunFile.Text, txtRunKeyword.Text);

                txtRunFile.Clear();
                txtRunKeyword.Clear();

                GetCustomCommands();
            }
        }

        private void DefineCmd_FileOk(object sender, CancelEventArgs e)
        {
            txtRunFile.Text = defineCommandDialog.FileName;
            txtRunKeyword.Text = Path.GetFileNameWithoutExtension(txtRunFile.Text).ToLower();
        }

        private void button60_Click(object sender, EventArgs e)
        {
            GetDesktopItems();
        }

        private void button61_Click(object sender, EventArgs e)
        {
            if (listDesktopItems.SelectedItems.Count == 1)
            {
                string item = listDesktopItems.SelectedItem.ToString();
                bool vn = OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
                if (FluentMessageBox.Show(vn
                        ? "Xóa mục menu chuột phải \"" + item + "\"? Thao tác này xóa khóa registry của mục đó."
                        : "Delete the right-click menu item \"" + item + "\"? This removes its registry key.",
                        Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                IntegratorHelper.RemoveItem(item);
                GetDesktopItems();
                LoadReadyMenusState();
            }
        }

        internal void RemoveAllDesktopItems()
        {
            List<string> collection = new List<string>();
            foreach (string item in listDesktopItems.Items)
            {
                collection.Add(item);
            }

            IntegratorHelper.RemoveAllItems(collection);

            GetDesktopItems();
        }

        private void button62_Click(object sender, EventArgs e)
        {
            if (listDesktopItems.Items.Count > 0)
            {
                HelperForm r = new HelperForm(this, MessageType.Integrator, _removeDesktopItemsMessage);
                r.ShowDialog(this);
            }
        }

        private void radioProgram_CheckedChanged(object sender, EventArgs e)
        {
            if (radioProgram.Checked)
            {
                btnBrowseItem.Enabled = true;
                txtItem.Clear();
                checkDefaultIcon.Checked = true;
                txtIcon.Enabled = false;
                btnBrowseIcon.Enabled = false;
                itemtoaddgroup.Text = OptionsHelper.TranslationList["itemtoaddgroup"];
                checkDefaultIcon.Visible = true;
                checkDefaultIcon.Text = OptionsHelper.TranslationList["checkDefaultIcon"];
                txtItemName.Clear();
                txtItem.ReadOnly = true;
                txtIcon.ReadOnly = true;
                _desktopItemType = DesktopItemType.Program;
            }
        }

        private void radioFolder_CheckedChanged(object sender, EventArgs e)
        {
            if (radioFolder.Checked)
            {
                checkDefaultIcon.Checked = true;
                btnBrowseItem.Enabled = true;
                txtItem.Clear();
                itemtoaddgroup.Text = OptionsHelper.TranslationList["folderToAdd"];
                checkDefaultIcon.Text = OptionsHelper.TranslationList["checkDefaultFolderIcon"];
                txtItemName.Clear();
                txtItem.ReadOnly = true;
                txtIcon.ReadOnly = true;
                _desktopItemType = DesktopItemType.Folder;
            }
        }

        private void radioLink_CheckedChanged(object sender, EventArgs e)
        {
            if (radioLink.Checked)
            {
                checkDefaultIcon.Checked = true;
                checkDefaultIcon.Text = OptionsHelper.TranslationList["checkFavicon"];
                btnBrowseItem.Enabled = false;
                itemtoaddgroup.Text = OptionsHelper.TranslationList["linkToAdd"];
                checkDefaultIcon.Visible = true;
                txtItem.Text = "http://";
                txtItemName.Clear();
                txtItem.ReadOnly = false;
                txtIcon.ReadOnly = true;
                _desktopItemType = DesktopItemType.Link;
            }
        }

        private void radioFile_CheckedChanged(object sender, EventArgs e)
        {
            if (radioFile.Checked)
            {
                checkDefaultIcon.Checked = true;
                checkDefaultIcon.Text = OptionsHelper.TranslationList["checkNoIcon"];
                btnBrowseItem.Enabled = true;
                itemtoaddgroup.Text = OptionsHelper.TranslationList["fileToAdd"];
                checkDefaultIcon.Visible = true;
                txtItem.Clear();
                txtItemName.Clear();
                txtItem.ReadOnly = true;
                txtIcon.ReadOnly = true;
                _desktopItemType = DesktopItemType.File;
            }
        }

        private void radioCommand_CheckedChanged(object sender, EventArgs e)
        {
            if (radioCommand.Checked)
            {
                btnBrowseItem.Enabled = false;
                txtItem.Clear();
                checkDefaultIcon.Checked = true;
                txtIcon.Enabled = false;
                btnBrowseIcon.Enabled = false;
                itemtoaddgroup.Text = OptionsHelper.TranslationList["commandToAdd"];
                checkDefaultIcon.Visible = true;
                checkDefaultIcon.Text = OptionsHelper.TranslationList["checkNoIcon"];
                txtItemName.Clear();
                txtItem.ReadOnly = false;
                txtIcon.ReadOnly = true;
                _desktopItemType = DesktopItemType.Command;
            }
        }

        private void checkDefaultIcon_CheckedChanged(object sender, EventArgs e)
        {
            if (checkDefaultIcon.Checked)
            {
                txtIcon.Clear();
                txtIcon.Enabled = false;
                btnBrowseIcon.Enabled = false;
            }
            else
            {
                txtIcon.Clear();
                txtIcon.Enabled = true;
                btnBrowseIcon.Enabled = true;
            }
        }

        private void btnBrowseItem_Click(object sender, EventArgs e)
        {
            switch (_desktopItemType)
            {
                case DesktopItemType.Program:
                    defineProgramDialog.ShowDialog();
                    break;
                case DesktopItemType.Folder:
                    string selectedFolder = FolderPicker.ShowDialog(this, "Select folder", txtItem.Text);
                    if (selectedFolder == null) break;
                    txtItem.Text = selectedFolder;
                    int i = selectedFolder.LastIndexOf("\\");
                    txtItemName.Text = selectedFolder.Substring(i + 1);
                    break;
                case DesktopItemType.File:
                    defineFileDialog.ShowDialog();
                    break;
            }
        }

        private void DefineProgramDialog_FileOk(object sender, CancelEventArgs e)
        {
            txtItem.Text = defineProgramDialog.FileName;
            txtItemName.Text = defineProgramDialog.SafeFileName.Replace(".exe", string.Empty);
        }

        private void DefineFileDialog_FileOk(object sender, CancelEventArgs e)
        {
            txtItem.Text = defineFileDialog.FileName;
            txtItemName.Text = defineFileDialog.SafeFileName;
        }

        private void btnBrowseIcon_Click(object sender, EventArgs e)
        {
            switch (_desktopItemType)
            {
                case DesktopItemType.Program:
                    DefineProgramIconDialog.ShowDialog();
                    break;
                case DesktopItemType.Folder:
                    DefineFolderIconDialog.ShowDialog();
                    break;
                case DesktopItemType.Link:
                    DefineURLIconDialog.ShowDialog();
                    break;
                case DesktopItemType.File:
                    DefineFileIconDialog.ShowDialog();
                    break;
                case DesktopItemType.Command:
                    DefineCommandIconDialog.ShowDialog();
                    break;
            }
        }

        private void DefineProgramIconDialog_FileOk(object sender, CancelEventArgs e)
        {
            txtIcon.Text = DefineProgramIconDialog.FileName;

            if (txtIcon.Text.Contains(".exe"))
            {
                string iconpath = IntegratorHelper.ExtractIconFromExecutable(txtItemName.Text, DefineProgramIconDialog.FileName);
                txtIcon.Text = iconpath;
            }
        }

        private void DefineFolderIconDialog_FileOk(object sender, CancelEventArgs e)
        {
            txtIcon.Text = DefineFolderIconDialog.FileName;

            if (txtIcon.Text.Contains(".exe"))
            {
                string iconpath = IntegratorHelper.ExtractIconFromExecutable(txtItemName.Text, DefineFolderIconDialog.FileName);
                txtIcon.Text = iconpath;
            }
        }

        private void DefineURLIconDialog_FileOk(object sender, CancelEventArgs e)
        {
            txtIcon.Text = DefineURLIconDialog.FileName;

            if (txtIcon.Text.Contains(".exe"))
            {
                string iconpath = IntegratorHelper.ExtractIconFromExecutable(txtItemName.Text, DefineURLIconDialog.FileName);
                txtIcon.Text = iconpath;
            }
        }

        private void DefineFileIconDialog_FileOk(object sender, CancelEventArgs e)
        {
            txtIcon.Text = DefineFileIconDialog.FileName;

            if (txtIcon.Text.Contains(".exe"))
            {
                string iconpath = IntegratorHelper.ExtractIconFromExecutable(txtItemName.Text, DefineFileIconDialog.FileName);
                txtIcon.Text = iconpath;
            }
        }

        private void DefineCommandIconDialog_FileOk(object sender, CancelEventArgs e)
        {
            txtIcon.Text = DefineCommandIconDialog.FileName;

            if (txtIcon.Text.Contains(".exe"))
            {
                string iconpath = IntegratorHelper.ExtractIconFromExecutable(txtItemName.Text, DefineCommandIconDialog.FileName);
                txtIcon.Text = iconpath;
            }
        }

        private void btnAddItem_Click(object sender, EventArgs e)
        {
            if (!checkDefaultIcon.Checked && (string.IsNullOrEmpty(txtItem.Text) || string.IsNullOrEmpty(txtItemName.Text) || string.IsNullOrEmpty(txtIcon.Text)))
            {
                return;
            }

            if (checkDefaultIcon.Checked && (string.IsNullOrEmpty(txtItem.Text) || string.IsNullOrEmpty(txtItemName.Text)))
            {
                return;
            }

            string icon = string.Empty;

            switch (_desktopItemType)
            {
                case DesktopItemType.Program:
                    if (checkDefaultIcon.Checked)
                    {
                        icon = txtItem.Text;
                    }
                    else
                    {
                        icon = txtIcon.Text;
                    }

                    IntegratorHelper.AddItem(txtItemName.Text, txtItem.Text, icon, _desktopItemPosition, checkShift.Checked, DesktopItemType.Program);

                    break;
                case DesktopItemType.Folder:
                    if (checkDefaultIcon.Checked)
                    {
                        icon = IntegratorHelper.FolderDefaultIcon;
                    }
                    else
                    {
                        icon = txtIcon.Text;
                    }

                    IntegratorHelper.AddItem(txtItemName.Text, txtItem.Text, icon, _desktopItemPosition, checkShift.Checked, DesktopItemType.Folder);

                    break;
                case DesktopItemType.Link:
                    if (checkDefaultIcon.Checked)
                    {
                        icon = IntegratorHelper.DownloadFavicon(txtItem.Text, txtItemName.Text);
                    }
                    else
                    {
                        icon = txtIcon.Text;
                    }

                    IntegratorHelper.AddItem(txtItemName.Text, txtItem.Text, icon, _desktopItemPosition, checkShift.Checked, DesktopItemType.Link);

                    break;
                case DesktopItemType.File:
                    if (!checkDefaultIcon.Checked)
                    {
                        icon = txtIcon.Text;
                    }

                    IntegratorHelper.AddItem(txtItemName.Text, txtItem.Text, icon, _desktopItemPosition, checkShift.Checked, DesktopItemType.File);

                    break;
                case DesktopItemType.Command:
                    if (!checkDefaultIcon.Checked)
                    {
                        icon = txtIcon.Text;
                    }

                    IntegratorHelper.AddItem(txtItemName.Text, txtItem.Text, icon, _desktopItemPosition, checkShift.Checked, DesktopItemType.Command);

                    break;
            }

            GetDesktopItems();
            ResetIntegratorForm();
        }

        private void radioTop_CheckedChanged(object sender, EventArgs e)
        {
            if (radioTop.Checked)
            {
                _desktopItemPosition = DesktopTypePosition.Top;
            }
        }

        private void radioMiddle_CheckedChanged(object sender, EventArgs e)
        {
            if (radioMiddle.Checked)
            {
                _desktopItemPosition = DesktopTypePosition.Middle;
            }
        }

        private void radioBottom_CheckedChanged(object sender, EventArgs e)
        {
            if (radioBottom.Checked)
            {
                _desktopItemPosition = DesktopTypePosition.Bottom;
            }
        }

        private void ResetIntegratorForm()
        {
            txtItem.Clear();
            txtIcon.Clear();
            checkDefaultIcon.Checked = true;
            txtItemName.Clear();

            if (radioLink.Checked)
            {
                txtItem.Text = "http://";
            }
        }

        private void chkBlock_CheckedChanged(object sender, EventArgs e)
        {
            if (chkBlock.Checked)
            {
                txtIP.Text = _blockedIP;
                txtIP.Enabled = false;
            }
            else
            {
                txtIP.Clear();
                txtIP.Enabled = true;
            }
        }

        private void button8_Click(object sender, EventArgs e)
        {
            GetCustomCommands();
        }

        private void button26_Click(object sender, EventArgs e)
        {
            if (listCustomCommands.SelectedItems.Count == 1)
            {
                string cmd = listCustomCommands.SelectedItem.ToString();
                bool vn = OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
                if (FluentMessageBox.Show(vn
                        ? "Xóa lệnh Run tùy chỉnh \"" + cmd + "\"? Win+R sẽ không còn chạy lệnh này."
                        : "Delete the custom Run command \"" + cmd + "\"? Win+R will no longer launch it.",
                        Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                IntegratorHelper.DeleteCustomCommand(cmd);
                GetCustomCommands();
            }
        }

        private void button75_Click(object sender, EventArgs e)
        {
            LoadInstalledSoftware();
        }

        private void button74_Click(object sender, EventArgs e)
        {
            UninstallSelectedSoftware();
        }

        private void chkSelectAllModernApps_CheckedChanged(object sender, EventArgs e)
        {
            if (_softwareList == null) return;
            _softwareList.BeginUpdate();
            try
            {
                foreach (ListViewItem item in _softwareList.Items)
                    item.Selected = chkSelectAllModernApps.Checked;
            }
            finally { _softwareList.EndUpdate(); }
            UpdateSoftwareFooter();
        }

        private void btnResetConfig_Click(object sender, EventArgs e)
        {
            if (FluentMessageBox.Show(_repairMessage, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                Utilities.Repair();
            }
        }

        private void toggleSwitch1_Click(object sender, EventArgs e)
        {
            if (performanceSw.ToggleChecked)
            {
                OptimizeHelper.EnablePerformanceTweaks();
            }
            else
            {
                OptimizeHelper.DisablePerformanceTweaks();
            }
            OptionsHelper.CurrentOptions.EnablePerformanceTweaks = performanceSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void toggleSwitch2_Click(object sender, EventArgs e)
        {
            if (networkSw.ToggleChecked)
            {
                OptimizeHelper.DisableNetworkThrottling();
            }
            else
            {
                OptimizeHelper.EnableNetworkThrottling();
            }
            OptionsHelper.CurrentOptions.DisableNetworkThrottling = networkSw.ToggleChecked;
        }

        private void toggleSwitch4_Click(object sender, EventArgs e)
        {
            if (systemRestoreSw.ToggleChecked)
            {
                if (FluentMessageBox.Show(OptionsHelper.TranslationList["systemRestoreM"].ToString(), Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                {
                    _skipSystemRestore = true;
                    systemRestoreSw.ToggleChecked = false;
                    return;
                }

                _skipSystemRestore = false;
                OptimizeHelper.DisableSystemRestore();
            }
            else
            {
                if (_skipSystemRestore) return;

                OptimizeHelper.EnableSystemRestore();
            }
            if (!_skipSystemRestore) OptionsHelper.CurrentOptions.DisableSystemRestore = systemRestoreSw.ToggleChecked;
        }

        private void toggleSwitch5_Click(object sender, EventArgs e)
        {
            if (printSw.ToggleChecked)
            {
                OptimizeHelper.DisablePrintService();
            }
            else
            {
                OptimizeHelper.EnablePrintService();
            }
            OptionsHelper.CurrentOptions.DisablePrintService = printSw.ToggleChecked;
        }

        private void toggleSwitch6_Click(object sender, EventArgs e)
        {
            if (mediaSharingSw.ToggleChecked)
            {
                OptimizeHelper.DisableMediaPlayerSharing();
            }
            else
            {
                OptimizeHelper.EnableMediaPlayerSharing();
            }
            OptionsHelper.CurrentOptions.DisableMediaPlayerSharing = mediaSharingSw.ToggleChecked;
        }

        private void toggleSwitch8_Click(object sender, EventArgs e)
        {
            if (reportingSw.ToggleChecked)
            {
                OptimizeHelper.DisableErrorReporting();
            }
            else
            {
                OptimizeHelper.EnableErrorReporting();
            }
            OptionsHelper.CurrentOptions.DisableErrorReporting = reportingSw.ToggleChecked;
        }

        private void toggleSwitch9_Click(object sender, EventArgs e)
        {
            if (homegroupSw.ToggleChecked)
            {
                OptimizeHelper.DisableHomeGroup();
            }
            else
            {
                OptimizeHelper.EnableHomeGroup();
            }
            OptionsHelper.CurrentOptions.DisableHomeGroup = homegroupSw.ToggleChecked;
        }

        private void toggleSwitch10_Click(object sender, EventArgs e)
        {
            if (superfetchSw.ToggleChecked)
            {
                OptimizeHelper.DisableSuperfetch();
            }
            else
            {
                OptimizeHelper.EnableSuperfetch();
            }
            OptionsHelper.CurrentOptions.DisableSuperfetch = superfetchSw.ToggleChecked;
        }

        private void toggleSwitch11_Click(object sender, EventArgs e)
        {
            if (telemetryTasksSw.ToggleChecked)
            {
                OptimizeHelper.DisableTelemetryTasks();
            }
            else
            {
                OptimizeHelper.EnableTelemetryTasks();
            }
            OptionsHelper.CurrentOptions.DisableTelemetryTasks = telemetryTasksSw.ToggleChecked;
        }

        private void DefenderTelemetrySw_ToggleClicked(object sender, EventArgs e)
        {
            if (defenderTelemetrySw.ToggleChecked)
            {
                OptimizeHelper.DisableDefenderTelemetry();
            }
            else
            {
                OptimizeHelper.EnableDefenderTelemetry();
            }
            OptionsHelper.CurrentOptions.DisableDefenderTelemetry = defenderTelemetrySw.ToggleChecked;
        }

        private void toggleSwitch12_Click(object sender, EventArgs e)
        {
            if (officeTelemetrySw.ToggleChecked)
            {
                OptimizeHelper.DisableOffice2016Telemetry();
            }
            else
            {
                OptimizeHelper.EnableOffice2016Telemetry();
            }
            OptionsHelper.CurrentOptions.DisableOffice2016Telemetry = officeTelemetrySw.ToggleChecked;
        }

        private void toggleSwitch13_Click(object sender, EventArgs e)
        {
            if (oldMixerSw.ToggleChecked)
            {
                OptimizeHelper.EnableLegacyVolumeSlider();
            }
            else
            {
                OptimizeHelper.DisableLegacyVolumeSlider();
            }
            OptionsHelper.CurrentOptions.EnableLegacyVolumeSlider = oldMixerSw.ToggleChecked;
        }

        private void toggleSwitch18_Click(object sender, EventArgs e)
        {
            if (oldExplorerSw.ToggleChecked)
            {
                OptimizeHelper.DisableQuickAccessHistory();
            }
            else
            {
                OptimizeHelper.EnableQuickAccessHistory();
            }
            OptionsHelper.CurrentOptions.DisableQuickAccessHistory = oldExplorerSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void toggleSwitch26_Click(object sender, EventArgs e)
        {
            if (adsSw.ToggleChecked)
            {
                OptimizeHelper.DisableStartMenuAds();
            }
            else
            {
                OptimizeHelper.EnableStartMenuAds();
            }
            OptionsHelper.CurrentOptions.DisableStartMenuAds = adsSw.ToggleChecked;
        }

        private void toggleSwitch14_Click(object sender, EventArgs e)
        {
            if (uODSw.ToggleChecked)
            {
                if (FluentMessageBox.Show(OptionsHelper.TranslationList["onedriveM"].ToString(), Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                {
                    _skipOneDrive = true;
                    uODSw.ToggleChecked = false;
                    return;
                }

                _skipOneDrive = false;

                Task t = new Task(() => OptimizeHelper.UninstallOneDrive());
                t.Start();
            }
            else
            {
                if (_skipOneDrive) return;

                Task t = new Task(() => OptimizeHelper.InstallOneDrive());
                t.Start();
            }

            if (!_skipOneDrive) OptionsHelper.CurrentOptions.UninstallOneDrive = uODSw.ToggleChecked;
        }

        private void toggleSwitch25_Click(object sender, EventArgs e)
        {
            if (peopleSw.ToggleChecked)
            {
                OptimizeHelper.DisableMyPeople();
            }
            else
            {
                OptimizeHelper.EnableMyPeople();
            }
            OptionsHelper.CurrentOptions.DisableMyPeople = peopleSw.ToggleChecked;
        }

        private void toggleSwitch24_Click(object sender, EventArgs e)
        {
            if (autoUpdatesSw.ToggleChecked)
            {
                OptimizeHelper.DisableAutomaticUpdates();
            }
            else
            {
                OptimizeHelper.EnableAutomaticUpdates();
            }
            OptionsHelper.CurrentOptions.DisableAutomaticUpdates = autoUpdatesSw.ToggleChecked;
        }

        private void toggleSwitch30_Click(object sender, EventArgs e)
        {
            if (driversSw.ToggleChecked)
            {
                OptimizeHelper.ExcludeDrivers();
            }
            else
            {
                OptimizeHelper.IncludeDrivers();
            }
            OptionsHelper.CurrentOptions.ExcludeDrivers = driversSw.ToggleChecked;
        }

        private void toggleSwitch23_Click(object sender, EventArgs e)
        {
            if (telemetryServicesSw.ToggleChecked)
            {
                OptimizeHelper.DisableTelemetryServices();
            }
            else
            {
                OptimizeHelper.EnableTelemetryServices();
            }
            OptionsHelper.CurrentOptions.DisableTelemetryServices = telemetryServicesSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void toggleSwitch21_Click(object sender, EventArgs e)
        {
            if (privacySw.ToggleChecked)
            {
                Task t = new Task(() => OptimizeHelper.EnhancePrivacy());
                t.Start();
            }
            else
            {
                Task t = new Task(() => OptimizeHelper.CompromisePrivacy());
                t.Start();
            }
            OptionsHelper.CurrentOptions.DisablePrivacyOptions = privacySw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void toggleSwitch16_Click(object sender, EventArgs e)
        {
            if (cortanaSw.ToggleChecked)
            {
                OptimizeHelper.DisableCortana();
            }
            else
            {
                OptimizeHelper.EnableCortana();
            }
            OptionsHelper.CurrentOptions.DisableCortana = cortanaSw.ToggleChecked;
        }

        private void toggleSwitch20_Click(object sender, EventArgs e)
        {
            if (sensorSw.ToggleChecked)
            {
                OptimizeHelper.DisableSensorServices();
            }
            else
            {
                OptimizeHelper.EnableSensorServices();
            }
            OptionsHelper.CurrentOptions.DisableSensorServices = sensorSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void toggleSwitch29_Click(object sender, EventArgs e)
        {
            if (inkSw.ToggleChecked)
            {
                OptimizeHelper.DisableWindowsInk();
            }
            else
            {
                OptimizeHelper.EnableWindowsInk();
            }
            OptionsHelper.CurrentOptions.DisableWindowsInk = inkSw.ToggleChecked;
        }

        private void toggleSwitch28_Click(object sender, EventArgs e)
        {
            if (spellSw.ToggleChecked)
            {
                OptimizeHelper.DisableSpellingAndTypingFeatures();
            }
            else
            {
                OptimizeHelper.EnableSpellingAndTypingFeatures();
            }
            OptionsHelper.CurrentOptions.DisableSpellingTyping = spellSw.ToggleChecked;
        }

        private void toggleSwitch17_Click(object sender, EventArgs e)
        {
            if (xboxSw.ToggleChecked)
            {
                OptimizeHelper.DisableXboxLive();
            }
            else
            {
                OptimizeHelper.EnableXboxLive();
            }
            OptionsHelper.CurrentOptions.DisableXboxLive = xboxSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void toggleSwitch15_Click(object sender, EventArgs e)
        {
            if (gameBarSw.ToggleChecked)
            {
                OptimizeHelper.DisableGameBar();
            }
            else
            {
                OptimizeHelper.EnableGameBar();
            }
            OptionsHelper.CurrentOptions.DisableGameBar = gameBarSw.ToggleChecked;
            ShowRestartNeeded();
        }

        private void toggleSwitch31_Click(object sender, EventArgs e)
        {
            if (disableOneDriveSw.ToggleChecked)
            {
                OptimizeHelper.DisableOneDrive();
            }
            else
            {
                OptimizeHelper.EnableOneDrive();
            }
            OptionsHelper.CurrentOptions.DisableOneDrive = disableOneDriveSw.ToggleChecked;
        }

        private void toggleSwitch32_Click(object sender, EventArgs e)
        {
            if (compatSw.ToggleChecked)
            {
                OptimizeHelper.DisableCompatibilityAssistant();
            }
            else
            {
                OptimizeHelper.EnableCompatibilityAssistant();
            }
            OptionsHelper.CurrentOptions.DisableCompatibilityAssistant = compatSw.ToggleChecked;
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            CheckForUpdate();
        }

        private void chkReadOnly_CheckedChanged(object sender, EventArgs e)
        {
            HostsHelper.ReadOnly(chkReadOnly.Checked);

            addHostB.Enabled = !chkReadOnly.Checked;
            removeAllHostsB.Enabled = !chkReadOnly.Checked;
            removeHostB.Enabled = !chkReadOnly.Checked;
            linkRestoreDefault.Enabled = !chkReadOnly.Checked;
            txtDomain.Enabled = !chkReadOnly.Checked;
            txtIP.Enabled = !chkReadOnly.Checked;

            txtIP.Focus();
        }

        bool _appsDownloading;
        string downloadLog = string.Empty;

        private void RenderAppDownloaderBusy()
        {
            UpdateAppsOperationButtons();
            changeDownDirB.Enabled = false;
            txtDownloadFolder.ReadOnly = true;
            c64.Enabled = false;
            c32.Enabled = false;
            cAutoInstall.Enabled = false;
            SetAppsSelectionEnabled(false);

            linkWarnings.Visible = false;
        }

        private void RenderAppDownloaderFree()
        {
            _appsDownloading = false;
            UpdateAppsOperationButtons();
            changeDownDirB.Enabled = true;
            txtDownloadFolder.ReadOnly = false;
            c64.Enabled = true;
            c32.Enabled = true;
            cAutoInstall.Enabled = true;
            SetAppsSelectionEnabled(true);
            progressDownloader.IsIndeterminate = false;
            UpdateGoToDownloadsButtonState();

            linkWarnings.Visible = !string.IsNullOrEmpty(downloadLog);

            txtDownloadStatus.Text = OptionsHelper.TranslationList["downloadsFinished"];
        }

        private async void btnDownloadApps_Click(object sender, EventArgs e)
        {
            if (_appsLoading || _appsDownloading) return;

            if (string.IsNullOrWhiteSpace(txtDownloadFolder.Text) || !Directory.Exists(txtDownloadFolder.Text))
            {
                FluentMessageBox.Show(OptionsHelper.TranslationList["downloadDirInvalid"].ToString(), Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Capture the complete batch before the first await. The running operation never
            // consults the mutable feed controls or options again.
            string downloadFolder;
            try
            {
                downloadFolder = Path.GetFullPath(txtDownloadFolder.Text);
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.btnDownloadApps_Click", ex.Message, ex.StackTrace);
                FluentMessageBox.Show(OptionsHelper.TranslationList["downloadDirInvalid"].ToString(), Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool prefer64Bit = c64.Checked;
            bool autoInstall = cAutoInstall.Checked;
            List<AppInfo> selectedApps = new List<AppInfo>();
            foreach (AppInfo app in AppsFromFeed)
            {
                if (string.IsNullOrEmpty(app.Tag)) continue;

                Control[] matches = appsTab.Controls.Find(app.Tag, true);
                MoonCheck appCheck = matches.Length > 0 ? matches[0] as MoonCheck : null;
                if (appCheck != null && appCheck.Checked)
                {
                    selectedApps.Add(new AppInfo
                    {
                        Title = app.Title,
                        Link64 = app.Link64,
                        Link = app.Link,
                        Tag = app.Tag
                    });
                }
            }

            _appsDownloading = true;
            downloadLog = string.Empty;

            try
            {
                RenderAppDownloaderBusy();
                List<string> downloadedInstallers = new List<string>();

                for (int i = 0; i < selectedApps.Count; i++)
                {
                    AppInfo app = selectedApps[i];
                    string downloadedFile = null;
                    int appNumber = i + 1;

                    if (prefer64Bit)
                    {
                        if (string.IsNullOrEmpty(app.Link64))
                        {
                            downloadLog += "• " + app.Title + ":" + Environment.NewLine + OptionsHelper.TranslationList["no64Download"] + Environment.NewLine + Environment.NewLine;
                            downloadedFile = await DownloadApp(app, false, downloadFolder, appNumber, selectedApps.Count);
                        }
                        else
                        {
                            downloadedFile = await DownloadApp(app, true, downloadFolder, appNumber, selectedApps.Count);
                        }
                    }
                    else if (!string.IsNullOrEmpty(app.Link))
                    {
                        downloadedFile = await DownloadApp(app, false, downloadFolder, appNumber, selectedApps.Count);
                    }
                    else
                    {
                        downloadLog += "• " + app.Title + ":" + Environment.NewLine + OptionsHelper.TranslationList["no32Download"] + Environment.NewLine + Environment.NewLine;
                    }

                    if (!string.IsNullOrEmpty(downloadedFile) && !downloadedInstallers.Contains(downloadedFile, StringComparer.OrdinalIgnoreCase))
                        downloadedInstallers.Add(downloadedFile);
                }

                if (autoInstall)
                {
                    int installCount = 0;
                    foreach (string installer in downloadedInstallers)
                    {
                        string extension = Path.GetExtension(installer);
                        if (!string.Equals(extension, ".exe", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(extension, ".msi", StringComparison.OrdinalIgnoreCase)) continue;

                        string signer;
                        if (!HasAuthenticodeSignature(installer, out signer))
                        {
                            // Never auto-run an unsigned/unverifiable download.
                            downloadLog += "• " + Path.GetFileName(installer) + ":" + Environment.NewLine +
                                "Downloaded but NOT auto-installed: no verifiable Authenticode signature. Verify the publisher yourself before running it." +
                                Environment.NewLine + Environment.NewLine;
                            continue;
                        }
                        try
                        {
                            using (Process process = new Process())
                            {
                                installCount++;
                                process.StartInfo.FileName = installer;
                                process.StartInfo.UseShellExecute = true;
                                process.StartInfo.WorkingDirectory = Path.GetDirectoryName(installer);

                                if (Path.GetFileNameWithoutExtension(installer).IndexOf("sumatra", StringComparison.OrdinalIgnoreCase) >= 0)
                                    process.StartInfo.Arguments = " -install";

                                txtDownloadStatus.Text = string.Format("{0}/{1} - {2} {3} ({4}) ...", installCount, downloadedInstallers.Count, OptionsHelper.TranslationList["installing"], Path.GetFileNameWithoutExtension(installer), signer);
                                await process.RunAsync();
                                int exitCode;
                                try { exitCode = process.ExitCode; } catch { exitCode = -1; }
                                if (exitCode != 0)
                                {
                                    downloadLog += "• " + Path.GetFileName(installer) + ":" + Environment.NewLine +
                                        "Installer exited with code " + exitCode + " (not a clean success; 3010/1641 mean restart required, 1602/1223 mean cancelled)." +
                                        Environment.NewLine + Environment.NewLine;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.LogError("MainForm.AutoInstall", installer + Environment.NewLine + ex.Message, ex.StackTrace);
                            downloadLog += "• " + Path.GetFileName(installer) + ":" + Environment.NewLine +
                                "Auto-install failed to start: " + ex.Message + Environment.NewLine + Environment.NewLine;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.btnDownloadApps_Click", ex.Message, ex.StackTrace);
            }
            finally
            {
                foreach (Control c in Utilities.GetSelfAndChildrenRecursive(appsTab))
                {
                    if (c.Name == "cAutoInstall") continue;
                    MoonCheck check = c as MoonCheck;
                    if (check != null && check.Checked) check.Checked = false;
                }

                RenderAppDownloaderFree();
            }
        }

        // Authenticode presence check: a signed file yields a certificate;
        // unsigned/corrupt files throw. This proves a signature exists and
        // names the publisher; it is not a full chain/revocation verdict,
        // which Windows SmartScreen/UAC still performs at launch.
        private static bool HasAuthenticodeSignature(string path, out string signer)
        {
            signer = string.Empty;
            try
            {
                using (System.Security.Cryptography.X509Certificates.X509Certificate cert =
                    System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(path))
                {
                    signer = cert.Subject;
                    return !string.IsNullOrWhiteSpace(signer);
                }
            }
            catch { return false; }
        }

        private async Task<string> DownloadApp(AppInfo app, bool pref64, string downloadFolder, int appNumber, int appCount)
        {
            string temporaryFile = null;
            try
            {
                string downloadLink = pref64 ? app.Link64 : app.Link;
                if (string.IsNullOrWhiteSpace(downloadLink)) throw new InvalidOperationException("No download URL was provided.");

                Uri downloadUri = new Uri(downloadLink, UriKind.Absolute);
                if (downloadUri.Scheme != Uri.UriSchemeHttps)
                    throw new InvalidOperationException("Refused non-HTTPS installer download (plain HTTP can be tampered with in transit): " + downloadUri.Host);

                string extension = downloadLink.IndexOf(".msi", StringComparison.OrdinalIgnoreCase) >= 0 ? ".msi" : ".exe";
                string safeTitle = Utilities.SanitizeFileFolderName(app.Title).Trim();
                if (string.IsNullOrWhiteSpace(safeTitle)) throw new InvalidOperationException("The application name cannot be used as a file name.");

                string folder = Path.GetFullPath(downloadFolder);
                string architecture = pref64 ? "-x64" : "-x86";
                string destinationFile = Path.GetFullPath(Path.Combine(folder, safeTitle + architecture + extension));
                string folderPrefix = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!destinationFile.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The installer path is outside the download directory.");

                temporaryFile = Path.Combine(folder, "." + Guid.NewGuid().ToString("N") + ".download");
                progressDownloader.Value = 0;
                progressDownloader.IsIndeterminate = true;
                txtDownloadStatus.Text = string.Format("({0}/{1}) - {2} ...", appNumber, appCount, app.Title);

                using (WebClient downloader = new WebClient())
                {
                    downloader.Headers.Add("User-Agent: Other");
                    downloader.Encoding = Encoding.UTF8;
                    downloader.DownloadProgressChanged += (sender, e) => Downloader_DownloadProgressChanged(app.Title, appNumber, appCount, e);
                    await downloader.DownloadFileTaskAsync(downloadUri, temporaryFile);
                }

                if (File.Exists(destinationFile))
                    File.Replace(temporaryFile, destinationFile, null);
                else
                    File.Move(temporaryFile, destinationFile);

                temporaryFile = null;
                return destinationFile;
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.DownloadApp", ex.Message, ex.StackTrace);
                downloadLog += "• " + app.Title + ":" + Environment.NewLine + OptionsHelper.TranslationList["linkInvalid"] + Environment.NewLine + Environment.NewLine;
                return null;
            }
            finally
            {
                if (!string.IsNullOrEmpty(temporaryFile) && File.Exists(temporaryFile))
                {
                    try { File.Delete(temporaryFile); }
                    catch (Exception ex) { Logger.LogError("MainForm.DownloadApp.Cleanup", ex.Message, ex.StackTrace); }
                }
            }
        }

        private void Downloader_DownloadProgressChanged(string appName, int appNumber, int appCount, DownloadProgressChangedEventArgs e)
        {
            if (IsDisposed || Disposing) return;

            MethodInvoker update = delegate
            {
                if (IsDisposed || Disposing) return;

                if (e.TotalBytesToReceive <= 0)
                {
                    progressDownloader.IsIndeterminate = true;
                    txtDownloadStatus.Text = string.Format("({0}/{1}) - {2} - {3} received", appNumber, appCount, appName, ByteSize.FromBytes(e.BytesReceived).ToString("MB"));
                    return;
                }

                double percentage = e.BytesReceived / (double)e.TotalBytesToReceive * 100.0;
                int progress = (int)Math.Truncate(Math.Max(0.0, Math.Min(100.0, percentage)));

                progressDownloader.IsIndeterminate = false;
                progressDownloader.Value = progress;
                txtDownloadStatus.Text = string.Format("({0}/{1}) - {2} - {3} / {4}", appNumber, appCount, appName, ByteSize.FromBytes(e.BytesReceived).ToString("MB"), ByteSize.FromBytes(e.TotalBytesToReceive).ToString("MB"));
            };

            if (InvokeRequired)
            {
                try { BeginInvoke(update); }
                catch (InvalidOperationException) { }
                return;
            }

            update();
        }

        private void button5_Click(object sender, EventArgs e)
        {
            string selectedFolder = FolderPicker.ShowDialog(this, "Select download folder", txtDownloadFolder.Text);
            if (selectedFolder == null) return;

            txtDownloadFolder.Text = selectedFolder;
            OptionsHelper.CurrentOptions.AppsFolder = selectedFolder;
            UpdateGoToDownloadsButtonState();
            OptionsHelper.SaveSettings();
        }

        private void button6_Click(object sender, EventArgs e)
        {
            if (!UpdateGoToDownloadsButtonState()) return;

            Process.Start(txtDownloadFolder.Text);
        }

        private void linkLabel1_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            InfoForm lf = new InfoForm(downloadLog);
            lf.ShowDialog(this);
        }

        private void chkOnlyRemovable_CheckedChanged(object sender, EventArgs e)
        {
            LoadInstalledSoftware();
        }

        private void btnGetFeed_Click(object sender, EventArgs e)
        {
            GetFeedAsync();
        }

        private void l2_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            AboutForm f = new AboutForm();
            f.ShowDialog(this);
        }

        private void btnViewLog_Click(object sender, EventArgs e)
        {
            if (File.Exists(Logger.ErrorLogFile))
            {
                InfoForm iform = new InfoForm(File.ReadAllText(Logger.ErrorLogFile, Encoding.UTF8));
                iform.ShowDialog();
            }
            else
            {
                FluentMessageBox.Show(OptionsHelper.TranslationList["noErrorsM"].ToString(), Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void btnOpenConf_Click(object sender, EventArgs e)
        {
            Process.Start(CoreHelper.CoreFolder);
        }

        private void btnPing_Click(object sender, EventArgs e)
        {
            TogglePing();
        }

        private void btnShodan_Click(object sender, EventArgs e)
        {
            IPAddress tryIP;
            if (IPAddress.TryParse(txtPingInput.Text, out tryIP))
            {
                Process.Start(string.Format("https://www.shodan.io/host/{0}", txtPingInput.Text));
                return;
            }

            if (!string.IsNullOrEmpty(_shodanIP))
            {
                Process.Start(string.Format("https://www.shodan.io/host/{0}", _shodanIP));
                return;
            }
        }

        private void copyB_Click(object sender, EventArgs e)
        {
            try
            {
                Clipboard.SetText(_shodanIP);
            }
            catch { }
        }

        private void copyIPB_Click(object sender, EventArgs e)
        {
            try
            {
                Clipboard.SetText(txtPingInput.Text);
            }
            catch { }
        }

        private void txtPingInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) btnPing.PerformClick();
        }

        private void btnExport_Click(object sender, EventArgs e)
        {
            if (ExportDialog.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    File.WriteAllLines(ExportDialog.FileName, listPingResults.Items.Cast<object>().Select(x => x.ToString()));
                }
                catch (Exception ex)
                {
                    Logger.LogError("btnExport.Click", ex.Message, ex.StackTrace);
                    FluentMessageBox.Show(ex.Message, Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void startupItem_Click(object sender, EventArgs e)
        {
            ShowStartupAppsSubTab();
            RestoreWindow();
        }

        private void cleanerItem_Click(object sender, EventArgs e)
        {
            SelectWorkspacePage(cleanerTab);
            RestoreWindow();
        }

        private void pingerItem_Click(object sender, EventArgs e)
        {
            bool shown = ShowNetworkToolboxSubTab();
            RestoreWindow();
            if (shown) txtPingInput.Focus();
        }

        private void hostsItem_Click(object sender, EventArgs e)
        {
            bool shown = ShowHostsSubTab();
            RestoreWindow();
            if (shown) txtIP.Focus();
        }

        private void appsItem_Click(object sender, EventArgs e)
        {
            SelectWorkspacePage(appsTab);
            RestoreWindow();
        }

        private void executionControlItem_Click(object sender, EventArgs e)
        {
            SelectWorkspacePage(executionControlTab);
            RestoreWindow();
        }

        private void exitItem_Click(object sender, EventArgs e)
        {
            _trayMenu = false;

            OptionsHelper.CurrentOptions.AppsFolder = txtDownloadFolder.Text;
            OptionsHelper.SaveSettings();

            Application.Exit();
        }

        private void RestoreWindow()
        {
            if (this.WindowState == FormWindowState.Minimized) this.WindowState = FormWindowState.Normal;
            this.Show();
            this.Activate();
            this.Focus();
        }

        private void launcherIcon_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (this.Visible)
            {
                if (this.WindowState == FormWindowState.Minimized) this.WindowState = FormWindowState.Normal;
                this.Hide();
            }
            else
            {
                RestoreWindow();
            }
        }

        private void linkLabel5_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(_licenseLink);
        }

        private void restartExpolorerItem_Click(object sender, EventArgs e)
        {
            Utilities.RestartExplorer();
        }

        private void flushCacheB_Click(object sender, EventArgs e)
        {
            if (FluentMessageBox.Show(_flushDNSMessage, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                PingerHelper.FlushDNSCache();
            }
        }

        private void button11_Click(object sender, EventArgs e)
        {
            ShowBackupConfirm();
        }

        private void ShowBackupConfirm()
        {
            _startupBackupOpen = true;
            backupStartupB.Enabled = false;
            startupBackupStrip.Visible = true;
            LayoutStartupTab();
            txtBackupTitle.Focus();
            txtBackupTitle.SelectAll();
        }

        private void HideBackupConfirm()
        {
            _startupBackupOpen = false;
            backupStartupB.Enabled = true;
            startupBackupStrip.Visible = false;
            LayoutStartupTab();
        }

        private void button12_Click(object sender, EventArgs e)
        {
            StartupRestoreForm f = new StartupRestoreForm();
            f.ShowDialog(this);

            GetStartupItems();
        }

        private void button14_Click(object sender, EventArgs e)
        {
            HideBackupConfirm();
        }

        private void button13_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(txtBackupTitle.Text.Trim()))
            {
                HideBackupConfirm();

                _backupItems.Clear();

                foreach (var x in _startUpItems)
                {
                    _backupItems.Add(new BackupStartupItem(x.Name, x.FileLocation, x.RegistryLocation.ToString(), x.StartupType.ToString()));
                }

                try
                {
                    File.WriteAllText(CoreHelper.StartupItemsBackupFolder + Utilities.SanitizeFileFolderName(txtBackupTitle.Text + " - [" + DateTime.Now.ToShortDateString() + "-" + DateTime.Now.ToShortTimeString()) + "].json", JsonConvert.SerializeObject(_backupItems, Formatting.Indented));
                }
                catch (Exception ex)
                {
                    Logger.LogError("MainForm.BackupStartupItems", ex.Message, ex.StackTrace);
                }
            }
        }

        private void btnOpenNetwork_Click(object sender, EventArgs e)
        {
            Process.Start("NCPA.cpl");
        }

        private void trayOptions_Click(object sender, EventArgs e)
        {
            tabCollection.SelectedTab = optionsTab;
            RestoreWindow();
        }

        private void trayRegistry_Click(object sender, EventArgs e)
        {
            SelectWorkspacePage(registryFixerTab);
            RestoreWindow();
        }

        private void quickAccessToggle_ToggleClicked(object sender, EventArgs e)
        {
            OptionsHelper.CurrentOptions.EnableTray = quickAccessToggle.ToggleChecked;
            OptionsHelper.SaveSettings();

            _trayMenu = quickAccessToggle.ToggleChecked;
            launcherIcon.Visible = quickAccessToggle.ToggleChecked;

            //if (Options.CurrentOptions.EnableTray)
            //{
            //    InitNetworkMonitoring();
            //}
            //else
            //{
            //    DisposeNetworkMonitoring();
            //}
        }

        private void SetUpdateAvailableIndicatorVisible(bool visible)
        {
            picUpdate.Visible = visible;
            lblUpdateAvailable.Visible = visible;
        }

        private void picUpdate_Click(object sender, EventArgs e)
        {
            CheckForUpdate();
        }

        private void lblUpdateAvailable_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            CheckForUpdate();
        }

        private void hwDetailed_ToggleClicked(object sender, EventArgs e)
        {
            if (_hwDetailed == null || _hwSummarized == null) return;

            specsTree.BeginUpdate();
            specsTree.Nodes.Clear();

            if (hwDetailed.ToggleChecked)
            {
                specsTree.Nodes.AddRange(_hwDetailed.ToArray());
            }
            else
            {
                specsTree.Nodes.AddRange(_hwSummarized);
            }

            //TranslateIndicium();
            specsTree.ExpandAll();
            specsTree.EndUpdate();
            if (specsTree.Nodes.Count > 0) specsTree.Nodes[0].EnsureVisible();
        }

        private void trayHW_Click(object sender, EventArgs e)
        {
            ShowHardwareInventorySubTab();
            RestoreWindow();
        }

        private void toolStripMenuItem1_Click(object sender, EventArgs e)
        {
            try
            {
                Clipboard.SetText(specsTree.SelectedNode.Text);
            }
            catch { }
        }

        private void toolStripMenuItem2_Click(object sender, EventArgs e)
        {
            if (specsTree.Nodes.Count > 0)
            {
                Utilities.SearchWith(specsTree.SelectedNode.Text, false);
            }
        }

        private void toolStripMenuItem3_Click(object sender, EventArgs e)
        {
            if (specsTree.Nodes.Count > 0)
            {
                Utilities.SearchWith(specsTree.SelectedNode.Text, true);
            }
        }

        private string GetSpecsToString(TreeView trv)
        {
            StringBuilder sb = new StringBuilder();
            foreach (TreeNode node in trv.Nodes)
            {
                WriteNodeIntoString(0, node, sb);
            }

            return sb.ToString();
        }

        private void WriteNodeIntoString(int level, TreeNode node, StringBuilder sb)
        {
            sb.AppendLine(new string('\t', level) + node.Text);

            foreach (TreeNode child in node.Nodes)
            {
                WriteNodeIntoString(level + 1, child, sb);
            }
        }

        private void specsTree_NodeMouseClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            if (e.Button == MouseButtons.Right || e.Button == MouseButtons.Left)
            {
                specsTree.SelectedNode = e.Node;
            }
        }

        private void linkLabel1_LinkClicked_1(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(_discordLink);
        }

        private void linkLabel2_LinkClicked_1(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(_githubProjectLink);
        }

        private void btnCopyHW_Click(object sender, EventArgs e)
        {
            try
            {
                Clipboard.SetText(GetSpecsToString(specsTree));
            }
            catch { }
        }

        private void btnSaveHW_Click(object sender, EventArgs e)
        {
            SaveFileDialog d = new SaveFileDialog();
            d.InitialDirectory = Application.StartupPath;
            d.Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*";
            d.FileName = $"AIO_Helpdesk_Tools_Hardware_{Environment.MachineName}_{DateTime.Now.ToString("dd-MM-yyyy")}.txt";

            if (d.ShowDialog() == DialogResult.OK) File.WriteAllText(d.FileName, GetSpecsToString(specsTree), Encoding.UTF8);
        }

        private string ParseChangelog()
        {
            string changelog;
            try
            {
                using (WebClient client = new UpdateWebClient { Encoding = Encoding.UTF8 })
                {
                    changelog = client.DownloadString(_changelogRawLink);
                }
            }
            catch (WebException ex)
            {
                string message = GetWebExceptionMessage("Could not retrieve the changelog", ex, _changelogRawLink);
                Logger.LogError("MainForm.ParseChangelog", message, ex.StackTrace);
                return string.Empty;
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.ParseChangelog", ex.Message, ex.StackTrace);
                return string.Empty;
            }

            if (string.IsNullOrWhiteSpace(changelog)) return string.Empty;

            List<string> changelogText = changelog.Trim().Split(
                new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None).ToList();

            string currentHeader = "## [" + Program.GetCurrentVersionTostring() + "]";
            int currentVersionIndex = changelogText.FindIndex(line =>
                line.StartsWith(currentHeader, StringComparison.OrdinalIgnoreCase));

            if (currentVersionIndex >= 0)
            {
                changelogText.RemoveRange(currentVersionIndex, changelogText.Count - currentVersionIndex);
            }
            else
            {
                // If the current version is absent from the changelog, still show the latest
                // release section instead of accidentally removing the entire changelog.
                int nextVersionIndex = changelogText.FindIndex(1, line =>
                    line.StartsWith("## [", StringComparison.Ordinal));
                if (nextVersionIndex > 0)
                {
                    changelogText.RemoveRange(nextVersionIndex, changelogText.Count - nextVersionIndex);
                }
            }

            if (changelogText.Count == 0 || changelogText.All(string.IsNullOrWhiteSpace)) return string.Empty;
            return string.Join(Environment.NewLine, changelogText).Replace("##", "➤");
        }

        private void boxLang_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (boxLang.Text == Constants.ENGLISH)
            {
                picFlag.Image = Properties.Resources.united_kingdom;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.EN;
            }
            else if (boxLang.Text == Constants.RUSSIAN)
            {
                picFlag.Image = Properties.Resources.russia;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.RU;
            }
            else if (boxLang.Text == Constants.HELLENIC)
            {
                picFlag.Image = Properties.Resources.greece;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.EL;
            }
            else if (boxLang.Text == Constants.GERMAN)
            {
                picFlag.Image = Properties.Resources.germany;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.DE;
            }
            else if (boxLang.Text == Constants.ITALIAN)
            {
                picFlag.Image = Properties.Resources.italy;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.IT;
            }
            else if (boxLang.Text == Constants.CZECH)
            {
                picFlag.Image = Properties.Resources.czech;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.CZ;
            }
            else if (boxLang.Text == Constants.TURKISH)
            {
                picFlag.Image = Properties.Resources.turkey;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.TR;
            }
            else if (boxLang.Text == Constants.SPANISH)
            {
                picFlag.Image = Properties.Resources.spain;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.ES;
            }
            else if (boxLang.Text == Constants.PORTUGUESE)
            {
                picFlag.Image = Properties.Resources.brazil;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.PT;
            }
            else if (boxLang.Text == Constants.FRENCH)
            {
                picFlag.Image = Properties.Resources.france;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.FR;
            }
            else if (boxLang.Text == Constants.CHINESE)
            {
                picFlag.Image = Properties.Resources.china;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.CN;
            }
            else if (boxLang.Text == Constants.TAIWANESE)
            {
                picFlag.Image = Properties.Resources.china;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.TW;
            }
            else if (boxLang.Text == Constants.KOREAN)
            {
                picFlag.Image = Properties.Resources.korea;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.KO;
            }
            else if (boxLang.Text == Constants.POLISH)
            {
                picFlag.Image = Properties.Resources.poland;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.PL;
            }
            else if (boxLang.Text == Constants.ARABIC)
            {
                picFlag.Image = Properties.Resources.egypt;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.AR;
            }
            else if (boxLang.Text == Constants.KURDISH)
            {
                picFlag.Image = Properties.Resources.kurdish;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.KU;
            }
            else if (boxLang.Text == Constants.HUNGARIAN)
            {
                picFlag.Image = Properties.Resources.hungary;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.HU;
            }
            else if (boxLang.Text == Constants.ROMANIAN)
            {
                picFlag.Image = Properties.Resources.romania;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.RO;
            }
            else if (boxLang.Text == Constants.DUTCH)
            {
                picFlag.Image = Properties.Resources.dutch;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.NL;
            }
            else if (boxLang.Text == Constants.UKRAINIAN)
            {
                picFlag.Image = Properties.Resources.ukraine;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.UA;
            }
            else if (boxLang.Text == Constants.JAPANESE)
            {
                picFlag.Image = Properties.Resources.japan;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.JA;
            }
            else if (boxLang.Text == Constants.PERSIAN)
            {
                picFlag.Image = Properties.Resources.iran;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.FA;
            }
            else if (boxLang.Text == Constants.NEPALI)
            {
                picFlag.Image = Properties.Resources.nepal;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.NE;
            }
            else if (boxLang.Text == Constants.BULGARIAN)
            {
                picFlag.Image = Properties.Resources.bulgaria;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.BG;
            }
            else if (boxLang.Text == Constants.VIETNAMESE)
            {
                picFlag.Image = Properties.Resources.vietnam;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.VN;
            }
            else if (boxLang.Text == Constants.URDU)
            {
                picFlag.Image = Properties.Resources.pakistan;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.UR;
            }
            else if (boxLang.Text == Constants.INDONESIAN)
            {
                picFlag.Image = Properties.Resources.indonesia;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.ID;
            }
            else if (boxLang.Text == Constants.CROATIAN)
            {
                picFlag.Image = Properties.Resources.indonesia;
                OptionsHelper.CurrentOptions.LanguageCode = LanguageCode.HR;
            }

            OptionsHelper.SaveSettings();
            OptionsHelper.LoadTranslation();
            Translate();

            FixTabHeaderWidth(tabCollection);
            FixTabHeaderWidth(synapse);
            FixTabHeaderWidth(netTools);
            if (_networkTabs != null && _networkTabs.TabPages.Count > 0)
                FixTabHeaderWidth(_networkTabs);

            btnUpdate.Focus();
        }

        private void cleanDriveB_Click(object sender, EventArgs e)
        {
            CleanSelectedAsync();
        }

        private void checkSelectAll_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (listCleanPreview.Items.Count < 1)
            {
                foreach (CheckBox x in CleanerBoxes())
                {
                    x.Checked = !x.Checked;
                }
                return;
            }

            _cleanSelectAll = !_cleanSelectAll;
            _cleanBulk = true;
            listCleanPreview.BeginUpdate();
            for (int i = 0; i < listCleanPreview.Items.Count; i++)
            {
                listCleanPreview.SetItemChecked(i, _cleanSelectAll);
            }
            listCleanPreview.EndUpdate();
            _cleanBulk = false;
            UpdateCleanSelection();
        }

        private void analyzeDriveB_Click(object sender, EventArgs e)
        {
            AnalyzeCleanerAsync();
        }

        private void linkLabel3_LinkClicked_1(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(_paypalSupportLink);
        }

        private void linkDNSIP_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            try
            {
                string ip = ((LinkLabel)sender).Text;
                if (string.IsNullOrWhiteSpace(ip) || ip == "-") return;
                Clipboard.SetText(ip);
                FlashDnsCopied();
            }
            catch { }
        }

        private void DisplayCurrentDNS()
        {
            if (boxAdapter.Items.Count <= 0) return;
            if (boxAdapter.SelectedIndex <= -1) return;
            if (PingerHelper.NetworkAdapters == null || boxAdapter.SelectedIndex >= PingerHelper.NetworkAdapters.Length) return;

            try
            {
                _currentDNS = PingerHelper.GetDNSFromNetworkAdapter(PingerHelper.NetworkAdapters[boxAdapter.SelectedIndex]).ToArray();
                ShowCurrentDNS();
            }
            catch { }
            finally { pingerTab.Focus(); }
        }
        private void boxAdapter_SelectedIndexChanged(object sender, EventArgs e)
        {
            LoadNetworkAdapterConfig();
            pingerTab.Focus();
        }

        // Freeze the content layout while the window is dragged or resized: the pages keep their last layout
        // (clipped or padded with the background) instead of re-flowing hundreds of controls per mouse move,
        // and everything re-flows once when the drag ends.
        bool _sizeMoveFrozen;

        private void MainForm_ResizeBegin(object sender, EventArgs e)
        {
            if (_sizeMoveFrozen) return;
            _sizeMoveFrozen = true;
            bpanel.SuspendLayout();
        }

        private void MainForm_ResizeEnd(object sender, EventArgs e)
        {
            if (!_sizeMoveFrozen) return;
            _sizeMoveFrozen = false;
            bpanel.ResumeLayout(true);
        }

        private void PMB_ToggleClicked(object sender, EventArgs e)
        {
            if (PMB.ToggleChecked)
            {
                Utilities.ImportRegistryScript(CoreHelper.ReadyMadeMenusFolder + "\\PowerMenu.reg");
            }
            else
            {
                IntegratorHelper.RemoveItem("Power Menu");
            }

            GetDesktopItems();
            LoadReadyMenusState(); // switch must reflect live registry, not the click
        }

        private void AddOwnerB_ToggleClicked(object sender, EventArgs e)
        {
            if (AddOwnerB.ToggleChecked)
            {
                IntegratorHelper.InstallTakeOwnership(false);
            }
            else
            {
                IntegratorHelper.InstallTakeOwnership(true);
            }

            GetDesktopItems();
            LoadReadyMenusState(); // switch must reflect live registry, not the click
        }

        private void AddCMDB_ToggleClicked(object sender, EventArgs e)
        {
            if (AddCMDB.ToggleChecked)
            {
                IntegratorHelper.InstallOpenWithCMD();
            }
            else
            {
                IntegratorHelper.DeleteOpenWithCMD();
            }

            GetDesktopItems();
            LoadReadyMenusState(); // switch must reflect live registry, not the click
        }

        private void DSB_ToggleClicked(object sender, EventArgs e)
        {
            if (DSB.ToggleChecked)
            {
                Utilities.ImportRegistryScript(CoreHelper.ReadyMadeMenusFolder + "\\DesktopShortcuts.reg");
            }
            else
            {
                IntegratorHelper.RemoveItem("DesktopShortcuts");
            }

            GetDesktopItems();
            LoadReadyMenusState(); // switch must reflect live registry, not the click
        }

        private void STB_ToggleClicked(object sender, EventArgs e)
        {
            if (STB.ToggleChecked)
            {
                Utilities.ImportRegistryScript(CoreHelper.ReadyMadeMenusFolder + "\\SystemTools.reg");
            }
            else
            {
                IntegratorHelper.RemoveItem("SystemTools");
            }

            GetDesktopItems();
            LoadReadyMenusState(); // switch must reflect live registry, not the click
        }

        private void WAB_ToggleClicked(object sender, EventArgs e)
        {
            if (WAB.ToggleChecked)
            {
                Utilities.ImportRegistryScript(CoreHelper.ReadyMadeMenusFolder + "\\WindowsApps.reg");
            }
            else
            {
                IntegratorHelper.RemoveItem("WindowsApps");
            }

            GetDesktopItems();
            LoadReadyMenusState(); // switch must reflect live registry, not the click
        }

        private void SSB_ToggleClicked(object sender, EventArgs e)
        {
            if (SSB.ToggleChecked)
            {
                Utilities.ImportRegistryScript(CoreHelper.ReadyMadeMenusFolder + "\\SystemShortcuts.reg");
            }
            else
            {
                IntegratorHelper.RemoveItem("SystemShortcuts");
            }

            GetDesktopItems();
            LoadReadyMenusState(); // switch must reflect live registry, not the click
        }

        private void trayUnlocker_Click(object sender, EventArgs e)
        {
            SelectWorkspacePage(fileHandlesTab);
            RestoreWindow();
        }

        private void picRestartNeeded_Click(object sender, EventArgs e)
        {
            ConfirmAndReboot();
        }

        private void ShowRestartNeeded()
        {
            restartAndApply.Visible = true;
            picRestartNeeded.Visible = true;
        }

        private void btnWinClean_Click(object sender, EventArgs e)
        {
            Process.Start("cleanmgr.exe");
        }

        private void restartAndApply_MouseLeave(object sender, EventArgs e)
        {
            restartAndApply.Font = Typography.WithStyle(restartAndApply.Font, FontStyle.Regular);
        }

        private void restartAndApply_MouseHover(object sender, EventArgs e)
        {
            restartAndApply.Font = Typography.WithStyle(restartAndApply.Font, FontStyle.Underline);
        }

        private void restartAndApply_MouseEnter(object sender, EventArgs e)
        {
            restartAndApply.Font = Typography.WithStyle(restartAndApply.Font, FontStyle.Underline);
        }

        private void restartAndApply_Click(object sender, EventArgs e)
        {
            ConfirmAndReboot();
        }

        private void colorPicker1_ColorChanged(object sender, EventArgs e)
        {
            OptionsHelper.CurrentOptions.Theme = colorPicker1.Color;
            RefreshTheme();

            OptionsHelper.SaveSettings();
        }

        private void themeModeToggle_ToggleClicked(object sender, EventArgs e)
        {
            OptionsHelper.CurrentOptions.ThemeMode = themeModeToggle.ToggleChecked ? ThemeMode.Dark : ThemeMode.Light;
            RefreshTheme();

            OptionsHelper.SaveSettings();
        }

        private void autoStartToggle_ToggleClicked(object sender, EventArgs e)
        {
            OptionsHelper.CurrentOptions.AutoStart = autoStartToggle.ToggleChecked;
            OptionsHelper.SaveSettings();

            if (OptionsHelper.CurrentOptions.AutoStart)
            {
                Utilities.RegisterAutoStart();
            }
            else
            {
                Utilities.UnregisterAutoStart();
            }
        }

        private void picLab_Click(object sender, EventArgs e)
        {
            TipBubble.Toggle(picLab, null, translationList["lblLab"].ToString());
        }

        private async void btnRestoreUwp_Click(object sender, EventArgs e)
        {
            if (FluentMessageBox.Show(_uwpRestoreMessage, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            btnRestoreUwp.Enabled = false;
            try
            {
                int errors = await Task.Run(() => UWPHelper.RestoreAllUWPApps());
                bool vn = OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
                string msg = errors < 0
                    ? (vn ? "Không chạy được khôi phục ứng dụng UWP. Xem log để biết chi tiết."
                          : "UWP restore could not run. See the log for details.")
                    : errors == 0
                        ? (vn ? "Đã đăng ký lại các gói UWP còn trên máy, không có lỗi. Ứng dụng đã bị xóa hẳn tệp cần cài lại từ Microsoft Store."
                              : "Re-registered the UWP packages still on this PC with no errors. Apps whose files were deleted must be reinstalled from the Microsoft Store.")
                        : string.Format(vn
                            ? "Khôi phục UWP hoàn tất nhưng có {0} gói báo lỗi (thường do tệp đã bị xóa). Cài lại các ứng dụng đó từ Microsoft Store. Chi tiết trong log."
                            : "UWP restore finished but {0} package(s) reported errors (usually deleted files). Reinstall those apps from the Microsoft Store. Details are in the log.", errors);
                FluentMessageBox.Show(msg, Constants.APP_NAME, MessageBoxButtons.OK,
                    errors == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                LoadInstalledSoftware();
            }
            finally { btnRestoreUwp.Enabled = true; }
        }

        private void btnRestartSafe_Click(object sender, EventArgs e)
        {
            Program.RestartInSafeMode();
        }

        private void btnRestart_Click(object sender, EventArgs e)
        {
            Program.RestartInNormalMode();
        }

        private void ConfirmAndReboot()
        {
            if (FluentMessageBox.Show(_uwpRestoreMessage, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                OptionsHelper.SaveSettings();
                Utilities.Reboot();
            }
        }

        private void linkLabel4_LinkClicked_1(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(_bugReportLink);
        }

        private void linkLabel6_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(_featureRequestLink);
        }

        private void btnRefreshFonts_Click(object sender, EventArgs e)
        {
            LoadAvailableFontsAsync();
        }

        private void btnRestoreFont_Click(object sender, EventArgs e)
        {
            if (FluentMessageBox.Show(_uwpRestoreMessage, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                FontHelper.RestoreDefaultGlobalFont();
                ShowRestartNeeded();
            }
        }

        private void btnSetGlobalFont_Click(object sender, EventArgs e)
        {
            if (listFonts.SelectedIndex < 0)
            {
                return;
            }
            if (FluentMessageBox.Show(_uwpRestoreMessage, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                string fontName = listFonts.SelectedItem.ToString();
                FontHelper.ChangeGlobalFont(fontName);
                ShowRestartNeeded();
            }
        }

        private void txtSearchFonts_TextChanged(object sender, EventArgs e)
        {
            PopulateAvailableFonts();
        }

        private void chkCustomDns_CheckedChanged(object sender, EventArgs e)
        {
            label10.Visible = chkCustomDns.Checked;
            label12.Visible = chkCustomDns.Checked;
            txtDns4A.Visible = chkCustomDns.Checked;
            txtDns4B.Visible = chkCustomDns.Checked;
            txtDns6A.Visible = chkCustomDns.Checked;
            txtDns6B.Visible = chkCustomDns.Checked;
            boxDNS.Visible = !chkCustomDns.Checked;
        }

        private void btnSetDns_Click(object sender, EventArgs e)
        {
            if (chkCustomDns.Checked)
            {
                ApplyCustomDNS();
            }
            else
            {
                ApplySelectedDNS();
            }
        }

        private void btnReinforce_Click(object sender, EventArgs e)
        {
            if (FluentMessageBox.Show(_reinforcePoliciesMessage, Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                Utilities.ReinforceCurrentTweaks();

                if (Program.MUTEX != null)
                {
                    Program.MUTEX.ReleaseMutex();
                    Program.MUTEX.Dispose();
                    Program.MUTEX = null;
                }
                Application.Restart();
            }
        }

        private void autoUpdateToggle_ToggleClicked(object sender, EventArgs e)
        {
            OptionsHelper.CurrentOptions.UpdateOnLaunch = autoUpdateToggle.ToggleChecked;
            OptionsHelper.SaveSettings();
        }

        private void linkLabel7_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(_faqSectionLink);
        }

        private void button2_Click(object sender, EventArgs e)
        {
            LoadSystemVariables();
        }

        private void button3_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(txtSysVar.Text))
            {
                listSystemVariables.Items.Add(txtSysVar.Text);
                _systemVariables.Add(txtSysVar.Text);
                IntegratorHelper.UpdatePathSystemVariables(_systemVariables.ToArray());
                txtSysVar.Clear();
                LoadSystemVariables();
                IntegratorHelper.ApplyPathSystemVariables();
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            if (listSystemVariables.SelectedItems.Count == 1)
            {
                string entry = listSystemVariables.SelectedItem.ToString();
                bool vn = OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
                if (FluentMessageBox.Show(vn
                        ? "Xóa mục PATH hệ thống này?\n\n" + entry + "\n\nChương trình dựa vào mục này có thể không còn chạy được từ dòng lệnh."
                        : "Delete this system PATH entry?\n\n" + entry + "\n\nPrograms relying on it may stop launching from the command line.",
                        Constants.APP_NAME, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                var indexToDelete = _systemVariables.FindIndex(x => x.Equals(listSystemVariables.SelectedItem.ToString(), StringComparison.OrdinalIgnoreCase));
                if (indexToDelete != -1)
                {
                    _systemVariables.RemoveAt(indexToDelete);
                }
                IntegratorHelper.UpdatePathSystemVariables(_systemVariables.ToArray());
                LoadSystemVariables();
                IntegratorHelper.ApplyPathSystemVariables();
            }
        }

        void InitExecutionControlTab()
        {
            executionControlTab = new TabPage();
            executionControlTab.Name = "executionControlTab";
            executionControlTab.SuspendLayout();
            executionControlTab.AutoScroll = true;

            _executionControlPanel = new ExecutionControlPanel();
            executionControlTab.Controls.Add(_executionControlPanel);

            executionControlTab.ResumeLayout(false);

            executionControlTab.Text = Translate("executionControlTab");
            tabCollection.TabPages.Add(executionControlTab);
        }

        // Grouped Hardware inventory replaces the single long designer tree (owner feedback
        // 2026-12-18). Designer controls stay in place (hidden) so existing tree/save/copy
        // handlers and translations keep compiling; HardwarePanel provides its own Save/Copy.
        void InitHardwarePanel()
        {
            if (indiciumTab == null) return;
            foreach (Control control in indiciumTab.Controls)
                control.Visible = false;
            _hardwarePanel = new HardwarePanel();
            _hardwarePanel.NavigateRequested += target =>
            {
                ShowDiagnosticsSubTab();
            };
            indiciumTab.Controls.Add(_hardwarePanel);
            _hardwarePanel.BringToFront();
        }

        void InitApplicationConfigTab()
        {
            applicationConfigTab = new TabPage();
            applicationConfigTab.Name = "applicationConfigTab";
            applicationConfigTab.SuspendLayout();
            applicationConfigTab.AutoScroll = true;

            _applicationConfigPanel = new ApplicationConfigPanel();
            applicationConfigTab.Controls.Add(_applicationConfigPanel);

            applicationConfigTab.ResumeLayout(false);

            applicationConfigTab.Text = Translate("applicationConfigTab");
            tabCollection.TabPages.Add(applicationConfigTab);
        }

        void InitNetworkMonitorTab()
        {
            networkMonitorTab = new TabPage();
            networkMonitorTab.Name = "networkMonitorTab";
            networkMonitorTab.SuspendLayout();
            networkMonitorTab.AutoScroll = true;

            _networkMonitorPanel = new NetworkMonitorPanel();
            networkMonitorTab.Controls.Add(_networkMonitorPanel);

            networkMonitorTab.ResumeLayout(false);

            networkMonitorTab.Text = Translate("networkMonitorTab");
            tabCollection.TabPages.Add(networkMonitorTab);
        }

        void InitCisBenchmarkTab()
        {
            cisBenchmarkTab = new TabPage();
            cisBenchmarkTab.Name = "cisBenchmarkTab";
            cisBenchmarkTab.SuspendLayout();
            cisBenchmarkTab.AutoScroll = true;

            _cisBenchmarkPanel = new CisBenchmarkPanel();
            cisBenchmarkTab.Controls.Add(_cisBenchmarkPanel);

            cisBenchmarkTab.ResumeLayout(false);

            cisBenchmarkTab.Text = Translate("cisBenchmarkTab");
            tabCollection.TabPages.Add(cisBenchmarkTab);
        }

        void InitRestoreUndoTab()
        {
            _restoreUndoPanel = new RestoreUndoPanel(
                UndoTweakEntry, PreviewGlobalRestoreDefaults, ExecuteGlobalRestoreDefaults);
            restoreUndoTab = AddPanelTab("restoreUndoTab", _restoreUndoPanel);
        }

        void InitBrowserAccountTab()
        {
            _browserAccountPanel = new BrowserAccountSecurityPanel();
            browserAccountTab = AddPanelTab("browserAccountTab", _browserAccountPanel);
        }

        void InitSecureEraseTab()
        {
            _secureErasePanel = new SecureErasePanel();
            secureEraseTab = AddPanelTab("secureEraseTab", _secureErasePanel);
        }

        // Modern Overview is the home tab: inserted first, before every
        // designer tab, while Dashboard & History keeps its own tab.
        void InitOverviewTab()
        {
            _overviewPanel = new OverviewPanel();
            // Quick Cleanup + Overview widget cards navigate to their
            // existing owning tabs only; sidebar/tab order untouched.
            _overviewPanel.NavigateRequested += target =>
            {
                if (target == "useful-commands") { SelectWorkspacePage(diagnosticsTab); if (_diagnosticsPanel != null) _diagnosticsPanel.SelectTroubleshootTab(false, null); return; }
                if (target == "diagnostics") { ShowDiagnosticsSubTab(); return; }
                if (target == "hardware") { ShowHardwareInventorySubTab(); return; }
                if (target == "network") { ShowNetworkMonitorSubTab(); return; }
                if (target == "cleaner")
                {
                    // Direct route, verified after grouping:
                    // repair grouping if needed, select the
                    // Utilities & Files host on the main strip,
                    // then Cleanup on its inner strip.
                    try { VerifyNavigationComplete(); } catch { }
                    if (_cleanupFilesHostTab != null &&
                        tabCollection.TabPages.Contains(_cleanupFilesHostTab))
                    {
                        TabControl inner = InnerTabsOf(_cleanupFilesHostTab);
                        if (inner != null && cleanerTab != null &&
                            !inner.TabPages.Contains(cleanerTab))
                            inner.TabPages.Add(cleanerTab);
                        tabCollection.SelectedTab = _cleanupFilesHostTab;
                        if (inner != null && cleanerTab != null)
                            inner.SelectedTab = cleanerTab;
                        sidebarNav.RefreshItems();
                        UpdatePageTitle();
                        AppLog.Info("tabs", "Quick Cleanup -> Utilities & Files / Cleanup");
                        return;
                    }
                    if (cleanerTab != null &&
                        tabCollection.TabPages.Contains(cleanerTab))
                    {
                        tabCollection.SelectedTab = cleanerTab;
                        sidebarNav.RefreshItems();
                        return;
                    }
                    AppLog.Warn("tabs", "Quick Cleanup route missing: host=" +
                        (_cleanupFilesHostTab == null ? "null" : _cleanupFilesHostTab.Name) +
                        " cleanerParent=" + (cleanerTab == null || cleanerTab.Parent == null
                            ? "null" : cleanerTab.Parent.Name));
                    return;
                }
                TabPage page = null;
                else if (target == "yara") page = yaraScannerTab;
                else if (target == "cis") page = cisBenchmarkTab;
                else if (target == "restore") page = restoreUndoTab;
                else if (target == "security") page = _securityHostTab ?? browserAccountTab; // Overview Security opens Security group
                if (page != null && !SelectWorkspacePage(page) &&
                    target == "cleaner" && _cleanupFilesHostTab != null)
                {
                    // Quick Cleanup must land on Cleanup inside
                    // Utilities & Files even if grouping repaired late.
                    SelectWorkspacePage(_cleanupFilesHostTab);
                    TabControl inner = InnerTabsOf(_cleanupFilesHostTab);
                    if (inner != null && inner.TabPages.Contains(cleanerTab))
                        inner.SelectedTab = cleanerTab;
                }
            };
            overviewTab = new TabPage();
            overviewTab.Name = "overviewTab";
            overviewTab.BackColor = ThemeManager.Current.WindowBg;
            overviewTab.SuspendLayout();
            // OverviewPanel owns scrolling (AutoScroll on the panel,
            // root docked Top); an AutoScroll tab + Dock=Fill panel +
            // huge MinimumSize rendered Overview blank for the owner.
            overviewTab.AutoScroll = false;
            _overviewPanel.Dock = DockStyle.Fill;
            _overviewPanel.BackColor = ThemeManager.Current.WindowBg;
            overviewTab.Controls.Add(_overviewPanel);
            overviewTab.ResumeLayout(false);
            // Text BEFORE Add (detached setter is safe), Add only -
            // never Insert pre-handle (phantom page, index -1 crash,
            // blank Overview; owner app.log 2026-12-19). Final first
            // position comes from ReorderTabsForNavigation.
            overviewTab.Text = Translate("overviewTab");
            tabCollection.TabPages.Add(overviewTab);
        }

        void InitAlertsAuditTab()
        {
            _alertsAuditPanel = new NotificationAuditPanel();
            alertsAuditTab = AddPanelTab("alertsAuditTab", _alertsAuditPanel);
        }

        void InitSoftwareLicenseTab()
        {
            _softwareLicensePanel = new SoftwareLicensePanel();
            softwareLicenseTab = AddPanelTab("softwareLicenseTab", _softwareLicensePanel);
        }

        void InitPlaybooksTab()
        {
            _playbooksPanel = new PlaybooksPanel();
            _playbooksPanel.NavigateRequested += NavigateToPlaybookTarget;
            playbooksTab = AddPanelTab("playbooksTab", _playbooksPanel);
        }

        void InitCloudTab()
        {
            _cloudPanel = new CloudReadinessPanel();
            cloudTab = AddPanelTab("cloudTab", _cloudPanel);
        }

        void InitUtilitiesTab()
        {
            _utilitiesPanel = new UtilitiesPanel();
            utilitiesTab = AddPanelTab("utilitiesTab", _utilitiesPanel);
        }

        void InitPortableAppsTab()
        {
            _portableAppsPanel = new PortableAppsPanel();
            portableAppsTab = AddPanelTab("portableAppsTab", _portableAppsPanel);
        }

        // Playbook step links reuse existing tabs; no duplicated tools.
        bool NavigateToPlaybookTarget(string target)
        {
            TabPage page = null;
            if (target == "overview") page = overviewTab;
            else if (target == "cleaner") page = cleanerTab;
            else if (target == "startup") return ShowStartupAppsSubTab();
            else if (target == "network") return ShowNetworkMonitorSubTab();
            else if (target == "networkToolbox") return ShowNetworkToolboxSubTab(true);
            else if (target == "hosts") return ShowHostsSubTab();
            else if (target == "diagnostics") return ShowDiagnosticsSubTab();
            else if (target == "hardware") return ShowHardwareInventorySubTab();
            else if (target == "drivers") page = deviceDriverTab;
            else if (target == "printer") return ShowPrinterSubTab();
            else if (target == "software") page = softwareLicenseTab;
            else if (target == "alerts") return ShowAlertsAuditSubTab();
            else if (target == "reports") return ShowReportsDispatchSubTab();
            else if (target == "yara") page = yaraScannerTab;
            else if (target == "cis") page = cisBenchmarkTab;
            else if (target == "restore") return ShowRestoreUndoSubTab();
            else if (target == "security") page = _securityHostTab ?? browserAccountTab; // Overview Security opens Security group
            else if (target == "utilities") page = _cleanupFilesHostTab ?? utilitiesTab;
            else if (target == "cloud") page = cloudTab;
            else if (target == "options") page = optionsTab;
            if (page == null) return false;
            // Nested pages select their host on the main strip, so
            // success is SelectWorkspacePage's own verdict.
            return SelectWorkspacePage(page);
        }

        void InitDeviceDriverTab()
        {
            deviceDriverTab = new TabPage();
            deviceDriverTab.Name = "deviceDriverTab";
            deviceDriverTab.SuspendLayout();
            deviceDriverTab.AutoScroll = true;

            _deviceDriverPanel = new DeviceDriverPanel();
            // Admin-tools restore-point shortcut deep-links to the
            // canonical History & Recovery workspace.
            _deviceDriverPanel.NavigateRequested += target =>
            {
                if (target != "restore") return false;
                bool opened = ShowRestoreUndoSubTab();
                if (opened && _restoreUndoPanel != null)
                    _restoreUndoPanel.ShowRestorePointTab();
                return opened;
            };
            deviceDriverTab.Controls.Add(_deviceDriverPanel);

            deviceDriverTab.ResumeLayout(false);

            deviceDriverTab.Text = Translate("deviceDriverTab");
            tabCollection.TabPages.Add(deviceDriverTab);
        }

        // Phase 2 panels share one tab-creation path so classification/order stays consistent:
        // History (DashboardPanel) -> Security Triage (YARA) -> Hardware Diagnostics.
        // dashboardTab is moved into the History & Recovery host by
        // InitHistoryRecoveryHost before navigation setup.
        TabPage AddPanelTab(string name, Control panel)
        {
            TabPage tab = new TabPage();
            tab.Name = name;
            tab.SuspendLayout();
            tab.AutoScroll = true;
            tab.Controls.Add(panel);
            tab.ResumeLayout(false);
            tab.Text = Translate(name);
            tabCollection.TabPages.Add(tab);
            return tab;
        }

        void InitDashboardTab()
        {
            _dashboardPanel = new DashboardPanel();
            dashboardTab = AddPanelTab("dashboardTab", _dashboardPanel);
        }

        void InitYaraScannerTab()
        {
            _yaraScannerPanel = new YaraScannerPanel();
            yaraScannerTab = AddPanelTab("yaraScannerTab", _yaraScannerPanel);
        }

        void InitDiagnosticsTab()
        {
            _diagnosticsPanel = new DiagnosticsPanel();
            diagnosticsTab = AddPanelTab("diagnosticsTab", _diagnosticsPanel);
        }

        void InitBottomStatusBar()
        {
            // Keep top-left header clean: hide OS/Bitness/.NET labels that collided with the app title and version
            txtOS.Visible = false;
            txtBitness.Visible = false;
            txtNetFw.Visible = false;

            label2.Location = new Point(Draw.SI(66), Draw.SI(10));
            txtVersion.Location = new Point(Draw.SI(68), Draw.SI(38));
            txtVersion.Font = Typography.GetMono(8.5f);
            tpanel.Paint += (s, e) =>
            {
                using (Pen sep = new Pen(ThemeManager.Current.Stroke, 1f))
                    e.Graphics.DrawLine(sep, 0, tpanel.Height - 1, tpanel.Width, tpanel.Height - 1);
            };

            _bottomStatusBar = new BottomStatusBar();
            Controls.Add(_bottomStatusBar);
            // Same dock-order rule as the menu bar: reserve the
            // bottom edge before the Fill content, never over it.
            ArrangeShellDockOrder();
            _bottomStatusBar.ApplyTheme(ThemeManager.Current);

            txtOS.TextChanged += (s, e) => UpdateBottomStatusBar();
            txtBitness.TextChanged += (s, e) => UpdateBottomStatusBar();
            txtNetFw.TextChanged += (s, e) => UpdateBottomStatusBar();
            txtVersion.TextChanged += (s, e) => UpdateBottomStatusBar();

            UpdateBottomStatusBar();
        }

        void UpdateBottomStatusBar()
        {
            if (_bottomStatusBar == null) return;
            string os = (txtOS.Text ?? string.Empty).Trim();
            string bits = (txtBitness.Text ?? string.Empty).Trim();
            string net = (txtNetFw.Text ?? string.Empty).Trim();
            string host = Environment.MachineName;

            string left = string.Format(
                CultureInfo.InvariantCulture,
                "{0}  •  {1}  •  {2}  •  Host: {3}  •  Administrator",
                os, bits, net, host);

            string build = Program.GetBuildStampString();
            string right = string.Format(
                CultureInfo.InvariantCulture,
                "{0}  v{1}{2}",
                Constants.APP_NAME,
                Program.GetCurrentVersionTostring(),
                build.Length > 0 ? "  •  Build " + build : string.Empty);

            _bottomStatusBar.SetInfo(left, right);
        }

        string Translate(string key)
        {
            string value;
            if (translationList != null && translationList.TryGetValue(key, out value))
                return value;
            if (key == "executionControlTab")
                return "Execution Control";
            if (key == "cisBenchmarkTab")
                return "CIS Benchmark";
            if (key == "restoreUndoTab")
                return "History & Recovery";
            if (key == "historyRecoveryTab")
                return "History & Recovery";
            if (key == "historySubTab")
                return "System & Scan History";
            if (key == "restoreUndoSubTab")
                return "Restore & Undo";
            if (key == "browserAccountTab")
                return I18n.T("Browser & Account Security");
            if (key == "secureEraseTab")
                return "Secure Erase";
            if (key == "overviewTab")
                return "Overview";
            if (key == "deviceDriverTab")
                return "Devices & Drivers";
            if (key == "networkMonitorTab")
                return "Network Monitor";
            if (key == "dashboardTab")
                return "System & Scan History";
            if (key == "yaraScannerTab")
                return "YARA Scanner";
            if (key == "diagnosticsTab")
                return "Hardware Diagnostics";
            if (key == "applicationConfigTab")
                return "Reports, Alerts & Audit";
            if (key == "reportsAlertsAuditTab")
                return "Reports, Alerts & Audit";
            if (key == "reportsDispatchSubTab")
                return "Reports & Dispatch";
            if (key == "alertsAuditTab" || key == "alertsAuditSubTab")
                return "Alerts & Audit";
            if (key == "softwareLicenseTab")
                return "Software & License";
            if (key == "playbooksTab")
                return "Playbooks";
            if (key == "cloudTab")
                return "Cloud Readiness";
            if (key == "utilitiesTab")
                return "Utilities";
            if (key == "portableAppsTab")
                return I18n.T("Portable Apps");
            return key;
        }
    }
}
