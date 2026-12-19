using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Optimizer {
    public sealed partial class StartupRestoreForm : Form {
        string[] _backups;

        public StartupRestoreForm()
        {
            InitializeComponent();

            CheckForIllegalCrossThreadCalls = false;
            OptionsHelper.ApplyTheme(this);

            // translate UI elements
            if (OptionsHelper.CurrentOptions.LanguageCode != LanguageCode.EN) Translate();

            RefreshBackups();
        }

        private void RefreshBackups()
        {
            _backups = Directory.GetFiles(CoreHelper.StartupItemsBackupFolder, "*.json");
            Array.Reverse(_backups);
            listRestoreItems.Items.Clear();

            txtNoBackups.Visible = _backups.Length == 0;

            foreach (string x in _backups)
            {
                listRestoreItems.Items.Add(Path.GetFileNameWithoutExtension(x));
            }

            if (_backups.Any()) listRestoreItems.SelectedIndex = 0;
        }

        private void Translate()
        {
            this.Text = OptionsHelper.TranslationList["StartupRestoreForm"];

            Dictionary<string, string> translationList = OptionsHelper.TranslationList.ToObject<Dictionary<string, string>>();

            Control element;

            foreach (var x in translationList)
            {
                if (x.Key == null || x.Key == string.Empty) continue;
                element = this.Controls.Find(x.Key, true).FirstOrDefault();

                if (element == null) continue;

                element.Text = x.Value;
            }
        }

        private void StartupRestoreForm_Load(object sender, EventArgs e)
        {

        }

        // DeleteStartupBackup
        private void button2_Click(object sender, EventArgs e)
        {
            if (listRestoreItems.SelectedIndex > -1)
            {
                if (FluentMessageBox.Show(I18n.T("Do you really want to delete this backup?"), "Delete Backup?", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    try
                    {
                        File.Delete(_backups[listRestoreItems.SelectedIndex]);
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError("StartupRestoreForm.DeleteStartupBackup", ex.Message, ex.StackTrace);
                    }

                    RefreshBackups();
                }
            }
        }

        private void ShowPreview()
        {
            if (listRestoreItems.SelectedIndex > -1)
            {
                List<BackupStartupItem> backup = JsonConvert.DeserializeObject<List<BackupStartupItem>>(File.ReadAllText(_backups[listRestoreItems.SelectedIndex]));
                StartupPreviewForm f = new StartupPreviewForm(backup);
                f.ShowDialog(this);
            }
        }

        private void button39_Click(object sender, EventArgs e)
        {
            ShowPreview();
        }

        private void listRestoreItems_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            ShowPreview();
        }

        // RestoreStartupBackup
        private void button1_Click(object sender, EventArgs e)
        {
            if (listRestoreItems.SelectedIndex > -1)
            {
                List<BackupStartupItem> backup = JsonConvert.DeserializeObject<List<BackupStartupItem>>(File.ReadAllText(_backups[listRestoreItems.SelectedIndex]));
                if (backup == null) backup = new List<BackupStartupItem>();
                int restored = 0, failed = 0, skipped = 0;
                List<string> problems = new List<string>();

                foreach (BackupStartupItem x in backup)
                {
                    // Reset per item: a previous item's hive/path must never be
                    // reused for an unknown location/type (wrong-hive write).
                    string keyPath = string.Empty;
                    RegistryKey hive = null;
                    if (x == null || string.IsNullOrWhiteSpace(x.Name) || string.IsNullOrWhiteSpace(x.FileLocation))
                    {
                        skipped++;
                        problems.Add("(unnamed entry): missing name or command");
                        continue;
                    }
                    if (x.RegistryLocation == StartupItemLocation.HKLM.ToString())
                    {
                        hive = Registry.LocalMachine;

                        if (x.StartupType == StartupItemType.Run.ToString())
                        {
                            keyPath = StartupHelper.LocalMachineRun;
                        }
                        else if (x.StartupType == StartupItemType.RunOnce.ToString())
                        {
                            keyPath = StartupHelper.LocalMachineRunOnce;
                        }
                    }
                    else if (x.RegistryLocation == StartupItemLocation.HKLMWoW.ToString())
                    {
                        hive = Registry.LocalMachine;

                        if (x.StartupType == StartupItemType.Run.ToString())
                        {
                            keyPath = StartupHelper.LocalMachineRunWoW;
                        }
                        else if (x.StartupType == StartupItemType.RunOnce.ToString())
                        {
                            keyPath = StartupHelper.LocalMachineRunOnceWow;
                        }
                    }
                    else if (x.RegistryLocation == StartupItemLocation.HKCU.ToString())
                    {
                        hive = Registry.CurrentUser;

                        if (x.StartupType == StartupItemType.Run.ToString())
                        {
                            keyPath = StartupHelper.CurrentUserRun;
                        }
                        else if (x.StartupType == StartupItemType.RunOnce.ToString())
                        {
                            keyPath = StartupHelper.CurrentUserRunOnce;
                        }
                    }

                    if (hive == null || keyPath.Length == 0)
                    {
                        skipped++;
                        problems.Add(x.Name + ": unknown location/type (" +
                            x.RegistryLocation + "/" + x.StartupType + ")");
                        continue;
                    }
                    try
                    {
                        using (RegistryKey key = hive.CreateSubKey(keyPath, true))
                        {
                            if (key == null) throw new InvalidOperationException("Could not open " + keyPath);
                            key.SetValue(x.Name, x.FileLocation, RegistryValueKind.String);
                            object readBack = key.GetValue(x.Name);
                            if (!string.Equals(readBack as string, x.FileLocation, StringComparison.Ordinal))
                                throw new InvalidOperationException("Read-back did not match for " + x.Name);
                        }
                        restored++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        problems.Add(x.Name + ": " + ex.Message);
                        Logger.LogError("StartupRestoreForm.RestoreStartupBackup", ex.Message, ex.StackTrace);
                    }
                }

                bool vn = OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
                string report = string.Format(vn
                    ? "Đã khôi phục {0} mục khởi động. Thất bại: {1}. Bỏ qua: {2}.\nLưu ý: trạng thái bật/tắt trong Task Manager (StartupApproved) không nằm trong bản sao lưu này; mục đã khôi phục sẽ chạy khi đăng nhập trừ khi bạn tắt trong Task Manager."
                    : "Restored {0} startup item(s). Failed: {1}. Skipped: {2}.\nNote: the Task Manager enabled/disabled state (StartupApproved) is not part of this backup; restored items will run at sign-in unless disabled in Task Manager.",
                    restored, failed, skipped);
                if (problems.Count > 0)
                    report += "\n\n" + string.Join("\n", problems.Take(15).ToArray());
                FluentMessageBox.Show(report, this.Text, MessageBoxButtons.OK,
                    failed + skipped == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (failed + skipped == 0) this.Close();
            }
        }
    }
}
