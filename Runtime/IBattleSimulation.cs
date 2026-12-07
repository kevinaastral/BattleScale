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
        Reforming,
        Engaged
    }

    public interface IBattleSimulation : IDisposable
    {
        bool TryQueueMove(int squad, float2 destination);
        bool StartBattle();
        void InspectUnit(float2 point, float radius);
        void Step();
        // Read during this phase only. Step and Dispose invalidate the view.
        BattleFrame ReadFrame();
    }

    public readonly struct TickPhaseTimings
    {
        public readonly double CommandsAndPathPlanning;
        public readonly double PassageAdmission;
        public readonly double SquadAdvance;
        public readonly double CombatPrepare;
        public readonly double UnitMotionAndAvoidance;
        public readonly double CombatResolve;
        public readonly double PassageUpdate;
        public readonly double FormationRecovery;
        public readonly double GridRebuild;
        internal readonly double MotionJobSchedule;
        internal readonly double MotionJobCompletionWait;

        internal TickPhaseTimings(double commandsAndPathPlanning, double passageAdmission, double squadAdvance,
            double combatPrepare, double unitMotionAndAvoidance, double combatResolve, double passageUpdate,
            double formationRecovery, double gridRebuild, double motionJobSchedule = 0, double motionJobCompletionWait = 0)
        {
            CommandsAndPathPlanning = commandsAndPathPlanning;
            PassageAdmission = passageAdmission;
            SquadAdvance = squadAdvance;
            CombatPrepare = combatPrepare;
            UnitMotionAndAvoidance = unitMotionAndAvoidance;
            CombatResolve = combatResolve;
            PassageUpdate = passageUpdate;
            FormationRecovery = formationRecovery;
            GridRebuild = gridRebuild;
            MotionJobSchedule = motionJobSchedule;
            MotionJobCompletionWait = motionJobCompletionWait;
        }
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
        private readonly NativeArray<CombatState>.ReadOnly combat;
        private readonly NativeArray<UnitKind>.ReadOnly kinds;
        private readonly SquadFrame[] squads;
        private readonly UnitSpatialGrid grid;
        private readonly SquadPassage[] passages;
        private readonly AttackEvent[] attacks;
        private readonly int[] livingUnits;
        private readonly int attackCount;
        private readonly int passageOwner;
        public readonly TickPhaseTimings PhaseTimings;
        public readonly long SimulationNativePayloadBytes;

        internal BattleFrame(long tick, UnitStore units, SquadFrame[] squads, UnitSpatialGrid grid, int inspectedUnitRow,
            SquadPassage[] passages, int pathSearches, int passageOwner, BattleOutcome outcome,
            int[] livingUnits, AttackEvent[] attacks, int attackCount, double stepMilliseconds,
            long candidatesExamined, TickPhaseTimings phaseTimings, long simulationNativePayloadBytes)
        {
            Tick = tick;
            Positions = units.Positions;
            PreviousPositions = units.PreviousPositions;
            formations = units.Formations;
            combat = units.Combat.AsReadOnly();
            kinds = units.Kinds;
            this.squads = squads;
            this.grid = grid;
            this.passages = passages;
            this.attacks = attacks;
            this.attackCount = attackCount;
            this.livingUnits = livingUnits;
            Outcome = outcome;
            StepMilliseconds = stepMilliseconds;
            CandidatesExamined = candidatesExamined;
            PhaseTimings = phaseTimings;
            SimulationNativePayloadBytes = simulationNativePayloadBytes;
            this.passageOwner = passageOwner;
            PathSearches = pathSearches;
            InspectedUnitRow = inspectedUnitRow;
            GridBuildMilliseconds = grid.BuildMilliseconds;
        }

        public int SquadCount => squads.Length;
        public int InspectedUnitRow { get; }
        public double GridBuildMilliseconds { get; }
        public double StepMilliseconds { get; }
        public long CandidatesExamined { get; }
        public int PathSearches { get; }
        public BattleOutcome Outcome { get; }
        public ReadOnlySpan<AttackEvent> Attacks => attacks.AsSpan(0, attackCount);
        public SquadFrame GetSquad(int index) => squads[index];
        public UnitKind GetUnitKind(int row) => kinds[row];
        public float GetUnitHealth(int row) => combat[row].Health;
        public int GetLivingCount(int team) => livingUnits[team];
        internal EntityId GetTarget(int row) => combat[row].Target;
        public ReadOnlySpan<float2> GetSquadRoute(int index) =>
            passages[index] == null ? ReadOnlySpan<float2>.Empty : passages[index].Points;
        public bool IsPassingInSingleFile(int index) => passages[index] != null && !passages[index].IsInFormation;
        public bool IsWaitingForPassage(int index) => passages[index]?.RequiresPassage == true && index != passageOwner;
        public int GetUnitSquad(int row) => formations[row].Squad;
        public RadiusQuery QueryRadius(float2 center, float radius) => grid.QueryRadius(center, radius);
    }
}
