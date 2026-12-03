using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    public enum MoveOrderStatus
    {
        None,
        Accepted,
        DestinationBlocked,
        DestinationOccupied,
        NoRoute,
        PassageBlocked,
        PassageInProgress
    }

    public enum FormationMotion
    {
        Holding,
        Marching,
        Weaving,
        WaitingForPassage,
        SingleFile,
        Reforming
    }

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
        public readonly MoveOrderStatus MoveOrder;
        public readonly FormationMotion FormationMotion;

        internal SquadFrame(int team, float2 center, float2 destination, MoveOrderStatus moveOrder = MoveOrderStatus.None,
            FormationMotion formationMotion = FormationMotion.Holding)
        {
            Team = team;
            Center = center;
            Destination = destination;
            MoveOrder = moveOrder;
            FormationMotion = formationMotion;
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
        private readonly SquadPassage[] passages;
        private readonly int passageOwner;

        internal BattleFrame(long tick, UnitStore units, SquadFrame[] squads, UnitSpatialGrid grid, int inspectedUnitRow,
            SquadPassage[] passages, int pathSearches, int passageOwner)
        {
            Tick = tick;
            Positions = units.Positions;
            PreviousPositions = units.PreviousPositions;
            formations = units.Formations;
            this.squads = squads;
            this.grid = grid;
            this.passages = passages;
            this.passageOwner = passageOwner;
            PathSearches = pathSearches;
            InspectedUnitRow = inspectedUnitRow;
            GridBuildMilliseconds = grid.BuildMilliseconds;
        }

        public int SquadCount => squads.Length;
        public int InspectedUnitRow { get; }
        public double GridBuildMilliseconds { get; }
        public int PathSearches { get; }
        public SquadFrame GetSquad(int index) => squads[index];
        public ReadOnlySpan<float2> GetSquadRoute(int index) =>
            passages[index] == null ? ReadOnlySpan<float2>.Empty : passages[index].Points;
        public bool IsPassingInSingleFile(int index) => passages[index] != null && !passages[index].IsInFormation;
        public bool IsWaitingForPassage(int index) => passages[index]?.RequiresPassage == true && index != passageOwner;
        public int GetUnitSquad(int row) => formations[row].Squad;
        public RadiusQuery QueryRadius(float2 center, float radius) => grid.QueryRadius(center, radius);
    }
}
