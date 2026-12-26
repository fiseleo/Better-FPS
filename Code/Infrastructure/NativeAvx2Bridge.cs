using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using BetterFPS.Domain;
using BetterFPS.Systems;

namespace BetterFPS.Infrastructure
{
    public static unsafe class NativeAvx2Bridge
    {
        private const string ResourceName = "BetterFPS.Native.BetterFPS_Avx2.dll";
        private static readonly double TicksToUs = 1_000_000.0 / Stopwatch.Frequency;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpLibFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate uint GetCpuCapsDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NoisePollutionStepDelegate(short* map, int size);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int GroundPollutionFadeDelegate(short* map, int count, float fadeAmount, uint seed);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int AirPollutionStepDelegate(
            short* pollutionMap,
            float* windMap,
            int pollSize,
            int windSize,
            float mapSize,
            float advectionSpeed,
            float fadeAmount,
            uint seed,
            short* scratchBuf);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int WindPressureSliceDelegate(
            float* cells,
            int resX,
            int resY,
            int resZ,
            int zStart,
            int zEnd,
            float windX,
            float windY);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int TrafficAmbienceSwapDelegate(float* cells, int count);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int FrameStatsReduceDelegate(
            float* cpuMain,
            float* cpuGame,
            float* cpuRender,
            float* gpu,
            float* delta,
            int count,
            float* outSums,
            int* outGpuBound);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int ZoneAmbienceSwapDelegate(float* cells, int count);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int CopyFloat2Delegate(float* src, float* dst, int count);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int GroundWaterStepDelegate(short* map, int size, float replenish, int purification, int* tmpXy);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int WindVelocitySliceDelegate(
            float* cells,
            float* heights2D,
            int resX,
            int resY,
            int resZ,
            int zStart,
            int zEnd,
            float terrainMinY,
            float terrainMaxY,
            float layerHeight,
            float airSlowdown,
            float terrainSlowdown,
            float verticalSlowdown,
            float changeFactor);

        private static readonly object InitLock = new object();
        private static IntPtr _moduleHandle;
        private static bool _initialized;

        private static NoisePollutionStepDelegate _noiseStep;
        private static GroundPollutionFadeDelegate _groundFade;
        private static AirPollutionStepDelegate _airStep;
        private static WindPressureSliceDelegate _windPressureSlice;
        private static WindVelocitySliceDelegate _windVelocitySlice;
        private static TrafficAmbienceSwapDelegate _trafficSwap;
        private static FrameStatsReduceDelegate _frameStatsReduce;
        private static ZoneAmbienceSwapDelegate _zoneAmbienceSwap;
        private static CopyFloat2Delegate _copyFloat2;
        private static GroundWaterStepDelegate _groundWaterStep;

        public static uint CpuCapsMask { get; private set; }
        public static bool HasAvx => (CpuCapsMask & 1u) != 0u;
        public static bool HasAvx2 => (CpuCapsMask & 2u) != 0u;
        public static bool HasFma3 => (CpuCapsMask & 4u) != 0u;
        public static bool HasBmi2 => (CpuCapsMask & 8u) != 0u;
        public static volatile bool IsAvailable;
        public static string StatusLabel { get; private set; } = "Uninitialized";
        public static string IsaSummary { get; private set; } = "Unknown";

        public static double TicksToMicroseconds(long ticks)
        {
            return ticks * TicksToUs;
        }

