using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using Newtonsoft.Json;

namespace Optimizer {
    /// <summary>
    /// Encrypted Wi-Fi profile export/import (Remaining Batch R3,
    /// WAITING_LIST section 5). Replaces plaintext-by-default thinking:
    /// passwords are included ONLY on explicit opt-in, and the export file
    /// is always encrypted. The old plaintext XML backup stays available in
    /// the panel behind an explicit warning for compatibility.
    ///
    /// How profiles are obtained/restored (Microsoft Learn, netsh wlan):
    ///   netsh wlan export profile folder="&lt;dir&gt;" [key=clear]
    ///   netsh wlan add profile filename="&lt;file.xml&gt;" user=current
    /// Without key=clear the XML key material stays machine-encrypted and
    /// is NOT portable to another PC; with key=clear (opt-in only) the XML
    /// contains the plaintext key, which is why it only ever exists inside
    /// the encrypted container and a short-lived temp folder that is
    /// deleted in a finally block. Processes are started directly
    /// (UseShellExecute=false in DeviceDriverHelper.RunProcessAsync), never
    /// through a shell, and paths are quoted.
    ///
    /// Container format "AIOWIFI1" (passphrase mode), all integers
    /// little-endian:
    ///   magic        8 bytes  ASCII "AIOWIFI1"
    ///   iterations   int32    PBKDF2 iteration count (600000)
    ///   salt         16 bytes random
    ///   iv           16 bytes random
    ///   hmac         32 bytes HMAC-SHA256(macKey, magic|iterations|salt|iv|ciphertext)
    ///   ciphertext   rest     AES-256-CBC/PKCS7(encKey, iv, payloadZip)
    /// Keys: Rfc2898DeriveBytes(passphrase, salt, iterations,
    /// HashAlgorithmName.SHA256) - the HashAlgorithmName constructors were
    /// added in .NET Framework 4.7.2, so they exist on this app's 4.8
    /// target. GetBytes(64) is split into encKey(32) + macKey(32).
    /// Encrypt-then-MAC: import verifies the HMAC (fixed-time compare)
    /// before decrypting, so a wrong passphrase or tampered file fails
    /// closed with one generic error.
    ///
    /// Container format "AIOWIFID" (DPAPI mode): magic 8 bytes, then
    /// ProtectedData.Protect(payloadZip, entropy, CurrentUser). DPAPI
    /// CurrentUser blobs only decrypt for the same Windows user on the
    /// same machine - labelled as such in the UI; use passphrase mode to
    /// move profiles to another PC.
    ///
    /// Payload: a ZIP (System.IO.Compression) holding manifest.json
    /// (SSID + authentication + includePasswords flag, never key material)
    /// plus one netsh WLAN profile XML per profile.
    ///
    /// Audit: export/import append to AuditChainHelper with counts and the
    /// include-passwords flag only - never SSID passwords, passphrases, or
    /// file contents.
    /// </summary>
    internal static class WifiEncryptedExportHelper {
        internal const int Pbkdf2Iterations = 600000;
        const int SaltBytes = 16;
        const int IvBytes = 16;
        const int HmacBytes = 32;
        static readonly byte[] MagicPassphrase = Encoding.ASCII.GetBytes("AIOWIFI1");
        static readonly byte[] MagicDpapi = Encoding.ASCII.GetBytes("AIOWIFID");
        static readonly byte[] DpapiEntropy =
            Encoding.UTF8.GetBytes("AIO_Tools_ITHelpdesk.WifiExport.v1");

        internal sealed class ExportManifest {
            [JsonProperty("format")] public string Format { get; set; } = "aio-wifi-export";
            [JsonProperty("version")] public int Version { get; set; } = 1;
            [JsonProperty("createdUtc")] public string CreatedUtc { get; set; }
            [JsonProperty("machine")] public string Machine { get; set; }
            [JsonProperty("includePasswords")] public bool IncludePasswords { get; set; }
            [JsonProperty("profiles")] public List<ManifestProfile> Profiles { get; set; }
                = new List<ManifestProfile>();
        }

        internal sealed class ManifestProfile {
            [JsonProperty("ssid")] public string Ssid { get; set; }
            [JsonProperty("authentication")] public string Authentication { get; set; }
            [JsonProperty("xmlFile")] public string XmlFile { get; set; }
        }

        internal sealed class ImportPreview {
            public ExportManifest Manifest { get; set; }
            public List<string> XmlFileNames { get; set; } = new List<string>();
            internal byte[] PayloadZip { get; set; }
        }

