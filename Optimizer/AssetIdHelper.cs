using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Pure asset-identity helpers (P1 unit-test extraction, 2026-12-19):
    /// the stable asset ID is the SHA-256 of "HOSTNAME|SERIAL" (see
    /// AssetInventoryHelper for where the serial is probed from firmware;
    /// placeholder serials are rejected by IsUsableSerial so the ID is
    /// honestly labelled hostname-only). No WMI/registry/file access here,
    /// so Optimizer.Tests links this file directly. AssetInventoryHelper
    /// delegates to these methods; behavior is unchanged.
    /// </summary>
    internal static class AssetIdHelper {
        internal static string ComputeAssetId(string hostName, string serial)
        {
            string material = (hostName ?? string.Empty).Trim().ToUpperInvariant() + "|" +
                              (string.IsNullOrWhiteSpace(serial)
                                  ? "NO-SERIAL"
                                  : serial.Trim().ToUpperInvariant());
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(material));
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }
                return hex.ToString();
            }
        }

        internal static string ShortAssetId(string assetId)
        {
            if (string.IsNullOrEmpty(assetId) || assetId.Length < 12) return "AST-UNKNOWN";
            return "AST-" + assetId.Substring(0, 6).ToUpperInvariant() + "-" +
                   assetId.Substring(6, 6).ToUpperInvariant();
        }

        internal static bool IsUsableSerial(string serial)
        {
            if (string.IsNullOrWhiteSpace(serial)) return false;
            string s = serial.Trim();
            string[] placeholders =
            {
                "To be filled by O.E.M.", "Default string", "System Serial Number",
                "None", "N/A", "Not Applicable", "0123456789", "00000000",
                "Serial Number", "Unknown"
            };
            foreach (string p in placeholders)
            {
                if (string.Equals(s, p, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return s.Length >= 3;
        }
    }
}
