using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Optimizer {
    /// <summary>
    /// DXGI 1.1 adapter inventory (P2, 2026-12-19) through the documented
    /// CreateDXGIFactory1 / IDXGIFactory1.EnumAdapters1 /
    /// IDXGIAdapter1.GetDesc1 path (Microsoft Learn, dxgi.h; DXGI 1.1 is
    /// available on Windows 7+). DXGI_ADAPTER_DESC1 gives the accurate
    /// graphics-memory figures Win32_VideoController.AdapterRAM cannot:
    /// DedicatedVideoMemory (bytes not shared with the CPU),
    /// DedicatedSystemMemory (system RAM allocated at boot, not shared)
    /// and SharedSystemMemory (maximum system RAM the adapter may use).
    /// This replaces the old "use Task Manager/dxdiag for exact VRAM"
    /// caveat with a real probe, while WMI still supplies driver
    /// version/date (DXGI does not expose those).
    ///
    /// Honesty contract: DXGI exposes no temperature, fan speed or
    /// utilization, so those stay N/A with reasons elsewhere - never
    /// estimated here. A software adapter (DXGI_ADAPTER_FLAG_SOFTWARE,
    /// e.g. Microsoft Basic Render Driver / WARP) is labelled as such,
    /// not presented as a physical GPU. Every failure path returns an
    /// error string instead of throwing into a panel.
    /// The pure formatting/classification helpers are unit-tested via
    /// Optimizer.Tests linking this file (the COM calls are never made
    /// by the tests).
    /// </summary>
    internal static class DxgiAdapterHelper {
        internal sealed class AdapterInfo {
            internal string Description = string.Empty;
            internal uint VendorId;
            internal uint DeviceId;
            internal uint Revision;
            internal ulong DedicatedVideoMemory;
            internal ulong DedicatedSystemMemory;
            internal ulong SharedSystemMemory;
            internal uint Flags;

            internal bool IsSoftware { get { return (Flags & 2u) != 0; } }
            internal bool IsRemote { get { return (Flags & 1u) != 0; } }
            internal ulong TotalGraphicsMemory {
                get { return DedicatedVideoMemory + DedicatedSystemMemory + SharedSystemMemory; }
            }
        }

        // ---- pure helpers (unit-tested) ----

        internal static string FormatMemory(ulong bytes)
        {
            if (bytes == 0) return "0 GiB";
            double gib = bytes / 1073741824.0;
            if (gib >= 1.0)
                return gib.ToString("0.0", CultureInfo.InvariantCulture) + " GiB";
            double mib = bytes / 1048576.0;
            return mib.ToString("0", CultureInfo.InvariantCulture) + " MiB";
        }

        internal static string MemorySummary(AdapterInfo adapter)
        {
            if (adapter == null) return "DXGI adapter detail not available";
            return "dedicated VRAM " + FormatMemory(adapter.DedicatedVideoMemory) +
                " · dedicated system " + FormatMemory(adapter.DedicatedSystemMemory) +
                " · shared system " + FormatMemory(adapter.SharedSystemMemory) +
                " · total graphics " + FormatMemory(adapter.TotalGraphicsMemory) +
                " (DXGI; shared is system RAM the GPU may borrow, not installed VRAM)";
        }

        internal static string KindText(AdapterInfo adapter)
        {
            if (adapter == null) return "unknown";
            if (adapter.IsSoftware) return "software adapter (no physical GPU)";
            if (adapter.IsRemote) return "remote adapter";
            return "hardware adapter";
        }

        internal static AdapterInfo FirstHardware(IList<AdapterInfo> adapters)
        {
            if (adapters == null) return null;
            foreach (AdapterInfo adapter in adapters)
                if (adapter != null && !adapter.IsSoftware) return adapter;
            return adapters.Count > 0 ? adapters[0] : null;
        }

        // ---- documented DXGI 1.1 interop (dxgi.h) ----

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DxgiAdapterDesc1 {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public UIntPtr DedicatedVideoMemory;
            public UIntPtr DedicatedSystemMemory;
            public UIntPtr SharedSystemMemory;
            public uint AdapterLuidLowPart;
            public int AdapterLuidHighPart;
            public uint Flags;
        }

        // Vtable order follows dxgi.h inheritance:
        // IUnknown(3) -> IDXGIObject(4) -> IDXGIFactory(5) -> IDXGIFactory1.
        // Placeholder slots keep EnumAdapters1 at its documented position;
        // only EnumAdapters1 is ever called.
        [ComImport]
        [Guid("770aae78-f26f-4dba-a829-253c83d1b387")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDxgiFactory1 {
            void SetPrivateData();
            void SetPrivateDataInterface();
            void GetPrivateData();
            void GetParent();
            void EnumAdapters();
            void MakeWindowAssociation();
            void GetWindowAssociation();
            void CreateSwapChain();
            void CreateSoftwareAdapter();
            [PreserveSig]
            int EnumAdapters1(uint index, out IDxgiAdapter1 adapter);
        }

        // IUnknown(3) -> IDXGIObject(4) -> IDXGIAdapter(3) -> IDXGIAdapter1.
        [ComImport]
        [Guid("29038f61-3839-4626-91fd-086879011a05")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDxgiAdapter1 {
            void SetPrivateData();
            void SetPrivateDataInterface();
            void GetPrivateData();
            void GetParent();
            void EnumOutputs();
            void GetDesc();
            void CheckInterfaceSupport();
            [PreserveSig]
            int GetDesc1(out DxgiAdapterDesc1 desc);
        }

        [DllImport("dxgi.dll", ExactSpelling = true)]
        static extern int CreateDXGIFactory1(ref Guid riid, out IDxgiFactory1 factory);

        const int DxgiErrorNotFound = unchecked((int)0x887A0002);

        internal static bool TryGetAdapters(out List<AdapterInfo> adapters, out string error)
        {
            adapters = new List<AdapterInfo>();
            error = string.Empty;
            IDxgiFactory1 factory = null;
            try
            {
                Guid iid = typeof(IDxgiFactory1).GUID;
                int hr = CreateDXGIFactory1(ref iid, out factory);
                if (hr < 0 || factory == null)
                {
                    error = "CreateDXGIFactory1 failed (HRESULT 0x" +
                        hr.ToString("X8", CultureInfo.InvariantCulture) + ")";
                    return false;
                }
                for (uint index = 0; index < 16; index++)
                {
                    IDxgiAdapter1 adapter = null;
                    try
                    {
                        hr = factory.EnumAdapters1(index, out adapter);
                        if (hr == DxgiErrorNotFound) break;
                        if (hr < 0 || adapter == null)
                        {
                            error = "EnumAdapters1 failed (HRESULT 0x" +
                                hr.ToString("X8", CultureInfo.InvariantCulture) + ")";
                            return adapters.Count > 0;
                        }
                        DxgiAdapterDesc1 desc;
                        hr = adapter.GetDesc1(out desc);
                        if (hr < 0) continue;
                        adapters.Add(new AdapterInfo
                        {
                            Description = desc.Description ?? string.Empty,
                            VendorId = desc.VendorId,
                            DeviceId = desc.DeviceId,
                            Revision = desc.Revision,
                            DedicatedVideoMemory = desc.DedicatedVideoMemory.ToUInt64(),
                            DedicatedSystemMemory = desc.DedicatedSystemMemory.ToUInt64(),
                            SharedSystemMemory = desc.SharedSystemMemory.ToUInt64(),
                            Flags = desc.Flags
                        });
                    }
                    finally
                    {
                        if (adapter != null) Marshal.ReleaseComObject(adapter);
                    }
                }
                if (adapters.Count == 0)
                    error = "DXGI enumerated no adapters";
                return adapters.Count > 0;
            }
            catch (Exception ex)
            {
                // DllNotFoundException on pre-DXGI systems, COM errors, etc.:
                // reported, never thrown into Diagnostics/Overview.
                error = "DXGI probe failed: " + ex.Message;
                return adapters.Count > 0;
            }
            finally
            {
                if (factory != null) Marshal.ReleaseComObject(factory);
            }
        }
    }
}