        /// <summary>
        /// Exports all saved WLAN profiles into an encrypted file.
        /// passphrase == null selects DPAPI mode. Returns a user-facing
        /// summary; throws InvalidOperationException with a safe message
        /// on failure (no secrets in messages).
        /// </summary>
        internal static string ExportEncrypted(string destinationPath,
            bool includePasswords, string passphrase)
        {
            if (string.IsNullOrWhiteSpace(destinationPath))
                throw new InvalidOperationException("No destination file was chosen.");
            if (passphrase != null && passphrase.Length < 10)
                throw new InvalidOperationException(
                    "Passphrase must be at least 10 characters. Use a long passphrase you can store safely; it cannot be recovered.");

            string tempDir = NewTempDir();
            try
            {
                string args = "wlan export profile folder=\"" + tempDir + "\"" +
                    (includePasswords ? " key=clear" : string.Empty);
                string output = DeviceDriverHelper.RunProcessAsync("netsh.exe", args)
                    .GetAwaiter().GetResult();
                string[] xmlFiles = Directory.GetFiles(tempDir, "*.xml");
                if (xmlFiles.Length == 0)
                    throw new InvalidOperationException(
                        "netsh exported no Wi-Fi profiles. " +
                        "This PC may have no saved WLAN profiles, or WLAN AutoConfig is unavailable. Output: " +
                        TrimForMessage(output));

                ExportManifest manifest = new ExportManifest
                {
                    CreatedUtc = DateTime.UtcNow.ToString(
                        "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                    Machine = Environment.MachineName,
                    IncludePasswords = includePasswords
                };
                foreach (string xml in xmlFiles)
                {
                    ManifestProfile profile = ReadManifestProfile(xml);
                    manifest.Profiles.Add(profile);
                }

                byte[] payload = BuildPayloadZip(manifest, xmlFiles);
                byte[] container = passphrase == null
                    ? EncryptDpapi(payload)
                    : EncryptPassphrase(payload, passphrase);
                WriteAtomic(destinationPath, container);

                AuditChainHelper.Append("WifiEncryptedExport",
                    "profiles=" + manifest.Profiles.Count.ToString(CultureInfo.InvariantCulture) +
                    " includePasswords=" + (includePasswords ? "yes-opt-in" : "no") +
                    " mode=" + (passphrase == null ? "dpapi-current-user" : "passphrase-aes256-pbkdf2"));
                return "Encrypted Wi-Fi export written: " + destinationPath +
                    "\r\nProfiles: " + manifest.Profiles.Count.ToString(CultureInfo.InvariantCulture) +
                    "\r\nPasswords included: " + (includePasswords
                        ? "YES (explicit opt-in; keys are inside the encrypted container only)"
                        : "NO (profile XML keys stay machine-encrypted and are not portable)") +
                    "\r\nProtection: " + (passphrase == null
                        ? "DPAPI CurrentUser (same Windows user + same PC only)"
                        : "AES-256-CBC + HMAC-SHA256, PBKDF2-HMAC-SHA256 x" +
                          Pbkdf2Iterations.ToString(CultureInfo.InvariantCulture));
            }
            finally
            {
                DeleteTempDir(tempDir);
            }
        }

        /// <summary>
        /// Decrypts and validates a container WITHOUT importing, so the
        /// panel can show the profile list and ask for confirmation first.
        /// passphrase == null selects DPAPI mode.
        /// </summary>
        internal static ImportPreview PreviewImport(string sourcePath, string passphrase)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                throw new InvalidOperationException("Export file not found.");
            byte[] container = File.ReadAllBytes(sourcePath);
            byte[] payload = DecryptContainer(container, passphrase);

            ImportPreview preview = new ImportPreview { PayloadZip = payload };
            using (MemoryStream ms = new MemoryStream(payload))
            using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string name = Path.GetFileName(entry.FullName);
                    if (name.Length == 0) continue;
                    if (name.Equals("manifest.json", StringComparison.OrdinalIgnoreCase))
                    {
                        using (StreamReader reader = new StreamReader(entry.Open(), Encoding.UTF8))
                        {
                            preview.Manifest = JsonConvert.DeserializeObject<ExportManifest>(
                                reader.ReadToEnd());
                        }
                    }
                    else if (name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                    {
                        preview.XmlFileNames.Add(name);
                    }
                }
            }
            if (preview.Manifest != null && preview.Manifest.Profiles == null)
                preview.Manifest.Profiles = new List<ManifestProfile>();
            if (preview.Manifest == null || preview.XmlFileNames.Count == 0)
                throw new InvalidOperationException(
                    "This file decrypted but does not contain a Wi-Fi export manifest and profile XML. Nothing was imported.");
            return preview;
        }

