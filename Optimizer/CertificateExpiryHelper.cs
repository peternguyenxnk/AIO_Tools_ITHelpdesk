using System;
using System.Collections.Generic;
using System.Security.Cryptography.X509Certificates;

namespace Optimizer {
    /// <summary>Expiry bucket for one certificate, soonest first.</summary>
    internal enum CertificateExpiryState {
        Expired,
        Within30Days,
        Within60Days,
        Within90Days,
        NotYetValid,
        Ok
    }

    /// <summary>
    /// One certificate's public metadata only. There is deliberately no
    /// private-key field: key material is never read, shown or exported.
    /// </summary>
    internal sealed class CertificateInfo {
        public string Subject { get; set; }
        public string SubjectSimpleName { get; set; }
        public string Issuer { get; set; }
        public string IssuerSimpleName { get; set; }
        public string FriendlyName { get; set; }
        public string Thumbprint { get; set; }
        public string SerialNumber { get; set; }
        public string StoreLocation { get; set; }
        public string StoreName { get; set; }
        public DateTime NotBefore { get; set; }
        public DateTime NotAfter { get; set; }
        public int DaysLeft { get; set; }
        public CertificateExpiryState State { get; set; }

        public string StoreDisplay {
            get { return StoreLocation + " \\ " + StoreName; }
        }

        /// <summary>First 12 hex chars; full thumbprint is in the detail
        /// pane (a thumbprint is a public hash, not key material).</summary>
        public string ThumbprintPrefix {
            get {
                string t = Thumbprint ?? string.Empty;
                return t.Length > 12 ? t.Substring(0, 12) + "…" : t;
            }
        }
    }

    internal sealed class CertificateExpiryResult {
        public List<CertificateInfo> Certificates { get; private set; }
        /// <summary>Per-store failures, shown honestly instead of hiding
        /// a store that could not be read.</summary>
        public List<string> Notes { get; private set; }
        public DateTime CollectedAt { get; set; }
        public int StoresRead { get; set; }
        public int StoresFailed { get; set; }

        public CertificateExpiryResult()
        {
            Certificates = new List<CertificateInfo>();
            Notes = new List<string>();
            CollectedAt = DateTime.Now;
        }
    }

    /// <summary>
    /// CertificateExpiryHelper — read-only certificate expiry inventory.
    /// Opens the CurrentUser and LocalMachine My / Root / CA /
    /// TrustedPublisher / TrustedPeople stores with
    /// OpenFlags.ReadOnly | OpenExistingOnly, copies public metadata
    /// (subject, issuer, thumbprint, validity window) and closes them.
    /// Nothing is added, removed or modified, and private keys are
    /// never accessed (the PrivateKey / HasPrivateKey properties are
    /// not touched anywhere in this file).
    /// </summary>
    internal static class CertificateExpiryHelper {
        static readonly StoreName[] StoreNames = {
            StoreName.My,
            StoreName.Root,
            StoreName.CertificateAuthority,
            StoreName.TrustedPublisher,
            StoreName.TrustedPeople
        };

        static readonly StoreLocation[] Locations = {
            StoreLocation.CurrentUser,
            StoreLocation.LocalMachine
        };

        public static CertificateExpiryResult Collect()
        {
            CertificateExpiryResult result = new CertificateExpiryResult();
            DateTime now = DateTime.Now;
            foreach (StoreLocation location in Locations)
            {
                foreach (StoreName name in StoreNames)
                    CollectStore(location, name, now, result);
            }
            // Soonest expiry first: the rows that need action are on top.
            result.Certificates.Sort((a, b) =>
            {
                int byExpiry = a.NotAfter.CompareTo(b.NotAfter);
                if (byExpiry != 0) return byExpiry;
                int byStore = string.Compare(a.StoreDisplay, b.StoreDisplay,
                    StringComparison.OrdinalIgnoreCase);
                if (byStore != 0) return byStore;
                return string.Compare(a.Subject, b.Subject,
                    StringComparison.OrdinalIgnoreCase);
            });
            result.CollectedAt = now;
            return result;
        }

