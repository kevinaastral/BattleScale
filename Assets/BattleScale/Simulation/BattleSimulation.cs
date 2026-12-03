using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    public sealed class BattleSimulation : IBattleSimulation
    {
        public const float TickSeconds = 1f / 20f;
        private const float TravelSpeed = 12f;
        private const float MaxTravel = TravelSpeed * TickSeconds;

        private readonly UnitStore units;
        private readonly UnitSpatialGrid grid;
        private readonly SquadFrame[] squads;
        private readonly SquadSpawn[] definitions;
        private readonly SquadPassage[] passages;
        private readonly BattlefieldMap map;
        private readonly SquadPathfinder pathfinder;
        private readonly UnitAvoidance avoidance;
        private readonly float2[] targets;
        private readonly bool[] formationReady;
        private readonly Queue<(int Squad, float2 Destination)> commands = new();
        private long tick;
        private bool disposed;
        private EntityId inspectedUnit;
        private int pathSearches;

        public BattleSimulation(ReadOnlySpan<SquadSpawn> spawns, BattlefieldMap map = null)
        {
            if (spawns.IsEmpty)
                throw new ArgumentException("Supply at least one squad.", nameof(spawns));

            int total = 0;
            foreach (var spawn in spawns)
            {
                if (spawn.Team < 0 || spawn.MemberCount <= 0 || spawn.Columns <= 0 ||
                    !math.all(math.isfinite(spawn.Center)) || !math.isfinite(spawn.Spacing) || spawn.Spacing <= 0)
                    throw new ArgumentException("Each squad needs a team and a valid formation.", nameof(spawns));

                total = checked(total + spawn.MemberCount);
            }

            squads = new SquadFrame[spawns.Length];
            definitions = spawns.ToArray();
            passages = new SquadPassage[spawns.Length];
            formationReady = new bool[spawns.Length];
            Array.Fill(formationReady, true);
            avoidance = new UnitAvoidance(total, MaxTravel, map == null ? 0 : map.Walls.Length);
            targets = new float2[total];
            this.map = map;
            if (map != null)
                pathfinder = new SquadPathfinder(map);
            units = new UnitStore(total);
            try
            {
                float2 origin = map?.Min ?? new float2(-55, -38);
                float2 upper = map?.Max ?? new float2(55, 38);
                grid = new UnitSpatialGrid(origin, (int2)math.ceil((upper - origin) / 2f), 2f, total);
                for (int index = 0; index < spawns.Length; index++)
                {
                    var spawn = spawns[index];
                    squads[index] = new SquadFrame(spawn.Team, spawn.Center, spawn.Center);
                    for (int member = 0; member < spawn.MemberCount; member++)
                    {
                        float2 offset = spawn.OffsetAt(member);
                        float2 position = spawn.Center + offset;
                        if (map != null && !map.CanTraverse(position, position))
                            throw new ArgumentException("A squad spawns outside the battlefield or in a wall.", nameof(spawns));
                        units.TryCreate(position, default, out _, new FormationSlot(index, offset, member));
                    }
                }

                grid.Rebuild(units.Positions);
                avoidance.ValidateSpawn(units.Positions, grid);
            }
            catch
            {
                grid?.Dispose();
                units.Dispose();
                throw;
            }
        }

        public bool TryQueueMove(int squad, float2 destination)
        {
            ThrowIfDisposed();
            if ((uint)squad >= (uint)squads.Length || !math.all(math.isfinite(destination)))
                return false;

            commands.Enqueue((squad, destination));
            return true;
        }

        public void Step()
        {
            ThrowIfDisposed();
            ApplyCommands();
            AdvanceSquads();
            CommitUnitMotion();
            UpdatePassages();
            grid.Rebuild(units.Positions);
            tick++;
        }

        public void InspectUnit(float2 point, float radius)
        {
            ThrowIfDisposed();
            var query = grid.QueryRadius(point, radius);
            var positions = units.Positions;
            inspectedUnit = default;
            double nearest = double.PositiveInfinity;
            while (query.MoveNext())
            {
                int row = query.Current;
                double distance = math.lengthsq((double2)positions[row] - (double2)point);
                var entity = units.GetEntityAtRow(row);
                if (distance < nearest || (distance == nearest && entity.Slot < inspectedUnit.Slot))
                {
                    nearest = distance;
                    inspectedUnit = entity;
                }
            }
        }

        public BattleFrame ReadFrame()
        {
            ThrowIfDisposed();
            units.TryGetRow(inspectedUnit, out int inspectedRow);
            return new BattleFrame(tick, units, squads, grid, inspectedRow, passages, pathSearches);
        }

        private void ApplyCommands()
        {
            while (commands.TryDequeue(out var command))
            {
                var squad = squads[command.Squad];
                var result = PlanMove(command.Squad, command.Destination);
                float2 destination = result == MoveOrderStatus.Accepted ? command.Destination : squad.Destination;
                squads[command.Squad] = new SquadFrame(squad.Team, squad.Center, destination, result);
            }
        }

        private MoveOrderStatus PlanMove(int index, float2 destination)
        {
            if (map == null)
                return MoveOrderStatus.Accepted;

            var squad = squads[index];
            var spawn = definitions[index];
            bool canMoveDirectly = true;
            for (int member = 0; member < spawn.MemberCount; member++)
            {
                float2 offset = spawn.OffsetAt(member);
                float2 goal = destination + offset;
                if (!map.CanTraverse(destination, goal))
                    return MoveOrderStatus.DestinationBlocked;
                canMoveDirectly &= map.CanTraverse(squad.Center + offset, goal);
            }

            if (passages[index] != null)
                return squad.Destination.Equals(destination) ? MoveOrderStatus.Accepted : MoveOrderStatus.PassageInProgress;
            if (canMoveDirectly)
                return MoveOrderStatus.Accepted;

            for (int member = 0; member < spawn.MemberCount; member++)
            {
                if (!map.CanTraverse(squad.Center + spawn.OffsetAt(member), squad.Center))
                    return MoveOrderStatus.NoRoute;
            }

            pathSearches++;
            float2[] route = pathfinder.FindRoute(squad.Center, destination);
            if (route == null)
                return MoveOrderStatus.NoRoute;

            passages[index] = new SquadPassage(route, spawn, map);
            return MoveOrderStatus.Accepted;
        }

        private void AdvanceSquads()
        {
            for (int index = 0; index < squads.Length; index++)
            {
                var squad = squads[index];
                var passage = passages[index];
                passage?.Advance(MaxTravel, formationReady[index]);
                float2 center = passage == null
                    ? SquadPassage.MoveTowards(squad.Center, squad.Destination, MaxTravel)
                    : passage.Center;
                squads[index] = new SquadFrame(squad.Team, center, squad.Destination, squad.MoveOrder);
            }
        }

        private void CommitUnitMotion()
        {
            var positions = units.Positions;
            var formations = units.Formations;
            for (int row = 0; row < units.Count; row++)
            {
                var slot = formations[row];
                var squad = squads[slot.Squad];
                var passage = passages[slot.Squad];
                float2 current = positions[row];
                targets[row] = passage?.Target(slot.Member, slot.Offset, MaxTravel) ?? squad.Center + slot.Offset;
                float2 preferred = SquadPassage.MoveTowards(current, targets[row], MaxTravel);
                avoidance.SetPreferred(row, current, preferred, passage == null || passage.IsInFormation, map);
            }

            avoidance.Solve(positions, units.Velocities, formations, grid, map);
            Array.Fill(formationReady, true);
            for (int row = 0; row < units.Count; row++)
            {
                var slot = formations[row];
                float2 move = avoidance.GetDisplacement(row);
                float2 position = positions[row] + move;
                units.CommitMotion(row, position, move / TickSeconds);
                passages[slot.Squad]?.CommitMember(slot.Member, position, targets[row]);
                formationReady[slot.Squad] &= math.distancesq(position, targets[row]) <= 0.00000001f;
            }
        }

        private void UpdatePassages()
        {
            for (int index = 0; index < passages.Length; index++)
            {
                var passage = passages[index];
                if (passage == null)
                    continue;

                if (passage.FinishTick())
                {
                    var formations = units.Formations;
                    for (int row = 0; row < units.Count; row++)
                    {
                        var slot = formations[row];
                        if (slot.Squad == index)
                            units.SetFormationSlot(row, passage.ReformedSlot(slot));
                    }
                }
                if (passage.IsComplete)
                    passages[index] = null;
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(BattleSimulation));
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            commands.Clear();
            grid.Dispose();
            units.Dispose();
        }
    }
}
