using System;
using System.Diagnostics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    internal sealed class UnitAvoidance : IDisposable
    {
        private const float Diameter = 2 * BattlefieldMap.UnitRadius;
        private const float OrcaDiameter = Diameter + 0.001f;
        private const float Horizon = 6f;
        private const int MaxNeighbors = 16;
        // The Jobs kernel uses FixedList512Bytes for wall and agent constraints.
        // Leave headroom for its length field and avoid overflow on valid wall-heavy maps.
        private const int MaxJobWalls = 20;

        private readonly float maxTravel;
        private readonly float2[] preferred;
        private readonly float2[] chosen;
        private readonly bool[] blocked;
        private readonly bool[] marching;
        private readonly bool[] holding;
        private readonly int[] stalled;
        private readonly (int Row, float Distance)[] nearest = new (int, float)[MaxNeighbors];
        private readonly OrcaVelocity.Plane[] planes;
        private readonly MotionBackend backend;
        private NativeArray<float2> jobPreferred;
        private NativeArray<byte> jobMarching;
        private NativeArray<byte> jobHolding;
        private NativeArray<float2> jobChosen;
        private NativeArray<int> jobCandidates;
        private NativeArray<BattlefieldWall> jobWalls;
        private int recoveryStart;
        public long CandidatesExamined { get; private set; }
        public double JobScheduleMilliseconds { get; private set; }
        public double JobCompletionWaitMilliseconds { get; private set; }
        public long NativePayloadBytes { get; private set; }

        public UnitAvoidance(int capacity, float maxTravel, BattlefieldMap map, MotionBackend backend = MotionBackend.Serial)
        {
            this.maxTravel = maxTravel;
            this.backend = backend;
            preferred = new float2[capacity];
            chosen = new float2[capacity];
            blocked = new bool[capacity];
            marching = new bool[capacity];
            holding = new bool[capacity];
            stalled = new int[capacity];
            planes = new OrcaVelocity.Plane[MaxNeighbors + (map?.Walls.Length ?? 0)];
            if (backend != MotionBackend.Serial)
            {
                try
                {
                    jobPreferred = new NativeArray<float2>(capacity, Allocator.Persistent);
                    jobMarching = new NativeArray<byte>(capacity, Allocator.Persistent);
                    jobHolding = new NativeArray<byte>(capacity, Allocator.Persistent);
                    jobChosen = new NativeArray<float2>(capacity, Allocator.Persistent);
                    jobCandidates = new NativeArray<int>(capacity, Allocator.Persistent);
                    if (map != null)
                    {
                        int wallCount = map.Walls.Length;
                        jobWalls = new NativeArray<BattlefieldWall>(Math.Max(1, wallCount), Allocator.Persistent);
                        for (int index = 0; index < wallCount; index++)
                            jobWalls[index] = map.Walls[index];
                    }
                    else
                    {
                        jobWalls = new NativeArray<BattlefieldWall>(1, Allocator.Persistent);
                    }
                    NativePayloadBytes = (long)jobPreferred.Length * UnsafeUtility.SizeOf<float2>() +
                        jobMarching.Length * UnsafeUtility.SizeOf<byte>() +
                        jobHolding.Length * UnsafeUtility.SizeOf<byte>() +
                        jobChosen.Length * UnsafeUtility.SizeOf<float2>() +
                        jobCandidates.Length * UnsafeUtility.SizeOf<int>() +
                        jobWalls.Length * UnsafeUtility.SizeOf<BattlefieldWall>();
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }
        }

        public void ValidateSpawn(NativeArray<float2>.ReadOnly positions, UnitSpatialGrid grid)
        {
            for (int row = 0; row < positions.Length; row++)
            {
                var nearby = grid.QueryRadius(positions[row], Diameter);
                while (nearby.MoveNext())
                {
                    if (nearby.Current > row && Overlaps((double2)positions[nearby.Current] - positions[row], default))
                        throw new ArgumentException("The starting formations contain overlapping units.");
                }
            }
        }

        public void SetPreferred(int row, float2 position, float2 target, FormationMotion motion, BattlefieldMap map)
        {
            holding[row] = motion == FormationMotion.Holding ||
                (motion == FormationMotion.WaitingForPassage && math.distancesq(position, target) <= 0.00000001f);
            preferred[row] = holding[row] ? default : map == null ? target - position : map.ConstrainMotion(position, target);
            marching[row] = motion == FormationMotion.Marching;
            if (backend != MotionBackend.Serial)
            {
                jobPreferred[row] = preferred[row];
                jobHolding[row] = holding[row] ? (byte)1 : (byte)0;
                jobMarching[row] = marching[row] ? (byte)1 : (byte)0;
            }
        }

        public float2 GetDisplacement(int row) => chosen[row];

        public void Solve(NativeArray<float2>.ReadOnly positions, NativeArray<float2>.ReadOnly velocities,
            NativeArray<FormationSlot>.ReadOnly formations, UnitSpatialGrid grid, BattlefieldMap map)
        {
            CandidatesExamined = 0;
            JobScheduleMilliseconds = 0;
            JobCompletionWaitMilliseconds = 0;
            if (!CanUseJobs(map))
            {
                for (int row = 0; row < positions.Length; row++)
                    chosen[row] = Choose(row, positions, velocities, formations, grid, map);
            }
            else
            {
                var choice = new UnitMotionChoice
                {
                    Positions = positions,
                    Velocities = velocities,
                    Formations = formations,
                    Preferred = jobPreferred.AsReadOnly(),
                    Marching = jobMarching.AsReadOnly(),
                    Holding = jobHolding.AsReadOnly(),
                    Chosen = jobChosen,
                    CandidateCounts = jobCandidates,
                    Grid = grid.AsReadOnlyView(),
                    Map = map == null
                        ? new BattlefieldMap.ReadOnlyView(default, default, jobWalls.AsReadOnly(), 0)
                        : map.AsReadOnlyView(jobWalls.AsReadOnly(), map.Walls.Length),
                    HasMap = map != null,
                    MaxTravel = maxTravel
                };
                long start = Stopwatch.GetTimestamp();
                JobHandle handle = new UnitMotionChooseJob { Choice = choice }.Schedule(positions.Length, 64);
                long scheduled = Stopwatch.GetTimestamp();
                JobScheduleMilliseconds = Elapsed(start, scheduled);
                handle.Complete();
                JobCompletionWaitMilliseconds = Elapsed(scheduled, Stopwatch.GetTimestamp());
                for (int row = 0; row < positions.Length; row++)
                {
                    chosen[row] = jobChosen[row];
                    CandidatesExamined += jobCandidates[row];
                }
            }

            // Stopping one unit can block another. Recheck until every remaining sweep is clear.
            while (StopConflictingMoves(positions, grid))
            {
                for (int row = 0; row < positions.Length; row++)
                {
                    if (blocked[row])
                        chosen[row] = default;
                }
            }

            RecoverStalledMoves(positions, grid, map);
        }

        private bool CanUseJobs(BattlefieldMap map) => backend == MotionBackend.Jobs &&
            (map == null ? 0 : map.Walls.Length) <= MaxJobWalls;

        private void RecoverStalledMoves(NativeArray<float2>.ReadOnly positions, UnitSpatialGrid grid, BattlefieldMap map)
        {
            for (int offset = 0; offset < positions.Length; offset++)
            {
                int row = (recoveryStart + offset) % positions.Length;
                float2 desired = preferred[row];
                if (math.lengthsq(desired) < 0.000025f || math.lengthsq(chosen[row]) >= 0.000025f)
                {
                    stalled[row] = 0;
                    continue;
                }
                stalled[row] = math.min(stalled[row] + 1, 8);
                if (stalled[row] < 8)
                    continue;

                float2 forward = math.normalizesafe(desired);
                float2 right = new float2(forward.y, -forward.x);
                float speed = math.min(maxTravel * 0.45f, math.length(desired));
                // Try forward first, then peel sideways from the blocked line.
                if (TryRecovery(row, forward * speed, positions, grid, map) ||
                    TryRecovery(row, math.normalizesafe(forward + right) * speed, positions, grid, map) ||
                    TryRecovery(row, math.normalizesafe(forward - right) * speed, positions, grid, map) ||
                    TryRecovery(row, right * speed, positions, grid, map))
                    continue;

                TryRecovery(row, -right * speed, positions, grid, map);
            }
            if (positions.Length > 0)
                recoveryStart = (recoveryStart + 1) % positions.Length;
        }

        private bool TryRecovery(int row, float2 delta, NativeArray<float2>.ReadOnly positions,
            UnitSpatialGrid grid, BattlefieldMap map)
        {
            float2 position = positions[row];
            float2 destination = position + delta;
            if (map != null && !map.CanTraverse(position, destination))
                return false;

            var query = grid.QueryRadius(position, Diameter + 2 * maxTravel + 0.0001f);
            while (query.MoveNext())
            {
                int other = query.Current;
                if (other == row)
                    continue;
                double2 start = (double2)positions[other] - position;
                double2 end = (double2)(positions[other] + chosen[other]) - destination;
                if (Overlaps(start, end - start))
                {
                    CandidatesExamined += query.CandidatesExamined;
                    return false;
                }
            }

            CandidatesExamined += query.CandidatesExamined;
            chosen[row] = delta;
            return true;
        }

        private float2 Choose(int row, NativeArray<float2>.ReadOnly positions, NativeArray<float2>.ReadOnly velocities,
            NativeArray<FormationSlot>.ReadOnly formations, UnitSpatialGrid grid, BattlefieldMap map)
        {
            if (holding[row])
                return default;

            float2 position = positions[row];
            float2 desired = preferred[row];
            // Sixteen local hits are already the exact nearest sixteen within the full horizon.
            int count = FindNearest(row, position, positions, grid, Diameter + 3 * maxTravel);
            if (count < MaxNeighbors)
                count = FindNearest(row, position, positions, grid, Diameter + 2 * maxTravel * Horizon);

            bool steerRight = false;
            int walls = map?.WriteWallConstraints(position, maxTravel, planes) ?? 0;
            float2 actual = velocities[row] * BattleSimulation.TickSeconds;
            for (int index = 0; index < count; index++)
            {
                int other = nearest[index].Row;
                float2 separation = positions[other] - position;
                bool sameSquad = formations[row].Squad == formations[other].Squad;
                bool marchingTogether = sameSquad && marching[row] && marching[other];
                float2 self = marchingTogether ? desired : actual;
                float2 neighbor = marchingTogether ? preferred[other] : velocities[other] * BattleSimulation.TickSeconds;
                if (holding[other])
                    neighbor = default;
                planes[walls + index] = OrcaVelocity.AgentConstraint(separation, self, neighbor,
                    OrcaDiameter, Horizon, holding[other] ? 1f : 0.5f);
                steerRight |= (!sameSquad || !marching[row] || !marching[other]) && math.dot(desired, preferred[other]) < 0 &&
                    math.dot(desired, separation) > 0 &&
                    Overlaps(separation, (preferred[other] - desired) * Horizon);
            }

            if (steerRight)
                desired += math.normalizesafe(new float2(desired.y, -desired.x)) * (maxTravel * 0.25f);

            float2 solved = OrcaVelocity.Solve(planes.AsSpan(0, walls + count), desired, maxTravel, walls);
            return map == null ? solved : map.ConstrainMotion(position, position + solved);
        }

        private int FindNearest(int row, float2 position, NativeArray<float2>.ReadOnly positions,
            UnitSpatialGrid grid, float radius)
        {
            int count = 0;
            var nearby = grid.QueryRadius(position, radius);
            while (nearby.MoveNext())
            {
                int other = nearby.Current;
                if (other == row)
                    continue;
                float distance = math.distancesq(positions[other], position);
                int index = count;
                while (index > 0 && distance < nearest[index - 1].Distance)
                    index--;
                if (index == MaxNeighbors)
                    continue;
                count = math.min(count + 1, MaxNeighbors);
                for (int next = count - 1; next > index; next--)
                    nearest[next] = nearest[next - 1];
                nearest[index] = (other, distance);
            }
            CandidatesExamined += nearby.CandidatesExamined;
            return count;
        }

        private bool StopConflictingMoves(NativeArray<float2>.ReadOnly positions, UnitSpatialGrid grid)
        {
            Array.Clear(blocked, 0, positions.Length);
            bool stopped = false;
            for (int row = 0; row < positions.Length; row++)
            {
                if (math.lengthsq(chosen[row]) == 0)
                    continue;

                float2 position = positions[row];
                var nearby = grid.QueryRadius(position, Diameter + 2 * maxTravel + 0.0001f);
                while (nearby.MoveNext())
                {
                    int other = nearby.Current;
                    if (other == row)
                        continue;
                    double2 start = (double2)positions[other] - position;
                    double2 end = (double2)(positions[other] + chosen[other]) - (position + chosen[row]);
                    if (!Overlaps(start, end - start))
                        continue;

                    blocked[row] = blocked[other] = true;
                    stopped = true;
                }
                CandidatesExamined += nearby.CandidatesExamined;
            }

            return stopped;
        }

        private static bool Overlaps(double2 offset, double2 relativeMove)
        {
            double motion = math.lengthsq(relativeMove);
            double time = motion > 0 ? math.saturate(-math.dot(offset, relativeMove) / motion) : 0;
            return math.lengthsq(offset + relativeMove * time) <
                (double)Diameter * Diameter;
        }

        private static double Elapsed(long start, long end) => (end - start) * (1000d / Stopwatch.Frequency);

        public void Dispose()
        {
            if (jobWalls.IsCreated) jobWalls.Dispose();
            if (jobCandidates.IsCreated) jobCandidates.Dispose();
            if (jobChosen.IsCreated) jobChosen.Dispose();
            if (jobHolding.IsCreated) jobHolding.Dispose();
            if (jobMarching.IsCreated) jobMarching.Dispose();
            if (jobPreferred.IsCreated) jobPreferred.Dispose();
        }
    }
}
