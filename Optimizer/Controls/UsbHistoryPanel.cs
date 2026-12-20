using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Utilities sub-tab: read-only USB device history (USBSTOR + USB
    /// registry enumeration, setupapi.dev.log install timestamps and a
    /// SetupAPI present-device check). Nothing is modified or deleted;
    /// see UsbHistoryHelper for sources and honesty rules, and the
    /// About sub-tab here (first, per the standing rule; Devices
    /// stays the default tab) for the user-facing explanation.
    /// </summary>
    public sealed class UsbHistoryPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        readonly List<UsbHistoryHelper.Entry> _all =
            new List<UsbHistoryHelper.Entry>();
        TextBox _searchBox;
        ComboBox _filterBox;
        PanelUi.BufferedListView _list;
        Label _status;
        Label _note;
        FluentButton _refreshBtn;
        FluentButton _exportBtn;
        bool _busy;
        bool _loadedOnce;

        public UsbHistoryPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            Resize += (s, e) => FitWidths();
            VisibleChanged += (s, e) =>
            {
                // First open only: never scan at app startup.
                if (Visible && !_loadedOnce) RefreshList();
            };
            ApplyTheme(ThemeManager.Current);
        }

        // Long About text: a text box is never re-localized by
        // I18n.Apply, so pick the language directly (EN/VN/zh-Hans).
        static string L3(string en, string vn, string zh)
        {
            LanguageCode lang = OptionsHelper.CurrentOptions != null
                ? OptionsHelper.CurrentOptions.LanguageCode
                : LanguageCode.EN;
            if (lang == LanguageCode.VN) return vn;
            if (lang == LanguageCode.CN) return zh;
            return en;
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));

            TableLayoutPanel devices = PanelUi.Rows(42, 42, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            _refreshBtn = PanelUi.Button(I18n.T("Refresh USB history"), 150,
                ButtonKind.Primary, RefreshList);
            _toolTip.SetToolTip(_refreshBtn, I18n.T(
                "Re-reads the USB registry entries, the setup log and the connected-device list. Read-only - nothing is changed or deleted."));
            Label searchCaption = PanelUi.Label(I18n.T("Search USB devices:"),
                9.5f, Typography.Weight.Regular, true);
            _searchBox = new TextBox {
                Width = Draw.SI(280),
                Height = Draw.SI(30),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _searchBox.TextChanged += (s, e) => ApplyFilter();
            _filterBox = PanelUi.Combo(new[]
            {
                I18n.T("All USB devices"),
                I18n.T("Connected USB devices"),
                I18n.T("Storage only (USBSTOR)")
            }, 0, 230);
            _filterBox.SelectedIndexChanged += (s, e) => ApplyFilter();
            _exportBtn = PanelUi.Button(I18n.T("Export USB history CSV..."), 170,
                ButtonKind.Standard, ExportCsv);
            _exportBtn.Enabled = false;
            bar.Controls.AddRange(new Control[]
                { _refreshBtn, searchCaption, _searchBox, _filterBox, _exportBtn });
            devices.Controls.Add(bar, 0, 0);

            _note = PanelUi.Label(I18n.T(
                "Read-only. Registry keys and logs can be cleared or rotated, so a USB device missing here does not prove it was never connected. Dates come only from the setup log or the registry key's last-modified time - Windows does not record a reliable first/last plugged-in time."),
                9.5f, Typography.Weight.Regular, true);
            devices.Controls.Add(_note, 0, 1);

            _list = PanelUi.ListView(new[]
            {
                I18n.T("USB device"),
                I18n.T("Connected now"),
                I18n.T("Source"),
                "VID:PID",
                I18n.T("Serial / Instance"),
                I18n.T("First in setup log"),
                I18n.T("Last in setup log"),
                I18n.T("Registry key modified"),
                I18n.T("USB Device ID")
            }, new[] { 240, 110, 90, 100, 190, 150, 150, 170, 280 });
            devices.Controls.Add(_list, 0, 2);

            TabPage devicesPage = new TabPage(I18n.T("Devices"));
            devicesPage.Controls.Add(devices);
            TabPage aboutPage = new TabPage(I18n.T("About"));
            TextBox about = PanelUi.LogBox(AboutText());
            aboutPage.Controls.Add(about);

            TableLayoutPanel root = PanelUi.Rows(0, 30);
            // About first (standing rule), Devices landing tab.
            MoonTabs tabs = PanelUi.Tabs(aboutPage, devicesPage);
            tabs.SelectedTab = devicesPage;
            root.Controls.Add(tabs, 0, 0);
            _status = PanelUi.Label(I18n.T(
                "Press Refresh to read the USB device history."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 1);
            Controls.Add(root);
            FitWidths();
        }

        // Keep the search box and the wrapped limitation note inside
        // the visible width at narrow sizes and 125/150% DPI; the
        // toolbar wraps instead of overlapping.
        void FitWidths()
        {
            int available = ClientSize.Width - Draw.SI(40);
            if (available < Draw.SI(240)) available = Draw.SI(240);
            if (_note != null)
                _note.MaximumSize = new System.Drawing.Size(available, 0);
            if (_status != null)
                _status.MaximumSize = new System.Drawing.Size(available, 0);
            if (_searchBox != null)
            {
                int search = ClientSize.Width - Draw.SI(760);
                if (search < Draw.SI(180)) search = Draw.SI(180);
                if (search > Draw.SI(360)) search = Draw.SI(360);
                _searchBox.Width = search;
            }
        }

        void SetStatus(string text)
        {
            PanelUi.Ui(this, () => { _status.Text = text; });
        }

        async void RefreshList()
        {
            if (_busy) return;
            _busy = true;
            _loadedOnce = true;
            PanelUi.Ui(this, () =>
            {
                _refreshBtn.Enabled = false;
                _exportBtn.Enabled = false;
            });
            SetStatus(I18n.T("Reading USB registry entries and setup log..."));
            try
            {
                UsbHistoryHelper.Result result =
                    await Task.Run(() => UsbHistoryHelper.Load());
                PanelUi.Ui(this, () =>
                {
                    _all.Clear();
                    _all.AddRange(result.Entries);
                    ApplyFilter();
                });
                int connected = 0;
                foreach (UsbHistoryHelper.Entry entry in result.Entries)
                    if (entry.Connected == true) connected++;
                string status = string.Format(I18n.T(
                    "{0} USB device(s) found, {1} connected now. Read-only - nothing was changed."),
                    result.Entries.Count, connected);
                if (!result.SetupLogRead)
                    status += " " + I18n.T(
                        "Setup log could not be read, so log dates are empty.");
                if (!result.PresentCheckOk)
                    status += " " + I18n.T(
                        "USB connected state could not be determined.");
                if (!string.IsNullOrEmpty(result.RegistryError))
                    status += " " + I18n.T("USB registry read error:") +
                        " " + result.RegistryError;
                SetStatus(status);
            }
            catch (Exception ex)
            {
                SetStatus(I18n.T("Could not read USB device history:") +
                    " " + ex.Message);
            }
            finally
            {
                _busy = false;
                PanelUi.Ui(this, () =>
                {
                    _refreshBtn.Enabled = true;
                    _exportBtn.Enabled = _all.Count > 0;
                });
            }
        }

        List<UsbHistoryHelper.Entry> Filtered()
        {
            string needle = (_searchBox.Text ?? string.Empty).Trim();
            int mode = _filterBox.SelectedIndex;
            var shown = new List<UsbHistoryHelper.Entry>();
            foreach (UsbHistoryHelper.Entry entry in _all)
            {
                if (mode == 1 && entry.Connected != true) continue;
                if (mode == 2 && entry.Source != "USBSTOR") continue;
                if (needle.Length > 0 && !Matches(entry, needle)) continue;
                shown.Add(entry);
            }
            return shown;
        }

        static bool Matches(UsbHistoryHelper.Entry entry, string needle)
        {
            return Contains(entry.DeviceName, needle) ||
                Contains(entry.DeviceId, needle) ||
                Contains(entry.InstanceId, needle) ||
                Contains(entry.Manufacturer, needle) ||
                Contains(entry.VendorId, needle) ||
                Contains(entry.ProductId, needle) ||
                Contains(entry.Source, needle);
        }

        static bool Contains(string value, string needle)
        {
            return !string.IsNullOrEmpty(value) &&
                value.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void ApplyFilter()
        {
            if (_list == null) return;
            List<UsbHistoryHelper.Entry> shown = Filtered();
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (UsbHistoryHelper.Entry entry in shown)
            {
                ListViewItem item = new ListViewItem(entry.DeviceName);
                item.SubItems.Add(entry.Connected.HasValue
                    ? I18n.T(entry.Connected.Value ? "Yes" : "No")
                    : I18n.T("Unknown"));
                item.SubItems.Add(entry.Source);
                item.SubItems.Add(entry.VendorId.Length > 0
                    ? entry.VendorId + ":" + entry.ProductId
                    : string.Empty);
                item.SubItems.Add(entry.InstanceId);
                item.SubItems.Add(UsbHistoryHelper.FormatDate(entry.FirstInSetupLog));
                item.SubItems.Add(UsbHistoryHelper.FormatDate(entry.LastInSetupLog));
                item.SubItems.Add(UsbHistoryHelper.FormatDate(entry.RegistryKeyModified));
                item.SubItems.Add(entry.DeviceId);
                item.Tag = entry;
                _list.Items.Add(item);
            }
            _list.EndUpdate();
            _exportBtn.Enabled = !_busy && shown.Count > 0;
        }

        void ExportCsv()
        {
            List<UsbHistoryHelper.Entry> shown = Filtered();
            if (shown.Count == 0)
            {
                SetStatus(I18n.T("Nothing to export - refresh USB history first."));
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = I18n.T("Export USB history CSV...");
                dialog.Filter = "CSV (*.csv)|*.csv";
                dialog.FileName = "usb-device-history.csv";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    // UTF-8 with BOM so Excel shows VN/ZH names correctly.
                    File.WriteAllText(dialog.FileName,
                        UsbHistoryHelper.BuildCsv(shown),
                        new UTF8Encoding(true));
                    SetStatus(string.Format(I18n.T(
                        "Exported {0} USB device(s) to {1}"),
                        shown.Count, dialog.FileName));
                }
                catch (Exception ex)
                {
                    SetStatus(I18n.T("USB history export failed:") + " " + ex.Message);
                }
            }
        }

        static string AboutText()
        {
            return L3(
@"USB Device History - About

WHAT THIS TAB SHOWS
A read-only list of USB devices Windows has enumerated on this computer, plus whether each one is connected right now. Use Search to filter by name, serial, VID/PID or device ID; use the drop-down for All / Connected now / Storage only; Export CSV saves the rows currently shown.

WHERE THE DATA COMES FROM
- Registry: HKLM\SYSTEM\CurrentControlSet\Enum\USBSTOR (USB mass-storage devices such as flash drives and external disks) and Enum\USB\VID_xxxx&PID_yyyy (other USB devices). Windows creates these Plug and Play (PnP) device-instance keys when a device is first enumerated. This tab only reads them - it never modifies or deletes registry data.
- Setup log: %SystemRoot%\INF\setupapi.dev.log records device-install sections with timestamps. ""First/Last in setup log"" is the earliest/latest install activity for that device instance found in the current log file.
- Connected now: Windows SetupAPI present-device enumeration (DIGCF_PRESENT), the same mechanism Device Manager uses to tell present devices from phantom (previously installed) ones.

TERMS AND STANDARDS
- VID / PID: the USB Vendor ID and Product ID from the device descriptor. Vendor IDs are assigned by the USB Implementers Forum (USB-IF); the product ID is chosen by the vendor. Together they identify the device model, not the individual unit.
- Serial / Instance: the device instance ID. If the device reports a unique serial number (USB string descriptor), Windows uses it here. If not, Windows generates an ID containing '&' characters, which can change between ports - it is not a hardware serial.
- USBSTOR / mass storage: the USB Mass Storage Class (MSC) defined by USB-IF; storage devices appear under USBSTOR with Ven_/Prod_/Rev_ in the key name.
- Composite devices expose several interfaces (MI_00, MI_01...). They are grouped under the parent device here instead of listed per interface. Root hubs are not listed.

LIMITATIONS - READ BEFORE CONCLUDING ANYTHING
- Windows does not record a reliable first/last plugged-in time. The ""Registry key modified"" column is only when that registry key last changed; log dates only cover the current setupapi.dev.log (it rotates and can be cleared).
- A device missing from this list does NOT prove it was never connected: registry keys may have been deleted, logs cleared, or the device may have been used under a different Windows installation.
- Conversely, a listed device proves enumeration on this Windows installation, not who used it or what was copied.
- Some dates may be empty. Empty means the source had no date - this tab never invents one.",
@"Lịch sử thiết bị USB - Giới thiệu

TAB NÀY HIỂN THỊ GÌ
Danh sách chỉ-đọc các thiết bị USB mà Windows đã nhận diện (enumerate) trên máy này, kèm trạng thái có đang cắm hay không. Dùng Tìm kiếm để lọc theo tên, số sê-ri, VID/PID hoặc Device ID; dùng danh sách thả xuống để chọn Tất cả / Đang kết nối / Chỉ lưu trữ; Xuất CSV lưu các dòng đang hiển thị.

DỮ LIỆU LẤY TỪ ĐÂU
- Registry: HKLM\SYSTEM\CurrentControlSet\Enum\USBSTOR (thiết bị lưu trữ USB như USB flash, ổ cứng rời) và Enum\USB\VID_xxxx&PID_yyyy (thiết bị USB khác). Windows tạo các khóa device-instance Plug and Play (PnP) này khi thiết bị được nhận diện lần đầu. Tab này chỉ đọc - không bao giờ sửa hay xóa dữ liệu registry.
- Nhật ký cài đặt: %SystemRoot%\INF\setupapi.dev.log ghi các mục cài đặt thiết bị kèm thời gian. ""Đầu/Cuối trong nhật ký"" là hoạt động cài đặt sớm nhất/muộn nhất của thiết bị đó tìm thấy trong tệp nhật ký hiện tại.
- Đang kết nối: liệt kê thiết bị hiện diện của Windows SetupAPI (DIGCF_PRESENT), cùng cơ chế Device Manager dùng để phân biệt thiết bị đang cắm với thiết bị ma (đã từng cài).

THUẬT NGỮ VÀ TIÊU CHUẨN
- VID / PID: mã nhà sản xuất (Vendor ID) và mã sản phẩm (Product ID) trong descriptor của thiết bị USB. Vendor ID do USB Implementers Forum (USB-IF) cấp; Product ID do nhà sản xuất chọn. Cặp này xác định mẫu thiết bị, không xác định từng chiếc cụ thể.
- Sê-ri / Instance: mã instance của thiết bị. Nếu thiết bị báo số sê-ri duy nhất (USB string descriptor), Windows dùng số đó. Nếu không, Windows tự sinh mã chứa ký tự '&', có thể thay đổi theo cổng cắm - đó không phải sê-ri phần cứng.
- USBSTOR / lưu trữ: lớp USB Mass Storage Class (MSC) do USB-IF định nghĩa; thiết bị lưu trữ nằm dưới USBSTOR với Ven_/Prod_/Rev_ trong tên khóa.
- Thiết bị composite có nhiều giao diện (MI_00, MI_01...). Ở đây chúng được gộp dưới thiết bị cha thay vì liệt kê từng giao diện. Root hub không được liệt kê.

GIỚI HẠN - ĐỌC TRƯỚC KHI KẾT LUẬN
- Windows không ghi thời gian cắm/rút đầu tiên/cuối cùng một cách đáng tin cậy. Cột ""Khóa registry sửa lần cuối"" chỉ là lúc khóa đó thay đổi gần nhất; ngày trong nhật ký chỉ phủ tệp setupapi.dev.log hiện tại (tệp này xoay vòng và có thể bị xóa).
- Thiết bị không có trong danh sách KHÔNG chứng minh nó chưa từng được cắm: khóa registry có thể đã bị xóa, nhật ký đã bị dọn, hoặc thiết bị đã dùng trên một bản Windows khác.
- Ngược lại, thiết bị có trong danh sách chỉ chứng minh nó đã được nhận diện trên bản Windows này, không cho biết ai đã dùng hay đã chép gì.
- Một số ngày có thể trống. Trống nghĩa là nguồn không có ngày - tab này không bao giờ bịa ngày.",
@"USB 设备历史 - 关于

此选项卡显示什么
只读列出 Windows 在本机上枚举过的 USB 设备，以及每个设备当前是否连接。可用搜索按名称、序列号、VID/PID 或设备 ID 筛选；可用下拉框选择全部 / 当前已连接 / 仅存储设备；导出 CSV 保存当前显示的行。

数据来源
- 注册表：HKLM\SYSTEM\CurrentControlSet\Enum\USBSTOR（U 盘、移动硬盘等 USB 大容量存储设备）和 Enum\USB\VID_xxxx&PID_yyyy（其他 USB 设备）。设备首次枚举时，Windows 会创建这些即插即用 (PnP) 设备实例键。此选项卡只读取，绝不修改或删除注册表数据。
- 安装日志：%SystemRoot%\INF\setupapi.dev.log 记录带时间戳的设备安装段。“日志中最早/最晚”是当前日志文件中该设备实例的最早/最晚安装活动。
- 当前已连接：Windows SetupAPI 在场设备枚举 (DIGCF_PRESENT)，与设备管理器区分在场设备和幻影（曾经安装）设备的机制相同。

术语与标准
- VID / PID：设备描述符中的 USB 厂商 ID 和产品 ID。厂商 ID 由 USB Implementers Forum (USB-IF) 分配；产品 ID 由厂商自选。两者共同标识设备型号，而非单个实物。
- 序列号 / 实例：设备实例 ID。若设备报告唯一序列号（USB 字符串描述符），Windows 会在此使用它；否则 Windows 生成含 '&' 字符的 ID，可能随端口变化，并非硬件序列号。
- USBSTOR / 大容量存储：USB-IF 定义的 USB Mass Storage Class (MSC)；存储设备位于 USBSTOR 下，键名含 Ven_/Prod_/Rev_。
- 复合设备有多个接口 (MI_00、MI_01...)，此处归入父设备，不逐个接口列出。根集线器不列出。

限制 - 得出结论前请先阅读
- Windows 不记录可靠的首次/最后插入时间。“注册表键最后修改”列只是该键最后变更的时间；日志日期仅覆盖当前 setupapi.dev.log（该文件会轮换，也可能被清除）。
- 设备不在列表中并不能证明它从未连接过：注册表键可能已被删除、日志已被清理，或设备曾在另一套 Windows 下使用。
- 反之，列表中的设备只能证明它曾在此 Windows 上枚举，不能证明使用者是谁或复制了什么。
- 某些日期可能为空。为空表示来源没有日期 - 此选项卡绝不编造日期。");
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
