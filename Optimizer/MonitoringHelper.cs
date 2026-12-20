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
    /// Central monitoring agent (1.1): collects hardware, installed
    /// software and Windows/Office license status and POSTs JSON to
    /// the ingestion API that feeds PostgreSQL + Grafana. Off until
    /// configured. Only the last 5 characters of product keys are
    /// sent. Token is stored with DPAPI, never logged.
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

        internal static Settings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    Settings s = JsonConvert.DeserializeObject<Settings>(
                        File.ReadAllText(SettingsPath));
                    if (s != null) return s;
                }
            }
            catch { }
            return new Settings
            {
                Endpoint = "http://10.10.10.10:8088/api/v1/inventory",
                GrafanaUrl = "http://10.10.10.10:3000",
                Group = "default",
                AgentId = Guid.NewGuid().ToString(),
                IntervalMinutes = 60
            };
        }

        internal static Result Save(string endpoint, string grafanaUrl,
            string group, string token, bool enabled, int interval)
        {
            Uri uri;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https"))
                return Result.Failure("Endpoint must be an http/https URL, " +
                    "for example http://192.168.1.10:8088/api/v1/inventory");
            Settings s = Load();
            s.Endpoint = endpoint.Trim();
            s.GrafanaUrl = (grafanaUrl ?? string.Empty).Trim();
            s.Group = string.IsNullOrWhiteSpace(group)
                ? "default" : group.Trim();
            s.Enabled = enabled;
            s.IntervalMinutes = Math.Max(5, interval);
            if (!string.IsNullOrEmpty(token))
                s.TokenProtected = Convert.ToBase64String(
                    ProtectedData.Protect(
                        Encoding.UTF8.GetBytes(token), null,
                        DataProtectionScope.CurrentUser));
            try
            {
                Directory.CreateDirectory(
                    Path.GetDirectoryName(SettingsPath));
                File.WriteAllText(SettingsPath,
                    JsonConvert.SerializeObject(s, Formatting.Indented));
            }
            catch (Exception ex)
            {
                return Result.Failure("Could not save settings: " +
                    ex.Message);
            }
            AuditChainHelper.Append("MonitoringSettings",
                "endpoint=" + s.Endpoint + " enabled=" + s.Enabled);
            return Result.Success("Monitoring settings saved. Agent ID " +
                s.AgentId + ". Token stored with DPAPI for this user." +
                (uri.Scheme == "http"
                    ? " Warning: HTTP sends inventory and token without " +
                      "encryption; use only on a trusted LAN or switch " +
                      "to HTTPS."
                    : string.Empty));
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

        internal static Result SendNow()
        {
            Settings s = Load();
            string token = Token(s);
            if (string.IsNullOrEmpty(token))
                return Result.Failure("No API token saved yet. Enter " +
                    "the token from server/.env (INGEST_TOKEN) and Save.");
            JObject payload = BuildPayload(s);
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    client.DefaultRequestHeaders.Authorization =
                        new AuthenticationHeaderValue("Bearer", token);
                    using (StringContent content = new StringContent(
                        payload.ToString(), Encoding.UTF8,
                        "application/json"))
                    using (HttpResponseMessage response =
                        client.PostAsync(s.Endpoint, content).Result)
                    {
                        string body = response.Content
                            .ReadAsStringAsync().Result;
                        s.LastSentUtc = DateTime.UtcNow.ToString("o");
                        s.LastResult = (int)response.StatusCode + " " +
                            response.ReasonPhrase;
                        File.WriteAllText(SettingsPath,
                            JsonConvert.SerializeObject(s,
                                Formatting.Indented));
                        AuditChainHelper.Append("MonitoringSend",
                            s.LastResult);
                        return response.IsSuccessStatusCode
                            ? Result.Success("Sent inventory to " +
                                s.Endpoint + ". Server replied " +
                                s.LastResult + ": " + body +
                                " Open Grafana to see this machine.")
                            : Result.Failure("Server rejected the " +
                                "payload: " + s.LastResult + " " + body);
                    }
                }
            }
            catch (Exception ex)
            {
                Exception inner = ex.InnerException ?? ex;
                return Result.Failure("Could not reach " + s.Endpoint +
                    ": " + inner.Message + " Check the server IP, " +
                    "port 8088, firewall and that docker compose is up.");
            }
        }

        internal static Result OpenGrafana()
        {
            Settings s = Load();
            if (string.IsNullOrWhiteSpace(s.GrafanaUrl))
                return Result.Failure("Grafana URL is empty.");
            try
            {
                Process.Start(new ProcessStartInfo(s.GrafanaUrl)
                { UseShellExecute = true });
                return Result.Success("Opened Grafana: " + s.GrafanaUrl);
            }
            catch (Exception ex)
            {
                return Result.Failure("Could not open Grafana: " +
                    ex.Message);
            }
        }

        static JObject BuildPayload(Settings s)
        {
            JObject root = new JObject
            {
                ["schemaVersion"] = 1,
                ["eventId"] = Guid.NewGuid().ToString(),
                ["sentAtUtc"] = DateTime.UtcNow.ToString("o"),
                ["agentVersion"] = "1.1.0"
            };
            JObject device = new JObject
            {
                ["agentId"] = s.AgentId,
                ["hostname"] = Environment.MachineName,
                ["group"] = s.Group,
                ["loggedOnUser"] = Environment.UserName,
                ["ipAddresses"] = IpAddresses()
            };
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
                device["serialNumber"] = Text(o, "SerialNumber");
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
                    ["serialNumber"] = Text(o, "SerialNumber"),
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
                            array.Add(ip.Address.ToString());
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
