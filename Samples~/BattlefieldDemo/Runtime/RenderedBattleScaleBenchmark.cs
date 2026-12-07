using System;
using System.Globalization;
using System.IO;
using System.Text;
using Stopwatch = System.Diagnostics.Stopwatch;
using BattleScale.Simulation;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleScale.UnityHost
{
    internal static class RenderedBattleScaleBenchmark
    {
        private static Session session;

        public static bool TryStart(BattleHost host)
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-benchRendered") < 0)
                return false;

            try
            {
                if (Array.IndexOf(args, "-nographics") >= 0 ||
                    SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Rendered benchmark requires an active graphics device; remove -nographics.");

                bool renderOnly = Array.IndexOf(args, "-benchRenderOnly") >= 0;
                bool captureFrameTimings = Array.IndexOf(args, "-benchGpuTiming") >= 0;
                int units = ReadInteger(args, "-benchUnits", 1000);
                double warmupSeconds = ReadNumber(args, "-benchWarmupSeconds", 10);
                double sampleSeconds = ReadNumber(args, "-benchSampleSeconds", 60);
                int width = ReadInteger(args, "-benchWidth", 1280);
                int height = ReadInteger(args, "-benchHeight", 720);
                int targetFps = ReadInteger(args, "-benchTargetFps", 60);
                int vSync = ReadInteger(args, "-benchVSync", 0);
                string output = ReadArgument(args, "-benchOutput") ?? Path.Combine(Environment.CurrentDirectory,
                    "Performance", "Rendered-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
                if (units < 4 || units % 2 != 0 || warmupSeconds < 0 || warmupSeconds > 600 ||
                    double.IsNaN(warmupSeconds) || double.IsInfinity(warmupSeconds) ||
                    double.IsNaN(sampleSeconds) || double.IsInfinity(sampleSeconds) ||
                    sampleSeconds < 1 || sampleSeconds > 600 || width < 320 || height < 200 ||
                    (targetFps != -1 && (targetFps < 1 || targetFps > 360)) || vSync < 0 || vSync > 1)
                    throw new ArgumentOutOfRangeException("benchmark configuration", "Use an even population >= 4, warmup 0..600 s, sample 1..600 s, resolution >= 320x200, target FPS -1 (unlimited) or 1..360, and VSync 0 or 1.");

                var setup = BattleScaleBenchmark.CreateRenderedOpenBattlefield(units);
                host.BeginRenderedBenchmark(setup.Spawns, setup.Map, measureCpuTime: true);
                Screen.fullScreenMode = FullScreenMode.Windowed;
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
                QualitySettings.vSyncCount = vSync;
                Application.targetFrameRate = vSync == 0 ? targetFps : -1;
                Application.runInBackground = true;
                session = new Session(host, setup, units, warmupSeconds, sampleSeconds, width, height,
                    targetFps, vSync, renderOnly, captureFrameTimings, output);
                string mode = renderOnly ? "frozen render only" : "simulation plus rendering";
                Debug.Log($"BattleScale rendered benchmark started: {units} units, mode={mode}, {width}x{height}, VSync={vSync}, target FPS={targetFps}, warmup={warmupSeconds:F1}s, sample={sampleSeconds:F1}s");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Application.Quit(1);
                return true;
            }
            return true;
        }

        public static bool Update(BattleHost host)
        {
            if (session == null)
            {
                host.ClearRenderedInterpolation();
                return false;
            }
            try
            {
                session.Update(host);
            }
            catch (Exception exception)
            {
                session = null;
                Debug.LogException(exception);
                Application.Quit(1);
                return true;
            }
            return true;
        }

        private static int ReadInteger(string[] args, string name, int fallback)
        {
            string value = ReadArgument(args, name);
            return value == null ? fallback : int.Parse(value, CultureInfo.InvariantCulture);
        }

        private static double ReadNumber(string[] args, string name, double fallback)
        {
            string value = ReadArgument(args, name);
            return value == null ? fallback : double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string ReadArgument(string[] args, string name)
        {
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private sealed class Session
        {
            private const int CommandInterval = 100;
            private readonly BattleScaleBenchmark.ScenarioSetup setup;
            private readonly int units, width, height, targetFps, vSync;
            private readonly bool renderOnly;
            private readonly bool captureFrameTimings;
            private readonly double warmupSeconds, sampleSeconds;
            private readonly string outputDirectory;
            private readonly long startTimestamp;
            private readonly double[] frameMilliseconds, renderCpuMilliseconds, frameElapsedSeconds;
            private readonly int[] ticksPerFrame;
            private readonly bool[] focusedFrames;
            private readonly double[] tickMilliseconds, gridMilliseconds, tickElapsedSeconds;
            private readonly long[] queryCandidates, allocatedBytes;
            private readonly int[] alive0, alive1;
            private readonly FrameTiming[] timingBuffer;
            private readonly TimedFrameTiming[] timingSamples;
            private readonly Stopwatch timer = Stopwatch.StartNew();
            private long previousFrameTimestamp;
            private ulong latestTimingTimestamp;
            private ulong sampleTimingStartTimestamp, sampleTimingCutoffTimestamp;
            private int previousFrameTickCount, stepCount, frameCount, tickSampleCount, acceptedOrders;
            private int timingSampleCount, timingPollsWithoutResult, duplicateTimingReads;
            private bool sampleStarted;
            private bool timingSupported;
            private bool timingWindowStarted, timingWindowClosed;
            private bool gpuTimingSupported;
            private string timingStatus;
            private double traveled0, traveled1, sampleStartTravel0, sampleStartTravel1;
            private float2 previousCenter0, previousCenter1;
            private double accumulator;

            public Session(BattleHost host, BattleScaleBenchmark.ScenarioSetup setup, int units,
                double warmupSeconds, double sampleSeconds, int width, int height, int targetFps, int vSync,
                bool renderOnly, bool captureFrameTimings, string outputDirectory)
            {
                this.setup = setup;
                this.units = units;
                this.warmupSeconds = warmupSeconds;
                this.sampleSeconds = sampleSeconds;
                this.width = width;
                this.height = height;
                this.targetFps = targetFps;
                this.vSync = vSync;
                this.renderOnly = renderOnly;
                this.captureFrameTimings = captureFrameTimings;
                this.outputDirectory = outputDirectory;
                startTimestamp = Stopwatch.GetTimestamp();
                const int MaxSampledFramesPerSecond = 1000;
                int capacityFps = MaxSampledFramesPerSecond;
                int frameCapacity = checked((int)Math.Ceiling(sampleSeconds * capacityFps) + 8);
                int timingCapacity = checked(frameCapacity + 256);
                int tickCapacity = checked((int)Math.Ceiling(sampleSeconds * 80) + 32);
                frameMilliseconds = new double[frameCapacity];
                renderCpuMilliseconds = new double[frameCapacity];
                frameElapsedSeconds = new double[frameCapacity];
                ticksPerFrame = new int[frameCapacity];
                focusedFrames = new bool[frameCapacity];
                timingBuffer = captureFrameTimings ? new FrameTiming[64] : null;
                timingSamples = captureFrameTimings ? new TimedFrameTiming[timingCapacity] : null;
                tickMilliseconds = new double[tickCapacity];
                gridMilliseconds = new double[tickCapacity];
                tickElapsedSeconds = new double[tickCapacity];
                queryCandidates = new long[tickCapacity];
                allocatedBytes = new long[tickCapacity];
                alive0 = new int[tickCapacity];
                alive1 = new int[tickCapacity];
                previousCenter0 = setup.Spawns[0].Center;
                previousCenter1 = setup.Spawns[1].Center;
                bool featureEnabled = !captureFrameTimings || FrameTimingManager.IsFeatureEnabled();
                timingSupported = captureFrameTimings && featureEnabled && SystemInfo.supportsDynamicResolution &&
                    SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12;
                timingStatus = !captureFrameTimings ? "disabled" : !featureEnabled
                    ? "unsupported-feature-disabled" : !SystemInfo.supportsDynamicResolution
                        ? "unsupported-dynamic-resolution" : SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D12
                            ? "unsupported-requires-d3d12" : "supported";
                gpuTimingSupported = timingSupported && FrameTimingManager.GetGpuTimerFrequency() > 0;
            }

            public void Update(BattleHost host)
            {
                long timestamp = Stopwatch.GetTimestamp();
                double elapsedSeconds = (timestamp - startTimestamp) / (double)Stopwatch.Frequency;
                bool sampleWindowEnded = elapsedSeconds >= warmupSeconds + sampleSeconds;
                if (captureFrameTimings && timingSupported && sampleWindowEnded && !timingWindowClosed)
                {
                    timingWindowClosed = true;
                    sampleTimingCutoffTimestamp = latestTimingTimestamp;
                }
                if (captureFrameTimings && timingSupported)
                    ReadFrameTimings(elapsedSeconds);
                if (captureFrameTimings && timingSupported && !timingWindowStarted && elapsedSeconds >= warmupSeconds)
                {
                    timingWindowStarted = true;
                    sampleTimingStartTimestamp = latestTimingTimestamp;
                }
                if (previousFrameTimestamp != 0 && elapsedSeconds >= warmupSeconds && elapsedSeconds < warmupSeconds + sampleSeconds)
                    RecordFrame(elapsedSeconds,
                        (timestamp - previousFrameTimestamp) * (1000d / Stopwatch.Frequency),
                        host.LastRenderCpuMilliseconds, stepCount - previousFrameTickCount);
                previousFrameTimestamp = timestamp;
                previousFrameTickCount = stepCount;

                if (elapsedSeconds >= warmupSeconds && !sampleStarted)
                {
                    sampleStarted = true;
                    sampleStartTravel0 = traveled0;
                    sampleStartTravel1 = traveled1;
                }

                if (elapsedSeconds >= warmupSeconds + sampleSeconds)
                {
                    if (captureFrameTimings && timingSupported && elapsedSeconds < warmupSeconds + sampleSeconds + 1)
                        return;
                    Finish();
                    return;
                }

                if (renderOnly)
                {
                    host.SetRenderedInterpolation(1);
                }
                else
                {
                    accumulator += Math.Min(Time.unscaledDeltaTime, 0.2f);
                    while (accumulator >= BattleSimulation.TickSeconds)
                    {
                        if (stepCount % CommandInterval == 0)
                        {
                            bool outbound = (stepCount / CommandInterval) % 2 == 0;
                            for (int squad = 0; squad < 2; squad++)
                            {
                                float2 destination = outbound
                                    ? setup.Destinations[squad]
                                    : setup.Spawns[squad].Center;
                                host.Simulation.TryQueueMove(squad, destination);
                            }
                        }

                        double stepElapsed = (Stopwatch.GetTimestamp() - startTimestamp) / (double)Stopwatch.Frequency;
                        long before = GC.GetAllocatedBytesForCurrentThread();
                        host.Simulation.Step();
                        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                        BattleFrame frame = host.Frame;
                        traveled0 += math.distance(previousCenter0, frame.GetSquad(0).Center);
                        traveled1 += math.distance(previousCenter1, frame.GetSquad(1).Center);
                        previousCenter0 = frame.GetSquad(0).Center;
                        previousCenter1 = frame.GetSquad(1).Center;
                        if (stepCount == 0)
                            for (int squad = 0; squad < 2; squad++)
                                if (frame.GetSquad(squad).MoveOrder == MoveOrderStatus.Accepted) acceptedOrders++;
                        if (stepElapsed >= warmupSeconds && stepElapsed < warmupSeconds + sampleSeconds)
                            RecordTick(frame, stepElapsed - warmupSeconds, allocated);

                        stepCount++;
                        accumulator -= BattleSimulation.TickSeconds;
                    }

                    host.SetRenderedInterpolation((float)(accumulator / BattleSimulation.TickSeconds));
                }
            }

            private void ReadFrameTimings(double elapsedSeconds)
            {
                FrameTimingManager.CaptureFrameTimings();
                uint count = FrameTimingManager.GetLatestTimings((uint)timingBuffer.Length, timingBuffer);
                if (count == 0)
                {
                    timingPollsWithoutResult++;
                    return;
                }

                for (int i = (int)count - 1; i >= 0; i--)
                {
                    FrameTiming timing = timingBuffer[i];
                    ulong frameTimestamp = timing.frameStartTimestamp;
                    if (frameTimestamp <= latestTimingTimestamp)
                    {
                        duplicateTimingReads++;
                        continue;
                    }
                    latestTimingTimestamp = frameTimestamp;
                    if (!timingWindowStarted || frameTimestamp <= sampleTimingStartTimestamp ||
                        (timingWindowClosed && frameTimestamp > sampleTimingCutoffTimestamp))
                        continue;
                    if (timingSampleCount >= timingSamples.Length)
                        throw new InvalidOperationException("Frame timing sample capacity exceeded.");
                    timingSamples[timingSampleCount++] = new TimedFrameTiming
                    {
                        Timing = timing,
                        RetrievedElapsedSeconds = elapsedSeconds
                    };
                }
            }

            private void RecordFrame(double elapsedSeconds, double milliseconds, double renderCpuMilliseconds, int frameTicks)
            {
                if (frameCount >= frameMilliseconds.Length)
                    throw new InvalidOperationException("Rendered frame sample capacity exceeded (1000 frames/s); reduce sample duration or set a positive target frame cap.");
                frameElapsedSeconds[frameCount] = elapsedSeconds - warmupSeconds;
                frameMilliseconds[frameCount] = milliseconds;
                this.renderCpuMilliseconds[frameCount] = renderCpuMilliseconds;
                ticksPerFrame[frameCount] = frameTicks;
                focusedFrames[frameCount] = Application.isFocused;
                frameCount++;
            }

            private void RecordTick(BattleFrame frame, double elapsedSeconds, long allocated)
            {
                if (tickSampleCount >= tickMilliseconds.Length)
                    throw new InvalidOperationException("Rendered Tick sample capacity exceeded.");
                tickElapsedSeconds[tickSampleCount] = elapsedSeconds;
                tickMilliseconds[tickSampleCount] = frame.StepMilliseconds;
                gridMilliseconds[tickSampleCount] = frame.GridBuildMilliseconds;
                queryCandidates[tickSampleCount] = frame.CandidatesExamined;
                allocatedBytes[tickSampleCount] = allocated;
                alive0[tickSampleCount] = frame.GetLivingCount(0);
                alive1[tickSampleCount] = frame.GetLivingCount(1);
                tickSampleCount++;
            }

            private void Finish()
            {
                if (frameCount < 2 ||
                    (renderOnly && tickSampleCount != 0) ||
                    (!renderOnly && (tickSampleCount == 0 || acceptedOrders < 2 ||
                        traveled0 - sampleStartTravel0 < 0.25 || traveled1 - sampleStartTravel1 < 0.25)))
                    throw new InvalidOperationException($"Rendered workload invalid: frames={frameCount}, ticks={tickSampleCount}, accepted opening orders={acceptedOrders}, measured travel m team 0/1={Format4(traveled0 - sampleStartTravel0)}/{Format4(traveled1 - sampleStartTravel1)}.");

                Directory.CreateDirectory(outputDirectory);
                string prefix = Path.Combine(outputDirectory, $"BattleScale-RenderedOpen-{units}");
                File.WriteAllText(prefix + ".frames.csv", FramesCsv(), new UTF8Encoding(false));
                File.WriteAllText(prefix + ".ticks.csv", TicksCsv(), new UTF8Encoding(false));
                File.WriteAllText(prefix + ".summary.txt", Summary(), Encoding.UTF8);
                File.WriteAllText(prefix + ".environment.txt", EnvironmentInfo(), Encoding.UTF8);
                if (captureFrameTimings)
                    File.WriteAllText(prefix + ".frame-timings.csv", FrameTimingsCsv(), new UTF8Encoding(false));
                Debug.Log($"BattleScale rendered benchmark saved to {Path.GetFullPath(outputDirectory)} ({frameCount} frames, {tickSampleCount} ticks)");
                session = null;
                Application.Quit(0);
            }

            private string FramesCsv()
            {
                var csv = new StringBuilder("SampleFrame,ElapsedSeconds,FrameMilliseconds,LateUpdateCpuMilliseconds,SimulationTicksInFrame,WindowFocused,Mode\n");
                for (int i = 0; i < frameCount; i++)
                    csv.Append(i.ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(Format6(frameElapsedSeconds[i])).Append(',').Append(Format6(frameMilliseconds[i])).Append(',')
                        .Append(Format6(renderCpuMilliseconds[i])).Append(',')
                        .Append(ticksPerFrame[i].ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(focusedFrames[i] ? "true" : "false").Append(',')
                        .Append(renderOnly ? "render-only-frozen" : "simulation-and-rendering").Append('\n');
                return csv.ToString();
            }

            private string TicksCsv()
            {
                var csv = new StringBuilder("SampleTick,ElapsedSeconds,StepMilliseconds,GridBuildMilliseconds,QueryCandidates,AllocatedBytes,AliveTeam0,AliveTeam1\n");
                for (int i = 0; i < tickSampleCount; i++)
                    csv.Append(i.ToString(CultureInfo.InvariantCulture)).Append(',').Append(Format6(tickElapsedSeconds[i])).Append(',')
                        .Append(Format6(tickMilliseconds[i])).Append(',').Append(Format6(gridMilliseconds[i])).Append(',')
                        .Append(queryCandidates[i].ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(allocatedBytes[i].ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(alive0[i].ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(alive1[i].ToString(CultureInfo.InvariantCulture)).Append('\n');
                return csv.ToString();
            }

            private string Summary()
            {
                string tickStats = tickSampleCount == 0 ? "n/a" : Percentiles(tickMilliseconds, tickSampleCount);
                string gridStats = tickSampleCount == 0 ? "n/a" : Percentiles(gridMilliseconds, tickSampleCount);
                string candidateStats = tickSampleCount == 0 ? "n/a" : Percentiles(queryCandidates, tickSampleCount);
                string allocationStats = tickSampleCount == 0 ? "n/a" : Percentiles(allocatedBytes, tickSampleCount);
                string population = tickSampleCount == 0
                    ? "n/a"
                    : $"team 0 {Min(alive0, tickSampleCount)} / {Max(alive0, tickSampleCount)}; team 1 {Min(alive1, tickSampleCount)} / {Max(alive1, tickSampleCount)}";
                return $"Scenario: Open Battlefield\nMode: {(renderOnly ? "render-only frozen snapshot (Simulation.Step skipped)" : "simulation plus rendering")}\nUnits: {units}\nWarmup seconds: {Format4(warmupSeconds)}\nSample seconds: {Format4(sampleSeconds)}\n" +
                    $"Sampled frames: {frameCount}\nSampled Ticks: {tickSampleCount}\nAccepted initial move orders: {acceptedOrders}\n" +
                    $"Measured travel meters team 0/1: {Format4(traveled0 - sampleStartTravel0)} / {Format4(traveled1 - sampleStartTravel1)}\n" +
                    $"Frame P50/P95/P99 ms: {Percentiles(frameMilliseconds, frameCount)}\n" +
                    $"LateUpdate CPU P50/P95/P99 ms: {Percentiles(renderCpuMilliseconds, frameCount)}\n" +
                    $"Simulation Tick P50/P95/P99 ms: {tickStats}\nGrid P50/P95/P99 ms: {gridStats}\n" +
                    $"Query candidates P50/P95/P99: {candidateStats}\nManaged bytes/Tick P50/P95/P99: {allocationStats}\n" +
                    $"Alive unit ranges: {population}\nFocused sampled frames: {CountFocusedFrames()} / {frameCount}\n" +
                    (captureFrameTimings ? FrameTimingSummary() : "") +
                    $"Window: {Screen.width}x{Screen.height}; requested {width}x{height}\nVSync count: {QualitySettings.vSyncCount}; targetFrameRate: {Application.targetFrameRate}\n" +
                    "LateUpdate CPU time covers host-side drawing work, including unit transform preparation and render-command submission; it is not GPU execution time.\n";
            }

            private static string Percentiles(double[] values, int count) =>
                $"{Format4(PercentileDouble(values, count, .50))} / {Format4(PercentileDouble(values, count, .95))} / {Format4(PercentileDouble(values, count, .99))}";

            private static string Percentiles(long[] values, int count) =>
                $"{PercentileLong(values, count, .50)} / {PercentileLong(values, count, .95)} / {PercentileLong(values, count, .99)}";

            private string EnvironmentInfo() =>
                $"Unity: {Application.unityVersion}\nBuild GUID: {Application.buildGUID}\nSource revision: {Environment.GetEnvironmentVariable("BATTLESCALE_SOURCE_REVISION") ?? "unspecified"}\n" +
                $"Platform: {Application.platform}\nOS: {SystemInfo.operatingSystem}\nCPU: {SystemInfo.processorType} ({SystemInfo.processorCount} logical processors)\nRAM MB: {SystemInfo.systemMemorySize}\n" +
                $"Graphics: {SystemInfo.graphicsDeviceType} / {SystemInfo.graphicsDeviceName}\nRendering: headful Windows Player; frame intervals measured between Update starts\n" +
                (captureFrameTimings ? $"Frame timing capture: {timingStatus}; Frame Timing Stats enabled={FrameTimingManager.IsFeatureEnabled()}; dynamic resolution supported={SystemInfo.supportsDynamicResolution}; CPU timer frequency={FrameTimingManager.GetCpuTimerFrequency()}; GPU timer frequency={FrameTimingManager.GetGpuTimerFrequency()}\n" : "Frame timing capture: disabled\n") +
                $"Mode: {(renderOnly ? "render-only frozen snapshot; simulation Steps skipped" : "simulation plus rendering")}\n" +
                $"Window requested/actual: {width}x{height} / {Screen.width}x{Screen.height}\nVSync count: {QualitySettings.vSyncCount}\nRequested target FPS: {targetFps}\nEffective targetFrameRate: {Application.targetFrameRate}\n" +
                $"Warmup/sample seconds: {Format4(warmupSeconds)} / {Format4(sampleSeconds)}\nUnits: {units}\n" +
                $"Map min/max: {Format2(setup.Map.Min)} / {Format2(setup.Map.Max)}\n" +
                $"Squad 0 team 0 units {setup.Spawns[0].MemberCount} center {Format2(setup.Spawns[0].Center)} order {Format2(setup.Destinations[0])}\n" +
                $"Squad 1 team 1 units {setup.Spawns[1].MemberCount} center {Format2(setup.Spawns[1].Center)} order {Format2(setup.Destinations[1])}\n" +
                "FrameMilliseconds is wall time between rendered-frame Update starts; LateUpdateCpuMilliseconds is host-side CPU time for the full LateUpdate drawing work, including transform preparation and render-command submission, not GPU time. Simulation StepMilliseconds is reported separately.\n";

            private string FrameTimingsCsv()
            {
                var csv = new StringBuilder("TimingSample,FrameStartTimestamp,RetrievedElapsedSeconds,CpuFrameMilliseconds,CpuMainThreadMilliseconds,CpuRenderThreadMilliseconds,CpuPresentWaitMilliseconds,GpuFrameMilliseconds,TimingStatus\n");
                if (!timingSupported)
                    return csv.Append(",,,,,,,,").Append(timingStatus).Append('\n').ToString();
                if (timingSampleCount == 0)
                    return csv.Append(",,,,,,,,missing-no-completed-timing-samples\n").ToString();
                for (int i = 0; i < timingSampleCount; i++)
                {
                    FrameTiming timing = timingSamples[i].Timing;
                    csv.Append(i.ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(timing.frameStartTimestamp.ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(Format6(timingSamples[i].RetrievedElapsedSeconds)).Append(',')
                        .Append(PositiveTiming(timing.cpuFrameTime)).Append(',')
                        .Append(PositiveTiming(timing.cpuMainThreadFrameTime)).Append(',')
                        .Append(PositiveTiming(timing.cpuRenderThreadFrameTime)).Append(',')
                        .Append(PositiveTiming(timing.cpuMainThreadPresentWaitTime)).Append(',')
                        .Append(PositiveTiming(timing.gpuFrameTime)).Append(',')
                        .Append(IsPositiveFinite(timing.gpuFrameTime) ? "sampled" : !gpuTimingSupported
                            ? "unsupported-gpu-timer" : "missing-gpu-sample").Append('\n');
                }
                return csv.ToString();
            }

            private string FrameTimingSummary()
            {
                int gpuCount = 0, cpuCount = 0;
                var gpu = new double[timingSampleCount];
                var cpu = new double[timingSampleCount];
                for (int i = 0; i < timingSampleCount; i++)
                {
                    double gpuTime = timingSamples[i].Timing.gpuFrameTime;
                    double cpuTime = timingSamples[i].Timing.cpuFrameTime;
                    if (IsPositiveFinite(gpuTime)) gpu[gpuCount++] = gpuTime;
                    if (IsPositiveFinite(cpuTime)) cpu[cpuCount++] = cpuTime;
                }
                return $"Frame timing capture status: {timingStatus}\nUnique timing rows: {timingSampleCount}; CPU timing rows: {cpuCount}; GPU timing rows: {gpuCount}; empty polls: {timingPollsWithoutResult}; duplicate/old reads: {duplicateTimingReads}\n" +
                    $"FrameTiming CPU frame P50/P95/P99 ms: {(cpuCount == 0 ? "n/a" : Percentiles(cpu, cpuCount))}\n" +
                    $"FrameTiming GPU capture status: {GpuTimingStatus()}\n" +
                    $"FrameTiming GPU P50/P95/P99 ms: {(gpuCount == 0 ? "n/a" : Percentiles(gpu, gpuCount))}\n" +
                    "FrameTimingManager GPU time is reported only for positive finite GPU samples; missing/zero GPU values are not measurements. Timing rows retain Unity's frameStartTimestamp because completed samples can arrive late.\n";
            }

            private static bool IsPositiveFinite(double value) => value > 0 && !double.IsNaN(value) && !double.IsInfinity(value);
            private static string PositiveTiming(double milliseconds) => IsPositiveFinite(milliseconds) ? Format6(milliseconds) : "";

            private string GpuTimingStatus() => !timingSupported ? timingStatus
                : gpuTimingSupported ? "supported" : "unsupported-gpu-timer-frequency";

            private struct TimedFrameTiming
            {
                public FrameTiming Timing;
                public double RetrievedElapsedSeconds;
            }

            private int CountFocusedFrames()
            {
                int count = 0;
                for (int i = 0; i < frameCount; i++)
                    if (focusedFrames[i]) count++;
                return count;
            }

            private static string Format2(float2 value) => $"({Format4(value.x)},{Format4(value.y)})";
            private static string Format4(double value) => value.ToString("F4", CultureInfo.InvariantCulture);
            private static string Format6(double value) => value.ToString("F6", CultureInfo.InvariantCulture);
            private static int Min(int[] values, int count) { int result = int.MaxValue; for (int i = 0; i < count; i++) result = Math.Min(result, values[i]); return result; }
            private static int Max(int[] values, int count) { int result = int.MinValue; for (int i = 0; i < count; i++) result = Math.Max(result, values[i]); return result; }
            private static double PercentileDouble(double[] values, int count, double percentile)
            {
                var copy = new double[count]; Array.Copy(values, copy, count); Array.Sort(copy);
                return copy[(int)Math.Ceiling(percentile * count) - 1];
            }
            private static long PercentileLong(long[] values, int count, double percentile)
            {
                var copy = new long[count]; Array.Copy(values, copy, count); Array.Sort(copy);
                return copy[(int)Math.Ceiling(percentile * count) - 1];
            }
            private static int Integer(string[] args, string name, int fallback)
            {
                string value = Argument(args, name);
                return value == null ? fallback : int.Parse(value, CultureInfo.InvariantCulture);
            }
            private static double Number(string[] args, string name, double fallback)
            {
                string value = Argument(args, name);
                return value == null ? fallback : double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
            }
            private static string Argument(string[] args, string name)
            {
                int index = Array.IndexOf(args, name);
                return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
            }
        }
    }
}