        public static bool Initialize()
        {
            lock (InitLock)
            {
                if (_initialized)
                    return IsAvailable;

                _initialized = true;
                IsAvailable = false;

                if (IntPtr.Size != 8 || Environment.OSVersion.Platform != PlatformID.Win32NT)
                {
                    StatusLabel = "Unsupported platform (x64 Windows required)";
                    IsaSummary = "N/A";
                    SyncRuntimeState();
                    return false;
                }

                try
                {
                    Assembly asm = typeof(NativeAvx2Bridge).Assembly;
                    byte[] dllBytes;
                    using (Stream stream = asm.GetManifestResourceStream(ResourceName))
                    {
                        if (stream == null)
                        {
                            StatusLabel = "Embedded AVX2 DLL missing";
                            IsaSummary = "N/A";
                            ModDiagnostics.Warn("Embedded resource not found: " + ResourceName);
                            SyncRuntimeState();
                            return false;
                        }
                        using (var ms = new MemoryStream((int)stream.Length))
                        {
                            stream.CopyTo(ms);
                            dllBytes = ms.ToArray();
                        }
                    }

                    string hashHex = ComputeShortSha256(dllBytes);
                    string nativeDir = Path.Combine(Path.GetTempPath(), "BetterFPS_Native");
                    Directory.CreateDirectory(nativeDir);
                    string dllPath = Path.Combine(nativeDir, "BetterFPS_Avx2_" + hashHex + ".dll");

                    bool needWrite = !File.Exists(dllPath) || new FileInfo(dllPath).Length != dllBytes.Length;
                    if (needWrite)
                    {
                        string tmpPath = dllPath + "." + Process.GetCurrentProcess().Id + ".tmp";
                        File.WriteAllBytes(tmpPath, dllBytes);
                        try
                        {
                            if (!File.Exists(dllPath))
                                File.Move(tmpPath, dllPath);
                            else
                                File.Delete(tmpPath);
                        }
                        catch
                        {
                            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                        }
                    }

                    if (_moduleHandle == IntPtr.Zero)
                    {
                        _moduleHandle = LoadLibraryW(dllPath);
                    }
                    if (_moduleHandle == IntPtr.Zero)
                    {
                        int err = Marshal.GetLastWin32Error();
                        StatusLabel = "LoadLibrary failed (err " + err + ")";
                        ModDiagnostics.Warn("NativeAvx2Bridge LoadLibraryW failed: " + dllPath + " err=" + err);
                        SyncRuntimeState();
                        return false;
                    }

                    var getCaps = GetExport<GetCpuCapsDelegate>("bfps_get_cpu_caps");
                    if (getCaps == null)
                    {
                        StatusLabel = "Missing bfps_get_cpu_caps export";
                        SyncRuntimeState();
                        return false;
                    }

                    CpuCapsMask = getCaps();
                    IsaSummary = BuildIsaSummary(CpuCapsMask);

                    if ((CpuCapsMask & 0x7u) != 0x7u)
                    {
                        StatusLabel = "CPU lacks AVX2+FMA3 (" + IsaSummary + ")";
                        ModDiagnostics.Info("NativeAvx2Bridge disabled: " + StatusLabel);
                        SyncRuntimeState();
                        return false;
                    }

                    _noiseStep = GetExport<NoisePollutionStepDelegate>("bfps_noise_pollution_step_avx2");
                    _groundFade = GetExport<GroundPollutionFadeDelegate>("bfps_ground_pollution_fade_avx2");
                    _airStep = GetExport<AirPollutionStepDelegate>("bfps_air_pollution_step_avx2");
                    _windPressureSlice = GetExport<WindPressureSliceDelegate>("bfps_wind_pressure_slice_avx2");
                    _windVelocitySlice = GetExport<WindVelocitySliceDelegate>("bfps_wind_velocity_slice_avx2");
                    _trafficSwap = GetExport<TrafficAmbienceSwapDelegate>("bfps_traffic_ambience_swap_avx2");
                    _frameStatsReduce = GetExport<FrameStatsReduceDelegate>("bfps_frame_stats_avx2");
                    _zoneAmbienceSwap = GetExport<ZoneAmbienceSwapDelegate>("bfps_zone_ambience_swap_avx2");
                    _copyFloat2 = GetExport<CopyFloat2Delegate>("bfps_copy_float2_avx2");
                    _groundWaterStep = GetExport<GroundWaterStepDelegate>("bfps_ground_water_step_avx2");

                    if (_noiseStep == null || _groundFade == null || _airStep == null ||
                        _windPressureSlice == null || _windVelocitySlice == null ||
                        _trafficSwap == null || _frameStatsReduce == null ||
                        _zoneAmbienceSwap == null || _copyFloat2 == null || _groundWaterStep == null)
                    {
                        StatusLabel = "Missing AVX2 kernel export(s)";
                        ModDiagnostics.Warn("NativeAvx2Bridge missing one or more kernel exports.");
                        SyncRuntimeState();
                        return false;
                    }

                    IsAvailable = true;
                    StatusLabel = "ACTIVE (AVX2 + FMA3)";
                    FrameStatsRingBuffer.NativeReducer = TryReduceFrameStats;
                    ModDiagnostics.Info("NativeAvx2Bridge initialized: " + IsaSummary + " | " + dllPath);
                    SyncRuntimeState();
                    return true;
                }
                catch (Exception ex)
                {
                    StatusLabel = "Init error: " + ex.Message;
                    ModDiagnostics.Error("NativeAvx2Bridge failed to initialize", ex);
                    SyncRuntimeState();
                    return false;
                }
            }
        }

