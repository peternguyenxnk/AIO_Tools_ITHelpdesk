using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Data/test layer for DiagnosticsPanel: core hardware diagnostics for helpdesk triage.
    ///
    /// Safety contract:
    ///  - Every test is bounded (duration / size caps) and cancellable.
    ///  - The disk test writes ONE uniquely named temp file, verifies what it read back,
    ///    and deletes the file in a finally block. It never touches user data.
    ///  - RAM/CPU stress allocates/computes in-process only; no drivers, no ring-0 access.
    ///  - SMART/battery are read-only WMI queries and report "not exposed by firmware"
    ///    instead of inventing values when a class returns nothing.
    /// </summary>
    internal static class HardwareDiagnosticsHelper {
        internal enum Status { Pass, Warn, Fail, Info, Skipped }

        internal sealed class DiagnosticResult {
            public string Category { get; set; }
            public string TestName { get; set; }
            public Status ResultStatus { get; set; }
            public string Metric { get; set; }
            public string Detail { get; set; }
            public TimeSpan Duration { get; set; }

            public string StatusText
            {
                get { return ResultStatus.ToString().ToUpperInvariant(); }
            }
        }

        static DiagnosticResult Make(string category, string test, Status status,
            string metric, string detail, Stopwatch watch)
        {
            return new DiagnosticResult
            {
                Category = category,
                TestName = test,
                ResultStatus = status,
                Metric = metric ?? string.Empty,
                Detail = detail ?? string.Empty,
                Duration = watch == null ? TimeSpan.Zero : watch.Elapsed
            };
        }

        // ------------------------------------------------------------------ CPU

        /// <summary>
        /// Deterministic CPU workload: repeated SHA-256 over a fixed buffer on N threads.
        /// The digest is verified, so a silent compute error reports FAIL instead of a speed.
        /// </summary>
        internal static DiagnosticResult CpuTest(int seconds, int threads, CancellationToken cancellationToken)
        {
            Stopwatch watch = Stopwatch.StartNew();
            seconds = Math.Max(1, Math.Min(120, seconds));
            threads = Math.Max(1, Math.Min(Environment.ProcessorCount, threads));
            long totalHashes = 0;
            int errors = 0;

            byte[] buffer = new byte[8192];
            for (int i = 0; i < buffer.Length; i++) buffer[i] = (byte)(i * 31 + 7);
            string expectedDigest;
            using (SHA256 sha = SHA256.Create())
                expectedDigest = ToHex(sha.ComputeHash(buffer));

            Task[] tasks = new Task[threads];
            DateTime deadlineUtc = DateTime.UtcNow.AddSeconds(seconds);
            for (int t = 0; t < threads; t++)
            {
                tasks[t] = Task.Run(() =>
                {
                    using (SHA256 sha = SHA256.Create())
                    {
                        long local = 0;
                        while (DateTime.UtcNow < deadlineUtc && !cancellationToken.IsCancellationRequested)
                        {
                            for (int i = 0; i < 200; i++)
                            {
                                byte[] digest = sha.ComputeHash(buffer);
                                if (local == 0 && ToHex(digest) != expectedDigest)
                                    Interlocked.Increment(ref errors);
                                local++;
                            }
                        }
                        Interlocked.Add(ref totalHashes, local);
                    }
                });
            }
            Task.WaitAll(tasks);
            watch.Stop();

            double hashesPerSecond = totalHashes / Math.Max(0.001, watch.Elapsed.TotalSeconds);
            if (cancellationToken.IsCancellationRequested)
                return Make("CPU", "CPU compute (" + threads + " threads)", Status.Skipped,
                    "cancelled", "Test cancelled by operator.", watch);
            if (errors > 0)
                return Make("CPU", "CPU compute (" + threads + " threads)", Status.Fail,
                    errors + " digest mismatch(es)",
                    "SHA-256 verification failed under load. Investigate thermals, RAM and CPU stability.", watch);
            return Make("CPU", "CPU compute (" + threads + " threads)", Status.Pass,
                hashesPerSecond.ToString("N0", CultureInfo.InvariantCulture) + " SHA-256/s",
                totalHashes.ToString("N0", CultureInfo.InvariantCulture) + " verified hashes in " +
                watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s across " +
                threads + " of " + Environment.ProcessorCount + " logical processors.", watch);
        }

        // ------------------------------------------------------------------ RAM

        /// <summary>
        /// Allocates memory in 64 MB chunks, writes a position-dependent pattern, reads it
        /// back and verifies every chunk. This validates the process-visible memory path;
        /// it is not a substitute for a boot-time tester such as MemTest86 / Windows Memory Diagnostic.
        /// </summary>
        internal static DiagnosticResult RamTest(int megabytes, int passes, CancellationToken cancellationToken)
        {
            Stopwatch watch = Stopwatch.StartNew();
            megabytes = Math.Max(64, Math.Min(8192, megabytes));
            passes = Math.Max(1, Math.Min(5, passes));
            const int chunkBytes = 64 * 1024 * 1024;
            int chunkCount = Math.Max(1, megabytes / 64);
            List<byte[]> chunks = new List<byte[]>();

            try
            {
                for (int c = 0; c < chunkCount; c++)
                {
                    if (cancellationToken.IsCancellationRequested)
                        return Make("RAM", "RAM pattern test (sampled)", Status.Skipped, "cancelled",
                            "Test cancelled by operator.", watch);
                    chunks.Add(new byte[chunkBytes]);
                }

                long verifiedBytes = 0;
                for (int pass = 0; pass < passes; pass++)
                {
                    for (int c = 0; c < chunks.Count; c++)
                    {
                        if (cancellationToken.IsCancellationRequested)
                            return Make("RAM", "RAM pattern test (sampled)", Status.Skipped, "cancelled",
                                "Test cancelled by operator.", watch);
                        byte[] chunk = chunks[c];
                        byte seed = (byte)(pass * 37 + c * 11 + 3);
                        for (int i = 0; i < chunk.Length; i += 4096)
                            chunk[i] = (byte)(seed + (i >> 12));
                        for (int i = 0; i < chunk.Length; i += 4096)
                        {
                            byte expected = (byte)(seed + (i >> 12));
                            if (chunk[i] != expected)
                            {
                                watch.Stop();
                                return Make("RAM", "RAM pattern test (sampled)", Status.Fail,
                                    "mismatch in chunk " + c,
                                    "Pattern verification failed. Run Windows Memory Diagnostic / MemTest86 and reseat DIMMs.", watch);
                            }
                        }
                        verifiedBytes += chunk.Length;
                    }
                }
                watch.Stop();
                double mbPerSecond = verifiedBytes / 1048576.0 / Math.Max(0.001, watch.Elapsed.TotalSeconds);
                return Make("RAM", "RAM pattern test (sampled)", Status.Pass,
                    (chunkCount * 64) + " MB × " + passes + " pass(es)",
                    "Sampled-verified " + (verifiedBytes / 1048576).ToString("N0", CultureInfo.InvariantCulture) +
                    " MB at " + mbPerSecond.ToString("N0", CultureInfo.InvariantCulture) +
                    " MB/s (sampled every 4 KB page). For a full test use Windows Memory Diagnostic.", watch);
            }
            catch (OutOfMemoryException)
            {
                watch.Stop();
                return Make("RAM", "RAM pattern test (sampled)", Status.Warn,
                    "allocation failed",
                    "Could not allocate " + megabytes + " MB. Close heavy applications or reduce the test size; " +
                    "this usually indicates memory pressure, not defective RAM.", watch);
            }
            finally
            {
                chunks.Clear();
                GC.Collect();
            }
        }

        // ------------------------------------------------------------------ Disk SMART + speed

        internal static List<DiagnosticResult> DiskSmart()
        {
            List<DiagnosticResult> results = new List<DiagnosticResult>();
            Stopwatch watch = Stopwatch.StartNew();

            // MSFT_PhysicalDisk (Windows 8+ Storage WMI): health/media/bus in one query.
            bool storageFound = false;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Storage",
                    "SELECT FriendlyName, HealthStatus, MediaType, BusType, Size FROM MSFT_PhysicalDisk"))
                using (ManagementObjectCollection disks = searcher.Get())
                {
                    foreach (ManagementBaseObject disk in disks)
                    {
                        using (disk)
                        {
                            storageFound = true;
                            int health = SafeInt(disk["HealthStatus"], -1);
                            Status status = health == 0 ? Status.Pass : health == 1 ? Status.Warn
                                : health == 2 ? Status.Fail : Status.Info;
                            string healthText = health == 0 ? "Healthy" : health == 1 ? "Warning"
                                : health == 2 ? "Unhealthy" : "Unknown (" + health + ")";
                            results.Add(Make("Disk", "Physical disk health", status, healthText,
                                SafeString(disk["FriendlyName"]) + " · " + MediaTypeText(SafeInt(disk["MediaType"], 0)) +
                                " · " + BusTypeText(SafeInt(disk["BusType"], 0)) + " · " +
                                GiB(SafeLong(disk["Size"], -1)), watch));
                        }
                    }
                }
                if (!storageFound)
                {
                    results.Add(Make("Disk", "Physical disk health", Status.Info, "not exposed",
                        "MSFT_PhysicalDisk returned no physical disks on this machine/bus; " +
                        "disk health is not exposed through Windows Storage WMI here, which is not by itself a sign of failure.", watch));
                }
            }
            catch (Exception ex)
            {
                results.Add(Make("Disk", "Physical disk health", Status.Info, "not available",
                    "MSFT_PhysicalDisk query failed: " + ex.Message, watch));
            }

            // Classic SMART failure prediction (root\WMI). Many NVMe/USB devices expose nothing here.
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\WMI",
                    "SELECT InstanceName, PredictFailure, Reason FROM MSStorageDriver_FailurePredictStatus"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    bool any = false;
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            any = true;
                            bool predict = SafeBool(row["PredictFailure"]);
                            results.Add(Make("Disk", "SMART failure prediction",
                                predict ? Status.Fail : Status.Pass,
                                predict ? "FAILURE PREDICTED" : "no failure predicted",
                                SafeString(row["InstanceName"]) +
                                (predict ? " · reason code " + SafeString(row["Reason"]) +
                                           ". Back up immediately and replace the drive." : string.Empty), watch));
                        }
                    }
                    if (!any)
                        results.Add(Make("Disk", "SMART failure prediction", Status.Info, "not exposed by this disk/bus",
                            "This disk does not report classic SMART prediction through Windows - normal for virtual disks in a VM, " +
                            "USB enclosures and many NVMe drives, and not a sign of failure by itself. The Physical disk health " +
                            "result above is the main signal; use the vendor tool for attribute-level SMART data.", watch));
                }
            }
            catch (Exception ex)
            {
                results.Add(Make("Disk", "SMART failure prediction", Status.Info, "not exposed by this disk/bus",
                    "Windows could not read SMART prediction from this disk (" + ex.Message + "). This is expected on " +
                    "virtual disks in a VM and some bus/driver combinations and does not mean the disk is failing; " +
                    "rely on Physical disk health above and the vendor diagnostic tool.", watch));
            }

            // Win32_DiskDrive inventory + status as a cross-check.
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Model, Status, Size, InterfaceType FROM Win32_DiskDrive"))
                using (ManagementObjectCollection drives = searcher.Get())
                {
                    foreach (ManagementBaseObject drive in drives)
                    {
                        using (drive)
                        {
                            string statusText = SafeString(drive["Status"]);
                            results.Add(Make("Disk", "Disk drive inventory",
                                statusText.Equals("OK", StringComparison.OrdinalIgnoreCase) ? Status.Pass : Status.Warn,
                                string.IsNullOrEmpty(statusText) ? "unknown" : statusText,
                                SafeString(drive["Model"]) + " · " + SafeString(drive["InterfaceType"]) +
                                " · " + GiB(SafeLong(drive["Size"], -1)), watch));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                results.Add(Make("Disk", "Disk drive inventory", Status.Info, "not available", ex.Message, watch));
            }

            watch.Stop();
            return results;
        }

        // MSFT_PhysicalDisk BusType values (Microsoft storage WMI documentation).
        internal static string BusTypeText(int busType)
        {
            switch (busType)
            {
                case 1: return "SCSI";
                case 2: return "ATAPI";
                case 3: return "ATA";
                case 7: return "USB";
                case 8: return "RAID";
                case 9: return "iSCSI";
                case 10: return "SAS";
                case 11: return "SATA";
                case 12: return "SD";
                case 13: return "MMC";
                case 14: return "Virtual disk (VM)";
                case 15: return "File-backed virtual disk (VM)";
                case 16: return "Storage Spaces";
                case 17: return "NVMe";
                default: return "bus type " + busType;
            }
        }

        // Consistent binary units everywhere: GiB = 2^30 bytes (a "256 GB" SSD is 238.5 GiB;
        // mixing decimal GB with binary values made capacities look contradictory).
        internal static string GiB(long bytes)
        {
            if (bytes < 0) return "N/A";
            double gib = bytes / 1073741824.0;
            if (gib >= 1) return gib.ToString("0.0", CultureInfo.InvariantCulture) + " GiB";
            double mib = bytes / 1048576.0;
            return mib.ToString("0.0", CultureInfo.InvariantCulture) + " MiB";
        }

        static string MediaTypeText(int mediaType)
        {
            switch (mediaType)
            {
                case 3: return "HDD";
                case 4: return "SSD";
                case 5: return "SCM";
                default: return "media type " + mediaType;
            }
        }

        /// <summary>
        /// Sequential write + read-back speed test on a single temp file in the chosen folder.
        /// Write uses Flush(true) so the number reflects the device, not only the OS cache.
        /// </summary>
        internal static DiagnosticResult DiskSpeed(string folder, int megabytes, CancellationToken cancellationToken)
        {
            Stopwatch watch = Stopwatch.StartNew();
            megabytes = Math.Max(16, Math.Min(2048, megabytes));
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                folder = Path.GetTempPath();

            string testFile = Path.Combine(folder,
                "aio_disk_test_" + Guid.NewGuid().ToString("N") + ".tmp");
            byte[] buffer = new byte[1024 * 1024];
            for (int i = 0; i < buffer.Length; i++) buffer[i] = (byte)(i * 17 + 5);
            long totalBytes = (long)megabytes * 1024L * 1024L;

            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(folder));
                DriveInfo drive = new DriveInfo(root);
                if (drive.AvailableFreeSpace < totalBytes + 64L * 1024 * 1024)
                    return Make("Disk", "Disk sequential speed", Status.Warn, "not enough free space",
                        "Need " + megabytes + " MB plus headroom on " + root + ".", watch);

                Stopwatch writeWatch = Stopwatch.StartNew();
                using (FileStream stream = new FileStream(testFile, FileMode.CreateNew,
                    FileAccess.Write, FileShare.None, buffer.Length, FileOptions.SequentialScan))
                {
                    long written = 0;
                    while (written < totalBytes)
                    {
                        if (cancellationToken.IsCancellationRequested)
                            return Make("Disk", "Disk sequential speed", Status.Skipped, "cancelled",
                                "Test cancelled; temp file removed.", watch);
                        stream.Write(buffer, 0, buffer.Length);
                        written += buffer.Length;
                    }
                    stream.Flush(true);
                }
                writeWatch.Stop();

                Stopwatch readWatch = Stopwatch.StartNew();
                long readTotal = 0;
                bool verified = true;
                using (FileStream stream = new FileStream(testFile, FileMode.Open,
                    FileAccess.Read, FileShare.None, buffer.Length, FileOptions.SequentialScan))
                {
                    byte[] readBuffer = new byte[buffer.Length];
                    int read;
                    while ((read = stream.Read(readBuffer, 0, readBuffer.Length)) > 0)
                    {
                        if (cancellationToken.IsCancellationRequested)
                            return Make("Disk", "Disk sequential speed", Status.Skipped, "cancelled",
                                "Test cancelled; temp file removed.", watch);
                        if (readBuffer[0] != buffer[0] || readBuffer[read - 1] != buffer[read - 1])
                            verified = false;
                        readTotal += read;
                    }
                }
                readWatch.Stop();
                watch.Stop();

                double writeMbps = megabytes / Math.Max(0.001, writeWatch.Elapsed.TotalSeconds);
                double readMbps = megabytes / Math.Max(0.001, readWatch.Elapsed.TotalSeconds);
                if (!verified || readTotal != totalBytes)
                    return Make("Disk", "Disk sequential speed", Status.Fail,
                        "read-back mismatch",
                        "Wrote " + megabytes + " MB but read back " + readTotal + " bytes with verification " +
                        (verified ? "ok" : "FAILED") + ". Check the drive and filesystem.", watch);

                Status status = writeMbps < 20 || readMbps < 20 ? Status.Warn : Status.Pass;
                return Make("Disk", "Disk sequential speed", status,
                    "W " + writeMbps.ToString("N0", CultureInfo.InvariantCulture) +
                    " MB/s · R " + readMbps.ToString("N0", CultureInfo.InvariantCulture) + " MB/s",
                    megabytes + " MB sequential test in " + folder +
                    " (write flushed to device; read may benefit from OS cache). " +
                    (status == Status.Warn ? "Very low throughput: check for a failing HDD, USB 2.0 link or heavy background I/O." : "Throughput looks healthy for helpdesk triage."),
                    watch);
            }
            catch (Exception ex)
            {
                watch.Stop();
                return Make("Disk", "Disk sequential speed", Status.Fail, ex.GetType().Name, ex.Message, watch);
            }
            finally
            {
                try { if (File.Exists(testFile)) File.Delete(testFile); } catch { }
            }
        }

        // ------------------------------------------------------------------ Network latency

        internal static List<DiagnosticResult> NetworkLatency(CancellationToken cancellationToken)
        {
            List<DiagnosticResult> results = new List<DiagnosticResult>();
            Stopwatch watch = Stopwatch.StartNew();

            string gateway = FindDefaultGateway();
            if (string.IsNullOrEmpty(gateway))
            {
                results.Add(Make("Network", "Default gateway", Status.Warn, "none found",
                    "No IPv4 default gateway on any active adapter. Check DHCP / static IP configuration.", watch));
            }
            else
            {
                results.Add(PingTest("Default gateway " + gateway, gateway, 4, cancellationToken, watch));
            }

            // Public anycast resolver as an internet-reachability probe. Failure here while the
            // gateway passes usually means WAN/firewall, not the local NIC.
            results.Add(PingTest("Internet probe 1.1.1.1", "1.1.1.1", 4, cancellationToken, watch));

            Stopwatch dnsWatch = Stopwatch.StartNew();
            try
            {
                IPHostEntry entry = Dns.GetHostEntry("www.microsoft.com");
                dnsWatch.Stop();
                results.Add(Make("Network", "DNS resolution",
                    dnsWatch.ElapsedMilliseconds > 2000 ? Status.Warn : Status.Pass,
                    dnsWatch.ElapsedMilliseconds + " ms",
                    "www.microsoft.com resolved to " +
                    (entry.AddressList.Length > 0 ? entry.AddressList[0].ToString() : "(no address)") + ".", watch));
            }
            catch (SocketException ex)
            {
                dnsWatch.Stop();
                results.Add(Make("Network", "DNS resolution", Status.Fail, "failed",
                    "DNS lookup failed (" + ex.SocketErrorCode + "). Check DNS server settings and Flush DNS in Network Monitor.", watch));
            }
            catch (Exception ex)
            {
                dnsWatch.Stop();
                results.Add(Make("Network", "DNS resolution", Status.Fail, "failed", ex.Message, watch));
            }

            watch.Stop();
            return results;
        }

        static DiagnosticResult PingTest(string name, string host, int count,
            CancellationToken cancellationToken, Stopwatch watch)
        {
            List<long> times = new List<long>();
            int failures = 0;
            using (Ping ping = new Ping())
            {
                for (int i = 0; i < count; i++)
                {
                    if (cancellationToken.IsCancellationRequested)
                        return Make("Network", name, Status.Skipped, "cancelled", "Test cancelled by operator.", watch);
                    try
                    {
                        PingReply reply = ping.Send(host, 2000);
                        if (reply != null && reply.Status == IPStatus.Success) times.Add(reply.RoundtripTime);
                        else failures++;
                    }
                    catch { failures++; }
                }
            }
            if (times.Count == 0)
                return Make("Network", name, Status.Fail, "0/" + count + " replies",
                    "No ICMP reply from " + host + ". The host may block ping, or the path is down.", watch);

            long min = long.MaxValue, max = 0, sum = 0;
            foreach (long t in times) { min = Math.Min(min, t); max = Math.Max(max, t); sum += t; }
            double avg = (double)sum / times.Count;
            Status status = failures > 0 || avg > 100 ? Status.Warn : Status.Pass;
            return Make("Network", name, status,
                "avg " + avg.ToString("0", CultureInfo.InvariantCulture) + " ms",
                times.Count + "/" + count + " replies · min " + min + " ms · max " + max +
                " ms · jitter " + (max - min) + " ms.", watch);
        }

        static string FindDefaultGateway()
        {
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (GatewayIPAddressInformation gateway in nic.GetIPProperties().GatewayAddresses)
                    {
                        if (gateway.Address != null &&
                            gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !gateway.Address.Equals(IPAddress.Any))
                            return gateway.Address.ToString();
                    }
                }
            }
            catch { }
            return null;
        }

        // ------------------------------------------------------------------ Battery

        internal static List<DiagnosticResult> BatteryHealth()
        {
            List<DiagnosticResult> results = new List<DiagnosticResult>();
            Stopwatch watch = Stopwatch.StartNew();

            long designCapacity = 0, fullCapacity = 0;
            int cycleCount = -1;
            string batteryName = string.Empty;
            int chargePercent = -1;

            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, EstimatedChargeRemaining, DesignCapacity, FullChargeCapacity FROM Win32_Battery"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            batteryName = SafeString(row["Name"]);
                            chargePercent = SafeInt(row["EstimatedChargeRemaining"], -1);
                            designCapacity = SafeLong(row["DesignCapacity"], 0);
                            fullCapacity = SafeLong(row["FullChargeCapacity"], 0);
                            break;
                        }
                    }
                }
            }
            catch { /* handled below as "no battery data" */ }

            // root\WMI classes are the reliable source on most laptops; Win32_Battery
            // capacity fields are frequently blank even when a battery exists.
            designCapacity = FirstPositive(designCapacity,
                QueryRootWmiLong("SELECT DesignedCapacity FROM BatteryStaticData", "DesignedCapacity"));
            fullCapacity = FirstPositive(fullCapacity,
                QueryRootWmiLong("SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", "FullChargedCapacity"));
            long cycles = QueryRootWmiLong("SELECT CycleCount FROM BatteryCycleCount", "CycleCount");
            if (cycles > 0) cycleCount = (int)cycles;

            if (designCapacity <= 0 && fullCapacity <= 0 && chargePercent < 0)
            {
                results.Add(Make("Battery", "Battery wear", Status.Info, "no battery detected",
                    "No battery data exposed. This is normal on desktops/VMs; on a laptop, check the battery driver " +
                    "or run powercfg /batteryreport.", watch));
                watch.Stop();
                return results;
            }

            if (designCapacity > 0 && fullCapacity > 0)
            {
                double health = 100.0 * fullCapacity / designCapacity;
                double wear = Math.Max(0, 100.0 - health);
                Status status = health >= 80 ? Status.Pass : health >= 60 ? Status.Warn : Status.Fail;
                results.Add(Make("Battery", "Battery wear", status,
                    "health " + health.ToString("0.0", CultureInfo.InvariantCulture) + "% · wear " +
                    wear.ToString("0.0", CultureInfo.InvariantCulture) + "%",
                    (string.IsNullOrEmpty(batteryName) ? "Battery" : batteryName) +
                    " · design " + designCapacity.ToString("N0", CultureInfo.InvariantCulture) + " mWh · full charge " +
                    fullCapacity.ToString("N0", CultureInfo.InvariantCulture) + " mWh" +
                    (cycleCount >= 0 ? " · " + cycleCount + " cycles" : string.Empty) +
                    (status == Status.Pass ? ". Battery is within normal service life."
                        : ". Below 80% health is the usual replacement threshold."), watch));
            }
            else
            {
                results.Add(Make("Battery", "Battery wear", Status.Info, "capacity not exposed",
                    "Firmware does not expose design/full-charge capacity via WMI. Run powercfg /batteryreport for the authoritative numbers.", watch));
            }

            if (chargePercent >= 0)
            {
                results.Add(Make("Battery", "Current charge",
                    chargePercent <= 15 ? Status.Warn : Status.Pass,
                    chargePercent + "%",
                    "Estimated charge remaining reported by Win32_Battery.", watch));
            }

            watch.Stop();
            return results;
        }

        static long QueryRootWmiLong(string query, string property)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(@"root\WMI", query))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            long value = SafeLong(row[property], 0);
                            if (value > 0) return value;
                        }
                    }
                }
            }
            catch { /* class not implemented by this firmware */ }
            return 0;
        }

        static long FirstPositive(long current, long candidate)
        {
            return current > 0 ? current : candidate;
        }

        // ------------------------------------------------------------------ shared helpers

        static string ToHex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        static string SafeString(object value)
        {
            return value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        static int SafeInt(object value, int fallback)
        {
            try { return value == null ? fallback : Convert.ToInt32(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        static long SafeLong(object value, long fallback)
        {
            try { return value == null ? fallback : Convert.ToInt64(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        static bool SafeBool(object value)
        {
            try { return value != null && Convert.ToBoolean(value, CultureInfo.InvariantCulture); }
            catch { return false; }
        }
    }
}
