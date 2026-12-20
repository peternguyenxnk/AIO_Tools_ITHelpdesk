using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.ServiceProcess;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Central monitoring (1.1, Phase C): collects hardware,
    /// installed software and Windows/Office license status and
    /// POSTs JSON to an ingestion API that feeds Grafana.
    /// Safety rules: no server address is built in (blank default),
    /// HTTPS is required (plain HTTP is rejected, localhost too),
    /// sending is manual only (default off, no auto-send, no
    /// scheduler), the payload preview is exactly what is sent,
    /// serial numbers and IP addresses are masked in the payload
    /// itself, only the last 5 characters of product keys are
    /// sent, and the API token is stored with DPAPI (current user)
    /// and never logged, shown or included in the payload.
    /// </summary>
    internal static class MonitoringHelper {
        internal sealed class Result {
            internal bool Ok;
            internal string Message;
            internal static Result Success(string m)
            { return new Result { Ok = true, Message = m }; }
            internal static Result Failure(string m)
            { return new Result { Ok = false, Message = m }; }
        }

        internal sealed class Settings {
            public string Endpoint { get; set; }
            public string GrafanaUrl { get; set; }
            public string Group { get; set; }
            public string AgentId { get; set; }
            public string TokenProtected { get; set; }
            public bool Enabled { get; set; }
            public int IntervalMinutes { get; set; }
            public string LastSentUtc { get; set; }
            public string LastResult { get; set; }
        }

        static string SettingsPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.CommonApplicationData),
                    "AIO Tools IT Helpdesk", "monitoring.json");
            }
        }

        // Blank defaults: no internal/server address ships in the
        // app, monitoring is off and nothing is ever sent until the
        // user enters an HTTPS endpoint, saves, previews and
        // confirms a manual send.
        internal static Settings DefaultSettings()
        {
            return new Settings
            {
                Endpoint = string.Empty,
                GrafanaUrl = string.Empty,
                Group = "default",
                AgentId = Guid.NewGuid().ToString(),
                TokenProtected = null,
                Enabled = false,
                IntervalMinutes = 60
            };
        }

        internal static Settings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    Settings s = JsonConvert.DeserializeObject<Settings>(
                        File.ReadAllText(SettingsPath));
                    if (s != null)
                    {
                        // Never surface a legacy/plain-HTTP address
                        // (including any pre-Phase-C built-in one):
                        // an endpoint that fails validation is
                        // treated as not configured.
                        string ignored;
                        if (!ValidateHttpsUrl(s.Endpoint, out ignored))
                            s.Endpoint = string.Empty;
                        if (!string.IsNullOrWhiteSpace(s.GrafanaUrl) &&
                            !ValidateHttpsUrl(s.GrafanaUrl, out ignored))
                            s.GrafanaUrl = string.Empty;
                        if (string.IsNullOrWhiteSpace(s.AgentId))
                            s.AgentId = Guid.NewGuid().ToString();
                        if (string.IsNullOrWhiteSpace(s.Group))
                            s.Group = "default";
                        // Manual send only in this version.
                        s.Enabled = false;
                        return s;
                    }
                }
            }
            catch { }
            return DefaultSettings();
        }

        // HTTPS only, no exceptions: plain HTTP (even localhost)
        // would expose the inventory and the bearer token. URLs
        // with embedded credentials or fragments are refused so a
        // secret can never ride inside the saved address.
        internal static bool ValidateHttpsUrl(string url,
            out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(url))
            {
                error = "URL is empty.";
                return false;
            }
            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri) ||
                string.IsNullOrEmpty(uri.Host))
            {
                error = "Enter a complete URL, for example " +
                    "https://monitor.example.com/api/v1/inventory";
                return false;
            }
            if (uri.Scheme != Uri.UriSchemeHttps)
            {
                error = "HTTPS is required. Plain HTTP is rejected " +
                    "(including localhost) because it would send " +
                    "the inventory and API token unencrypted.";
                return false;
            }
            if (!string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Fragment))
            {
                error = "URL must not contain a user name, " +
                    "password or #fragment.";
                return false;
            }
            return true;
        }

        internal static Result Save(string endpoint, string grafanaUrl,
            string group, string token)
        {
            string error;
            if (!ValidateHttpsUrl(endpoint, out error))
                return Result.Failure("Ingestion API endpoint: " +
                    error + " Nothing was saved.");
            if (!string.IsNullOrWhiteSpace(grafanaUrl) &&
                !ValidateHttpsUrl(grafanaUrl, out error))
                return Result.Failure("Grafana URL: " + error +
                    " Nothing was saved.");
            Settings s = Load();
            s.Endpoint = endpoint.Trim();
            s.GrafanaUrl = (grafanaUrl ?? string.Empty).Trim();
            s.Group = string.IsNullOrWhiteSpace(group)
                ? "default" : group.Trim();
            // No scheduler exists yet: saving never enables
            // automatic sending.
            s.Enabled = false;
            if (!string.IsNullOrEmpty(token))
                s.TokenProtected = Convert.ToBase64String(
                    ProtectedData.Protect(
                        Encoding.UTF8.GetBytes(token), null,
                        DataProtectionScope.CurrentUser));
            Result written = WriteSettings(s);
            if (!written.Ok) return written;
            // Audit host only: never the token, never the payload.
            AuditChainHelper.Append("MonitoringSettings",
                "host=" + new Uri(s.Endpoint).Host +
                " manualSendOnly=true");
            return Result.Success("Monitoring settings saved. " +
                "Agent ID " + s.AgentId + ". The API token is " +
                "stored encrypted with DPAPI for this Windows " +
                "user and is never shown or logged. Nothing is " +
                "sent automatically; use Preview Payload, then " +
                "Send Now and confirm.");
        }

        static Result WriteSettings(Settings s)
        {
            try
            {
                Directory.CreateDirectory(
                    Path.GetDirectoryName(SettingsPath));
                File.WriteAllText(SettingsPath,
                    JsonConvert.SerializeObject(s,
                        Formatting.Indented));
                return Result.Success(string.Empty);
            }
            catch (Exception ex)
            {
                return Result.Failure("Could not save settings: " +
                    ex.Message);
            }
        }

        internal static Result DeleteConfig()
        {
            try
            {
                bool existed = File.Exists(SettingsPath);
                if (existed) File.Delete(SettingsPath);
                AuditChainHelper.Append("MonitoringSettingsDeleted",
                    "existed=" + existed);
                return Result.Success(existed
                    ? "Saved monitoring configuration deleted, " +
                      "including the DPAPI-encrypted token. " +
                      "Nothing will be sent."
                    : "No saved monitoring configuration existed. " +
                      "Nothing will be sent.");
            }
            catch (Exception ex)
            {
                return Result.Failure("Could not delete the " +
                    "monitoring configuration: " + ex.Message);
            }
        }

        internal static bool HasSavedToken()
        {
            return !string.IsNullOrEmpty(Token(Load()));
        }

        static string Token(Settings s)
        {
            try
            {
                if (string.IsNullOrEmpty(s.TokenProtected)) return null;
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(
                    Convert.FromBase64String(s.TokenProtected), null,
                    DataProtectionScope.CurrentUser));
            }
            catch { return null; }
        }

        internal static string PreviewPayload()
        {
            return BuildPayload(Load()).ToString(Formatting.Indented);
        }

        internal const int SendTimeoutSeconds = 30;

        // Manual send only. The caller (panel) must have shown a
        // confirmation first; this method re-validates everything
        // so a tampered/legacy config can never downgrade to HTTP.
        internal static Result SendNow()
        {
            Settings s = Load();
            string error;
            if (!ValidateHttpsUrl(s.Endpoint, out error))
                return Result.Failure("Not sent. " + error +
                    " Enter an HTTPS endpoint and Save first.");
            string token = Token(s);
            if (string.IsNullOrEmpty(token))
                return Result.Failure("Not sent. No API token is " +
                    "saved yet. Enter the token issued by your " +
                    "monitoring server and Save first.");
            JObject payload = BuildPayload(s);
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    client.Timeout =
                        TimeSpan.FromSeconds(SendTimeoutSeconds);
                    client.DefaultRequestHeaders.Authorization =
                        new AuthenticationHeaderValue("Bearer", token);
                    using (StringContent content = new StringContent(
                        payload.ToString(), Encoding.UTF8,
                        "application/json"))
                    using (HttpResponseMessage response =
                        client.PostAsync(s.Endpoint, content).Result)
                    {
                        string body = Redact(response.Content
                            .ReadAsStringAsync().Result, token);
                        if (body.Length > 500)
                            body = body.Substring(0, 500) + "...";
                        s.LastSentUtc = DateTime.UtcNow.ToString("o");
                        s.LastResult = (int)response.StatusCode + " " +
                            response.ReasonPhrase;
                        WriteSettings(s);
                        AuditChainHelper.Append("MonitoringSend",
                            "host=" + new Uri(s.Endpoint).Host +
                            " result=" + s.LastResult);
                        return response.IsSuccessStatusCode
                            ? Result.Success("Sent inventory to " +
                                s.Endpoint + ". Server replied " +
                                s.LastResult +
                                (body.Length > 0 ? ": " + body : "") +
                                " Open Grafana to see this machine.")
                            : Result.Failure("Server rejected the " +
                                "payload: " + s.LastResult +
                                (body.Length > 0 ? " " + body : "") +
                                " Check the endpoint path and token " +
                                "on the server; nothing else was sent.");
                    }
                }
            }
            catch (Exception ex)
            {
                Exception inner = Unwrap(ex);
                bool timeout = inner is System.Threading.Tasks
                        .TaskCanceledException ||
                    inner is System.TimeoutException;
                AuditChainHelper.Append("MonitoringSendFailed",
                    "host=" + new Uri(s.Endpoint).Host +
                    " error=" + inner.GetType().Name);
                return Result.Failure(timeout
                    ? "Not sent: the server did not answer within " +
                      SendTimeoutSeconds + " seconds (timeout). " +
                      "Check the HTTPS address, firewall and that " +
                      "the monitoring server is running."
                    : "Could not reach " + s.Endpoint + ": " +
                      Redact(inner.Message, token) +
                      " Check the HTTPS address, firewall, TLS " +
                      "certificate and that the monitoring server " +
                      "is running.");
            }
        }

        // HttpClient .Result wraps failures in AggregateException;
        // unwrap so timeout vs connection errors stay honest.
        static Exception Unwrap(Exception ex)
        {
            AggregateException agg = ex as AggregateException;
            if (agg != null && agg.InnerExceptions.Count > 0)
                return Unwrap(agg.InnerExceptions[0]);
            return ex;
        }

        // The token must never reach the screen, a log or the
        // audit chain, even if a server echoes it back.
        internal static string Redact(string text, string secret)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (string.IsNullOrEmpty(secret)) return text;
            return text.Replace(secret, "***");
        }

        internal static Result OpenGrafana()
        {
            Settings s = Load();
            string error;
            if (!ValidateHttpsUrl(s.GrafanaUrl, out error))
                return Result.Failure("Grafana not opened. " +
                    (string.IsNullOrWhiteSpace(s.GrafanaUrl)
                        ? "Grafana URL is empty; enter an HTTPS " +
                          "Grafana URL and Save first."
                        : error));
            try
            {
                Process.Start(new ProcessStartInfo(s.GrafanaUrl)
                { UseShellExecute = true });
                return Result.Success("Opened Grafana: " +
                    s.GrafanaUrl);
            }
            catch (Exception ex)
            {
                return Result.Failure("Could not open Grafana: " +
                    ex.Message);
            }
        }

        // Privacy masking, applied inside the payload itself so
        // the preview is exactly what leaves this PC: serials keep
        // only the last 4 characters, IPv4 keeps the first three
        // octets, IPv6 keeps the first two groups.
        internal static string MaskSerial(string serial)
        {
            if (string.IsNullOrWhiteSpace(serial)) return null;
            string value = serial.Trim();
            if (value.Length <= 4) return "****";
            return "****" + value.Substring(value.Length - 4);
        }

        internal static string MaskIp(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip)) return "***";
            string value = ip.Trim();
            string[] v4 = value.Split('.');
            if (v4.Length == 4)
                return v4[0] + "." + v4[1] + "." + v4[2] + ".*";
            if (value.Contains(":"))
            {
                string[] v6 = value.Split(':');
                return v6[0] + ":" +
                    (v6.Length > 1 ? v6[1] : string.Empty) + ":*:*";
            }
            return "***";
        }

        // Payload skeleton (no token field ever). BuildPayload
        // fills the inventory sections into this shape.
        internal static JObject SkeletonPayload(Settings s)
        {
            JObject root = new JObject
            {
                ["schemaVersion"] = 1,
                ["eventId"] = Guid.NewGuid().ToString(),
                ["sentAtUtc"] = DateTime.UtcNow.ToString("o"),
                ["agentVersion"] = "1.1.0"
            };
            root["device"] = new JObject
            {
                ["agentId"] = s.AgentId,
                ["hostname"] = Environment.MachineName,
                ["group"] = s.Group,
                ["loggedOnUser"] = Environment.UserName,
                ["ipAddresses"] = IpAddresses()
            };
            return root;
        }

        static JObject BuildPayload(Settings s)
        {
            JObject root = SkeletonPayload(s);
            JObject device = (JObject)root["device"];
            foreach (ManagementObject o in Query(
                "SELECT Manufacturer, Model, TotalPhysicalMemory " +
                "FROM Win32_ComputerSystem"))
            {
                device["manufacturer"] = Text(o, "Manufacturer");
                device["model"] = Text(o, "Model");
                device["totalRamBytes"] = Number(o, "TotalPhysicalMemory");
            }
            foreach (ManagementObject o in Query(
                "SELECT SerialNumber FROM Win32_BIOS"))
                device["serialNumber"] =
                    MaskSerial(Text(o, "SerialNumber"));
            root["device"] = device;

            JObject os = new JObject();
            foreach (ManagementObject o in Query(
                "SELECT Caption, Version, BuildNumber, OSArchitecture, " +
                "LastBootUpTime FROM Win32_OperatingSystem"))
            {
                os["caption"] = Text(o, "Caption");
                os["version"] = Text(o, "Version");
                os["build"] = Text(o, "BuildNumber");
                os["architecture"] = Text(o, "OSArchitecture");
                os["lastBootUtc"] = WmiDate(Text(o, "LastBootUpTime"));
            }
            root["os"] = os;

            JObject hardware = new JObject();
            JArray cpus = new JArray();
            foreach (ManagementObject o in Query(
                "SELECT Name, NumberOfCores, NumberOfLogicalProcessors " +
                "FROM Win32_Processor"))
                cpus.Add(new JObject
                {
                    ["name"] = Text(o, "Name"),
                    ["cores"] = Number(o, "NumberOfCores"),
                    ["threads"] = Number(o, "NumberOfLogicalProcessors")
                });
            hardware["cpu"] = cpus;
            JArray ram = new JArray();
            foreach (ManagementObject o in Query(
                "SELECT Capacity, Speed, Manufacturer, PartNumber, " +
                "DeviceLocator FROM Win32_PhysicalMemory"))
                ram.Add(new JObject
                {
                    ["capacityBytes"] = Number(o, "Capacity"),
                    ["speedMhz"] = Number(o, "Speed"),
                    ["manufacturer"] = Text(o, "Manufacturer"),
                    ["partNumber"] = Text(o, "PartNumber"),
                    ["slot"] = Text(o, "DeviceLocator")
                });
            hardware["ramSticks"] = ram;
            JArray disks = new JArray();
            foreach (ManagementObject o in Query(
                "SELECT Model, Size, SerialNumber, InterfaceType " +
                "FROM Win32_DiskDrive"))
                disks.Add(new JObject
                {
                    ["model"] = Text(o, "Model"),
                    ["sizeBytes"] = Number(o, "Size"),
                    ["serialNumber"] =
                        MaskSerial(Text(o, "SerialNumber")),
                    ["interface"] = Text(o, "InterfaceType")
                });
            hardware["disks"] = disks;
            JArray gpus = new JArray();
            foreach (ManagementObject o in Query(
                "SELECT Name, AdapterRAM, DriverVersion " +
                "FROM Win32_VideoController"))
                gpus.Add(new JObject
                {
                    ["name"] = Text(o, "Name"),
                    ["adapterRamBytes"] = Number(o, "AdapterRAM"),
                    ["driverVersion"] = Text(o, "DriverVersion")
                });
            hardware["gpu"] = gpus;
            root["hardware"] = hardware;

            root["software"] = Software();
            root["licenses"] = Licenses();

            JArray volumes = new JArray();
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (!drive.IsReady) continue;
                    volumes.Add(new JObject
                    {
                        ["name"] = drive.Name,
                        ["totalBytes"] = drive.TotalSize,
                        ["freeBytes"] = drive.AvailableFreeSpace
                    });
                }
                catch { }
            }
            root["metrics"] = new JObject
            {
                ["uptimeHours"] = Math.Round(
                    TimeSpan.FromMilliseconds(Environment.TickCount)
                        .TotalHours, 1),
                ["pendingReboot"] = PendingReboot(),
                ["printSpooler"] = ServiceState("Spooler"),
                ["volumes"] = volumes
            };
            return root;
        }

        static JArray Software()
        {
            Dictionary<string, JObject> found =
                new Dictionary<string, JObject>(
                    StringComparer.OrdinalIgnoreCase);
            string[] roots =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            foreach (RegistryKey hive in new[]
                { Registry.LocalMachine, Registry.CurrentUser })
            foreach (string rootPath in roots)
            {
                try
                {
                    using (RegistryKey root = hive.OpenSubKey(rootPath))
                    {
                        if (root == null) continue;
                        foreach (string subName in root.GetSubKeyNames())
                        using (RegistryKey sub = root.OpenSubKey(subName))
                        {
                            if (sub == null) continue;
                            string name = sub.GetValue("DisplayName")
                                as string;
                            if (string.IsNullOrWhiteSpace(name)) continue;
                            if (Convert.ToInt32(
                                    sub.GetValue("SystemComponent") ?? 0)
                                == 1) continue;
                            string version = sub.GetValue(
                                "DisplayVersion") as string;
                            string key = name + "|" + version;
                            if (found.ContainsKey(key)) continue;
                            found[key] = new JObject
                            {
                                ["name"] = name.Trim(),
                                ["version"] = version,
                                ["publisher"] = sub.GetValue("Publisher")
                                    as string,
                                ["installDate"] = sub.GetValue(
                                    "InstallDate") as string
                            };
                        }
                    }
                }
                catch { }
            }
            JArray array = new JArray();
            foreach (JObject item in found.Values) array.Add(item);
            return array;
        }

        static JArray Licenses()
        {
            JArray array = new JArray();
            foreach (ManagementObject o in Query(
                "SELECT Name, Description, LicenseStatus, " +
                "PartialProductKey FROM SoftwareLicensingProduct " +
                "WHERE PartialProductKey IS NOT NULL"))
            {
                int status = (int)Number(o, "LicenseStatus");
                array.Add(new JObject
                {
                    ["product"] = Text(o, "Name"),
                    ["description"] = Text(o, "Description"),
                    ["licenseStatus"] = status,
                    ["licenseStatusText"] = LicenseStatusText(status),
                    ["partialKeyLast5"] = Text(o, "PartialProductKey")
                });
            }
            return array;
        }

        static string LicenseStatusText(int status)
        {
            switch (status)
            {
                case 0: return "Unlicensed";
                case 1: return "Licensed";
                case 2: return "OOB grace";
                case 3: return "OOT grace";
                case 4: return "Non-genuine grace";
                case 5: return "Notification";
                case 6: return "Extended grace";
                default: return "Unknown";
            }
        }

        static bool PendingReboot()
        {
            string[] paths =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"
            };
            foreach (string path in paths)
            {
                try
                {
                    using (RegistryKey key =
                        Registry.LocalMachine.OpenSubKey(path))
                        if (key != null) return true;
                }
                catch { }
            }
            return false;
        }

        static string ServiceState(string name)
        {
            try
            {
                using (ServiceController c = new ServiceController(name))
                    return c.Status.ToString();
            }
            catch { return "Unknown"; }
        }

        static JArray IpAddresses()
        {
            JArray array = new JArray();
            try
            {
                foreach (NetworkInterface nic in
                    NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up)
                        continue;
                    foreach (UnicastIPAddressInformation ip in
                        nic.GetIPProperties().UnicastAddresses)
                        if (ip.Address.AddressFamily ==
                            System.Net.Sockets.AddressFamily.InterNetwork)
                            array.Add(MaskIp(ip.Address.ToString()));
                }
            }
            catch { }
            return array;
        }

        static IEnumerable<ManagementObject> Query(string wql)
        {
            List<ManagementObject> results =
                new List<ManagementObject>();
            try
            {
                using (ManagementObjectSearcher searcher =
                    new ManagementObjectSearcher(wql))
                using (ManagementObjectCollection collection =
                    searcher.Get())
                    foreach (ManagementObject item in collection)
                        results.Add(item);
            }
            catch { }
            return results;
        }

        static string Text(ManagementObject o, string property)
        {
            try
            {
                object value = o[property];
                return value == null ? null : value.ToString().Trim();
            }
            catch { return null; }
        }

        static long Number(ManagementObject o, string property)
        {
            try
            {
                object value = o[property];
                return value == null ? 0 : Convert.ToInt64(value);
            }
            catch { return 0; }
        }

        static string WmiDate(string value)
        {
            try
            {
                return ManagementDateTimeConverter.ToDateTime(value)
                    .ToUniversalTime().ToString("o");
            }
            catch { return value; }
        }
    }
}