        /// <summary>
        /// Imports every profile XML from a previewed container via
        /// netsh wlan add profile ... user=current. The caller must have
        /// shown the preview and received explicit confirmation. Temp XML
        /// (which may contain plaintext keys) is deleted afterwards.
        /// </summary>
        internal static string ImportPreviewed(ImportPreview preview)
        {
            if (preview == null || preview.PayloadZip == null)
                throw new InvalidOperationException("Nothing to import.");
            string tempDir = NewTempDir();
            int imported = 0;
            List<string> failures = new List<string>();
            try
            {
                using (MemoryStream ms = new MemoryStream(preview.PayloadZip))
                using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        // Path-traversal guard: only a bare .xml file name
                        // inside the fresh temp folder is ever written.
                        string name = Path.GetFileName(entry.FullName);
                        if (name.Length == 0 ||
                            !name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                            continue;
                        string target = Path.Combine(tempDir, name);
                        using (Stream input = entry.Open())
                        using (FileStream output = File.Create(target))
                        {
                            input.CopyTo(output);
                        }
                        if (!IsWlanProfileXml(target))
                        {
                            failures.Add(name + " (not a WLANProfile XML, skipped)");
                            continue;
                        }
                        string result = DeviceDriverHelper.RunProcessAsync("netsh.exe",
                            "wlan add profile filename=\"" + target + "\" user=current")
                            .GetAwaiter().GetResult();
                        if (result.IndexOf("added on interface", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            result.IndexOf("Exit Code: 0", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            imported++;
                        }
                        else
                        {
                            failures.Add(name + " (" + TrimForMessage(result) + ")");
                        }
                    }
                }
            }
            finally
            {
                DeleteTempDir(tempDir);
            }

            AuditChainHelper.Append("WifiEncryptedImport",
                "imported=" + imported.ToString(CultureInfo.InvariantCulture) +
                " failed=" + failures.Count.ToString(CultureInfo.InvariantCulture) +
                " includePasswords=" +
                (preview.Manifest != null && preview.Manifest.IncludePasswords ? "yes" : "no"));
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Imported " + imported.ToString(CultureInfo.InvariantCulture) +
                " Wi-Fi profile(s) for the current user.");
            if (failures.Count > 0)
            {
                sb.AppendLine("Not imported:");
                foreach (string failure in failures) sb.AppendLine("- " + failure);
            }
            sb.AppendLine("Verify in Settings > Network & internet > Wi-Fi > Manage known networks, " +
                "then connect once to confirm the key works.");
            return sb.ToString().TrimEnd();
        }

        internal static string FormatDescription()
        {
            return "Encrypted Wi-Fi export format (AIOWIFI1): AES-256-CBC with " +
                "encrypt-then-MAC HMAC-SHA256; keys derived from your passphrase with " +
                "PBKDF2-HMAC-SHA256, " +
                Pbkdf2Iterations.ToString(CultureInfo.InvariantCulture) +
                " iterations, random 16-byte salt and IV stored in the file header. " +
                "A wrong passphrase and a tampered file produce the same generic error. " +
                "DPAPI mode (AIOWIFID) uses Windows ProtectedData CurrentUser and only " +
                "decrypts for the same user on the same PC. Passwords are included only " +
                "when you tick the opt-in box; without it, netsh XML keys stay " +
                "machine-encrypted and will not work on another PC. There is no " +
                "plaintext default and no passphrase recovery.";
        }

        // ---- container crypto ----

        static byte[] EncryptPassphrase(byte[] payload, string passphrase)
        {
            byte[] salt = RandomBytes(SaltBytes);
            byte[] iv = RandomBytes(IvBytes);
            byte[] keys = DeriveKeys(passphrase, salt, Pbkdf2Iterations);
            try
            {
                byte[] cipher = AesTransform(payload, keys, 0, iv, encrypt: true);
                using (MemoryStream ms = new MemoryStream())
                {
                    ms.Write(MagicPassphrase, 0, MagicPassphrase.Length);
                    WriteInt32Le(ms, Pbkdf2Iterations);
                    ms.Write(salt, 0, salt.Length);
                    ms.Write(iv, 0, iv.Length);
                    byte[] header = ms.ToArray();
                    byte[] mac = ComputeMac(keys, 32, header, cipher);
                    ms.Write(mac, 0, mac.Length);
                    ms.Write(cipher, 0, cipher.Length);
                    return ms.ToArray();
                }
            }
            finally { Array.Clear(keys, 0, keys.Length); }
        }

