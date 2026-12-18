using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    public readonly struct Arrow
    {
        public const int FlightTicks = 20;
        public readonly AttackEvent Shot;
        public readonly long ImpactTick;

        internal Arrow(AttackEvent shot, long tick)
        {
            Shot = shot;
            ImpactTick = tick + FlightTicks;
        }
    }

    // Equal flight times keep the ring ordered by arrival. Only its due prefix needs a query.
    internal sealed class ProjectileSystem : IDisposable
    {
        internal const float HitRadius = 0.6f;
        private NativeArray<Arrow> arrows;
        private int head;
        public int Count { get; private set; }
        public readonly float2[] Hits;
        public int HitCount { get; private set; }

        public ProjectileSystem(int capacity)
        {
            int volleys = (Arrow.FlightTicks + UnitStats.For(UnitKind.Archer).CooldownTicks - 1)
                / UnitStats.For(UnitKind.Archer).CooldownTicks;
            Hits = new float2[capacity];
            arrows = new NativeArray<Arrow>(capacity * volleys, Allocator.Persistent);
        }

        public Arrow this[int index] => (uint)index < (uint)Count
            ? arrows[(head + index) % arrows.Length] : throw new ArgumentOutOfRangeException(nameof(index));

        public AttackEvent Launch(float2 start, float2 target, float2 velocity, int team, float damage, long tick)
        {
            if (Count == arrows.Length) throw new InvalidOperationException("Arrow capacity exceeded.");
            float2 destination = target + velocity * (Arrow.FlightTicks * BattleSimulation.TickSeconds);
            var shot = new AttackEvent(start, destination, damage, team, UnitKind.Archer);
            arrows[(head + Count) % arrows.Length] = new Arrow(shot, tick);
            Count++;
            return shot;
        }

        public void ResolveDue(long tick, UnitStore units, UnitSpatialGrid grid, float[] damage)
        {
            HitCount = 0;
            if (Count == 0 || arrows[head].ImpactTick > tick) return;
            var positions = units.Positions;
            var slots = units.SlotByRow;
            var kinds = units.Kinds;
            var team0 = grid.CreateTeamView(0);
            var team1 = grid.CreateTeamView(1);
            while (Count > 0 && arrows[head].ImpactTick <= tick)
            {
                var shot = arrows[head].Shot;
                head = (head + 1) % arrows.Length;
                Count--;
                // Grid cells still refer to the previous Tick. Narrow phase uses committed positions.
                var enemies = shot.Team == 0 ? team1 : team0;
                int nearest = enemies.NearestAtImpact(shot.End, HitRadius, slots);
                if (nearest < 0) continue;
                damage[nearest] += CombatSystem.DamageAfterArmor(shot.Damage, UnitStats.For(kinds[nearest]).Armor);
                Hits[HitCount++] = positions[nearest];
            }
        }

        public void Dispose()
        {
            if (arrows.IsCreated) arrows.Dispose();
        }
    }
}
