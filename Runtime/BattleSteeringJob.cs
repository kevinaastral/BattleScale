using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    // Commands and passage state remain in BattleSimulation. Engaged units only read Tick snapshots.
    [BurstCompile(CompileSynchronously = true)]
    internal struct BattleSteeringJob : IJobParallelFor
    {
        internal struct SquadInput
        {
            public float2 Approach;
            public float2 Forward;
            public bool HasEnemy;
            public bool YieldToReinforcements;
            public int Team;
        }

        [ReadOnly] public NativeArray<SquadInput>.ReadOnly Squads;
        [ReadOnly] public NativeArray<float2>.ReadOnly Positions;
        [ReadOnly] public NativeArray<FormationSlot>.ReadOnly Slots;
        [ReadOnly] public NativeArray<bool>.ReadOnly HasTarget;
        [ReadOnly] public NativeArray<float2>.ReadOnly CombatTargets;
        [ReadOnly] public NativeArray<ReinforcementLane>.ReadOnly Lanes;
        [ReadOnly] public NativeArray<float>.ReadOnly Team0Centers;
        [ReadOnly] public NativeArray<float>.ReadOnly Team1Centers;
        [ReadOnly] public BattlefieldMapView Map;
        [WriteOnly] public NativeArray<float2> Preferred;
        [WriteOnly] public NativeArray<bool> Marching;
        [WriteOnly] public NativeArray<bool> Holding;

        public void Execute(int row)
        {
            FormationSlot slot = Slots[row];
            SquadInput squad = Squads[slot.Squad];
            float2 position = Positions[row];
            float2 target;
            if (slot.Lane != 0)
                target = Lanes[math.abs(slot.Lane) - 1].Target(position, slot.Offset);
            else if (HasTarget[row])
                target = CombatTargets[row];
            else if (!squad.HasEnemy)
                target = position;
            else
            {
                target = squad.Approach + slot.Offset;
                if (math.distancesq(target, position) <= 0.36f)
                    target = position + squad.Forward;
            }
            if (squad.YieldToReinforcements && math.abs(position.x) > 22f && math.abs(position.x) < 70f)
                target = KeepArcherOutOfLane(squad.Team == 0 ? Team0Centers : Team1Centers, position, target);
            target = SquadPassage.MoveTowards(position, target, BattleSimulation.MaxTravelPerTick);
            Preferred[row] = Map.ConstrainMotion(position, target);
            Marching[row] = false;
            Holding[row] = false;
        }

        internal static float2 KeepArcherOutOfLane(NativeArray<float>.ReadOnly centers, float2 position, float2 target)
        {
            const float clearance = 2.6f;
            int lo = 0, hi = centers.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (centers[mid] < position.y) lo = mid + 1;
                else hi = mid;
            }
            if (lo >= centers.Length || (lo > 0 && position.y - centers[lo - 1] < centers[lo] - position.y)) lo--;
            if (lo < 0) return target;

            float center = centers[lo];
            float offset = position.y - center;
            if (math.abs(offset) < clearance)
                return new float2(position.x, center + (offset < 0 ? -clearance : clearance));
            if (offset < 0) target.y = math.min(target.y, center - clearance);
            else target.y = math.max(target.y, center + clearance);
            return target;
        }
    }
}