        static void CollectStore(StoreLocation location, StoreName name,
            DateTime now, CertificateExpiryResult result)
        {
            string storeDisplay = location + " \\ " + FriendlyStoreName(name);
            X509Store store = null;
            try
            {
                store = new X509Store(name, location);
                // ReadOnly + OpenExistingOnly: never creates a store,
                // never writes to one.
                store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                foreach (X509Certificate2 cert in store.Certificates)
                {
                    try
                    {
                        result.Certificates.Add(ToInfo(cert, location, name, now));
                    }
                    catch (Exception ex)
                    {
                        result.Notes.Add(storeDisplay + ": " +
                            ex.GetType().Name + ": " + ex.Message);
                    }
                    finally
                    {
                        cert.Dispose();
                    }
                }
                result.StoresRead++;
            }
            catch (Exception ex)
            {
                // Honest N/A: a store that cannot be opened (missing,
                // access denied without elevation, ...) is reported,
                // not silently skipped.
                result.StoresFailed++;
                result.Notes.Add(storeDisplay + " N/A: " +
                    ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                if (store != null) store.Close();
            }
        }

        static CertificateInfo ToInfo(X509Certificate2 cert,
            StoreLocation location, StoreName name, DateTime now)
        {
            DateTime notBefore = cert.NotBefore;
            DateTime notAfter = cert.NotAfter;
            return new CertificateInfo {
                Subject = cert.Subject ?? string.Empty,
                SubjectSimpleName = SafeNameInfo(cert, X509NameType.SimpleName, false),
                Issuer = cert.Issuer ?? string.Empty,
                IssuerSimpleName = SafeNameInfo(cert, X509NameType.SimpleName, true),
                FriendlyName = SafeFriendlyName(cert),
                Thumbprint = cert.Thumbprint ?? string.Empty,
                SerialNumber = cert.SerialNumber ?? string.Empty,
                StoreLocation = location.ToString(),
                StoreName = FriendlyStoreName(name),
                NotBefore = notBefore,
                NotAfter = notAfter,
                DaysLeft = (notAfter.Date - now.Date).Days,
                State = Classify(notBefore, notAfter, now)
            };
        }

        static string SafeNameInfo(X509Certificate2 cert,
            X509NameType type, bool issuer)
        {
            try { return cert.GetNameInfo(type, issuer) ?? string.Empty; }
            catch { return string.Empty; }
        }

        static string SafeFriendlyName(X509Certificate2 cert)
        {
            try { return cert.FriendlyName ?? string.Empty; }
            catch { return string.Empty; }
        }

        /// <summary>Bucket by whole days left (date-based, so a cert
        /// expiring later today is 0 days left, not already expired).</summary>
        public static CertificateExpiryState Classify(
            DateTime notBefore, DateTime notAfter, DateTime now)
        {
            if (notAfter <= now) return CertificateExpiryState.Expired;
            if (notBefore > now) return CertificateExpiryState.NotYetValid;
            int daysLeft = (notAfter.Date - now.Date).Days;
            if (daysLeft <= 30) return CertificateExpiryState.Within30Days;
            if (daysLeft <= 60) return CertificateExpiryState.Within60Days;
            if (daysLeft <= 90) return CertificateExpiryState.Within90Days;
            return CertificateExpiryState.Ok;
        }

        public static bool NeedsAttention(CertificateExpiryState state)
        {
            return state == CertificateExpiryState.Expired ||
                state == CertificateExpiryState.Within30Days ||
                state == CertificateExpiryState.Within60Days ||
                state == CertificateExpiryState.Within90Days;
        }

        /// <summary>certmgr-style store names technicians recognise.</summary>
        public static string FriendlyStoreName(StoreName name)
        {
            switch (name)
            {
                case StoreName.My: return "My (Personal)";
                case StoreName.Root: return "Root (Trusted Root)";
                case StoreName.CertificateAuthority: return "CA (Intermediate)";
                case StoreName.TrustedPublisher: return "TrustedPublisher";
                case StoreName.TrustedPeople: return "TrustedPeople";
                default: return name.ToString();
            }
        }
    }
}
