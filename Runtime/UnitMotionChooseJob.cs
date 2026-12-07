using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    internal enum MotionBackend
    {
        Serial,
        Jobs
    }

    internal struct UnitMotionChoice
    {
        internal const int MaxNeighbors = 16;
        private const float Diameter = 2 * BattlefieldMap.UnitRadius;
        private const float OrcaDiameter = Diameter + 0.001f;
        private const float Horizon = 6f;

        [ReadOnly] internal NativeArray<float2>.ReadOnly Positions;
        [ReadOnly] internal NativeArray<float2>.ReadOnly Velocities;
        [ReadOnly] internal NativeArray<FormationSlot>.ReadOnly Formations;
        [ReadOnly] internal NativeArray<float2>.ReadOnly Preferred;
        [ReadOnly] internal NativeArray<byte>.ReadOnly Marching;
        [ReadOnly] internal NativeArray<byte>.ReadOnly Holding;
        [NativeDisableParallelForRestriction] internal NativeArray<float2> Chosen;
        [NativeDisableParallelForRestriction] internal NativeArray<int> CandidateCounts;
        internal UnitSpatialGrid.ReadOnlyView Grid;
        internal BattlefieldMap.ReadOnlyView Map;
        internal bool HasMap;
        internal float MaxTravel;

        internal void Execute(int row)
        {
            if (Holding[row] != 0)
            {
                Chosen[row] = default;
                CandidateCounts[row] = 0;
                return;
            }

            float2 position = Positions[row];
            float2 desired = Preferred[row];
            FixedList512Bytes<Neighbor> nearest = default;
            int candidates = FindNearest(row, position, Diameter + 3 * MaxTravel, ref nearest);
            if (nearest.Length < MaxNeighbors)
            {
                nearest = default;
                candidates += FindNearest(row, position, Diameter + 2 * MaxTravel * Horizon, ref nearest);
            }

            FixedList512Bytes<OrcaVelocity.Plane> planes = default;
            int walls = HasMap ? Map.WriteWallConstraints(position, MaxTravel, ref planes) : 0;
            float2 actual = Velocities[row] * BattleSimulation.TickSeconds;
            bool steerRight = false;
            for (int index = 0; index < nearest.Length; index++)
            {
                int other = nearest[index].Row;
                float2 separation = Positions[other] - position;
                bool sameSquad = Formations[row].Squad == Formations[other].Squad;
                bool marchingTogether = sameSquad && Marching[row] != 0 && Marching[other] != 0;
                float2 self = marchingTogether ? desired : actual;
                float2 neighbor = marchingTogether ? Preferred[other] : Velocities[other] * BattleSimulation.TickSeconds;
                if (Holding[other] != 0)
                    neighbor = default;
                planes.Add(OrcaVelocity.AgentConstraint(separation, self, neighbor,
                    OrcaDiameter, Horizon, Holding[other] != 0 ? 1f : 0.5f));
                steerRight |= (!sameSquad || Marching[row] == 0 || Marching[other] == 0) &&
                    math.dot(desired, Preferred[other]) < 0 && math.dot(desired, separation) > 0 &&
                    Overlaps(separation, (Preferred[other] - desired) * Horizon);
            }

            if (steerRight)
                desired += math.normalizesafe(new float2(desired.y, -desired.x)) * (MaxTravel * 0.25f);
            float2 solved = OrcaVelocity.Solve(planes.AsSpan(), desired, MaxTravel, walls);
            Chosen[row] = HasMap ? Map.ConstrainMotion(position, position + solved) : solved;
            CandidateCounts[row] = candidates;
        }

        private int FindNearest(int row, float2 position, float radius,
            ref FixedList512Bytes<Neighbor> nearest)
        {
            var nearby = Grid.QueryRadius(position, radius);
            while (nearby.MoveNext())
            {
                int other = nearby.Current;
                if (other == row)
                    continue;
                var candidate = new Neighbor(other, math.distancesq(Positions[other], position));
                int index = nearest.Length;
                while (index > 0 && candidate.Distance < nearest[index - 1].Distance)
                    index--;
                if (index == MaxNeighbors)
                    continue;
                if (nearest.Length == MaxNeighbors)
                    nearest.RemoveAt(nearest.Length - 1);
                nearest.Insert(index, candidate);
            }
            return nearby.CandidatesExamined;
        }

        private static bool Overlaps(double2 offset, double2 relativeMove)
        {
            double motion = math.lengthsq(relativeMove);
            double time = motion > 0 ? math.saturate(-math.dot(offset, relativeMove) / motion) : 0;
            return math.lengthsq(offset + relativeMove * time) < (double)Diameter * Diameter;
        }

        private struct Neighbor
        {
            internal int Row;
            internal float Distance;

            internal Neighbor(int row, float distance)
            {
                Row = row;
                Distance = distance;
            }
        }
    }

    internal struct UnitMotionChooseJob : IJobParallelFor
    {
        internal UnitMotionChoice Choice;
        public void Execute(int index) => Choice.Execute(index);
    }

}
