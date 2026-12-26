using System;
using System.Runtime.InteropServices;

namespace BetterFPS.Infrastructure
{
    public static class WindowsMemoryInfo
    {
        private const double BytesPerMb = 1024.0 * 1024.0;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_MEMORY_COUNTERS
        {
            public uint cb;
            public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize;
            public UIntPtr WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage;
            public UIntPtr QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage;
            public UIntPtr QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage;
            public UIntPtr PeakPagefileUsage;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool K32GetProcessMemoryInfo(
            IntPtr hProcess,
            out PROCESS_MEMORY_COUNTERS ppsmemCounters,
            uint cb);

        public static bool TryReadMemoryMb(
            out double processWorkingSetMb,
            out double processPrivateMb,
            out double systemUsedMb,
            out double systemTotalMb)
        {
            processWorkingSetMb = 0.0;
            processPrivateMb = 0.0;
            systemUsedMb = 0.0;
            systemTotalMb = 0.0;

            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                return false;

            try
            {
                var memStatus = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                bool gotSys = GlobalMemoryStatusEx(ref memStatus);
                if (gotSys && memStatus.ullTotalPhys > 0)
                {
                    systemTotalMb = memStatus.ullTotalPhys / BytesPerMb;
                    ulong used = memStatus.ullTotalPhys >= memStatus.ullAvailPhys
                        ? memStatus.ullTotalPhys - memStatus.ullAvailPhys
                        : 0UL;
                    systemUsedMb = used / BytesPerMb;
                }

                PROCESS_MEMORY_COUNTERS pmc;
                bool gotProc = K32GetProcessMemoryInfo(
                    GetCurrentProcess(),
                    out pmc,
                    (uint)Marshal.SizeOf(typeof(PROCESS_MEMORY_COUNTERS)));
                if (gotProc)
                {
                    processWorkingSetMb = pmc.WorkingSetSize.ToUInt64() / BytesPerMb;
                    processPrivateMb = pmc.PagefileUsage.ToUInt64() / BytesPerMb;
                }

                return gotSys || gotProc;
            }
            catch
            {
                return false;
            }
        }
    }
}
