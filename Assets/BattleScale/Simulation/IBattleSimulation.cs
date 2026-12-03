using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    public interface IBattleSimulation : IDisposable
    {
        bool TryQueueMove(int squad, float2 destination);
        void InspectUnit(float2 point, float radius);
        void Step();
        // Read during this phase only. Step and Dispose invalidate the view.
        BattleFrame ReadFrame();
    }

    public readonly struct SquadFrame
    {
        public readonly int Team;
        public readonly float2 Center;
        public readonly float2 Destination;

        internal SquadFrame(int team, float2 center, float2 destination)
        {
            Team = team;
            Center = center;
            Destination = destination;
        }
    }

    public readonly struct BattleFrame
    {
        public readonly long Tick;
        public readonly NativeArray<float2>.ReadOnly Positions;
        public readonly NativeArray<float2>.ReadOnly PreviousPositions;
        private readonly NativeArray<FormationSlot>.ReadOnly formations;
        private readonly SquadFrame[] squads;
        private readonly UnitSpatialGrid grid;

        internal BattleFrame(long tick, UnitStore units, SquadFrame[] squads, UnitSpatialGrid grid, int inspectedUnitRow)
        {
            Tick = tick;
            Positions = units.Positions;
            PreviousPositions = units.PreviousPositions;
            formations = units.Formations;
            this.squads = squads;
            this.grid = grid;
            InspectedUnitRow = inspectedUnitRow;
            GridBuildMilliseconds = grid.BuildMilliseconds;
        }

        public int SquadCount => squads.Length;
        public int InspectedUnitRow { get; }
        public double GridBuildMilliseconds { get; }
        public SquadFrame GetSquad(int index) => squads[index];
        public int GetUnitSquad(int row) => formations[row].Squad;
        public RadiusQuery QueryRadius(float2 center, float radius) => grid.QueryRadius(center, radius);
    }
}
