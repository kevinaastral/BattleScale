using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal sealed class CombatSystem : IDisposable
{
	[BurstCompile(CompileSynchronously = true)]
	private struct PrepareTargetsJob : IJobParallelFor
	{
		[ReadOnly]
		public NativeArray<float2>.ReadOnly Positions;

		[ReadOnly]
		public NativeArray<FormationSlot>.ReadOnly Formations;

		[ReadOnly]
		public NativeArray<UnitKind>.ReadOnly Kinds;

		public NativeArray<CombatState> CombatStates;

		[ReadOnly]
		public NativeArray<UnitStore.Slot>.ReadOnly Slots;

		[ReadOnly]
		public NativeArray<int>.ReadOnly SlotByRow;

		[ReadOnly]
		public NativeArray<int>.ReadOnly Team0Starts;

		[ReadOnly]
		public NativeArray<int>.ReadOnly Team1Starts;

		[ReadOnly]
		public NativeArray<int>.ReadOnly TeamRows;

		public float2 GridOrigin;

		public int2 GridSize;

		public float GridCellWidth;

		[ReadOnly]
		public NativeArray<SquadInput>.ReadOnly SquadInputs;

		[ReadOnly]
		public NativeArray<UnitStats>.ReadOnly StatsByKind;

		[ReadOnly]
		public NativeArray<long>.ReadOnly NextSearchTickBySlot;

		[WriteOnly]
		public NativeArray<long> NextSearchTickByRow;

		[WriteOnly]
		public NativeArray<bool> HasTarget;

		[WriteOnly]
		public NativeArray<float2> MovementTargets;

		[WriteOnly]
		public NativeArray<PrepareMetrics> Metrics;

		public long Tick;

		public void Execute(int row)
		{
			UnitSpatialGridView team0Grid = new UnitSpatialGridView(Positions, Team0Starts, TeamRows, GridOrigin, GridSize, GridCellWidth);
			UnitSpatialGridView team1Grid = new UnitSpatialGridView(Positions, Team1Starts, TeamRows, GridOrigin, GridSize, GridCellWidth);
			PrepareMetrics metrics = default(PrepareMetrics);
			MarkManagedFallback(ref metrics);
			PrepareRow(row, Positions, Formations, Kinds, CombatStates, Slots, SlotByRow, team0Grid, team1Grid, SquadInputs, StatsByKind, NextSearchTickBySlot, NextSearchTickByRow, HasTarget, MovementTargets, Tick, ref metrics);
			Metrics[row] = metrics;
		}
	}

	private readonly struct SquadInput
	{
		public readonly int Team;

		public readonly byte Ready;

		public bool Eligible => Ready != 0;

		public SquadInput(int team, bool eligible)
		{
			Team = team;
			Ready = (eligible ? ((byte)1) : ((byte)0));
		}
	}

	private struct PrepareMetrics
	{
		public long CandidatesExamined;

		public int ManagedFallback;

		public int TargetSearches;
	}

	private const int MissedTargetRetryTicks = 3;

	private const float InitialTargetSearchRadius = 8f;

	private NativeArray<bool> hasTarget;

	private NativeArray<long> nextTargetSearchTick;

	private readonly bool[] engagedSquads;

	private NativeArray<float2> movementTargets;

	private readonly float[] damage;

	private readonly EntityId[] deaths;

	private readonly AttackEvent[] attacks;

	private readonly KillEvent[] killEvents;

	private readonly long[] killCounts = new long[2];

	private NativeArray<SquadInput> squadInputs;

	private NativeArray<long> nextSearchTickByRow;

	private NativeArray<UnitStats> statsByKind;

	private NativeArray<PrepareMetrics> prepareMetrics;

	private int attackCount;

	private int killEventCount;

	private bool disposed;

	internal static bool UseParallelPrepare { get; set; } = true;

	public BattleOutcome Outcome { get; private set; }

	public ReadOnlySpan<AttackEvent> Attacks => attacks.AsSpan(0, attackCount);

	public AttackEvent[] AttackBuffer => attacks;

	public int AttackCount => attackCount;

	public KillEvent[] KillEventBuffer => killEvents;

	public int KillEventCount => killEventCount;

	public long[] KillCounts => killCounts;

	public long CandidatesExamined { get; private set; }

	internal int TargetSearchesThisTick { get; private set; }

	internal bool LastPrepareUsedBurst { get; private set; }

	internal bool LastPrepareHadManagedFallback { get; private set; }

	public CombatSystem(int capacity, int squadCount)
	{
		engagedSquads = new bool[squadCount];
		try
		{
			hasTarget = new NativeArray<bool>(capacity, Allocator.Persistent);
			nextTargetSearchTick = new NativeArray<long>(capacity, Allocator.Persistent);
			movementTargets = new NativeArray<float2>(capacity, Allocator.Persistent);
			damage = new float[capacity];
			deaths = new EntityId[capacity];
			attacks = new AttackEvent[capacity];
			killEvents = new KillEvent[capacity];
			squadInputs = new NativeArray<SquadInput>(squadCount, Allocator.Persistent);
			nextSearchTickByRow = new NativeArray<long>(capacity, Allocator.Persistent);
			statsByKind = new NativeArray<UnitStats>(3, Allocator.Persistent);
			prepareMetrics = new NativeArray<PrepareMetrics>(capacity, Allocator.Persistent);
			statsByKind[0] = UnitStats.For(UnitKind.Infantry);
			statsByKind[1] = UnitStats.For(UnitKind.Archer);
			statsByKind[2] = UnitStats.For(UnitKind.Guardian);
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	public bool StartBattle()
	{
		if (Outcome != BattleOutcome.NotStarted)
		{
			return false;
		}
		Outcome = BattleOutcome.Ongoing;
		return true;
	}

	public bool IsEngaged(int squad)
	{
		return engagedSquads[squad];
	}

	public bool HasTarget(int row)
	{
		return hasTarget[row];
	}

	public float2 MovementTarget(int row)
	{
		return movementTargets[row];
	}

	public void Prepare(UnitStore units, UnitSpatialGrid grid, SquadFrame[] squads, SquadPassage[] passages, bool[] formationReady, long tick)
	{
		attackCount = 0;
		CandidatesExamined = 0L;
		TargetSearchesThisTick = 0;
		LastPrepareUsedBurst = false;
		LastPrepareHadManagedFallback = false;
		Array.Clear(engagedSquads, 0, engagedSquads.Length);
		if (Outcome != BattleOutcome.Ongoing)
		{
			for (int i = 0; i < units.Count; i++)
			{
				hasTarget[i] = false;
			}
			return;
		}
		for (int j = 0; j < squads.Length; j++)
		{
			SquadFrame squadFrame = squads[j];
			bool eligible = squadFrame.Center.Equals(squadFrame.Destination) && passages[j] == null && formationReady[j];
			squadInputs[j] = new SquadInput(squadFrame.Team, eligible);
		}
		_ = units.Positions;
		NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
		for (int k = 0; k < units.Count; k++)
		{
			int squad = formations[k].Squad;
			if (squadInputs[squad].Eligible)
			{
				engagedSquads[squad] = true;
			}
		}
		if (UseParallelPrepare && BurstCompiler.IsEnabled)
		{
			LastPrepareUsedBurst = true;
			SchedulePrepare(units, grid, tick);
		}
		else
		{
			RunSerialPrepare(units, grid.CreateTeamView(0), grid.CreateTeamView(1), tick);
		}
		NativeArray<int>.ReadOnly slotByRow = units.SlotByRow;
		int targetSearches = 0;
		for (int l = 0; l < units.Count; l++)
		{
			PrepareMetrics prepareMetrics = this.prepareMetrics[l];
			CandidatesExamined += prepareMetrics.CandidatesExamined;
			targetSearches += prepareMetrics.TargetSearches;
			LastPrepareHadManagedFallback |= prepareMetrics.ManagedFallback != 0;
			nextTargetSearchTick[slotByRow[l]] = nextSearchTickByRow[l];
		}
		TargetSearchesThisTick = targetSearches;
	}

	private void SchedulePrepare(UnitStore units, UnitSpatialGrid grid, long tick)
	{
		IJobParallelForExtensions.Schedule(new PrepareTargetsJob
		{
			Positions = units.Positions,
			Formations = units.Formations,
			Kinds = units.Kinds,
			CombatStates = units.Combat,
			Slots = units.Slots,
			SlotByRow = units.SlotByRow,
			Team0Starts = grid.TeamStarts(0),
			Team1Starts = grid.TeamStarts(1),
			TeamRows = grid.TeamRows,
			GridOrigin = grid.Origin,
			GridSize = grid.Size,
			GridCellWidth = grid.CellWidth,
			SquadInputs = squadInputs.AsReadOnly(),
			StatsByKind = statsByKind.AsReadOnly(),
			NextSearchTickBySlot = nextTargetSearchTick.AsReadOnly(),
			NextSearchTickByRow = nextSearchTickByRow,
			HasTarget = hasTarget,
			MovementTargets = movementTargets,
			Metrics = prepareMetrics,
			Tick = tick
		}, units.Count, 32).Complete();
	}

	private void RunSerialPrepare(UnitStore units, UnitSpatialGridView team0Grid, UnitSpatialGridView team1Grid, long tick)
	{
		NativeArray<float2>.ReadOnly positions = units.Positions;
		NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
		NativeArray<UnitKind>.ReadOnly kinds = units.Kinds;
		NativeArray<CombatState> combat = units.Combat;
		NativeArray<UnitStore.Slot>.ReadOnly slots = units.Slots;
		NativeArray<int>.ReadOnly slotByRow = units.SlotByRow;
		for (int i = 0; i < units.Count; i++)
		{
			PrepareMetrics metrics = default(PrepareMetrics);
			PrepareRow(i, positions, formations, kinds, combat, slots, slotByRow, team0Grid, team1Grid, squadInputs.AsReadOnly(), statsByKind.AsReadOnly(), nextTargetSearchTick.AsReadOnly(), nextSearchTickByRow, hasTarget, movementTargets, tick, ref metrics);
			prepareMetrics[i] = metrics;
		}
	}

	private static void PrepareRow(int row, NativeArray<float2>.ReadOnly positions, NativeArray<FormationSlot>.ReadOnly formations, NativeArray<UnitKind>.ReadOnly kinds, NativeArray<CombatState> states, NativeArray<UnitStore.Slot>.ReadOnly slots, NativeArray<int>.ReadOnly slotByRow, UnitSpatialGridView team0Grid, UnitSpatialGridView team1Grid, NativeArray<SquadInput>.ReadOnly squadInputs, NativeArray<UnitStats>.ReadOnly statsByKind, NativeArray<long>.ReadOnly nextSearchTickBySlot, NativeArray<long> nextSearchTickByRow, NativeArray<bool> hasTarget, NativeArray<float2> movementTargets, long tick, ref PrepareMetrics metrics)
	{
		SquadInput squadInput = squadInputs[formations[row].Squad];
		CombatState value = states[row];
		int num = slotByRow[row];
		long num2 = nextSearchTickBySlot[num];
		int targetRow = -1;
		if (squadInput.Eligible && formations[row].Lane == 0)
		{
			value.CooldownTicks = math.max(0, value.CooldownTicks - 1);
			UnitStats unitStats = statsByKind[(int)kinds[row]];
			if (!TryKeepTarget(positions, formations, slots, squadInputs, row, value.Target, unitStats.SightRange, out targetRow))
			{
				bool num3 = value.Target.Generation != 0 || tick >= num2;
				UnitSpatialGridView enemyGrid = ((squadInput.Team == 0) ? team1Grid : team0Grid);
				if (num3)
				{
					metrics.TargetSearches++;
				}
				targetRow = (num3 ? FindTarget(positions, slotByRow, enemyGrid, row, unitStats.SightRange, ref metrics) : (-1));
				value.Target = ((targetRow < 0) ? default(EntityId) : CreateEntityId(targetRow, slots, slotByRow));
				if (num3 && targetRow < 0)
				{
					num2 = tick + 3 + num % 3;
				}
			}
			if (targetRow >= 0)
			{
				hasTarget[row] = true;
				float2 @float = positions[targetRow];
				float2 x = @float - positions[row];
				float num4 = math.length(x);
				movementTargets[row] = ((num4 > unitStats.Range) ? (@float - math.normalizesafe(x) * unitStats.Range) : positions[row]);
			}
			else
			{
				hasTarget[row] = false;
				movementTargets[row] = default(float2);
			}
		}
		else
		{
			value.Target = default(EntityId);
			hasTarget[row] = false;
			movementTargets[row] = default(float2);
		}
		states[row] = value;
		nextSearchTickByRow[row] = num2;
	}

	private static bool TryKeepTarget(NativeArray<float2>.ReadOnly positions, NativeArray<FormationSlot>.ReadOnly formations, NativeArray<UnitStore.Slot>.ReadOnly slots, NativeArray<SquadInput>.ReadOnly squadInputs, int row, EntityId target, float sightRange, out int targetRow)
	{
		if (TryGetRow(target, slots, positions.Length, out targetRow) && squadInputs[formations[row].Squad].Team != squadInputs[formations[targetRow].Squad].Team && math.distancesq(positions[row], positions[targetRow]) <= sightRange * sightRange)
		{
			return true;
		}
		targetRow = -1;
		return false;
	}

	private static bool TryGetRow(EntityId entity, NativeArray<UnitStore.Slot>.ReadOnly slots, int count, out int row)
	{
		if ((uint)entity.Slot < (uint)slots.Length)
		{
			UnitStore.Slot slot = slots[entity.Slot];
			if (slot.Row < count && slot.Generation == entity.Generation)
			{
				row = slot.Row;
				return true;
			}
		}
		row = -1;
		return false;
	}

	private static EntityId CreateEntityId(int row, NativeArray<UnitStore.Slot>.ReadOnly slots, NativeArray<int>.ReadOnly slotByRow)
	{
		int num = slotByRow[row];
		return new EntityId(num, slots[num].Generation);
	}

	private static int FindTarget(NativeArray<float2>.ReadOnly positions, NativeArray<int>.ReadOnly slotByRow, UnitSpatialGridView enemyGrid, int row, float sightRange, ref PrepareMetrics metrics)
	{
		float num = math.min(8f, sightRange);
		int num2;
		while (true)
		{
			num2 = -1;
			int num3 = int.MaxValue;
			float num4 = num * num;
			RadiusQuery radiusQuery = enemyGrid.QueryRadius(positions[row], num);
			while (radiusQuery.MoveNext())
			{
				int current = radiusQuery.Current;
				if (current != row)
				{
					float num5 = math.distancesq(positions[row], positions[current]);
					int num6 = slotByRow[current];
					if (num5 < num4 || (num5 == num4 && num6 < num3))
					{
						num4 = num5;
						num2 = current;
						num3 = num6;
					}
				}
			}
			metrics.CandidatesExamined += radiusQuery.CandidatesExamined;
			if (num2 >= 0 || num >= sightRange)
			{
				break;
			}
			num = math.min(num * 2f, sightRange);
		}
		return num2;
	}

	public void Resolve(UnitStore units, SquadFrame[] squads, int[] livingUnits, UnitSpatialGrid grid, long tick)
	{
		killEventCount = 0;
		units.Projectiles.ResolveDue(tick, units, grid, damage);
		if (Outcome != BattleOutcome.Ongoing)
		{
			return;
		}
		NativeArray<float2>.ReadOnly positions = units.Positions;
		NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
		NativeArray<UnitKind>.ReadOnly kinds = units.Kinds;
		NativeArray<CombatState> combat = units.Combat;
		var velocities = units.Velocities;
		for (int i = 0; i < units.Count; i++)
		{
			if (!hasTarget[i])
			{
				continue;
			}
			CombatState value = combat[i];
			if (value.CooldownTicks <= 0 && units.TryGetRow(value.Target, out var row))
			{
				int team = squads[formations[i].Squad].Team;
				int team2 = squads[formations[row].Squad].Team;
				UnitStats unitStats = UnitStats.For(kinds[i]);
				if (team != team2 && !(math.distancesq(positions[i], positions[row]) > unitStats.Range * unitStats.Range))
				{
					if (kinds[i] == UnitKind.Archer)
					{
						attacks[attackCount++] = units.Projectiles.Launch(positions[i], positions[row], velocities[row], team, unitStats.Damage, tick);
					}
					else
					{
						var attacker = units.GetEntityAtRow(i);
						long id = ((long)attacker.Generation << 32) | (uint)attacker.Slot;
						attacks[attackCount++] = new AttackEvent(positions[i], positions[row], unitStats.Damage, team, kinds[i], id);
						damage[row] += DamageAfterArmor(unitStats.Damage, UnitStats.For(kinds[row]).Armor);
					}
					value.CooldownTicks = unitStats.CooldownTicks;
					combat[i] = value;
				}
			}
		}
		int num = 0;
		for (int j = 0; j < units.Count; j++)
		{
			if (!(damage[j] <= 0f))
			{
				CombatState value2 = combat[j];
				value2.Health = math.max(0f, value2.Health - damage[j]);
				combat[j] = value2;
				if (value2.Health == 0f)
				{
					deaths[num++] = units.GetEntityAtRow(j);
				}
			}
		}
		for (int k = 0; k < num; k++)
		{
			EntityId entity = deaths[k];
			if (units.TryGetRow(entity, out var row2))
			{
				int team3 = squads[formations[row2].Squad].Team;
				UnitKind victimKind = kinds[row2];
				float2 victimPosition = positions[row2];
				if (units.TryRemove(entity))
				{
					livingUnits[team3]--;
					int killerTeam = 1 - team3;
					killCounts[killerTeam]++;
					long victimId = ((long)entity.Generation << 32) | (uint)entity.Slot;
					killEvents[killEventCount++] = new KillEvent(killerTeam, team3, victimKind, victimPosition, victimId);
				}
			}
		}
		// A final volley can still turn a victory into a draw.
		if (units.Projectiles.Count > 0 && (livingUnits[0] == 0 || livingUnits[1] == 0)) return;
		if (livingUnits[0] == 0 && livingUnits[1] == 0)
		{
			Outcome = BattleOutcome.Draw;
		}
		else if (livingUnits[0] == 0)
		{
			Outcome = BattleOutcome.Team1Wins;
		}
		else if (livingUnits[1] == 0)
		{
			Outcome = BattleOutcome.Team0Wins;
		}
	}

	internal static float DamageAfterArmor(float damage, float armor)
	{
		return math.max(0f, damage - armor);
	}

	public void Dispose()
	{
		if (!disposed)
		{
			disposed = true;
			if (prepareMetrics.IsCreated)
			{
				prepareMetrics.Dispose();
			}
			if (statsByKind.IsCreated)
			{
				statsByKind.Dispose();
			}
			if (nextSearchTickByRow.IsCreated)
			{
				nextSearchTickByRow.Dispose();
			}
			if (squadInputs.IsCreated)
			{
				squadInputs.Dispose();
			}
			if (movementTargets.IsCreated)
			{
				movementTargets.Dispose();
			}
			if (nextTargetSearchTick.IsCreated)
			{
				nextTargetSearchTick.Dispose();
			}
			if (hasTarget.IsCreated)
			{
				hasTarget.Dispose();
			}
		}
	}

	[BurstDiscard]
	private static void MarkManagedFallback(ref PrepareMetrics metrics)
	{
		metrics.ManagedFallback = 1;
	}
}
}
