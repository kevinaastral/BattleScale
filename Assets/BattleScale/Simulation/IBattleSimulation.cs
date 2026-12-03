using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    public interface IBattleSimulation : IDisposable
    {
        bool TryQueueMove(int squad, float2 destination);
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

        internal BattleFrame(long tick, UnitStore units, SquadFrame[] squads)
        {
            Tick = tick;
            Positions = units.Positions;
            PreviousPositions = units.PreviousPositions;
            formations = units.Formations;
            this.squads = squads;
        }

        public int SquadCount => squads.Length;
        public SquadFrame GetSquad(int index) => squads[index];
        public int GetUnitSquad(int row) => formations[row].Squad;
    }
}