        public static void Shutdown()
        {
            lock (InitLock)
            {
                // Keep module mapped so any in-flight job worker cannot jump into unmapped memory.
                IsAvailable = false;
                FrameStatsRingBuffer.NativeReducer = null;
                StatusLabel = "Disabled";
                SyncRuntimeState();
            }
        }

        public static int RunNoisePollutionStep(short* map, int size)
        {
            var fn = _noiseStep;
            if (!IsAvailable || fn == null || map == null)
                return 0;

            long t0 = Stopwatch.GetTimestamp();
            int cells = fn(map, size);
            long dt = Stopwatch.GetTimestamp() - t0;
            RecordCall(cells, dt);
            return cells;
        }

        public static int RunGroundPollutionFade(short* map, int count, float fadeAmount, uint seed)
        {
            var fn = _groundFade;
            if (!IsAvailable || fn == null || map == null)
                return 0;

            long t0 = Stopwatch.GetTimestamp();
            int cells = fn(map, count, fadeAmount, seed);
            long dt = Stopwatch.GetTimestamp() - t0;
            RecordCall(cells, dt);
            return cells;
        }

        public static int RunAirPollutionStep(
            short* pollutionMap,
            float* windMap,
            int pollSize,
            int windSize,
            float mapSize,
            float advectionSpeed,
            float fadeAmount,
            uint seed,
            short* scratchBuf)
        {
            var fn = _airStep;
            if (!IsAvailable || fn == null || pollutionMap == null || windMap == null || scratchBuf == null)
                return 0;

            long t0 = Stopwatch.GetTimestamp();
            int cells = fn(pollutionMap, windMap, pollSize, windSize, mapSize, advectionSpeed, fadeAmount, seed, scratchBuf);
            long dt = Stopwatch.GetTimestamp() - t0;
            RecordCall(cells, dt);
            return cells;
        }

        public static int RunWindPressureSlice(
            float* cells,
            int resX,
            int resY,
            int resZ,
            int zStart,
            int zEnd,
            float windX,
            float windY)
        {
            var fn = _windPressureSlice;
            if (!IsAvailable || fn == null || cells == null)
                return 0;

            long t0 = Stopwatch.GetTimestamp();
            int processed = fn(cells, resX, resY, resZ, zStart, zEnd, windX, windY);
            long dt = Stopwatch.GetTimestamp() - t0;
            RecordCall(processed, dt);
            return processed;
        }

        public static int RunWindVelocitySlice(
            float* cells,
            float* heights2D,
            int resX,
            int resY,
            int resZ,
            int zStart,
            int zEnd,
            float terrainMinY,
            float terrainMaxY,
            float layerHeight,
            float airSlowdown,
            float terrainSlowdown,
            float verticalSlowdown,
            float changeFactor)
        {
            var fn = _windVelocitySlice;
            if (!IsAvailable || fn == null || cells == null || heights2D == null)
                return 0;

            long t0 = Stopwatch.GetTimestamp();
            int processed = fn(
                cells, heights2D, resX, resY, resZ, zStart, zEnd,
                terrainMinY, terrainMaxY, layerHeight,
                airSlowdown, terrainSlowdown, verticalSlowdown, changeFactor);
            long dt = Stopwatch.GetTimestamp() - t0;
            RecordCall(processed, dt);
            return processed;
        }

        public static int RunTrafficAmbienceSwap(float* cells, int count)
        {
            var fn = _trafficSwap;
            if (!IsAvailable || fn == null || cells == null)
                return 0;

            long t0 = Stopwatch.GetTimestamp();
            int processed = fn(cells, count);
            long dt = Stopwatch.GetTimestamp() - t0;
            RecordCall(processed, dt);
            return processed;
        }

        public static int RunZoneAmbienceSwap(float* cells, int count)
        {
            var fn = _zoneAmbienceSwap;
            if (!IsAvailable || fn == null || cells == null)
                return 0;

            long t0 = Stopwatch.GetTimestamp();
            int processed = fn(cells, count);
            long dt = Stopwatch.GetTimestamp() - t0;
            RecordCall(processed, dt);
            return processed;
        }

