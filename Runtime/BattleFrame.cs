using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
public readonly struct BattleFrame
{
	public readonly long Tick;

	public readonly NativeArray<float2>.ReadOnly Positions;

	public readonly NativeArray<float2>.ReadOnly PreviousPositions;

	private readonly NativeArray<FormationSlot>.ReadOnly formations;

	private readonly NativeArray<CombatState>.ReadOnly combat;

	private readonly NativeArray<UnitKind>.ReadOnly kinds;

	private readonly NativeArray<UnitStore.Slot>.ReadOnly slots;

	private readonly NativeArray<int>.ReadOnly slotByRow;

	private readonly SquadFrame[] squads;

	private readonly UnitSpatialGrid grid;

	private readonly SquadPassage[] passages;

	private readonly ProjectileSystem projectiles;

	public int ArrowCount => projectiles?.Count ?? 0;

	public Arrow GetArrow(int index) => projectiles[index];

	public ReadOnlySpan<float2> ArrowHits => projectiles.Hits.AsSpan(0, projectiles.HitCount);

	private readonly AttackEvent[] attacks;

	private readonly KillEvent[] killEvents;

	private readonly long[] killCounts;

	private readonly int[] livingUnits;

	private readonly int attackCount;

	private readonly int killEventCount;

	private readonly int passageOwner;

	public int SquadCount => squads.Length;

	public int InspectedUnitRow { get; }

	public double GridBuildMilliseconds { get; }

	public double StepMilliseconds { get; }

	public long CandidatesExamined { get; }

	public BattleStepMetrics StepMetrics { get; }

	public int PathSearches { get; }

	public BattleOutcome Outcome { get; }

	public ReadOnlySpan<AttackEvent> Attacks => attacks.AsSpan(0, attackCount);

	public ReadOnlySpan<KillEvent> KillEvents => killEvents.AsSpan(0, killEventCount);

	internal BattleFrame(long tick, UnitStore units, SquadFrame[] squads, UnitSpatialGrid grid, int inspectedUnitRow, SquadPassage[] passages, int pathSearches, int passageOwner, BattleOutcome outcome, int[] livingUnits, AttackEvent[] attacks, int attackCount, KillEvent[] killEvents, int killEventCount, long[] killCounts, double stepMilliseconds, long candidatesExamined, BattleStepMetrics stepMetrics)
	{
		Tick = tick;
		projectiles = units.Projectiles;
		Positions = units.Positions;
		PreviousPositions = units.PreviousPositions;
		formations = units.Formations;
		combat = units.Combat.AsReadOnly();
		kinds = units.Kinds;
		slots = units.Slots;
		slotByRow = units.SlotByRow;
		this.squads = squads;
		this.grid = grid;
		this.passages = passages;
		this.attacks = attacks;
		this.attackCount = attackCount;
		this.killEvents = killEvents;
		this.killEventCount = killEventCount;
		this.killCounts = killCounts;
		this.livingUnits = livingUnits;
		Outcome = outcome;
		StepMilliseconds = stepMilliseconds;
		CandidatesExamined = candidatesExamined;
		StepMetrics = stepMetrics;
		this.passageOwner = passageOwner;
		PathSearches = pathSearches;
		InspectedUnitRow = inspectedUnitRow;
		GridBuildMilliseconds = grid.BuildMilliseconds;
	}

	public SquadFrame GetSquad(int index)
	{
		return squads[index];
	}

	public UnitKind GetUnitKind(int row)
	{
		return kinds[row];
	}

	public float GetUnitHealth(int row)
	{
		return combat[row].Health;
	}

	public int GetLivingCount(int team)
	{
		return livingUnits[team];
	}

	public long GetKillCount(int team)
	{
		return killCounts[team];
	}

	internal EntityId GetTarget(int row)
	{
		return combat[row].Target;
	}

	public ReadOnlySpan<float2> GetSquadRoute(int index)
	{
		if (passages[index] != null)
		{
			return passages[index].Points;
		}
		return ReadOnlySpan<float2>.Empty;
	}

	public bool IsPassingInSingleFile(int index)
	{
		if (passages[index] != null)
		{
			return !passages[index].IsInFormation;
		}
		return false;
	}

	public bool IsWaitingForPassage(int index)
	{
		SquadPassage obj = passages[index];
		if (obj != null && obj.RequiresPassage)
		{
			return index != passageOwner;
		}
		return false;
	}

	public int GetUnitSquad(int row)
	{
		return formations[row].Squad;
	}

	public long GetStableUnitId(int row)
	{
		int slotIndex = slotByRow[row];
		return ((long)slots[slotIndex].Generation << 32) | (uint)slotIndex;
	}

	public RadiusQuery QueryRadius(float2 center, float radius)
	{
		return grid.QueryRadius(center, radius);
	}
}
}
