using System;
using Stopwatch = System.Diagnostics.Stopwatch;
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
        private const int SpatialQueryCenterCount = 128;
        private const int SpatialQueryWarmupPasses = 1;
        private const int SpatialQueryMeasuredPasses = 5;
        // Mirrors UnitAvoidance's swept-collision broad phase: body diameter + two ticks of max travel + epsilon.
        private const float AvoidanceQueryRadius = 2 * BattlefieldMap.UnitRadius + 2 * 12 * BattleSimulation.TickSeconds + 0.0001f;
        private const float CombatSightRadius = 32f;

        private enum Scenario
        {
            Control,
            OpenBattlefield,
            Chokepoint,
            DenseMelee,
            RangedWarfare
        }

        private sealed class Samples
        {
            public readonly double[] Tick;
            public readonly TickPhaseTimings[] Phases;
            public readonly long[] NativePayload;
            public readonly long[] UnityAllocated;
            public readonly long[] UnityReserved;
            public readonly double[] Grid;
            public readonly long[] Candidates;
            public readonly int[] TargetSearches;
            public readonly long[] Allocated;
            public readonly int[] Alive0;
            public readonly int[] Alive1;
            public readonly int[] Attacks0;
            public readonly int[] Attacks1;
            public readonly int[] Infantry0;
            public readonly int[] Infantry1;
            public readonly int[] Archer0;
            public readonly int[] Archer1;
            public readonly int[] Outcome;
            public readonly int[] SingleFileSquads;
            public readonly int[] ReformingSquads;
            public readonly int[] Crossing0;
            public readonly int[] Crossing1;
            public readonly int[] Active0;
            public readonly int[] Active1;
            public readonly double[] Traveled0;
            public readonly double[] Traveled1;

            public Samples(int count, bool profile)
            {
                Tick = new double[count]; Grid = new double[count]; Candidates = new long[count];
                TargetSearches = new int[count];
                if (profile)
                {
                    Phases = new TickPhaseTimings[count]; NativePayload = new long[count];
                    UnityAllocated = new long[count]; UnityReserved = new long[count];
                }
                Allocated = new long[count]; Alive0 = new int[count]; Alive1 = new int[count];
                Attacks0 = new int[count]; Attacks1 = new int[count]; Infantry0 = new int[count];
                Infantry1 = new int[count]; Archer0 = new int[count]; Archer1 = new int[count];
                Outcome = new int[count]; SingleFileSquads = new int[count]; ReformingSquads = new int[count];
                Crossing0 = new int[count]; Crossing1 = new int[count]; Active0 = new int[count]; Active1 = new int[count];
                Traveled0 = new double[count]; Traveled1 = new double[count];
            }
        }

        public static bool TryRunFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-benchRendered") >= 0)
                return false;
            if (Array.IndexOf(args, "-benchSpatialCompare") >= 0)
            {
                try
                {
                    string unitValue = Argument(args, "-benchUnits");
                    if (!int.TryParse(unitValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int units))
                        throw new ArgumentException("-benchSpatialCompare requires one -benchUnits value.");
                    Scenario scenario = ParseScenario(Argument(args, "-benchScenario"));
                    string output = Argument(args, "-benchOutput") ?? Path.Combine(Environment.CurrentDirectory, "SpatialComparison");
                    RunSpatialComparison(scenario, units, output);
                    Debug.Log($"BattleScale spatial query comparison saved to {Path.GetFullPath(output)}");
                    Application.Quit(0);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    Application.Quit(1);
                }
                return true;
            }
            string unitArg = Argument(args, "-benchUnits");
            if (unitArg == null)
                return false;

            try
            {
                int[] counts = Array.ConvertAll(unitArg.Split(','), value => int.Parse(value, CultureInfo.InvariantCulture));
                string output = Argument(args, "-benchOutput") ?? Path.Combine(Environment.CurrentDirectory, "Performance");
                Scenario scenario = ParseScenario(Argument(args, "-benchScenario"));
                bool profile = Array.IndexOf(args, "-benchProfile") >= 0;
                MotionBackend motionBackend = ParseMotionBackend(Argument(args, "-benchMotionBackend"));
                int defaultWarmup = scenario == Scenario.Control ? 200 : 0;
                int defaultSamples = scenario == Scenario.Control ? 1000 : scenario == Scenario.Chokepoint ? 1800 : 300;
                int warmupTicks = int.Parse(Argument(args, "-benchWarmup") ?? defaultWarmup.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                int sampleTicks = int.Parse(Argument(args, "-benchTicks") ?? defaultSamples.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                foreach (int count in counts)
                    Run(scenario, count, warmupTicks, sampleTicks, output, profile, motionBackend);
                Debug.Log($"BattleScale {ScenarioName(scenario)} benchmark results saved to {Path.GetFullPath(output)}");
                Application.Quit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Application.Quit(1);
            }

            return true;
        }

        private static void Run(Scenario scenario, int unitCount, int warmupTicks, int sampleTicks,
            string outputDirectory, bool profile, MotionBackend motionBackend)
        {
            if (unitCount < 2 || unitCount % 2 != 0 || warmupTicks < 0 || sampleTicks <= 0)
                throw new ArgumentOutOfRangeException(nameof(unitCount), "Use an even unit count, nonnegative warmup, and positive sample length.");
            if (scenario != Scenario.Control && unitCount < 4)
                throw new ArgumentOutOfRangeException(nameof(unitCount), "Named scenarios require at least two units per team.");

            ScenarioSetup setup = CreateScenario(scenario, unitCount);
            var samples = new Samples(sampleTicks, profile);
            int acceptedOrders = 0;
            int totalCrossings0 = 0, totalCrossings1 = 0;
            using var battle = new BattleSimulation(setup.Spawns, setup.Map, motionBackend);
            if (profile)
                battle.EnablePhaseTimings();
            var crossedTeam0 = new bool[unitCount];
            var crossedTeam1 = new bool[unitCount];
            float2 previousCenter0 = setup.Spawns[0].Center;
            float2 previousCenter1 = setup.Spawns[1].Center;
            double traveled0 = 0, traveled1 = 0, sampleStartTraveled0 = 0, sampleStartTraveled1 = 0;
            if (setup.StartsBattle && !battle.StartBattle())
                throw new InvalidOperationException("Scenario failed to start combat.");

            for (int tick = 0; tick < warmupTicks + sampleTicks; tick++)
            {
                if (tick == warmupTicks)
                {
                    sampleStartTraveled0 = traveled0;
                    sampleStartTraveled1 = traveled1;
                }
                if (tick == 0 && (scenario is Scenario.Control or Scenario.OpenBattlefield or Scenario.Chokepoint))
                    QueueOpeningOrders(battle, scenario, setup, tick);
                else if (scenario == Scenario.Control && tick % CommandInterval == 0)
                    QueueOpeningOrders(battle, scenario, setup, tick);

                long before = GC.GetAllocatedBytesForCurrentThread();
                battle.Step();
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                BattleFrame frame = battle.ReadFrame();
                traveled0 += math.distance(previousCenter0, frame.GetSquad(0).Center);
                traveled1 += math.distance(previousCenter1, frame.GetSquad(1).Center);
                previousCenter0 = frame.GetSquad(0).Center;
                previousCenter1 = frame.GetSquad(1).Center;
                if (scenario == Scenario.Chokepoint)
                {
                    for (int row = 0; row < frame.Positions.Length; row++)
                    {
                        int squad = frame.GetUnitSquad(row);
                        if (squad >= 2) continue;
                        float previousX = frame.PreviousPositions[row].x;
                        float currentX = frame.Positions[row].x;
                        if (squad == 0 && previousX < 0 && currentX >= 0 && !crossedTeam0[row])
                        {
                            crossedTeam0[row] = true;
                            if (tick >= warmupTicks) totalCrossings0++;
                        }
                        else if (squad == 1 && previousX >= 0 && currentX < 0 && !crossedTeam1[row])
                        {
                            crossedTeam1[row] = true;
                            if (tick >= warmupTicks) totalCrossings1++;
                        }
                    }
                }
                if (tick == 0)
                    for (int squad = 0; squad < frame.SquadCount; squad++)
                        if (frame.GetSquad(squad).MoveOrder == MoveOrderStatus.Accepted) acceptedOrders++;
                if (tick < warmupTicks)
                    continue;

                int sample = tick - warmupTicks;
                samples.Tick[sample] = frame.StepMilliseconds;
                if (profile)
                {
                    samples.Phases[sample] = frame.PhaseTimings;
                    samples.NativePayload[sample] = frame.SimulationNativePayloadBytes;
                    samples.UnityAllocated[sample] = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                    samples.UnityReserved[sample] = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
                }
                samples.Grid[sample] = frame.GridBuildMilliseconds;
                samples.Candidates[sample] = frame.CandidatesExamined;
                samples.TargetSearches[sample] = battle.TargetSearchesLastStep;
                samples.Allocated[sample] = allocated;
                samples.Alive0[sample] = frame.GetLivingCount(0);
                samples.Alive1[sample] = frame.GetLivingCount(1);
                samples.Outcome[sample] = (int)frame.Outcome;
                samples.Crossing0[sample] = totalCrossings0;
                samples.Crossing1[sample] = totalCrossings1;
                samples.Traveled0[sample] = traveled0 - sampleStartTraveled0;
                samples.Traveled1[sample] = traveled1 - sampleStartTraveled1;
                for (int squad = 0; squad < frame.SquadCount; squad++)
                {
                    SquadFrame squadFrame = frame.GetSquad(squad);
                    if (squadFrame.FormationMotion == FormationMotion.SingleFile)
                    {
                        samples.SingleFileSquads[sample]++;
                        if (squadFrame.Team == 0) samples.Active0[sample] += setup.SquadSizes[squad];
                        else samples.Active1[sample] += setup.SquadSizes[squad];
                    }
                    if (squadFrame.FormationMotion == FormationMotion.Reforming)
                        samples.ReformingSquads[sample]++;
                }
                foreach (AttackEvent attack in frame.Attacks)
                {
                    if (attack.Team == 0)
                    {
                        samples.Attacks0[sample]++;
                        if (attack.Kind == UnitKind.Infantry) samples.Infantry0[sample]++;
                        else samples.Archer0[sample]++;
                    }
                    else
                    {
                        samples.Attacks1[sample]++;
                        if (attack.Kind == UnitKind.Infantry) samples.Infantry1[sample]++;
                        else samples.Archer1[sample]++;
                    }
                }
            }

            ValidateWorkload(scenario, setup, samples, acceptedOrders);
            Directory.CreateDirectory(outputDirectory);
            string name = scenario == Scenario.Control
                ? $"BattleScale-{unitCount}"
                : $"BattleScale-{ScenarioName(scenario)}-{unitCount}";
            string csvPath = Path.Combine(outputDirectory, name + ".csv");
            File.WriteAllText(csvPath, Csv(samples), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outputDirectory, name + ".summary.txt"),
                Summary(scenario, unitCount, warmupTicks, sampleTicks, setup, samples, acceptedOrders, motionBackend), Encoding.UTF8);
            File.WriteAllText(Path.Combine(outputDirectory, name + ".environment.txt"),
                EnvironmentInfo(scenario, unitCount, warmupTicks, sampleTicks, acceptedOrders, setup, csvPath, profile, motionBackend), Encoding.UTF8);
            if (profile)
            {
                File.WriteAllText(Path.Combine(outputDirectory, name + ".profile.csv"), ProfileCsv(samples), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(outputDirectory, name + ".profile.summary.txt"), ProfileSummary(samples), Encoding.UTF8);
            }
        }

        private static void RunSpatialComparison(Scenario scenario, int unitCount, string outputDirectory)
        {
            if (scenario == Scenario.Control || unitCount < 4 || unitCount % 2 != 0)
                throw new ArgumentOutOfRangeException(nameof(unitCount), "Spatial comparison requires an even unit count and one of the four named scenarios.");

            ScenarioSetup setup = CreateScenario(scenario, unitCount);
            using var battle = new BattleSimulation(setup.Spawns, setup.Map);
            if (setup.StartsBattle && !battle.StartBattle())
                throw new InvalidOperationException("Scenario failed to start combat.");

            BattleFrame frame = battle.ReadFrame();
            float2[] centers = CreateQueryCenters(setup.Map);
            int resultSetLength = checked(centers.Length * frame.Positions.Length);
            var gridHits = new bool[resultSetLength];
            var bruteHits = new bool[resultSetLength];
            float[] radii = { AvoidanceQueryRadius, CombatSightRadius };
            var gridMilliseconds = new double[radii.Length][];
            var bruteMilliseconds = new double[radii.Length][];
            var gridCandidates = new long[radii.Length][];
            var bruteCandidates = new long[radii.Length][];
            var gridResults = new int[radii.Length][];
            var bruteResults = new int[radii.Length][];
            for (int radiusIndex = 0; radiusIndex < radii.Length; radiusIndex++)
            {
                int measured = SpatialQueryMeasuredPasses;
                gridMilliseconds[radiusIndex] = new double[measured];
                bruteMilliseconds[radiusIndex] = new double[measured];
                gridCandidates[radiusIndex] = new long[measured];
                bruteCandidates[radiusIndex] = new long[measured];
                gridResults[radiusIndex] = new int[measured];
                bruteResults[radiusIndex] = new int[measured];
                for (int pass = 0; pass < SpatialQueryWarmupPasses + measured; pass++)
                {
                    SpatialQueryPass result = MeasureSpatialQueries(frame, centers, radii[radiusIndex], gridHits, bruteHits);
                    if (pass < SpatialQueryWarmupPasses)
                        continue;

                    int sample = pass - SpatialQueryWarmupPasses;
                    gridMilliseconds[radiusIndex][sample] = result.GridMilliseconds;
                    bruteMilliseconds[radiusIndex][sample] = result.BruteMilliseconds;
                    gridCandidates[radiusIndex][sample] = result.GridCandidates;
                    bruteCandidates[radiusIndex][sample] = result.BruteCandidates;
                    gridResults[radiusIndex][sample] = result.GridResults;
                    bruteResults[radiusIndex][sample] = result.BruteResults;
                }
            }

            Directory.CreateDirectory(outputDirectory);
            string scenarioName = ScenarioName(scenario);
            string name = $"BattleScale-SpatialCompare-{scenarioName}-{unitCount}";
            string csvPath = Path.Combine(outputDirectory, name + ".csv");
            File.WriteAllText(csvPath, SpatialComparisonCsv(radii, gridMilliseconds, bruteMilliseconds,
                gridCandidates, bruteCandidates, gridResults, bruteResults), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outputDirectory, name + ".summary.txt"), SpatialComparisonSummary(
                scenario, unitCount, frame.GridBuildMilliseconds, radii, gridMilliseconds, bruteMilliseconds,
                gridCandidates, bruteCandidates, gridResults, bruteResults), Encoding.UTF8);
            File.WriteAllText(Path.Combine(outputDirectory, name + ".environment.txt"), SpatialComparisonEnvironment(
                scenario, unitCount, setup, csvPath), Encoding.UTF8);
            string outputArgument = Argument(Environment.GetCommandLineArgs(), "-benchOutput") ?? "SpatialComparison";
            File.WriteAllText(Path.Combine(outputDirectory, "command.txt"),
                $"BattleScale.exe -batchmode -nographics -benchSpatialCompare -benchUnits {Invariant(unitCount)} " +
                $"-benchScenario {ScenarioArgument(scenario)} -benchOutput {outputArgument}\n", Encoding.UTF8);
        }

        private readonly struct SpatialQueryPass
        {
            public readonly double GridMilliseconds;
            public readonly double BruteMilliseconds;
            public readonly long GridCandidates;
            public readonly long BruteCandidates;
            public readonly int GridResults;
            public readonly int BruteResults;

            public SpatialQueryPass(double gridMilliseconds, double bruteMilliseconds,
                long gridCandidates, long bruteCandidates, int gridResults, int bruteResults)
            {
                GridMilliseconds = gridMilliseconds;
                BruteMilliseconds = bruteMilliseconds;
                GridCandidates = gridCandidates;
                BruteCandidates = bruteCandidates;
                GridResults = gridResults;
                BruteResults = bruteResults;
            }
        }

        private static SpatialQueryPass MeasureSpatialQueries(BattleFrame frame, float2[] centers, float radius,
            bool[] gridHits, bool[] bruteHits)
        {
            double radiusSquared = (double)radius * radius;
            long gridCandidates = 0;
            long bruteCandidates = 0;
            int gridResultCount = 0;
            int bruteResultCount = 0;
            long gridStart = Stopwatch.GetTimestamp();
            for (int centerIndex = 0; centerIndex < centers.Length; centerIndex++)
            {
                float2 center = centers[centerIndex];
                int offset = centerIndex * frame.Positions.Length;
                Array.Clear(gridHits, offset, frame.Positions.Length);
                var query = frame.QueryRadius(center, radius);
                int queryCount = 0;
                while (query.MoveNext())
                {
                    int row = query.Current;
                    if (gridHits[offset + row])
                        throw new InvalidOperationException($"Grid query returned duplicate row {row} at radius {radius}.");
                    gridHits[offset + row] = true;
                    queryCount++;
                }
                gridCandidates += query.CandidatesExamined;
                gridResultCount += queryCount;
            }
            double gridMilliseconds = (Stopwatch.GetTimestamp() - gridStart) * (1000d / Stopwatch.Frequency);

            long bruteStart = Stopwatch.GetTimestamp();
            for (int centerIndex = 0; centerIndex < centers.Length; centerIndex++)
            {
                float2 center = centers[centerIndex];
                int offset = centerIndex * frame.Positions.Length;
                Array.Clear(bruteHits, offset, frame.Positions.Length);
                double2 queryCenter = center;
                for (int row = 0; row < frame.Positions.Length; row++)
                {
                    double2 delta = (double2)frame.Positions[row] - queryCenter;
                    if (math.lengthsq(delta) <= radiusSquared)
                    {
                        bruteHits[offset + row] = true;
                        bruteResultCount++;
                    }
                    bruteCandidates++;
                }
            }
            double bruteMilliseconds = (Stopwatch.GetTimestamp() - bruteStart) * (1000d / Stopwatch.Frequency);

            // Keep exact parity checking outside both timers and compare corresponding centers.
            for (int centerIndex = 0; centerIndex < centers.Length; centerIndex++)
            {
                float2 center = centers[centerIndex];
                int offset = centerIndex * frame.Positions.Length;
                for (int row = 0; row < frame.Positions.Length; row++)
                    if (gridHits[offset + row] != bruteHits[offset + row])
                        throw new InvalidOperationException($"Grid/brute radius-query results differ at radius {radius}, center {center}, row {row}.");
            }
            return new SpatialQueryPass(gridMilliseconds, bruteMilliseconds, gridCandidates,
                bruteCandidates, gridResultCount, bruteResultCount);
        }

        private static float2[] CreateQueryCenters(BattlefieldMap map)
        {
            const int columns = 16;
            const int rows = SpatialQueryCenterCount / columns;
            var centers = new float2[SpatialQueryCenterCount];
            float2 extent = map.Max - map.Min;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                    centers[y * columns + x] = map.Min + extent * new float2((x + 0.5f) / columns, (y + 0.5f) / rows);
            return centers;
        }

        private static string SpatialComparisonCsv(float[] radii, double[][] gridMilliseconds, double[][] bruteMilliseconds,
            long[][] gridCandidates, long[][] bruteCandidates, int[][] gridResults, int[][] bruteResults)
        {
            var csv = new StringBuilder("RadiusMeters,MeasuredPass,QueryCenters,GridMilliseconds,BruteMilliseconds,GridCandidatesExamined,BruteCandidatesExamined,GridResultCount,BruteResultCount,ResultSetsMatched\n");
            for (int radiusIndex = 0; radiusIndex < radii.Length; radiusIndex++)
                for (int pass = 0; pass < SpatialQueryMeasuredPasses; pass++)
                {
                    csv.Append(Format(radii[radiusIndex])).Append(',').Append(Invariant(pass + 1)).Append(',')
                        .Append(Invariant(SpatialQueryCenterCount)).Append(',').Append(Format(gridMilliseconds[radiusIndex][pass])).Append(',')
                        .Append(Format(bruteMilliseconds[radiusIndex][pass])).Append(',')
                        .Append(Invariant(gridCandidates[radiusIndex][pass])).Append(',')
                        .Append(Invariant(bruteCandidates[radiusIndex][pass])).Append(',')
                        .Append(Invariant(gridResults[radiusIndex][pass])).Append(',')
                        .Append(Invariant(bruteResults[radiusIndex][pass])).Append(",true\n");
                }
            return csv.ToString();
        }

        private static string SpatialComparisonSummary(Scenario scenario, int units, double buildMilliseconds,
            float[] radii, double[][] gridMilliseconds, double[][] bruteMilliseconds, long[][] gridCandidates,
            long[][] bruteCandidates, int[][] gridResults, int[][] bruteResults)
        {
            var summary = new StringBuilder()
                .Append("Scenario: ").Append(ScenarioName(scenario)).Append('\n')
                .Append("Units configured: ").Append(Invariant(units)).Append('\n')
                .Append("Motion backend: Serial C# (snapshot source)\n")
                .Append("Measured query centers: ").Append(Invariant(SpatialQueryCenterCount)).Append('\n')
                .Append("Warmup passes per radius: ").Append(Invariant(SpatialQueryWarmupPasses)).Append('\n')
                .Append("Measured passes per radius: ").Append(Invariant(SpatialQueryMeasuredPasses)).Append('\n')
                .Append("Grid build milliseconds: ").Append(Format4(buildMilliseconds)).Append('\n');
            for (int i = 0; i < radii.Length; i++)
            {
                summary.Append("Radius ").Append(Format(radii[i])).Append(" m grid query P50/P95/P99 ms: ")
                    .Append(Format4(Percentile(gridMilliseconds[i], .50))).Append(" / ")
                    .Append(Format4(Percentile(gridMilliseconds[i], .95))).Append(" / ")
                    .Append(Format4(Percentile(gridMilliseconds[i], .99))).Append('\n')
                    .Append("Radius ").Append(Format(radii[i])).Append(" m brute query P50/P95/P99 ms: ")
                    .Append(Format4(Percentile(bruteMilliseconds[i], .50))).Append(" / ")
                    .Append(Format4(Percentile(bruteMilliseconds[i], .95))).Append(" / ")
                    .Append(Format4(Percentile(bruteMilliseconds[i], .99))).Append('\n')
                    .Append("Radius ").Append(Format(radii[i])).Append(" m grid candidates per pass: ")
                    .Append(Invariant(Percentile(gridCandidates[i], .50))).Append('\n')
                    .Append("Radius ").Append(Format(radii[i])).Append(" m brute candidates per pass: ")
                    .Append(Invariant(Percentile(bruteCandidates[i], .50))).Append('\n')
                    .Append("Radius ").Append(Format(radii[i])).Append(" m matched results per pass: ")
                    .Append(Invariant(Percentile(gridResults[i], .50))).Append('\n');
            }
            summary.Append("Result parity: exact unit-row set equality for every center, radius and measured/warmup pass\n")
                .Append("Timing unit: milliseconds for all 128 query centers in one pass\n")
                .Append("Candidate counts include rows examined before the exact radius filter\n");
            return summary.ToString();
        }

        private static string SpatialComparisonEnvironment(Scenario scenario, int units, ScenarioSetup setup, string csvPath) =>
            $"Unity: {Application.unityVersion}\nBuild: {Application.buildGUID}\nSource revision: {Revision()}\n" +
            $"OS: {SystemInfo.operatingSystem}\nCPU: {SystemInfo.processorType} ({SystemInfo.processorCount} logical processors)\n" +
            $"RAM MB: {SystemInfo.systemMemorySize}\nGraphics: {SystemInfo.graphicsDeviceType}\n" +
            $"Rendering: {(SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ? "disabled (headless)" : "graphics device active; rendered frame time is not measured")}\n" +
            $"Scenario: {ScenarioName(scenario)}\nUnits configured: {Invariant(units)}\n" +
            "Snapshot: initial deterministic BattleSimulation frame from CreateScenario; no Tick advanced\n" +
            $"Grid cell width meters: 2\nMap bounds min/max: {Format2(setup.Map.Min)} / {Format2(setup.Map.Max)}\n" +
            $"Query centers: {Invariant(SpatialQueryCenterCount)} evenly spaced over map bounds\n" +
            $"Raw data: {Path.GetFileName(csvPath)}\n";

        internal sealed class ScenarioSetup
        {
            public SquadSpawn[] Spawns;
            public BattlefieldMap Map;
            public int[] SquadSizes;
            public float2[] Destinations;
            public bool StartsBattle;
            public int ActiveUnits0;
            public int ActiveUnits1;
            public int ObserverUnits0;
            public int ObserverUnits1;
        }

        private static ScenarioSetup CreateScenario(Scenario scenario, int unitCount)
        {
            int eachTeam = unitCount / 2;
            if (scenario == Scenario.Control || scenario == Scenario.OpenBattlefield)
            {
                SquadSpawn[] spawns = CreateOpposingMovementSpawns(eachTeam, out float startX, out float halfHeight);
                float halfWidth = (Math.Min(spawns[0].Columns, eachTeam) - 1) * 0.5f;
                float2[] destination = scenario == Scenario.Control
                    ? new[] { new float2(-startX, 5), new float2(startX, -5) }
                    : new[] { new float2(startX, -halfHeight - 3), new float2(-startX, halfHeight + 3) };
                float mapHalfWidth = startX + (scenario == Scenario.Control
                    ? Math.Max(50, halfWidth + 2)
                    : 2 * halfWidth + 10);
                float mapHalfHeight = scenario == Scenario.Control ? halfHeight + 15 : 2 * halfHeight + 20;
                if (scenario == Scenario.OpenBattlefield)
                    spawns = new[]
                    {
                        new SquadSpawn(0, new float2(-startX, -halfHeight - 3), eachTeam, spawns[0].Columns, 1),
                        new SquadSpawn(1, new float2(startX, halfHeight + 3), eachTeam, spawns[1].Columns, 1)
                    };
                var map = new BattlefieldMap(new float2(-mapHalfWidth, -mapHalfHeight), new float2(mapHalfWidth, mapHalfHeight));
                return Setup(spawns, map, destination, startsBattle: false, eachTeam, eachTeam);
            }

            if (scenario == Scenario.Chokepoint)
            {
                int activeEachTeam = Math.Min(100, eachTeam);
                int columns = 10;
                int rows = (activeEachTeam - 1) / columns + 1;
                float halfWidth = (Math.Min(columns, activeEachTeam) - 1) * 0.5f;
                float halfHeight = (rows - 1) * 0.5f;
                int observerEachTeam = eachTeam - activeEachTeam;
                int observerColumns = observerEachTeam == 0 ? 1 : (int)Math.Ceiling(Math.Sqrt(observerEachTeam));
                int observerRows = observerEachTeam == 0 ? 0 : (observerEachTeam - 1) / observerColumns + 1;
                float observerHalfWidth = observerEachTeam == 0 ? 0 : (Math.Min(observerColumns, observerEachTeam) - 1) * 0.5f;
                float observerHalfHeight = observerEachTeam == 0 ? 0 : (observerRows - 1) * 0.5f;
                float startX = 31;
                float observerLane = halfHeight + observerHalfHeight + 5;
                // Large observer formations must sit fully outside the gate wall's x span.
                // Keep the existing ±31 m placement for 1k/5k while moving wider formations
                // far enough out that their innermost unit and radius clear the wall.
                float observerCenterX = Math.Max(startX,
                    observerHalfWidth + 2 + BattlefieldMap.UnitRadius + 2);
                float mapHalfWidth = Math.Max(55, observerCenterX + observerHalfWidth + 5);
                float mapHalfHeight = Math.Max(38, observerLane + observerHalfHeight + 5);
                float2 mapMin = new float2(-mapHalfWidth, -mapHalfHeight);
                float2 mapMax = new float2(mapHalfWidth, mapHalfHeight);
                var map = new BattlefieldMap(mapMin, mapMax,
                    new BattlefieldWall(new float2(-2, mapMin.y), new float2(2, 2)),
                    new BattlefieldWall(new float2(-2, 5), new float2(2, mapMax.y)));
                var spawns = observerEachTeam == 0 ? new[]
                {
                    new SquadSpawn(0, new float2(-startX, 0), activeEachTeam, columns, 1),
                    new SquadSpawn(1, new float2(startX, 0), activeEachTeam, columns, 1)
                } : new[]
                {
                    new SquadSpawn(0, new float2(-startX, 0), activeEachTeam, columns, 1),
                    new SquadSpawn(1, new float2(startX, 0), activeEachTeam, columns, 1),
                    new SquadSpawn(0, new float2(-observerCenterX, -observerLane), observerEachTeam, observerColumns, 1),
                    new SquadSpawn(1, new float2(observerCenterX, observerLane), observerEachTeam, observerColumns, 1)
                };
                return Setup(spawns, map, new[] { new float2(17, -6), new float2(-17, 6) },
                    false, activeEachTeam, activeEachTeam, observerEachTeam, observerEachTeam);
            }

            UnitKind kind = scenario == Scenario.RangedWarfare ? UnitKind.Archer : UnitKind.Infantry;
            int combatColumns = (int)Math.Ceiling(Math.Sqrt(eachTeam));
            int combatRows = (eachTeam - 1) / combatColumns + 1;
            float halfWidthCombat = (Math.Min(combatColumns, eachTeam) - 1) * 0.5f;
            float halfHeightCombat = (combatRows - 1) * 0.5f;
            float centerGap = kind == UnitKind.Archer
                ? 2 * (halfWidthCombat + 3)
                : 2 * (halfWidthCombat + BattlefieldMap.UnitRadius) + 12;
            var combatSpawns = new[]
            {
                new SquadSpawn(0, new float2(-centerGap * 0.5f, 0), eachTeam, combatColumns, 1, kind),
                new SquadSpawn(1, new float2(centerGap * 0.5f, 0), eachTeam, combatColumns, 1, kind)
            };
            float2 combatExtent = new float2(centerGap * 0.5f + halfWidthCombat + 50, halfHeightCombat + 20);
            var combatMap = new BattlefieldMap(-combatExtent, combatExtent);
            return Setup(combatSpawns, combatMap, null, true, eachTeam, eachTeam);
        }

        internal static ScenarioSetup CreateRenderedOpenBattlefield(int unitCount) =>
            CreateScenario(Scenario.OpenBattlefield, unitCount);

        private static SquadSpawn[] CreateOpposingMovementSpawns(int eachTeam, out float startX, out float halfHeight)
        {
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

        private static ScenarioSetup Setup(SquadSpawn[] spawns, BattlefieldMap map, float2[] destinations,
            bool startsBattle, int active0, int active1, int observers0 = 0, int observers1 = 0)
        {
            var sizes = new int[spawns.Length];
            for (int squad = 0; squad < spawns.Length; squad++)
                sizes[squad] = spawns[squad].MemberCount;
            return new ScenarioSetup
            {
                Spawns = spawns, Map = map, SquadSizes = sizes,
                Destinations = destinations, StartsBattle = startsBattle,
                ActiveUnits0 = active0, ActiveUnits1 = active1,
                ObserverUnits0 = observers0, ObserverUnits1 = observers1
            };
        }

        private static void QueueOpeningOrders(BattleSimulation battle, Scenario scenario, ScenarioSetup setup, int tick)
        {
            if (scenario == Scenario.Control)
            {
                float side = (tick / CommandInterval) % 2 == 0 ? 1 : -1;
                battle.TryQueueMove(0, new float2(setup.Spawns[0].Center.x, side * 5));
                battle.TryQueueMove(1, new float2(setup.Spawns[1].Center.x, -side * 5));
                return;
            }
            if (setup.Destinations == null) return;
            battle.TryQueueMove(0, setup.Destinations[0]);
            battle.TryQueueMove(1, setup.Destinations[1]);
        }

        private static void ValidateWorkload(Scenario scenario, ScenarioSetup setup, Samples samples, int acceptedOrders)
        {
            if (scenario == Scenario.Control)
                return;
            if (scenario == Scenario.OpenBattlefield)
            {
                if (acceptedOrders < 2 || Max(samples.Traveled0) < 0.25 || Max(samples.Traveled1) < 0.25)
                    throw new InvalidOperationException($"Movement workload invalid: accepted orders={acceptedOrders}; max travel meters squad 0/1={Max(samples.Traveled0):F3}/{Max(samples.Traveled1):F3}.");
            }
            else if (scenario == Scenario.Chokepoint)
            {
                if (acceptedOrders < 2 || Max(samples.SingleFileSquads) == 0 ||
                    Max(samples.Crossing0) == 0 || Max(samples.Crossing1) == 0)
                    throw new InvalidOperationException($"Chokepoint workload invalid: accepted orders={acceptedOrders}; SingleFile samples={CountPositive(samples.SingleFileSquads)}; crossings team 0/1={Max(samples.Crossing0)}/{Max(samples.Crossing1)}; routed units team 0/1={setup.ActiveUnits0}/{setup.ActiveUnits1}; off-lane observers team 0/1={setup.ObserverUnits0}/{setup.ObserverUnits1}.");
            }
            else
            {
                long attacks0 = Sum(samples.Attacks0), attacks1 = Sum(samples.Attacks1);
                long correct0 = scenario == Scenario.DenseMelee ? Sum(samples.Infantry0) : Sum(samples.Archer0);
                long correct1 = scenario == Scenario.DenseMelee ? Sum(samples.Infantry1) : Sum(samples.Archer1);
                long alive = (long)setup.ActiveUnits0 + setup.ActiveUnits1;
                int minPopulation = Min(samples.Alive0) + Min(samples.Alive1);
                int activeTicks = 0, terminalTicks = 0;
                foreach (int outcome in samples.Outcome)
                {
                    if (outcome == (int)BattleOutcome.Ongoing) activeTicks++;
                    else if (outcome == (int)BattleOutcome.Team0Wins || outcome == (int)BattleOutcome.Team1Wins ||
                             outcome == (int)BattleOutcome.Draw) terminalTicks++;
                }
                if (!setup.StartsBattle || attacks0 == 0 || attacks1 == 0 || correct0 != attacks0 || correct1 != attacks1 ||
                    minPopulation <= 0 || alive <= 0 || activeTicks + terminalTicks != samples.Outcome.Length ||
                    activeTicks < samples.Outcome.Length / 2)
                    throw new InvalidOperationException($"Combat workload invalid: attacks team 0/1={attacks0}/{attacks1}; correct-kind={correct0}/{correct1}; min living team 0/1={Min(samples.Alive0)}/{Min(samples.Alive1)}; ongoing/terminal/not-started={activeTicks}/{terminalTicks}/{CountOutcome(samples, BattleOutcome.NotStarted)}.");
            }
        }

        private static string Csv(Samples s)
        {
            var csv = new StringBuilder("SampleTick,StepMilliseconds,GridBuildMilliseconds,QueryCandidates,FullTargetSearches,AllocatedBytes,AliveUnits,AliveTeam0,AliveTeam1,AttacksTeam0,AttacksTeam1,InfantryAttacksTeam0,InfantryAttacksTeam1,ArcherAttacksTeam0,ArcherAttacksTeam1,Outcome,SingleFileSquads,ReformingSquads,ActiveSingleFileUnitsTeam0,ActiveSingleFileUnitsTeam1,CrossingsTeam0,CrossingsTeam1,TraveledMetersSquad0,TraveledMetersSquad1\n");
            for (int i = 0; i < s.Tick.Length; i++)
                csv.Append(i.ToString(CultureInfo.InvariantCulture)).Append(',').Append(Format(s.Tick[i])).Append(',')
                    .Append(Format(s.Grid[i])).Append(',').Append(s.Candidates[i]).Append(',').Append(s.TargetSearches[i]).Append(',').Append(s.Allocated[i]).Append(',')
                    .Append(s.Alive0[i] + s.Alive1[i]).Append(',').Append(s.Alive0[i]).Append(',').Append(s.Alive1[i]).Append(',').Append(s.Attacks0[i]).Append(',').Append(s.Attacks1[i]).Append(',')
                    .Append(s.Infantry0[i]).Append(',').Append(s.Infantry1[i]).Append(',').Append(s.Archer0[i]).Append(',').Append(s.Archer1[i]).Append(',')
                    .Append(((BattleOutcome)s.Outcome[i]).ToString()).Append(',').Append(s.SingleFileSquads[i]).Append(',').Append(s.ReformingSquads[i]).Append(',')
                    .Append(s.Active0[i]).Append(',').Append(s.Active1[i]).Append(',').Append(s.Crossing0[i]).Append(',').Append(s.Crossing1[i]).Append(',')
                    .Append(Format(s.Traveled0[i])).Append(',').Append(Format(s.Traveled1[i])).Append('\n');
            return csv.ToString();
        }

        private static string ProfileCsv(Samples s)
        {
            var csv = new StringBuilder("SampleTick,StepMilliseconds,FullTargetSearches,CommandsAndPathPlanningMs,PassageAdmissionMs,SquadAdvanceMs,CombatPrepareMs,UnitMotionAndAvoidanceMs,MotionJobScheduleMs,MotionJobCompleteWaitMs,CombatResolveMs,PassageUpdateMs,FormationRecoveryMs,GridRebuildMs,SimulationNativePayloadBytes,UnityTotalAllocatedBytes,UnityTotalReservedBytes\n");
            for (int i = 0; i < s.Tick.Length; i++)
            {
                TickPhaseTimings p = s.Phases[i];
                csv.Append(i.ToString(CultureInfo.InvariantCulture)).Append(',').Append(Format(s.Tick[i])).Append(',')
                    .Append(s.TargetSearches[i]).Append(',')
                    .Append(Format(p.CommandsAndPathPlanning)).Append(',').Append(Format(p.PassageAdmission)).Append(',')
                    .Append(Format(p.SquadAdvance)).Append(',').Append(Format(p.CombatPrepare)).Append(',')
                    .Append(Format(p.UnitMotionAndAvoidance)).Append(',').Append(Format(p.MotionJobSchedule)).Append(',')
                    .Append(Format(p.MotionJobCompletionWait)).Append(',').Append(Format(p.CombatResolve)).Append(',')
                    .Append(Format(p.PassageUpdate)).Append(',').Append(Format(p.FormationRecovery)).Append(',')
                    .Append(Format(p.GridRebuild)).Append(',').Append(s.NativePayload[i].ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(s.UnityAllocated[i].ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(s.UnityReserved[i].ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            return csv.ToString();
        }

        private static string ProfileSummary(Samples s)
        {
            var text = new StringBuilder("Per-phase timings are opt-in instrumentation inside BattleSimulation.Step; timings are milliseconds.\n")
                .Append("Simulation native payload bytes count UnitStore, UnitSpatialGrid, and active Jobs motion NativeArray element payload; allocator overhead is excluded.\n")
                .Append("Unity total allocated/reserved memory are whole-Unity process values from Profiler.GetTotalAllocatedMemoryLong/GetTotalReservedMemoryLong, not simulation-native-only.\n");
            AppendPhase(text, "Commands and path planning", s, p => p.CommandsAndPathPlanning);
            AppendPhase(text, "Passage admission", s, p => p.PassageAdmission);
            AppendPhase(text, "Squad advance", s, p => p.SquadAdvance);
            AppendPhase(text, "Combat prepare", s, p => p.CombatPrepare);
            AppendPhase(text, "Unit motion and avoidance", s, p => p.UnitMotionAndAvoidance);
            AppendPhase(text, "Motion Job schedule", s, p => p.MotionJobSchedule);
            AppendPhase(text, "Motion Job completion wait", s, p => p.MotionJobCompletionWait);
            AppendPhase(text, "Combat resolve", s, p => p.CombatResolve);
            AppendPhase(text, "Passage update", s, p => p.PassageUpdate);
            AppendPhase(text, "Formation recovery", s, p => p.FormationRecovery);
            AppendPhase(text, "Grid rebuild", s, p => p.GridRebuild);
            text.Append("Simulation native payload bytes P50/P95/P99: ").Append(Percentile(s.NativePayload, .50)).Append(" / ")
                .Append(Percentile(s.NativePayload, .95)).Append(" / ").Append(Percentile(s.NativePayload, .99)).Append('\n')
                .Append("Unity total allocated bytes P50/P95/P99: ").Append(Percentile(s.UnityAllocated, .50)).Append(" / ")
                .Append(Percentile(s.UnityAllocated, .95)).Append(" / ").Append(Percentile(s.UnityAllocated, .99)).Append('\n')
                .Append("Unity total reserved bytes P50/P95/P99: ").Append(Percentile(s.UnityReserved, .50)).Append(" / ")
                .Append(Percentile(s.UnityReserved, .95)).Append(" / ").Append(Percentile(s.UnityReserved, .99)).Append('\n')
                .Append("Full target searches per Tick P50/P95/P99: ").Append(Invariant(Percentile(s.TargetSearches, .50))).Append(" / ")
                .Append(Invariant(Percentile(s.TargetSearches, .95))).Append(" / ").Append(Invariant(Percentile(s.TargetSearches, .99))).Append('\n');
            return text.ToString();
        }

        private static void AppendPhase(StringBuilder text, string name, Samples samples, Func<TickPhaseTimings, double> select)
        {
            var values = new double[samples.Phases.Length];
            for (int i = 0; i < values.Length; i++) values[i] = select(samples.Phases[i]);
            text.Append(name).Append(" P50/P95/P99 ms: ").Append(Format4(Percentile(values, .50))).Append(" / ")
                .Append(Format4(Percentile(values, .95))).Append(" / ").Append(Format4(Percentile(values, .99))).Append('\n');
        }

        private static string Summary(Scenario scenario, int units, int warmup, int count, ScenarioSetup setup,
            Samples s, int accepted, MotionBackend motionBackend)
        {
            var summary = new StringBuilder();
            summary.Append("Scenario: ").Append(ScenarioName(scenario)).Append('\n')
                .Append("Units configured: ").Append(Invariant(units)).Append('\n')
                .Append("Units active in scenario: ").Append(Invariant(setup.ActiveUnits0 + setup.ActiveUnits1)).Append('\n')
                .Append("Motion backend: ").Append(MotionBackendName(motionBackend)).Append('\n')
                .Append("Warmup ticks: ").Append(Invariant(warmup)).Append('\n')
                .Append("Measured ticks: ").Append(Invariant(count)).Append('\n')
                .Append("Accepted opening orders: ").Append(Invariant(accepted)).Append('\n')
                .Append("Tick P50/P95/P99 ms: ").Append(Format4(Percentile(s.Tick, .50))).Append(" / ")
                .Append(Format4(Percentile(s.Tick, .95))).Append(" / ").Append(Format4(Percentile(s.Tick, .99))).Append('\n')
                .Append("Grid P50/P95/P99 ms: ").Append(Format4(Percentile(s.Grid, .50))).Append(" / ")
                .Append(Format4(Percentile(s.Grid, .95))).Append(" / ").Append(Format4(Percentile(s.Grid, .99))).Append('\n')
                .Append("Query candidates P50/P95/P99: ").Append(Invariant(Percentile(s.Candidates, .50))).Append(" / ")
                .Append(Invariant(Percentile(s.Candidates, .95))).Append(" / ").Append(Invariant(Percentile(s.Candidates, .99))).Append('\n')
                .Append("Full target searches per Tick P50/P95/P99: ").Append(Invariant(Percentile(s.TargetSearches, .50))).Append(" / ")
                .Append(Invariant(Percentile(s.TargetSearches, .95))).Append(" / ").Append(Invariant(Percentile(s.TargetSearches, .99))).Append('\n')
                .Append("Managed bytes per Tick P50/P95/P99: ").Append(Invariant(Percentile(s.Allocated, .50))).Append(" / ")
                .Append(Invariant(Percentile(s.Allocated, .95))).Append(" / ").Append(Invariant(Percentile(s.Allocated, .99))).Append('\n')
                .Append("Alive team 0 min/max: ").Append(Invariant(Min(s.Alive0))).Append(" / ").Append(Invariant(Max(s.Alive0))).Append('\n')
                .Append("Alive team 1 min/max: ").Append(Invariant(Min(s.Alive1))).Append(" / ").Append(Invariant(Max(s.Alive1))).Append('\n')
                .Append("Total attacks team 0/1: ").Append(Invariant(Sum(s.Attacks0))).Append(" / ").Append(Invariant(Sum(s.Attacks1))).Append('\n')
                .Append("Infantry attacks team 0/1: ").Append(Invariant(Sum(s.Infantry0))).Append(" / ").Append(Invariant(Sum(s.Infantry1))).Append('\n')
                .Append("Archer attacks team 0/1: ").Append(Invariant(Sum(s.Archer0))).Append(" / ").Append(Invariant(Sum(s.Archer1))).Append('\n')
                .Append("Ongoing samples: ").Append(Invariant(CountOutcome(s, BattleOutcome.Ongoing))).Append('\n')
                .Append("Terminal samples: ").Append(Invariant(CountTerminal(s))).Append('\n')
                .Append("NotStarted samples: ").Append(Invariant(CountOutcome(s, BattleOutcome.NotStarted))).Append('\n')
                .Append("Samples with SingleFile squads: ").Append(Invariant(CountPositive(s.SingleFileSquads)))
                .Append("; peak active SingleFile units team 0/1: ").Append(Invariant(Max(s.Active0))).Append(" / ")
                .Append(Invariant(Max(s.Active1))).Append('\n')
                .Append("Samples with Reforming squads: ").Append(Invariant(CountPositive(s.ReformingSquads))).Append('\n');
            if (scenario == Scenario.Chokepoint)
                summary.Append("Off-lane observers team 0/1: ").Append(Invariant(setup.ObserverUnits0)).Append(" / ")
                    .Append(Invariant(setup.ObserverUnits1)).Append('\n')
                    .Append("Distinct gate crossings during measured window team 0/1: ")
                    .Append(Invariant(Max(s.Crossing0))).Append(" / ").Append(Invariant(Max(s.Crossing1))).Append('\n');
            else
                summary.Append("Gate crossings: not applicable\n");
            return summary.ToString();
        }

        private static string EnvironmentInfo(Scenario scenario, int units, int warmup, int count, int accepted,
            ScenarioSetup setup, string csvPath, bool profile, MotionBackend motionBackend) =>
            $"Unity: {Application.unityVersion}\nBuild: {Application.buildGUID}\nSource revision: {Revision()}\n" +
            $"OS: {SystemInfo.operatingSystem}\nCPU: {SystemInfo.processorType} ({SystemInfo.processorCount} logical processors)\n" +
            $"RAM MB: {SystemInfo.systemMemorySize}\nGraphics: {SystemInfo.graphicsDeviceType}\n" +
            $"Rendering: {(SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ? "disabled (headless)" : "graphics device active; rendered frame time is not measured")}\n" +
            $"Scenario: {ScenarioName(scenario)}\nUnits configured: {Invariant(units)}\nActive units team 0/1: {Invariant(setup.ActiveUnits0)}/{Invariant(setup.ActiveUnits1)}\n" +
            $"Off-lane observer units team 0/1: {Invariant(setup.ObserverUnits0)}/{Invariant(setup.ObserverUnits1)}\n" +
            $"Warmup ticks: {Invariant(warmup)}\nSample ticks: {Invariant(count)}\nOpening orders accepted: {Invariant(accepted)}\n" +
            $"Per-phase profiling: {(profile ? "enabled" : "disabled")}\n" +
            $"Motion backend: {MotionBackendName(motionBackend)}\n" +
            $"Configuration: {ScenarioDescription(scenario)}\n{ExactConfiguration(setup)}" +
            "Measurements: BattleSimulation.StepMilliseconds, GridBuildMilliseconds, CandidatesExamined, GC allocated bytes per calling thread; attacks and population sampled from BattleFrame.\n" +
            (profile ? "Profile output additionally contains opt-in per-phase Step timings, simulation-owned NativeArray payload bytes, and Unity-wide total allocated/reserved memory. These runs are instrumented and are not directly comparable to unprofiled benchmark timings.\n" : "") +
            $"Raw data: {Path.GetFileName(csvPath)}\n";

        private static string Revision()
        {
            string revision = Environment.GetEnvironmentVariable("BATTLESCALE_SOURCE_REVISION");
            return string.IsNullOrWhiteSpace(revision) ? "unspecified (set BATTLESCALE_SOURCE_REVISION when collecting release evidence)" : revision;
        }

        private static string ExactConfiguration(ScenarioSetup setup)
        {
            var config = new StringBuilder();
            config.Append("Tick seconds: 0.05\nGrid cell width meters: 2\nMap bounds min/max: ")
                .Append(Format2(setup.Map.Min)).Append(" / ").Append(Format2(setup.Map.Max)).Append('\n');
            for (int i = 0; i < setup.Map.Walls.Length; i++)
                config.Append("Wall ").Append(Invariant(i)).Append(" min/max: ")
                    .Append(Format2(setup.Map.Walls[i].Min)).Append(" / ").Append(Format2(setup.Map.Walls[i].Max)).Append('\n');
            for (int i = 0; i < setup.Spawns.Length; i++)
            {
                SquadSpawn spawn = setup.Spawns[i];
                bool observer = setup.ObserverUnits0 + setup.ObserverUnits1 > 0 && i >= 2;
                float2 destination = setup.Destinations != null && i < 2 ? setup.Destinations[i] : spawn.Center;
                config.Append("Squad ").Append(Invariant(i)).Append(" role/team/kind/count/columns/spacing/center/destination: ")
                    .Append(observer ? "observer" : "active").Append('/')
                    .Append(Invariant(spawn.Team)).Append('/').Append(spawn.Kind).Append('/')
                    .Append(Invariant(spawn.MemberCount)).Append('/').Append(Invariant(spawn.Columns)).Append('/')
                    .Append(Format3(spawn.Spacing)).Append('/').Append(Format2(spawn.Center)).Append('/')
                    .Append(Format2(destination)).Append('\n');
            }
            return config.ToString();
        }

        private static string ScenarioDescription(Scenario scenario) => scenario switch
        {
            Scenario.Control => "fixed-population movement control; alternate opposing lateral orders every 100 ticks",
            Scenario.OpenBattlefield => "two opposing formations receive one cross-field movement order; combat disabled",
            Scenario.Chokepoint => "up to 100 routed units per side cross the tested 3 m gate setup; remaining units are labeled off-lane observers; combat disabled",
            Scenario.DenseMelee => "two opposing infantry formations start combat with a 12 m edge gap; default infantry health/damage/range/cooldown",
            Scenario.RangedWarfare => "two opposing archer formations start combat with front ranks 6 m apart, inside the 8 m range; default archer health/damage/range/cooldown",
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        private static Scenario ParseScenario(string value) => string.IsNullOrWhiteSpace(value) || value.Equals("control", StringComparison.OrdinalIgnoreCase)
            ? Scenario.Control
            : value.ToLowerInvariant() switch
            {
                "open" or "open-battlefield" => Scenario.OpenBattlefield,
                "chokepoint" => Scenario.Chokepoint,
                "dense-melee" => Scenario.DenseMelee,
                "ranged-warfare" => Scenario.RangedWarfare,
                _ => throw new ArgumentException($"Unknown -benchScenario '{value}'. Use control, open-battlefield, chokepoint, dense-melee or ranged-warfare.")
            };

        private static MotionBackend ParseMotionBackend(string value) => string.IsNullOrWhiteSpace(value) ||
            value.Equals("serial", StringComparison.OrdinalIgnoreCase)
                ? MotionBackend.Serial
                : value.ToLowerInvariant() switch
                {
                    "jobs" => MotionBackend.Jobs,
                    _ => throw new ArgumentException($"Unknown -benchMotionBackend '{value}'. Use serial or jobs.")
                };

        private static string MotionBackendName(MotionBackend backend) => backend switch
        {
            MotionBackend.Serial => "serial C#",
            MotionBackend.Jobs => "Unity Jobs C#",
            _ => throw new ArgumentOutOfRangeException(nameof(backend))
        };

        private static string ScenarioName(Scenario scenario) => scenario switch
        {
            Scenario.Control => "Control", Scenario.OpenBattlefield => "OpenBattlefield", Scenario.Chokepoint => "Chokepoint",
            Scenario.DenseMelee => "DenseMelee", Scenario.RangedWarfare => "RangedWarfare", _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        private static string ScenarioArgument(Scenario scenario) => scenario switch
        {
            Scenario.OpenBattlefield => "open-battlefield",
            Scenario.Chokepoint => "chokepoint",
            Scenario.DenseMelee => "dense-melee",
            Scenario.RangedWarfare => "ranged-warfare",
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        private static long Sum(int[] values) { long sum = 0; foreach (int value in values) sum += value; return sum; }
        private static int Min(int[] values) { int min = int.MaxValue; foreach (int value in values) min = Math.Min(min, value); return min; }
        private static int Max(int[] values) { int max = 0; foreach (int value in values) max = Math.Max(max, value); return max; }
        private static double Max(double[] values) { double max = double.NegativeInfinity; foreach (double value in values) max = Math.Max(max, value); return max; }
        private static int CountPositive(int[] values) { int count = 0; foreach (int value in values) if (value > 0) count++; return count; }
        private static int CountOutcome(Samples samples, BattleOutcome outcome) { int count = 0; foreach (int value in samples.Outcome) if (value == (int)outcome) count++; return count; }
        private static int CountTerminal(Samples samples) => CountOutcome(samples, BattleOutcome.Team0Wins) +
            CountOutcome(samples, BattleOutcome.Team1Wins) + CountOutcome(samples, BattleOutcome.Draw);
        private static long Percentile(long[] values, double percentile) { var sorted = (long[])values.Clone(); Array.Sort(sorted); return sorted[(int)Math.Ceiling(percentile * sorted.Length) - 1]; }
        private static double Percentile(double[] values, double percentile) { var sorted = (double[])values.Clone(); Array.Sort(sorted); return sorted[(int)Math.Ceiling(percentile * sorted.Length) - 1]; }
        private static int Percentile(int[] values, double percentile) { var sorted = (int[])values.Clone(); Array.Sort(sorted); return sorted[(int)Math.Ceiling(percentile * sorted.Length) - 1]; }
        private static string Format(double value) => value.ToString("F6", CultureInfo.InvariantCulture);
        private static string Format4(double value) => value.ToString("F4", CultureInfo.InvariantCulture);
        private static string Format3(float value) => value.ToString("F3", CultureInfo.InvariantCulture);
        private static string Format2(float2 value) => $"({Format3(value.x)},{Format3(value.y)})";
        private static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static string Invariant(long value) => value.ToString(CultureInfo.InvariantCulture);
        private static string Argument(string[] args, string name) { int index = Array.IndexOf(args, name); return index >= 0 && index + 1 < args.Length ? args[index + 1] : null; }
    }
}
