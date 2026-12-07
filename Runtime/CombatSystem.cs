using System;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    internal sealed class CombatSystem
    {
        private readonly bool[] hasTarget;
        private readonly bool[] engagedSquads;
        private readonly float2[] movementTargets;
        private readonly float[] damage;
        private readonly EntityId[] deaths;
        private readonly AttackEvent[] attacks;
        private int attackCount;

        private const int TargetSearchRetryPeriod = 3;

        public BattleOutcome Outcome { get; private set; }
        public ReadOnlySpan<AttackEvent> Attacks => attacks.AsSpan(0, attackCount);
        public AttackEvent[] AttackBuffer => attacks;
        public int AttackCount => attackCount;
        public long CandidatesExamined { get; private set; }
        internal int TargetSearchesThisTick { get; private set; }

        public CombatSystem(int capacity, int squadCount)
        {
            hasTarget = new bool[capacity];
            engagedSquads = new bool[squadCount];
            movementTargets = new float2[capacity];
            damage = new float[capacity];
            deaths = new EntityId[capacity];
            attacks = new AttackEvent[capacity];
        }

        public bool StartBattle()
        {
            if (Outcome != BattleOutcome.NotStarted)
                return false;

            Outcome = BattleOutcome.Ongoing;
            return true;
        }

        public bool IsEngaged(int squad) => engagedSquads[squad];
        public bool HasTarget(int row) => hasTarget[row];
        public float2 MovementTarget(int row) => movementTargets[row];

        public void Prepare(UnitStore units, UnitSpatialGrid grid, SquadFrame[] squads,
            SquadPassage[] passages, bool[] formationReady, long tick)
        {
            attackCount = 0;
            CandidatesExamined = 0;
            TargetSearchesThisTick = 0;
            Array.Clear(hasTarget, 0, units.Count);
            Array.Clear(engagedSquads, 0, engagedSquads.Length);
            if (Outcome != BattleOutcome.Ongoing)
                return;

            var positions = units.Positions;
            var formations = units.Formations;
            var kinds = units.Kinds;
            var states = units.Combat;
            for (int row = 0; row < units.Count; row++)
            {
                var formation = formations[row];
                var squad = squads[formation.Squad];
                var state = states[row];
                if (!squad.Center.Equals(squad.Destination) || passages[formation.Squad] != null ||
                    !formationReady[formation.Squad])
                {
                    state.Target = default;
                    state.TargetSearchDelayTicks = 0;
                    states[row] = state;
                    continue;
                }

                engagedSquads[formation.Squad] = true;
                state.CooldownTicks = math.max(0, state.CooldownTicks - 1);
                UnitStats stats = UnitStats.For(kinds[row]);
                bool hasStoredTarget = state.Target.Generation != 0;
                int targetRow = -1;
                bool hasValidTarget = hasStoredTarget && TryKeepTarget(units, positions, formations, squads,
                    row, state.Target, stats.SightRange, out targetRow);
                if (hasValidTarget)
                {
                    state.TargetSearchDelayTicks = 0;
                }
                else if (hasStoredTarget || state.TargetSearchDelayTicks == 0)
                    SearchTarget(units, grid, positions, formations, squads, row, stats.SightRange, tick,
                        ref state, out targetRow);
                else
                {
                    state.TargetSearchDelayTicks--;
                    targetRow = -1;
                    if (state.TargetSearchDelayTicks == 0)
                        SearchTarget(units, grid, positions, formations, squads, row, stats.SightRange, tick,
                            ref state, out targetRow);
                    else
                    {
                        states[row] = state;
                        continue;
                    }
                }

                states[row] = state;
                if (targetRow < 0)
                    continue;

                hasTarget[row] = true;
                float2 target = positions[targetRow];
                float2 delta = target - positions[row];
                float distance = math.length(delta);
                movementTargets[row] = distance > stats.Range
                    ? target - math.normalizesafe(delta) * stats.Range
                    : positions[row];
            }
        }

        private void SearchTarget(UnitStore units, UnitSpatialGrid grid,
            Unity.Collections.NativeArray<float2>.ReadOnly positions,
            Unity.Collections.NativeArray<FormationSlot>.ReadOnly formations, SquadFrame[] squads,
            int row, float sightRange, long tick, ref CombatState state, out int targetRow)
        {
            TargetSearchesThisTick++;
            targetRow = FindTarget(units, grid, positions, formations, squads, row, sightRange);
            if (targetRow >= 0)
            {
                state.Target = units.GetEntityAtRow(targetRow);
                state.TargetSearchDelayTicks = 0;
                return;
            }

            state.Target = default;
            int slotPhase = units.GetEntityAtRow(row).Slot % TargetSearchRetryPeriod;
            int tickPhase = (int)(tick % TargetSearchRetryPeriod);
            state.TargetSearchDelayTicks = (slotPhase - tickPhase + TargetSearchRetryPeriod) % TargetSearchRetryPeriod + 1;
        }

        public void Resolve(UnitStore units, SquadFrame[] squads, int[] livingUnits)
        {
            if (Outcome != BattleOutcome.Ongoing)
                return;

            Array.Clear(damage, 0, units.Count);
            var positions = units.Positions;
            var formations = units.Formations;
            var kinds = units.Kinds;
            var states = units.Combat;
            for (int row = 0; row < units.Count; row++)
            {
                if (!hasTarget[row])
                    continue;

                var state = states[row];
                if (state.CooldownTicks > 0 || !units.TryGetRow(state.Target, out int targetRow))
                    continue;

                int team = squads[formations[row].Squad].Team;
                int targetTeam = squads[formations[targetRow].Squad].Team;
                UnitStats stats = UnitStats.For(kinds[row]);
                UnitStats targetStats = UnitStats.For(kinds[targetRow]);
                if (team == targetTeam || math.distancesq(positions[row], positions[targetRow]) > stats.Range * stats.Range)
                    continue;

                attacks[attackCount++] = new AttackEvent(positions[row], positions[targetRow], stats.Damage, team, kinds[row]);
                damage[targetRow] += DamageAfterArmor(stats.Damage, targetStats.Armor);
                state.CooldownTicks = stats.CooldownTicks;
                states[row] = state;
            }

            int deathCount = 0;
            for (int row = 0; row < units.Count; row++)
            {
                if (damage[row] <= 0)
                    continue;

                var state = states[row];
                state.Health = math.max(0, state.Health - damage[row]);
                states[row] = state;
                if (state.Health == 0)
                    deaths[deathCount++] = units.GetEntityAtRow(row);
            }

            for (int index = 0; index < deathCount; index++)
            {
                EntityId entity = deaths[index];
                if (!units.TryGetRow(entity, out int row))
                    continue;

                int team = squads[formations[row].Squad].Team;
                if (units.TryRemove(entity))
                    livingUnits[team]--;
            }

            if (livingUnits[0] == 0 && livingUnits[1] == 0)
                Outcome = BattleOutcome.Draw;
            else if (livingUnits[0] == 0)
                Outcome = BattleOutcome.Team1Wins;
            else if (livingUnits[1] == 0)
                Outcome = BattleOutcome.Team0Wins;
        }

        internal static float DamageAfterArmor(float damage, float armor) => math.max(0, damage - armor);

        private static bool TryKeepTarget(UnitStore units, Unity.Collections.NativeArray<float2>.ReadOnly positions,
            Unity.Collections.NativeArray<FormationSlot>.ReadOnly formations, SquadFrame[] squads,
            int row, EntityId target, float sightRange, out int targetRow)
        {
            if (units.TryGetRow(target, out targetRow) &&
                squads[formations[row].Squad].Team != squads[formations[targetRow].Squad].Team &&
                math.distancesq(positions[row], positions[targetRow]) <= sightRange * sightRange)
                return true;

            targetRow = -1;
            return false;
        }

        private int FindTarget(UnitStore units, UnitSpatialGrid grid,
            Unity.Collections.NativeArray<float2>.ReadOnly positions,
            Unity.Collections.NativeArray<FormationSlot>.ReadOnly formations,
            SquadFrame[] squads, int row, float sightRange)
        {
            int team = squads[formations[row].Squad].Team;
            int selected = -1;
            int selectedSlot = int.MaxValue;
            float nearest = sightRange * sightRange;
            var query = grid.QueryRadius(positions[row], sightRange);
            while (query.MoveNext())
            {
                int candidate = query.Current;
                if (candidate == row || squads[formations[candidate].Squad].Team == team)
                    continue;

                float distance = math.distancesq(positions[row], positions[candidate]);
                int slot = units.GetEntityAtRow(candidate).Slot;
                if (distance < nearest || (distance == nearest && slot < selectedSlot))
                {
                    nearest = distance;
                    selected = candidate;
                    selectedSlot = slot;
                }
            }
            CandidatesExamined += query.CandidatesExamined;
            return selected;
        }
    }
}