        static byte[] EncryptDpapi(byte[] payload)
        {
            byte[] blob = ProtectedData.Protect(payload, DpapiEntropy,
                DataProtectionScope.CurrentUser);
            using (MemoryStream ms = new MemoryStream())
            {
                ms.Write(MagicDpapi, 0, MagicDpapi.Length);
                ms.Write(blob, 0, blob.Length);
                return ms.ToArray();
            }
        }

        static byte[] DecryptContainer(byte[] container, string passphrase)
        {
            const string generic =
                "Could not decrypt this export (wrong passphrase/mode, or the file is damaged or tampered with). Nothing was imported.";
            if (container == null || container.Length < MagicPassphrase.Length + 1)
                throw new InvalidOperationException(generic);

            if (StartsWith(container, MagicDpapi))
            {
                if (passphrase != null)
                    throw new InvalidOperationException(
                        "This export uses DPAPI (same user + same PC). Clear the passphrase option and import it on the original PC/user.");
                try
                {
                    byte[] blob = new byte[container.Length - MagicDpapi.Length];
                    Array.Copy(container, MagicDpapi.Length, blob, 0, blob.Length);
                    return ProtectedData.Unprotect(blob, DpapiEntropy,
                        DataProtectionScope.CurrentUser);
                }
                catch (CryptographicException)
                {
                    throw new InvalidOperationException(generic);
                }
            }

            if (!StartsWith(container, MagicPassphrase) || passphrase == null)
                throw new InvalidOperationException(
                    "This export is passphrase-protected (or not a Wi-Fi export). Enter its passphrase to import.");
            int headerLength = MagicPassphrase.Length + 4 + SaltBytes + IvBytes;
            if (container.Length < headerLength + HmacBytes + 16)
                throw new InvalidOperationException(generic);

            int iterations = ReadInt32Le(container, MagicPassphrase.Length);
            if (iterations < 100000 || iterations > 5000000)
                throw new InvalidOperationException(generic);
            byte[] salt = Slice(container, MagicPassphrase.Length + 4, SaltBytes);
            byte[] iv = Slice(container, MagicPassphrase.Length + 4 + SaltBytes, IvBytes);
            byte[] storedMac = Slice(container, headerLength, HmacBytes);
            byte[] cipher = Slice(container, headerLength + HmacBytes,
                container.Length - headerLength - HmacBytes);
            byte[] header = Slice(container, 0, headerLength);

            byte[] keys = DeriveKeys(passphrase, salt, iterations);
            try
            {
                byte[] expectedMac = ComputeMac(keys, 32, header, cipher);
                if (!FixedTimeEquals(expectedMac, storedMac))
                    throw new InvalidOperationException(generic);
                try
                {
                    return AesTransform(cipher, keys, 0, iv, encrypt: false);
                }
                catch (CryptographicException)
                {
                    throw new InvalidOperationException(generic);
                }
            }
            finally { Array.Clear(keys, 0, keys.Length); }
        }