        public static int RunCopyFloat2(float* src, float* dst, int count)
        {
            var fn = _copyFloat2;
            if (!IsAvailable || fn == null || src == null || dst == null)
                return 0;

            long t0 = Stopwatch.GetTimestamp();
            int processed = fn(src, dst, count);
            long dt = Stopwatch.GetTimestamp() - t0;
            RecordCall(processed, dt);
            return processed;
        }

        public static int RunGroundWaterStep(short* map, int size, float replenish, int purification, int* tmpXy)
        {
            var fn = _groundWaterStep;
            if (!IsAvailable || fn == null || map == null || tmpXy == null)
                return 0;

            long t0 = Stopwatch.GetTimestamp();
            int processed = fn(map, size, replenish, purification, tmpXy);
            long dt = Stopwatch.GetTimestamp() - t0;
            RecordCall(processed, dt);
            return processed;
        }

        public static bool TryReduceFrameStats(
            float[] cpuMain,
            float[] cpuGame,
            float[] cpuRender,
            float[] gpu,
            float[] delta,
            int count,
            out float sumMain,
            out float sumGame,
            out float sumRender,
            out float sumGpu,
            out float sumDelta,
            out int gpuBound)
        {
            sumMain = 0f;
            sumGame = 0f;
            sumRender = 0f;
            sumGpu = 0f;
            sumDelta = 0f;
            gpuBound = 0;

            var fn = _frameStatsReduce;
            if (!IsAvailable || fn == null || count <= 0)
                return false;

            float* sums = stackalloc float[5];
            int gb = 0;
            long t0 = Stopwatch.GetTimestamp();
            int res;
            fixed (float* pMain = cpuMain)
            fixed (float* pGame = cpuGame)
            fixed (float* pRender = cpuRender)
            fixed (float* pGpu = gpu)
            fixed (float* pDelta = delta)
            {
                res = fn(pMain, pGame, pRender, pGpu, pDelta, count, sums, &gb);
            }
            long dt = Stopwatch.GetTimestamp() - t0;
            if (res != count)
                return false;

            Interlocked.Increment(ref BetterFpsRuntimeState.Avx2FrameStatsCallsCount);
            if (dt > 0)
                Interlocked.Add(ref BetterFpsRuntimeState.Avx2FrameStatsTotalTicks, dt);

            sumMain = sums[0];
            sumGame = sums[1];
            sumRender = sums[2];
            sumGpu = sums[3];
            sumDelta = sums[4];
            gpuBound = gb;
            return true;
        }

        private static void RecordCall(int cells, long elapsedTicks)
        {
            if (cells <= 0)
                return;
            Interlocked.Increment(ref BetterFpsRuntimeState.Avx2KernelCallsCount);
            Interlocked.Add(ref BetterFpsRuntimeState.Avx2CellsProcessedCount, cells);
            if (elapsedTicks > 0)
                Interlocked.Add(ref BetterFpsRuntimeState.Avx2TotalKernelTicks, elapsedTicks);
        }

        private static void SyncRuntimeState()
        {
            BetterFpsRuntimeState.Avx2Available = IsAvailable;
            BetterFpsRuntimeState.Avx2StatusText = StatusLabel;
            BetterFpsRuntimeState.CpuIsaText = IsaSummary;
        }

        private static T GetExport<T>(string name) where T : class
        {
            IntPtr ptr = GetProcAddress(_moduleHandle, name);
            if (ptr == IntPtr.Zero)
                return null;
            return Marshal.GetDelegateForFunctionPointer(ptr, typeof(T)) as T;
        }

        private static string ComputeShortSha256(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                return hash[0].ToString("x2") + hash[1].ToString("x2") + hash[2].ToString("x2") + hash[3].ToString("x2");
            }
        }

        private static string BuildIsaSummary(uint caps)
        {
            var parts = new string[4];
            int n = 0;
            if ((caps & 1u) != 0u) parts[n++] = "AVX";
            if ((caps & 2u) != 0u) parts[n++] = "AVX2";
            if ((caps & 4u) != 0u) parts[n++] = "FMA3";
            if ((caps & 8u) != 0u) parts[n++] = "BMI2";
            return n == 0 ? "SSE-only" : string.Join(" / ", parts, 0, n);
        }
    }
}
