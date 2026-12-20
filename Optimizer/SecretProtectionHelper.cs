using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// DPAPI protection for Report &amp; Dispatch channel secrets (Batch B, item 6).
    ///
    /// Uses System.Security.Cryptography.ProtectedData with
    /// DataProtectionScope.CurrentUser (Microsoft Learn, "ProtectedData Class
    /// (System.Security.Cryptography)", .NET Framework 4.8: Protect/Unprotect
    /// wrap Windows DPAPI; CurrentUser data can be decrypted only by the same
    /// Windows user). ProtectedData lives in the System.Security assembly,
    /// referenced from Optimizer.csproj.
    ///
    /// Design (safe migration, existing config.js workflow keeps working):
    /// - On Save, secret fields are encrypted into a per-user store under
    ///   %APPDATA%\AIO_Tools_ITHelpdesk\protected-secrets.json and BLANKED in
    ///   config.js, so config.js no longer holds plaintext tokens/passwords.
    /// - On Load, protected values (when present) take preference and are
    ///   applied over whatever config.js contains. A legacy plaintext config.js
    ///   still loads exactly as before (backward compatible) and the UI warns
    ///   until the next Save migrates it.
    /// - Rollback is explicit in the UI: "Restore plaintext to config.js"
    ///   writes the current values back and clears the protected store.
    /// - Secret values are never logged; only field names / counts are.
    /// - Copying config.js to another machine/user does NOT copy secrets:
    ///   re-enter them there (DPAPI CurrentUser blobs are user/machine bound).
    /// </summary>
    internal static class SecretProtectionHelper {
        // App-binding entropy (not a secret): Protect and Unprotect must use
        // the same optionalEntropy, per Microsoft Learn ProtectedData docs.
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("AIO_Tools_ITHelpdesk.ReportDispatch.v1");

        internal static string AppDataFolder
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrWhiteSpace(root)) root = CoreHelper.CoreFolder;
                return Path.Combine(root, "AIO_Tools_ITHelpdesk");
            }
        }

        internal static string StorePath
        {
            get { return Path.Combine(AppDataFolder, "protected-secrets.json"); }
        }

        sealed class ProtectedStore {
            [JsonProperty("version")]
            public int Version { get; set; } = 1;

            [JsonProperty("scope")]
            public string Scope { get; set; } = "CurrentUser";

            [JsonProperty("secrets")]
            public Dictionary<string, string> Secrets { get; set; } = new Dictionary<string, string>();
        }

        // Field keys are stable identifiers, never values.
        internal static List<KeyValuePair<string, string>> CollectSecrets(ReportAppConfig config)
        {
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            if (config == null) return list;
            config.EnsureDefaults();
            AddIfSet(list, "msteams.webhookUrl", config.Channels.MsTeams.WebhookUrl);
            AddIfSet(list, "slack.webhookUrl", config.Channels.Slack.WebhookUrl);
            AddIfSet(list, "slack.botToken", config.Channels.Slack.BotToken);
            AddIfSet(list, "discord.botToken", config.Channels.Discord.BotToken);
            AddIfSet(list, "telegram.botToken", config.Channels.Telegram.BotToken);
            AddIfSet(list, "email.password", config.Channels.Email.Password);
            return list;
        }

        static void AddIfSet(List<KeyValuePair<string, string>> list, string key, string value)
        {
            if (!string.IsNullOrEmpty(value))
                list.Add(new KeyValuePair<string, string>(key, value));
        }

        internal static bool HasPlaintextSecrets(ReportAppConfig config)
        {
            return CollectSecrets(config).Count > 0;
        }

        /// <summary>Returns a deep copy with every secret field blanked (for config.js).</summary>
        internal static ReportAppConfig CloneWithSecretsBlanked(ReportAppConfig config)
        {
            string json = JsonConvert.SerializeObject(config);
            ReportAppConfig clone = JsonConvert.DeserializeObject<ReportAppConfig>(json);
            if (clone == null) clone = new ReportAppConfig();
            clone.EnsureDefaults();
            clone.Channels.MsTeams.WebhookUrl = string.Empty;
            clone.Channels.Slack.WebhookUrl = string.Empty;
            clone.Channels.Slack.BotToken = string.Empty;
            clone.Channels.Discord.BotToken = string.Empty;
            clone.Channels.Telegram.BotToken = string.Empty;
            clone.Channels.Email.Password = string.Empty;
            return clone;
        }

        /// <summary>
        /// Encrypts the config's secret fields into the per-user store.
        /// Throws on DPAPI/IO failure so the caller can fall back WITHOUT
        /// blanking config.js (no secret is ever lost by a failed migration).
        /// </summary>
        internal static int ProtectAndStore(ReportAppConfig config)
        {
            List<KeyValuePair<string, string>> secrets = CollectSecrets(config);
            ProtectedStore store = new ProtectedStore();
            foreach (KeyValuePair<string, string> pair in secrets)
            {
                byte[] plain = Encoding.UTF8.GetBytes(pair.Value);
                try
                {
                    byte[] blob = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
                    store.Secrets[pair.Key] = Convert.ToBase64String(blob);
                }
                finally
                {
                    Array.Clear(plain, 0, plain.Length);
                }
            }
            WriteStoreAtomic(store);
            return secrets.Count;
        }

        /// <summary>
        /// Applies protected secrets over the loaded config (read preference).
        /// Returns how many fields were applied; warning explains failures
        /// (e.g. store copied from another Windows user) without any values.
        /// </summary>
        internal static int ApplyToConfig(ReportAppConfig config, out string warning)
        {
            warning = string.Empty;
            if (config == null) return 0;
            config.EnsureDefaults();

            ProtectedStore store = ReadStore(out warning);
            if (store == null || store.Secrets == null || store.Secrets.Count == 0) return 0;

            int applied = 0;
            int failed = 0;
            foreach (KeyValuePair<string, string> pair in store.Secrets)
            {
                string value = null;
                try
                {
                    byte[] blob = Convert.FromBase64String(pair.Value ?? string.Empty);
                    byte[] plain = ProtectedData.Unprotect(blob, Entropy, DataProtectionScope.CurrentUser);
                    try { value = Encoding.UTF8.GetString(plain); }
                    finally { Array.Clear(plain, 0, plain.Length); }
                }
                catch (CryptographicException) { failed++; continue; }
                catch (FormatException) { failed++; continue; }

                if (ApplyField(config, pair.Key, value)) applied++;
            }

            if (failed > 0)
            {
                warning = failed + " protected secret(s) could not be decrypted for this Windows user " +
                          "(DPAPI CurrentUser). Re-enter them in Report & Dispatch and Save again.";
                Logger.LogError("SecretProtectionHelper.ApplyToConfig",
                    "DPAPI unprotect failed for " + failed + " field(s); values not logged.", "CryptographicException");
            }
            return applied;
        }

        static bool ApplyField(ReportAppConfig config, string key, string value)
        {
            switch (key)
            {
                case "msteams.webhookUrl": config.Channels.MsTeams.WebhookUrl = value; return true;
                case "slack.webhookUrl": config.Channels.Slack.WebhookUrl = value; return true;
                case "slack.botToken": config.Channels.Slack.BotToken = value; return true;
                case "discord.botToken": config.Channels.Discord.BotToken = value; return true;
                case "telegram.botToken": config.Channels.Telegram.BotToken = value; return true;
                case "email.password": config.Channels.Email.Password = value; return true;
                default: return false;
            }
        }

        internal static bool HasProtectedSecrets()
        {
            string warning = string.Empty;
            ProtectedStore store = ReadStore(out warning);
            return store != null && store.Secrets != null && store.Secrets.Count > 0;
        }

        internal static int ProtectedSecretCount()
        {
            string warning = string.Empty;
            ProtectedStore store = ReadStore(out warning);
            return (store != null && store.Secrets != null) ? store.Secrets.Count : 0;
        }

        /// <summary>Rollback step: delete the protected store (after plaintext is restored).</summary>
        internal static void ClearProtectedSecrets()
        {
            if (File.Exists(StorePath)) File.Delete(StorePath);
        }

        static ProtectedStore ReadStore(out string warning)
        {
            warning = string.Empty;
            try
            {
                if (!File.Exists(StorePath)) return null;
                string json = File.ReadAllText(StorePath, Encoding.UTF8);
                ProtectedStore store = JsonConvert.DeserializeObject<ProtectedStore>(json);
                if (store != null && store.Secrets == null)
                    store.Secrets = new Dictionary<string, string>();
                return store;
            }
            catch (Exception ex)
            {
                // Never log file contents (they are encrypted blobs, still not for logs).
                Logger.LogError("SecretProtectionHelper.ReadStore",
                    "Protected secret store could not be read; contents not logged.", ex.GetType().Name);
                warning = "Protected secret store could not be read (" + ex.GetType().Name +
                          "). This is NOT treated as 'no secrets': DPAPI secrets were not applied, " +
                          "and saving now would replace the store. Fix/backup the store file first. " +
                          "Plaintext secrets from config.js (if any) are still used.";
                return null;
            }
        }

        static void WriteStoreAtomic(ProtectedStore store)
        {
            Directory.CreateDirectory(AppDataFolder);
            string path = StorePath;
            string json = JsonConvert.SerializeObject(store, Formatting.Indented);
            string tempFile = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(json);
                using (FileStream fs = new FileStream(tempFile, FileMode.CreateNew, FileAccess.Write,
                           FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(path)) File.Replace(tempFile, path, null);
                else File.Move(tempFile, path);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }
    }
}