        static byte[] DeriveKeys(string passphrase, byte[] salt, int iterations)
        {
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(
                passphrase, salt, iterations, HashAlgorithmName.SHA256))
            {
                return kdf.GetBytes(64);
            }
        }

        static byte[] AesTransform(byte[] data, byte[] keys, int keyOffset,
            byte[] iv, bool encrypt)
        {
            using (Aes aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                byte[] key = new byte[32];
                Array.Copy(keys, keyOffset, key, 0, 32);
                aes.Key = key;
                aes.IV = iv;
                using (ICryptoTransform transform = encrypt
                    ? aes.CreateEncryptor()
                    : aes.CreateDecryptor())
                {
                    return transform.TransformFinalBlock(data, 0, data.Length);
                }
            }
        }

        static byte[] ComputeMac(byte[] keys, int keyOffset, byte[] header, byte[] cipher)
        {
            byte[] macKey = new byte[32];
            Array.Copy(keys, keyOffset, macKey, 0, 32);
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                hmac.TransformBlock(header, 0, header.Length, null, 0);
                hmac.TransformFinalBlock(cipher, 0, cipher.Length);
                return hmac.Hash;
            }
        }

        static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static byte[] RandomBytes(int count)
        {
            byte[] bytes = new byte[count];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            return bytes;
        }

        // ---- payload zip / manifest ----

        static byte[] BuildPayloadZip(ExportManifest manifest, string[] xmlFiles)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    ZipArchiveEntry manifestEntry = zip.CreateEntry("manifest.json");
                    using (StreamWriter writer = new StreamWriter(
                        manifestEntry.Open(), new UTF8Encoding(false)))
                    {
                        writer.Write(JsonConvert.SerializeObject(manifest, Newtonsoft.Json.Formatting.Indented));
                    }
                    foreach (string xml in xmlFiles)
                    {
                        ZipArchiveEntry entry = zip.CreateEntry(Path.GetFileName(xml));
                        using (Stream input = File.OpenRead(xml))
                        using (Stream output = entry.Open())
                        {
                            input.CopyTo(output);
                        }
                    }
                }
                return ms.ToArray();
            }
        }

        static ManifestProfile ReadManifestProfile(string xmlPath)
        {
            ManifestProfile profile = new ManifestProfile
            {
                Ssid = Path.GetFileNameWithoutExtension(xmlPath),
                Authentication = "-",
                XmlFile = Path.GetFileName(xmlPath)
            };
            try
            {
                XmlDocument doc = new XmlDocument { XmlResolver = null };
                doc.Load(xmlPath);
                XmlNode name = doc.SelectSingleNode(
                    "/*[local-name()='WLANProfile']/*[local-name()='name']");
                if (name != null && name.InnerText.Trim().Length > 0)
                    profile.Ssid = name.InnerText.Trim();
                XmlNode auth = doc.SelectSingleNode(
                    "//*[local-name()='authentication']");
                if (auth != null && auth.InnerText.Trim().Length > 0)
                    profile.Authentication = auth.InnerText.Trim();
            }
            catch
            {
                // Manifest metadata is best-effort; the XML itself is what
                // netsh consumes, and import re-validates the root element.
            }
            return profile;
        }

        static bool IsWlanProfileXml(string path)
        {
            try
            {
                XmlDocument doc = new XmlDocument { XmlResolver = null };
                doc.Load(path);
                return doc.DocumentElement != null &&
                    doc.DocumentElement.LocalName == "WLANProfile";
            }
            catch
            {
                return false;
            }
        }

        // ---- small utilities ----

        static string NewTempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(),
                "AIO_WifiExport_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        static void DeleteTempDir(string dir)
        {
            try
            {
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    Directory.Delete(dir, true);
            }
            catch
            {
                // Best effort: temp profile XML must not linger, but a
                // locked file must not mask the real result. The folder
                // name is random and under the user temp directory.
            }
        }

        static void WriteAtomic(string destinationPath, byte[] bytes)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(destinationPath));
            Directory.CreateDirectory(dir);
            string temp = Path.Combine(dir,
                ".aio-wifi-" + Guid.NewGuid().ToString("N") + ".tmp");
            File.WriteAllBytes(temp, bytes);
            try
            {
                if (File.Exists(destinationPath)) File.Delete(destinationPath);
                File.Move(temp, destinationPath);
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch { }
            }
        }

        static bool StartsWith(byte[] data, byte[] prefix)
        {
            if (data.Length < prefix.Length) return false;
            for (int i = 0; i < prefix.Length; i++)
                if (data[i] != prefix[i]) return false;
            return true;
        }

        static byte[] Slice(byte[] data, int offset, int count)
        {
            byte[] slice = new byte[count];
            Array.Copy(data, offset, slice, 0, count);
            return slice;
        }

        static void WriteInt32Le(Stream stream, int value)
        {
            stream.WriteByte((byte)(value & 0xFF));
            stream.WriteByte((byte)((value >> 8) & 0xFF));
            stream.WriteByte((byte)((value >> 16) & 0xFF));
            stream.WriteByte((byte)((value >> 24) & 0xFF));
        }

        static int ReadInt32Le(byte[] data, int offset)
        {
            return data[offset] | (data[offset + 1] << 8) |
                   (data[offset + 2] << 16) | (data[offset + 3] << 24);
        }

        static string TrimForMessage(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "(no output)";
            string trimmed = text.Trim();
            return trimmed.Length <= 300 ? trimmed : trimmed.Substring(0, 300) + "...";
        }
    }
}
