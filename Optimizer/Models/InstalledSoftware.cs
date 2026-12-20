using System;
using System.Drawing;

namespace Optimizer {
    /// <summary>Where an installed-software entry came from.</summary>
    internal enum SoftwareSource {
        Desktop,
        Uwp
    }

    /// <summary>
    /// One row of the Uninstall Software tab: either a classic desktop
    /// program from a registry Uninstall key or a packaged (UWP/AppX)
    /// app. Fields Windows does not report stay null/empty and are
    /// shown as N/A - never invented.
    /// </summary>
    internal sealed class InstalledSoftware {
        public string Name { get; set; }
        public string Publisher { get; set; }
        public DateTime? InstalledOn { get; set; }
        public long? SizeBytes { get; set; }
        public string Version { get; set; }
        /// <summary>Registry Comments, package Description, or a known
        /// mapping for well-known runtimes; otherwise empty.</summary>
        public string Purpose { get; set; }
        public SoftwareSource Source { get; set; }
        public Image Icon { get; set; }
        /// <summary>Desktop only: raw UninstallString from the registry.</summary>
        public string UninstallString { get; set; }
        /// <summary>Desktop only: registry key the entry came from.</summary>
        public string RegistryKeyPath { get; set; }
        public bool NoRemove { get; set; }
        /// <summary>32-bit / 64-bit registry view for desktop rows.</summary>
        public string Architecture { get; set; }
        /// <summary>Machine (HKLM) or User (HKCU/UWP) install scope.</summary>
        public string Scope { get; set; }
        public string InstallLocation { get; set; }
        public string Website { get; set; }
        /// <summary>UWP only: the packaged app behind this row.</summary>
        public UwpApp Uwp { get; set; }

        public bool CanUninstall
        {
            get
            {
                if (NoRemove) return false;
                if (Source == SoftwareSource.Uwp)
                    return Uwp != null && Uwp.IsRemovable && !Uwp.IsFramework;
                return !string.IsNullOrWhiteSpace(UninstallString);
            }
        }
    }
}
