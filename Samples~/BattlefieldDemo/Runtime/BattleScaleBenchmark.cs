using System;
using System.Globalization;
using System.IO;
using System.Text;
using BattleScale.Simulation;
using Unity.Mathematics;
using UnityEngine;

namespace BattleScale.UnityHost
{
    internal static class BattleScaleBenchmark
    {
        private const int CommandInterval = 100;

        public static bool TryRunFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            string unitArg = Argument(args, "-benchUnits");
            if (unitArg == null)
                return false;

            try
            {
                int[] counts = Array.ConvertAll(unitArg.Split(','), int.Parse);
                int warmupTicks = int.Parse(Argument(args, "-benchWarmup") ?? "200");
                int sampleTicks = int.Parse(Argument(args, "-benchTicks") ?? "1000");
                string output = Argument(args, "-benchOutput") ?? Path.Combine(Environment.CurrentDirectory, "Performance");
                foreach (int count in counts)
                    Run(count, warmupTicks, sampleTicks, output);
                Debug.Log($"BattleScale benchmark results saved to {Path.GetFullPath(output)}");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }

            Application.Quit();
            return true;
        }

        private static void Run(int unitCount, int warmupTicks, int sampleTicks, string outputDirectory)
        {
            if (unitCount < 2 || unitCount % 2 != 0 || warmupTicks < 0 || sampleTicks <= 0)
                throw new ArgumentOutOfRangeException(nameof(unitCount), "Use an even unit count, nonnegative warmup, and positive sample length.");

            Directory.CreateDirectory(outputDirectory);
            var spawns = CreateSpawns(unitCount, out float startX, out float halfHeight);
            var map = new BattlefieldMap(new float2(-startX - 50, -halfHeight - 15),
                new float2(startX + 50, halfHeight + 15));
            var stepTimes = new double[sampleTicks];
            var gridTimes = new double[sampleTicks];
            var candidates = new long[sampleTicks];
            var allocations = new long[sampleTicks];
            string name = $"BattleScale-{unitCount}";
            string csvPath = Path.Combine(outputDirectory, name + ".csv");
            using var battle = new BattleSimulation(spawns, map);
            using (var csv = new StreamWriter(csvPath, false, Encoding.UTF8))
            {
                csv.WriteLine("SampleTick,StepMilliseconds,GridBuildMilliseconds,QueryCandidates,AllocatedBytes,AliveUnits");
                for (int tick = 0; tick < warmupTicks + sampleTicks; tick++)
                {
                    if (tick % CommandInterval == 0)
                    {
                        float side = (tick / CommandInterval) % 2 == 0 ? 1 : -1;
                        battle.TryQueueMove(0, new float2(-startX, side * 5));
                        battle.TryQueueMove(1, new float2(startX, -side * 5));
                    }

                    long before = GC.GetAllocatedBytesForCurrentThread();
                    battle.Step();
                    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                    if (tick < warmupTicks)
                        continue;

                    int sample = tick - warmupTicks;
                    var frame = battle.ReadFrame();
                    stepTimes[sample] = frame.StepMilliseconds;
                    gridTimes[sample] = frame.GridBuildMilliseconds;
                    candidates[sample] = frame.CandidatesExamined;
                    allocations[sample] = allocated;
                    csv.WriteLine(string.Join(",", sample.ToString(CultureInfo.InvariantCulture),
                        Format(stepTimes[sample]), Format(gridTimes[sample]),
                        candidates[sample].ToString(CultureInfo.InvariantCulture),
                        allocations[sample].ToString(CultureInfo.InvariantCulture),
                        frame.Positions.Length.ToString(CultureInfo.InvariantCulture)));
                }
            }

            string summaryPath = Path.Combine(outputDirectory, name + ".summary.txt");
            File.WriteAllText(summaryPath, Summary(unitCount, warmupTicks, sampleTicks, stepTimes,
                gridTimes, candidates, allocations), Encoding.UTF8);
            File.WriteAllText(Path.Combine(outputDirectory, name + ".environment.txt"), EnvironmentInfo(unitCount,
                warmupTicks, sampleTicks, csvPath), Encoding.UTF8);
        }

        private static SquadSpawn[] CreateSpawns(int unitCount, out float startX, out float halfHeight)
        {
            int eachTeam = unitCount / 2;
            int columns = (int)Math.Ceiling(Math.Sqrt(eachTeam));
            int rows = (eachTeam - 1) / columns + 1;
            float halfWidth = (Math.Min(columns, eachTeam) - 1) * 0.5f;
            halfHeight = (rows - 1) * 0.5f;
            startX = halfWidth + 17.5f;
            return new[]
            {
                new SquadSpawn(0, new float2(-startX, -5), eachTeam, columns, 1),
                new SquadSpawn(1, new float2(startX, 5), eachTeam, columns, 1)
            };
        }

        private static string Summary(int units, int warmupTicks, int sampleTicks, double[] stepTimes,
            double[] gridTimes, long[] candidates, long[] allocations)
        {
            Array.Sort(candidates);
            Array.Sort(allocations);
            return $"Units: {units}\nWarmup ticks: {warmupTicks}\nSample ticks: {sampleTicks}\n" +
                $"Tick P50 (ms): {Percentile(stepTimes, 0.50):F4}\nTick P95 (ms): {Percentile(stepTimes, 0.95):F4}\n" +
                $"Grid P50 (ms): {Percentile(gridTimes, 0.50):F4}\nGrid P95 (ms): {Percentile(gridTimes, 0.95):F4}\n" +
                $"Query candidates P50: {Percentile(candidates, 0.50)}\nQuery candidates P95: {Percentile(candidates, 0.95)}\n" +
                $"Managed bytes per Tick P50: {Percentile(allocations, 0.50)}\n" +
                $"Managed bytes per Tick P95: {Percentile(allocations, 0.95)}\n";
        }

        private static string EnvironmentInfo(int units, int warmupTicks, int sampleTicks, string csvPath) =>
            $"Unity: {Application.unityVersion}\nBuild: {Application.buildGUID}\n" +
            $"OS: {SystemInfo.operatingSystem}\nCPU: {SystemInfo.processorType} ({SystemInfo.processorCount} logical processors)\n" +
            $"RAM MB: {SystemInfo.systemMemorySize}\nGraphics: {SystemInfo.graphicsDeviceType}\n" +
            $"Units: {units}\nWarmup ticks: {warmupTicks}\nSample ticks: {sampleTicks}\n" +
            "Scenario: two equal opposing formations alternate 10 m lateral march orders every 100 ticks; no combat, fixed population.\n" +
            "QueryCandidates counts ORCA neighborhood and combat target scan candidates per Tick.\n" +
            $"Raw data: {Path.GetFileName(csvPath)}\n";

        private static string Argument(string[] args, string name)
        {
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private static double Percentile(double[] values, double percentile)
        {
            var sorted = (double[])values.Clone();
            Array.Sort(sorted);
            return sorted[(int)Math.Ceiling(percentile * sorted.Length) - 1];
        }

        private static long Percentile(long[] sortedValues, double percentile) =>
            sortedValues[(int)Math.Ceiling(percentile * sortedValues.Length) - 1];

        private static string Format(double value) => value.ToString("F6", CultureInfo.InvariantCulture);
    }
}
