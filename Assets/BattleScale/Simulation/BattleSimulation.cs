using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    public sealed class BattleSimulation : IBattleSimulation
    {
        public const float TickSeconds = 1f / 20f;
        private const float TravelSpeed = 12f;

        private readonly UnitStore units;
        private readonly UnitSpatialGrid grid;
        private readonly SquadFrame[] squads;
        private readonly Queue<(int Squad, float2 Destination)> commands = new();
        private long tick;
        private bool disposed;
        private EntityId inspectedUnit;

        public BattleSimulation(ReadOnlySpan<SquadSpawn> spawns)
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
            units = new UnitStore(total);
            try
            {
                grid = new UnitSpatialGrid(new float2(-55, -38), new int2(55, 38), 2f, total);
                for (int index = 0; index < spawns.Length; index++)
                {
                    var spawn = spawns[index];
                    squads[index] = new SquadFrame(spawn.Team, spawn.Center, spawn.Center);
                    for (int member = 0; member < spawn.MemberCount; member++)
                    {
                        float2 offset = spawn.OffsetAt(member);
                        units.TryCreate(spawn.Center + offset, default, out _, new FormationSlot(index, offset));
                    }
                }

                grid.Rebuild(units.Positions);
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
            return new BattleFrame(tick, units, squads, grid, inspectedRow);
        }

        private void ApplyCommands()
        {
            while (commands.TryDequeue(out var command))
            {
                var squad = squads[command.Squad];
                squads[command.Squad] = new SquadFrame(squad.Team, squad.Center, command.Destination);
            }
        }

        private void AdvanceSquads()
        {
            float maxTravel = TravelSpeed * TickSeconds;
            for (int index = 0; index < squads.Length; index++)
            {
                var squad = squads[index];
                float2 delta = squad.Destination - squad.Center;
                float distance = math.length(delta);
                float2 center = distance > maxTravel
                    ? squad.Center + delta / distance * maxTravel
                    : squad.Destination;
                squads[index] = new SquadFrame(squad.Team, center, squad.Destination);
            }
        }

        private void CommitUnitMotion()
        {
            var positions = units.Positions;
            var formations = units.Formations;
            for (int row = 0; row < units.Count; row++)
            {
                var slot = formations[row];
                float2 position = squads[slot.Squad].Center + slot.Offset;
                units.CommitMotion(row, position, (position - positions[row]) / TickSeconds);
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
