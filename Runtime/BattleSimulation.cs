using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
public sealed class BattleSimulation : IBattleSimulation, IDisposable
{
	public const float TickSeconds = 0.05f;

	private const float GridCellWidth = 2f;

	private const int ApproachTargetRefreshTicks = 10;

	private const float TravelSpeed = 12f;
	internal const float MaxTravelPerTick = TravelSpeed * TickSeconds;

	private const float MaxTravel = 0.6f;

	private readonly UnitStore units;
	private ReinforcementLane[] lanes = Array.Empty<ReinforcementLane>();
	private readonly NativeArray<float>[] laneCenters = new NativeArray<float>[2];
	private NativeArray<ReinforcementLane> steeringLanes;
	private NativeArray<BattleSteeringJob.SquadInput> steeringSquads;
	private readonly int[] initialStrength = new int[2];
	private const int WaveSize = 25;
	private readonly int[] nextLane = new int[2];
	public int Reinforced { get; private set; }
	public int CrossedGate { get; private set; }
	public int JoinedFront { get; private set; }

	private readonly UnitSpatialGrid grid;

	private readonly SquadFrame[] squads;

	private readonly SquadSpawn[] definitions;

	private readonly SquadPassage[] passages;

	private readonly BattlefieldMap map;

	private readonly SquadPathfinder pathfinder;

	private readonly UnitAvoidance avoidance;

	private readonly float2[] targets;

	private readonly float2[] approachSquadCenters;

	private readonly int[] approachSquadCounts;

	private readonly int[] approachEnemySquads;

	private readonly float2[] approachPositions;

	private readonly int[] livingUnits = new int[2];

	private readonly bool[] formationReady;

	private readonly int[] ticksOutOfFormation;

	private readonly bool[] flexibleTravel;

	private readonly bool[] destinationAssigned;

	private readonly CombatSystem combat;

	private readonly Queue<(int Squad, float2 Destination)> commands = new Queue<(int, float2)>();

	private readonly Queue<(int Squad, SquadPassage Route)> passageQueue = new Queue<(int, SquadPassage)>();

	private int passageOwner = -1;

	private long tick;

	private double stepMilliseconds;

	private BattleStepMetrics stepMetrics;

	private long gridAndRemainingCandidates;

	private bool disposed;

	private EntityId inspectedUnit;

	private int pathSearches;

	private long nextApproachTargetRefreshTick;

	public static bool HotspotMetricsEnabled { get; set; }

	public static bool PhaseMetricsEnabled { get; set; }

	public static bool OrcaSamplingEnabled { get; set; }

	internal bool LastCombatPrepareUsedBurst => combat.LastPrepareUsedBurst;

	internal bool LastCombatPrepareHadManagedFallback => combat.LastPrepareHadManagedFallback;

	internal bool LastAvoidanceChooseUsedBurst => avoidance.LastChooseUsedBurst;

	internal bool LastAvoidanceChooseHadManagedFallback => avoidance.LastChooseHadManagedFallback;

	internal bool LastConflictClosureUsedBurst => avoidance.LastConflictClosureUsedBurst;

	internal bool LastConflictClosureHadManagedFallback => avoidance.LastConflictClosureHadManagedFallback;

	public BattleSimulation(ReadOnlySpan<SquadSpawn> spawns, BattlefieldMap map = null)
		: this(spawns, GetInitialUnitCapacity(spawns), map)
	{
	}

	public BattleSimulation(ReadOnlySpan<SquadSpawn> spawns, int unitCapacity, BattlefieldMap map = null)
	{
		if (spawns.IsEmpty)
		{
			throw new ArgumentException("Supply at least one squad.", "spawns");
		}
		int num = 0;
		ReadOnlySpan<SquadSpawn> readOnlySpan = spawns;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			SquadSpawn squadSpawn = readOnlySpan[i];
			if ((uint)squadSpawn.Team >= 2u || squadSpawn.MemberCount <= 0 || squadSpawn.Columns <= 0 || !math.all(math.isfinite(squadSpawn.Center)) || !math.isfinite(squadSpawn.Spacing) || squadSpawn.Spacing <= 0f)
			{
				throw new ArgumentException("Each squad needs a team and a valid formation.", "spawns");
			}
			UnitStats.For(squadSpawn.Kind);
			checked
			{
				num += squadSpawn.MemberCount;
				livingUnits[squadSpawn.Team] = livingUnits[squadSpawn.Team] + squadSpawn.MemberCount;
			}
		}
		if (unitCapacity < num)
		{
			throw new ArgumentOutOfRangeException(nameof(unitCapacity), "Capacity must fit every initial unit.");
		}
		livingUnits.CopyTo(initialStrength, 0);
		squads = new SquadFrame[spawns.Length];
		definitions = spawns.ToArray();
		passages = new SquadPassage[spawns.Length];
		formationReady = new bool[spawns.Length];
		ticksOutOfFormation = new int[spawns.Length];
		flexibleTravel = new bool[spawns.Length];
		destinationAssigned = new bool[spawns.Length];
		combat = new CombatSystem(unitCapacity, spawns.Length);
		Array.Fill(formationReady, value: true);
		targets = new float2[unitCapacity];
		approachSquadCenters = new float2[spawns.Length];
		approachSquadCounts = new int[spawns.Length];
		approachEnemySquads = new int[spawns.Length];
		Array.Fill(approachEnemySquads, -1);
		approachPositions = new float2[spawns.Length];
		this.map = map;
		if (map != null)
		{
			pathfinder = new SquadPathfinder(map);
		}
		units = new UnitStore(unitCapacity);
		try
		{
			float2 @float = map?.Min ?? new float2(-55f, -38f);
			float2 float2 = map?.Max ?? new float2(55f, 38f);
			grid = new UnitSpatialGrid(@float, (int2)math.ceil((float2 - @float) / 2f), 2f, unitCapacity);
			avoidance = new UnitAvoidance(unitCapacity, MaxTravelPerTick, map);
			steeringSquads = new NativeArray<BattleSteeringJob.SquadInput>(spawns.Length, Allocator.Persistent);
			steeringLanes = new NativeArray<ReinforcementLane>(0, Allocator.Persistent);
			for (int team = 0; team < laneCenters.Length; team++)
				laneCenters[team] = new NativeArray<float>(0, Allocator.Persistent);
			for (int j = 0; j < spawns.Length; j++)
			{
				SquadSpawn squadSpawn2 = spawns[j];
				squads[j] = new SquadFrame(squadSpawn2.Team, squadSpawn2.Center, squadSpawn2.Center);
				for (int k = 0; k < squadSpawn2.MemberCount; k++)
				{
					float2 float3 = squadSpawn2.OffsetAt(k);
					float2 float4 = squadSpawn2.Center + float3;
					if (map != null && !map.CanTraverse(float4, float4))
					{
						throw new ArgumentException("A squad spawns outside the battlefield or in a wall.", "spawns");
					}
					units.TryCreate(float4, default(float2), out var _, new FormationSlot(j, float3, k), squadSpawn2.Kind);
				}
			}
			grid.Rebuild(units.Positions, units.Formations, squads, useBurst: true);
			avoidance.ValidateSpawn(units.Positions, grid);
		}
		catch
		{
			DisposeSteering();
			combat.Dispose();
			avoidance?.Dispose();
			grid?.Dispose();
			units.Dispose();
			throw;
		}
	}

	private static int GetInitialUnitCapacity(ReadOnlySpan<SquadSpawn> spawns)
	{
		int capacity = 0;
		checked
		{
			for (int i = 0; i < spawns.Length; i++)
			{
				capacity += spawns[i].MemberCount;
			}
		}
		return capacity;
	}

	public bool TryQueueMove(int squad, float2 destination)
	{
		ThrowIfDisposed();
		BattleOutcome outcome = combat.Outcome;
		bool flag = (uint)(outcome - 2) <= 2u;
		if (flag || (uint)squad >= (uint)squads.Length || !math.all(math.isfinite(destination)))
		{
			return false;
		}
		commands.Enqueue((squad, destination));
		return true;
	}

	public bool TryRecruit(int squad, int memberCount)
	{
		ThrowIfDisposed();
		if ((uint)squad >= (uint)squads.Length || memberCount <= 0 ||
			(combat.Outcome != BattleOutcome.NotStarted && combat.Outcome != BattleOutcome.Ongoing) ||
			passages[squad] != null || memberCount > units.Capacity - units.Count)
		{
			return false;
		}

		SquadSpawn current = definitions[squad];
		int expandedCount;
		try
		{
			expandedCount = checked(current.MemberCount + memberCount);
		}
		catch (OverflowException)
		{
			return false;
		}
		SquadSpawn expanded = new SquadSpawn(current.Team, current.Center, expandedCount, current.Columns, current.Spacing, current.Kind);
		float2 center = squads[squad].Center;
		for (int i = current.MemberCount; i < expandedCount; i++)
		{
			float2 position = center + expanded.OffsetAt(i);
			if (map != null && !map.CanTraverse(center, position))
			{
				return false;
			}
		}

		definitions[squad] = expanded;
		NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
		for (int row = 0; row < formations.Length; row++)
		{
			FormationSlot slot = formations[row];
			if (slot.Squad == squad && slot.Lane == 0 && (uint)slot.Member < (uint)current.MemberCount)
			{
				units.SetFormationSlot(row, new FormationSlot(squad, expanded.OffsetAt(slot.Member), slot.Member));
			}
		}
		for (int i = current.MemberCount; i < expandedCount; i++)
		{
			float2 offset = expanded.OffsetAt(i);
			if (!units.TryCreate(center + offset, default, out _, new FormationSlot(squad, offset, i), current.Kind))
			{
				throw new InvalidOperationException("Recruitment capacity changed during unit creation.");
			}
		}
		livingUnits[current.Team] += memberCount;
		formationReady[squad] = false;
		ticksOutOfFormation[squad] = 0;
		grid.Rebuild(units.Positions, units.Formations, squads, useBurst: true);
		return true;
	}

	public void ConfigureReinforcements(params ReinforcementLane[] routes)
	{
		ThrowIfDisposed();
		if (combat.Outcome != BattleOutcome.NotStarted || map == null)
			throw new InvalidOperationException("Configure lanes before starting a mapped battle.");
		foreach (var route in routes)
		{
			if ((uint)route.Squad >= (uint)squads.Length || definitions[route.Squad].Kind != UnitKind.Infantry ||
				!math.all(math.isfinite(route.Spawn)) || !math.isfinite(route.EntryX) || !math.isfinite(route.ExitX) || !math.isfinite(route.MergeX) ||
				(route.EntryX - route.ExitX) * (route.ExitX - route.MergeX) <= 0 ||
				(route.Spawn.x - route.EntryX) * (route.EntryX - route.ExitX) <= 0)
				throw new ArgumentException("Invalid infantry reinforcement lane.");
			for (int i = 0; i < WaveSize; i++)
			{
				float2 point = route.Spawn + WaveOffset(i);
				if (!map.CanTraverse(point, point)) throw new ArgumentException("Blocked reinforcement spawn.");
			}
		}
		lanes = (ReinforcementLane[])routes.Clone();
		var newSteeringLanes = new NativeArray<ReinforcementLane>(lanes, Allocator.Persistent);
		steeringLanes.Dispose();
		steeringLanes = newSteeringLanes;
		for (int team = 0; team < laneCenters.Length; team++)
		{
			var centers = new List<float>();
			foreach (var route in lanes)
				if (squads[route.Squad].Team == team) centers.Add(route.Spawn.y);
			centers.Sort();
			var nextCenters = new NativeArray<float>(centers.ToArray(), Allocator.Persistent);
			laneCenters[team].Dispose();
			laneCenters[team] = nextCenters;
		}
	}

	private void DisposeSteering()
	{
		if (steeringSquads.IsCreated) steeringSquads.Dispose();
		if (steeringLanes.IsCreated) steeringLanes.Dispose();
		for (int team = 0; team < laneCenters.Length; team++)
			if (laneCenters[team].IsCreated) laneCenters[team].Dispose();
	}

	private static float2 WaveOffset(int i) => new float2(i % 5 - 2, i / 5 - 2) * 1.1f;

	private void Reinforce()
	{
		if (combat.Outcome != BattleOutcome.Ongoing) return;
		for (int team = 0; team < 2; team++)
		{
			if (initialStrength[team] - livingUnits[team] < WaveSize) continue;
			int first = nextLane[team];
			for (int n = 0; n < lanes.Length && initialStrength[team] - livingUnits[team] >= WaveSize; n++)
			{
				int lane = (first + n) % lanes.Length;
				var route = lanes[lane];
				if (squads[route.Squad].Team != team || passages[route.Squad] != null ||
					!squads[route.Squad].Center.Equals(squads[route.Squad].Destination)) continue;
				var positions = units.Positions;
				bool clear = true;
				for (int row = 0; row < positions.Length; row++)
				{
					if (math.cmax(math.abs(positions[row] - route.Spawn)) >= 3.01f) continue;
					clear = false;
					break;
				}
				if (!clear) continue;
				for (int i = 0; i < WaveSize; i++)
				{
					float2 offset = WaveOffset(i);
					if (!units.TryCreate(route.Spawn + offset, default, out _, new FormationSlot(route.Squad, offset, i, lane + 1)))
						throw new InvalidOperationException("Reinforcement capacity exceeded.");
				}
				livingUnits[team] += WaveSize;
				Reinforced += WaveSize;
				nextLane[team] = lane + 1;
			}
		}
	}

	public bool StartBattle()
	{
		ThrowIfDisposed();
		if (livingUnits[0] <= 0 || livingUnits[1] <= 0 || !combat.StartBattle())
		{
			return false;
		}
		RefreshBattleApproachTargets();
		return true;
	}

	private void RefreshBattleApproachTargets()
	{
		Array.Clear(approachSquadCenters, 0, approachSquadCenters.Length);
		Array.Clear(approachSquadCounts, 0, approachSquadCounts.Length);
		NativeArray<float2>.ReadOnly positions = units.Positions;
		NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
		for (int i = 0; i < units.Count; i++)
		{
			int squad = formations[i].Squad;
			approachSquadCenters[squad] += positions[i];
			approachSquadCounts[squad]++;
		}
		for (int j = 0; j < squads.Length; j++)
		{
			if (approachSquadCounts[j] > 0)
			{
				approachSquadCenters[j] /= (float)approachSquadCounts[j];
			}
		}
		for (int k = 0; k < squads.Length; k++)
		{
			int num = -1;
			float num2 = float.PositiveInfinity;
			if (approachSquadCounts[k] == 0)
			{
				approachEnemySquads[k] = num;
				continue;
			}
			for (int l = 0; l < squads.Length; l++)
			{
				if (approachSquadCounts[l] != 0 && squads[l].Team != squads[k].Team)
				{
					float num3 = math.distancesq(approachSquadCenters[k], approachSquadCenters[l]);
					if (num3 < num2 || (num3 == num2 && (num < 0 || l < num)))
					{
						num2 = num3;
						num = l;
					}
				}
			}
			approachEnemySquads[k] = num;
			if (num >= 0)
			{
				float2 x = approachSquadCenters[num] - approachSquadCenters[k];
				float2 @float = math.normalizesafe(x);
				float num4 = math.length(x);
				float num5 = math.dot(math.abs(@float), definitions[k].HalfExtents + definitions[num].HalfExtents);
				float num6 = UnitStats.For(definitions[k].Kind).SightRange * 0.75f;
				float num7 = num5 + num6;
				approachPositions[k] = ((num4 <= num7) ? approachSquadCenters[k] : (approachSquadCenters[num] - @float * num7));
			}
		}
		nextApproachTargetRefreshTick = tick + 10;
	}

	public void Step()
	{
		ThrowIfDisposed();
		bool hotspotMetricsEnabled = HotspotMetricsEnabled;
		bool flag = PhaseMetricsEnabled || hotspotMetricsEnabled;
		long timestamp = Stopwatch.GetTimestamp();
		long startTime = (flag ? timestamp : 0);
		gridAndRemainingCandidates = 0L;
		ApplyCommands();
		AdmitPassage();
		AdvanceSquads();
		double num = (flag ? ElapsedMilliseconds(startTime) : 0.0);
		if (combat.Outcome == BattleOutcome.Ongoing && tick >= nextApproachTargetRefreshTick)
		{
			RefreshBattleApproachTargets();
		}
		startTime = (flag ? Stopwatch.GetTimestamp() : 0);
		combat.Prepare(units, grid, squads, passages, formationReady, tick);
		double targetPreparationMilliseconds = (flag ? ElapsedMilliseconds(startTime) : 0.0);
		long targetPreparationCandidates = (flag ? combat.CandidatesExamined : 0);
		double preferredTargetMilliseconds = 0.0;
		double avoidanceSolveMilliseconds = 0.0;
		double positionCommitMilliseconds = 0.0;
		startTime = (flag ? Stopwatch.GetTimestamp() : 0);
		CommitUnitMotion(out preferredTargetMilliseconds, out avoidanceSolveMilliseconds, out positionCommitMilliseconds);
		double unitMotionMilliseconds = (flag ? ElapsedMilliseconds(startTime) : 0.0);
		long unitMotionCandidates = (flag ? avoidance.CandidatesExamined : 0);
		startTime = (flag ? Stopwatch.GetTimestamp() : 0);
		combat.Resolve(units, squads, livingUnits, grid, tick + 1);
		double combatResolveMilliseconds = (flag ? ElapsedMilliseconds(startTime) : 0.0);
		startTime = (flag ? Stopwatch.GetTimestamp() : 0);
		UpdatePassages();
		RestoreStalledFormations();
		if (lanes.Length != 0) Reinforce();
		grid.Rebuild(units.Positions, units.Formations, squads, useBurst: true);
		if (flag)
		{
			num += ElapsedMilliseconds(startTime);
		}
		tick++;
		stepMilliseconds = (double)(Stopwatch.GetTimestamp() - timestamp) * (1000.0 / (double)Stopwatch.Frequency);
		stepMetrics = (flag ? new BattleStepMetrics(targetPreparationMilliseconds, targetPreparationCandidates, unitMotionMilliseconds, unitMotionCandidates, combatResolveMilliseconds, 0L, num, gridAndRemainingCandidates, preferredTargetMilliseconds, avoidanceSolveMilliseconds, positionCommitMilliseconds, avoidance.Diagnostics) : default(BattleStepMetrics));
	}

	private static double ElapsedMilliseconds(long startTime)
	{
		return (double)(Stopwatch.GetTimestamp() - startTime) * (1000.0 / (double)Stopwatch.Frequency);
	}

	public void InspectUnit(float2 point, float radius)
	{
		ThrowIfDisposed();
		RadiusQuery radiusQuery = grid.QueryRadius(point, radius);
		NativeArray<float2>.ReadOnly positions = units.Positions;
		inspectedUnit = default(EntityId);
		double num = double.PositiveInfinity;
		while (radiusQuery.MoveNext())
		{
			int current = radiusQuery.Current;
			double num2 = math.lengthsq((double2)positions[current] - (double2)point);
			EntityId entityAtRow = units.GetEntityAtRow(current);
			if (num2 < num || (num2 == num && entityAtRow.Slot < inspectedUnit.Slot))
			{
				num = num2;
				inspectedUnit = entityAtRow;
			}
		}
	}

	public BattleFrame ReadFrame()
	{
		ThrowIfDisposed();
		units.TryGetRow(inspectedUnit, out var row);
		return new BattleFrame(tick, units, squads, grid, row, passages, pathSearches, passageOwner, combat.Outcome, livingUnits, combat.AttackBuffer, combat.AttackCount, combat.KillEventBuffer, combat.KillEventCount, combat.KillCounts, stepMilliseconds, avoidance.CandidatesExamined + combat.CandidatesExamined, stepMetrics);
	}

	private void ApplyCommands()
	{
		(int, float2) result;
		while (commands.TryDequeue(out result))
		{
			SquadFrame squadFrame = squads[result.Item1];
			MoveOrderStatus moveOrderStatus = PlanMove(result.Item1, result.Item2);
			float2 @float = ((moveOrderStatus == MoveOrderStatus.Accepted) ? result.Item2 : squadFrame.Destination);
			if (!squadFrame.Destination.Equals(@float))
			{
				flexibleTravel[result.Item1] = false;
				destinationAssigned[result.Item1] = false;
				ticksOutOfFormation[result.Item1] = 0;
			}
			squads[result.Item1] = new SquadFrame(squadFrame.Team, squadFrame.Center, @float, moveOrderStatus, squadFrame.FormationMotion);
		}
	}

	private MoveOrderStatus PlanMove(int index, float2 destination)
	{
		SquadFrame squadFrame = squads[index];
		if (map == null)
		{
			return MoveOrderStatus.Accepted;
		}
		SquadSpawn formation = definitions[index];
		bool flag = true;
		for (int i = 0; i < formation.MemberCount; i++)
		{
			float2 @float = formation.OffsetAt(i);
			float2 to = destination + @float;
			if (!map.CanTraverse(destination, to))
			{
				return MoveOrderStatus.DestinationBlocked;
			}
			flag &= map.CanTraverse(squadFrame.Center + @float, to);
		}
		if (DestinationReserved(index, destination))
		{
			return MoveOrderStatus.DestinationOccupied;
		}
		if (passages[index] != null)
		{
			if (squadFrame.Destination.Equals(destination))
			{
				return MoveOrderStatus.Accepted;
			}
			if (passageOwner == index || !passages[index].RequiresPassage)
			{
				return MoveOrderStatus.PassageInProgress;
			}
		}
		if (flag)
		{
			passages[index] = null;
			return MoveOrderStatus.Accepted;
		}
		for (int j = 0; j < formation.MemberCount; j++)
		{
			if (!map.CanTraverse(squadFrame.Center + formation.OffsetAt(j), squadFrame.Center))
			{
				return MoveOrderStatus.NoRoute;
			}
		}
		pathSearches++;
		float2[] array = pathfinder.FindRoute(squadFrame.Center, destination);
		if (array == null)
		{
			return MoveOrderStatus.NoRoute;
		}
		SquadPassage squadPassage = new SquadPassage(array, formation, map);
		passages[index] = squadPassage;
		if (squadPassage.RequiresPassage)
		{
			passageQueue.Enqueue((index, squadPassage));
		}
		return MoveOrderStatus.Accepted;
	}

	private bool DestinationReserved(int index, float2 destination)
	{
		for (int i = 0; i < squads.Length; i++)
		{
			if (i != index)
			{
				float2 @float = definitions[index].HalfExtents + definitions[i].HalfExtents + 0.8f;
				if (math.all(math.abs(squads[i].Destination - destination) < @float))
				{
					return true;
				}
			}
		}
		return false;
	}

	private void AdmitPassage()
	{
		if (passageOwner >= 0 && passages[passageOwner] != null)
		{
			return;
		}
		passageOwner = -1;
		(int, SquadPassage) result;
		while (passageQueue.TryDequeue(out result))
		{
			if (passages[result.Item1] != result.Item2)
			{
				continue;
			}
			SquadPassage squadPassage = RouteAroundParkedSquads(result.Item1, result.Item2);
			if (squadPassage == null)
			{
				SquadFrame squadFrame = squads[result.Item1];
				squads[result.Item1] = new SquadFrame(squadFrame.Team, squadFrame.Center, squadFrame.Center, MoveOrderStatus.PassageBlocked);
				passages[result.Item1] = null;
				continue;
			}
			passages[result.Item1] = squadPassage;
			if (!squadPassage.RequiresPassage)
			{
				continue;
			}
			(passageOwner, _) = result;
			break;
		}
	}

	private SquadPassage RouteAroundParkedSquads(int moving, SquadPassage route)
	{
		List<BattlefieldWall> list = null;
		List<BattlefieldWall> list2 = null;
		for (int i = 0; i < squads.Length; i++)
		{
			if (i != moving && passages[i] == null && squads[i].Center.Equals(squads[i].Destination))
			{
				if (list == null)
				{
					list = new List<BattlefieldWall>(map.Walls.ToArray());
				}
				if (list2 == null)
				{
					list2 = new List<BattlefieldWall>();
				}
				float2 @float = definitions[i].HalfExtents + 0.4f;
				float2 center = squads[i].Center;
				list.Add(new BattlefieldWall(center - @float, center + @float));
				@float += definitions[moving].HalfExtents;
				list2.Add(new BattlefieldWall(center - @float, center + @float));
			}
		}
		if (list == null)
		{
			return route;
		}
		BattlefieldMap battlefieldMap = new BattlefieldMap(map.Min, map.Max, list2.ToArray());
		ReadOnlySpan<float2> points = route.Points;
		for (int j = 1; j < points.Length; j++)
		{
			if (!battlefieldMap.CanTraverse(points[j - 1], points[j]))
			{
				BattlefieldMap battlefieldMap2 = new BattlefieldMap(map.Min, map.Max, list.ToArray());
				pathSearches++;
				SquadFrame squadFrame = squads[moving];
				float2[] array = new SquadPathfinder(battlefieldMap2).FindRoute(squadFrame.Center, squadFrame.Destination);
				if (array != null)
				{
					return new SquadPassage(array, definitions[moving], battlefieldMap2);
				}
				return null;
			}
		}
		return route;
	}

	private void AdvanceSquads()
	{
		for (int num = 0; num < squads.Length; num++)
		{
			SquadFrame squad = squads[num];
			SquadPassage squadPassage = passages[num];
			int num2;
			if (squadPassage != null && squadPassage.RequiresPassage)
			{
				num2 = ((passageOwner != num) ? 1 : 0);
				if (num2 != 0)
				{
					if (CanApproachPassage(num, squadPassage))
					{
						squadPassage.Advance(0.6f, formationReady[num], flexible: false, canEnter: false);
					}
					goto IL_00ae;
				}
			}
			else
			{
				num2 = 0;
			}
			if (squadPassage == null || squadPassage.IsInFormation)
			{
				if (!flexibleTravel[num])
				{
					flexibleTravel[num] = (squadPassage != null && squadPassage.IsDeparting) || MarchCorridorIsObstructed(num, squad, squadPassage);
				}
				squadPassage?.Advance(0.6f, formationReady[num], flexibleTravel[num]);
			}
			goto IL_00ae;
			IL_00ae:
			float2 center = squadPassage?.Center ?? SquadPassage.MoveTowards(squad.Center, squad.Destination, 0.6f);
			if (center.Equals(squad.Destination) && flexibleTravel[num] && !destinationAssigned[num] && MembersNearDestination(num, squad.Destination))
			{
				FormationRestoration.Assign(units, num, definitions[num], squad.Destination, map);
				destinationAssigned[num] = true;
			}
			FormationMotion formationMotion;
			if (num2 != 0)
			{
				formationMotion = ((!center.Equals(squad.Center) || !formationReady[num]) ? FormationMotion.Marching : FormationMotion.WaitingForPassage);
			}
			else if (squadPassage != null && !squadPassage.IsInFormation)
			{
				formationMotion = FormationMotion.SingleFile;
			}
			else if (!center.Equals(squad.Destination) || !squad.Center.Equals(squad.Destination) || !formationReady[num])
			{
				formationMotion = ((!center.Equals(squad.Destination) || (!destinationAssigned[num] && (flexibleTravel[num] || !center.Equals(squad.Center)))) ? ((!flexibleTravel[num]) ? FormationMotion.Marching : FormationMotion.Weaving) : FormationMotion.Reforming);
			}
			else
			{
				flexibleTravel[num] = false;
				formationMotion = FormationMotion.Holding;
			}
			squads[num] = new SquadFrame(squad.Team, center, squad.Destination, squad.MoveOrder, formationMotion);
		}
	}

	private bool CanApproachPassage(int index, SquadPassage route)
	{
		if (passageOwner < 0 || route.IsAtMarchLimit)
		{
			return false;
		}
		SquadPassage obj = passages[passageOwner];
		float2 center = route.Center;
		float2 y = route.LookAhead(0.6f);
		float2 @float = definitions[index].HalfExtents + 1.05f;
		float2 float2 = math.min(center, y) - @float;
		float2 float3 = math.max(center, y) + @float;
		float2 halfExtents = definitions[passageOwner].HalfExtents;
		if (obj.IntersectsRemainingCorridor(float2 - halfExtents, float3 + halfExtents))
		{
			return false;
		}
		for (int i = 0; i < squads.Length; i++)
		{
			if (i != index && i != passageOwner)
			{
				float2 center2 = squads[i].Center;
				float2 halfExtents2 = definitions[i].HalfExtents;
				if (math.all((center2 >= float2 - halfExtents2) & (center2 <= float3 + halfExtents2)))
				{
					return false;
				}
			}
		}
		return true;
	}

	private bool MarchCorridorIsObstructed(int index, SquadFrame squad, SquadPassage passage)
	{
		float2 @float = passage?.LookAhead(3.6000001f) ?? SquadPassage.MoveTowards(squad.Center, squad.Destination, 3.6000001f);
		float2 float2 = @float - squad.Center;
		if (math.lengthsq(float2) < 1E-06f)
		{
			return false;
		}
		SquadSpawn squadSpawn = definitions[index];
		if (map != null)
		{
			for (int i = 0; i < squadSpawn.MemberCount; i++)
			{
				float2 float3 = squadSpawn.OffsetAt(i);
				if (!map.CanTraverse(squad.Center + float3, @float + float3))
				{
					return true;
				}
			}
		}
		float2 float4 = squadSpawn.HalfExtents + 0.8f;
		float radius = math.length(float4) + math.length(float2) + 3.6000001f;
		RadiusQuery radiusQuery = grid.QueryRadius(squad.Center, radius);
		NativeArray<float2>.ReadOnly positions = units.Positions;
		NativeArray<float2>.ReadOnly velocities = units.Velocities;
		NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
		while (radiusQuery.MoveNext())
		{
			int current = radiusQuery.Current;
			if (formations[current].Squad == index)
			{
				continue;
			}
			float2 start = positions[current] - squad.Center;
			float2 displacement = velocities[current] * 0.3f - float2;
			if (BattlefieldMap.IntersectsBox(start, displacement, -float4, float4))
			{
				if (HotspotMetricsEnabled)
				{
					gridAndRemainingCandidates += radiusQuery.CandidatesExamined;
				}
				return true;
			}
		}
		if (HotspotMetricsEnabled)
		{
			gridAndRemainingCandidates += radiusQuery.CandidatesExamined;
		}
		return false;
	}

	private bool MembersNearDestination(int index, float2 destination)
	{
		NativeArray<float2>.ReadOnly positions = units.Positions;
		NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
		float2 @float = definitions[index].HalfExtents + 1.5f;
		for (int i = 0; i < formations.Length; i++)
		{
			if (formations[i].Squad == index && math.any(math.abs(positions[i] - destination) > @float))
			{
				return false;
			}
		}
		return true;
	}

	private bool TryPrepareBattleSteering(NativeArray<float2>.ReadOnly positions, NativeArray<FormationSlot>.ReadOnly formations)
	{
		if (positions.Length < 1024 || combat.Outcome != BattleOutcome.Ongoing || !BurstCompiler.IsEnabled) return false;
		for (int i = 0; i < squads.Length; i++)
		{
			// Empty squads can ignore this fast-path decision. Explicit orders and active passages use the original path.
			if (!combat.IsEngaged(i) && (approachSquadCounts[i] != 0 || !formationReady[i] ||
				passages[i] != null || !squads[i].Center.Equals(squads[i].Destination))) return false;
			int enemy = approachEnemySquads[i];
			steeringSquads[i] = new BattleSteeringJob.SquadInput
			{
				Approach = approachPositions[i],
				Forward = enemy < 0 ? default : math.normalizesafe(approachSquadCenters[enemy] - approachSquadCenters[i]),
				HasEnemy = enemy >= 0,
				YieldToReinforcements = Reinforced > 0 && definitions[i].Kind == UnitKind.Archer,
				Team = squads[i].Team
			};
		}

		avoidance.ScheduleBattleSteering(new BattleSteeringJob
		{
			Squads = steeringSquads.AsReadOnly(),
			Positions = positions,
			Slots = formations,
			HasTarget = combat.TargetFlags,
			CombatTargets = combat.MovementTargets,
			Lanes = steeringLanes.AsReadOnly(),
			Team0Centers = laneCenters[0].AsReadOnly(),
			Team1Centers = laneCenters[1].AsReadOnly()
		}, positions.Length);
		return true;
	}

	private void CommitUnitMotion(out double preferredTargetMilliseconds, out double avoidanceSolveMilliseconds, out double positionCommitMilliseconds)
	{
		NativeArray<float2>.ReadOnly positions = units.Positions;
		NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
		bool flag = PhaseMetricsEnabled || HotspotMetricsEnabled;
		long startTime = (flag ? Stopwatch.GetTimestamp() : 0);
		if (!TryPrepareBattleSteering(positions, formations))
		{
			for (int i = 0; i < units.Count; i++)
			{
				FormationSlot slot = formations[i];
				SquadFrame squad = squads[slot.Squad];
				SquadPassage squadPassage = passages[slot.Squad];
				float2 @float = positions[i];
				bool flag2 = combat.IsEngaged(slot.Squad);
				if (slot.Lane != 0)
				{
					targets[i] = lanes[math.abs(slot.Lane) - 1].Target(@float, slot.Offset);
				}
				else if (flag2 && combat.HasTarget(i))
				{
					targets[i] = combat.MovementTarget(i);
				}
				else if (flag2)
				{
					int num = approachEnemySquads[slot.Squad];
					float2 float2 = approachPositions[slot.Squad] + slot.Offset;
					if (num < 0)
					{
						targets[i] = @float;
					}
					else if (math.distancesq(float2, @float) <= 0.36f)
					{
						float2 float3 = math.normalizesafe(approachSquadCenters[num] - approachSquadCenters[slot.Squad]);
						targets[i] = @float + float3;
					}
					else
					{
						targets[i] = float2;
					}
				}
				else if (squad.FormationMotion == FormationMotion.Weaving)
				{
					targets[i] = WeavingTarget(@float, slot, squad, squadPassage);
				}
				else
				{
					targets[i] = squadPassage?.Target(slot.Member, slot.Offset, 0.6f) ?? (squad.Center + slot.Offset);
				}
				if (Reinforced > 0 && flag2 && definitions[slot.Squad].Kind == UnitKind.Archer &&
					math.abs(@float.x) > 22f && math.abs(@float.x) < 70f)
					targets[i] = BattleSteeringJob.KeepArcherOutOfLane(laneCenters[squad.Team].AsReadOnly(), @float, targets[i]);
				float2 target = SquadPassage.MoveTowards(@float, targets[i], 0.6f);
				avoidance.SetPreferred(i, @float, target, flag2 ? FormationMotion.Weaving : squad.FormationMotion, map);
			}
		}
		preferredTargetMilliseconds = (flag ? ElapsedMilliseconds(startTime) : 0.0);
		startTime = (flag ? Stopwatch.GetTimestamp() : 0);
		avoidance.Solve(positions, units.Velocities, formations, grid, map);
		avoidanceSolveMilliseconds = (flag ? ElapsedMilliseconds(startTime) : 0.0);
		startTime = (flag ? Stopwatch.GetTimestamp() : 0);
		Array.Fill(formationReady, value: true);
		for (int j = 0; j < units.Count; j++)
		{
			FormationSlot formationSlot = formations[j];
			float2 displacement = avoidance.GetDisplacement(j);
			float2 float4 = positions[j] + displacement;
			units.CommitMotion(j, float4, displacement / 0.05f);
			if (formationSlot.Lane != 0)
			{
				var lane = lanes[math.abs(formationSlot.Lane) - 1];
				float sign = math.sign(lane.Spawn.x - lane.ExitX);
				if ((lane.MergeX - float4.x) * sign >= 0)
				{
					units.SetFormationSlot(j, new FormationSlot(formationSlot.Squad, formationSlot.Offset, formationSlot.Member));
					JoinedFront++;
				}
				else if (formationSlot.Lane > 0 && (lane.ExitX - float4.x) * sign >= 0)
				{
					units.SetFormationSlot(j, new FormationSlot(formationSlot.Squad,
						formationSlot.Offset, formationSlot.Member, -formationSlot.Lane));
					CrossedGate++;
				}
				continue;
			}
			passages[formationSlot.Squad]?.CommitMember(formationSlot.Member, float4, targets[j]);
			SquadPassage obj = passages[formationSlot.Squad];
			float2 y = ((obj != null && !obj.IsInFormation) ? targets[j] : (squads[formationSlot.Squad].Center + formationSlot.Offset));
			if (!combat.IsEngaged(formationSlot.Squad))
			{
				formationReady[formationSlot.Squad] &= math.distancesq(float4, y) <= 1E-08f;
			}
		}
		for (int k = 0; k < squads.Length; k++)
		{
			if (combat.IsEngaged(k))
			{
				SquadFrame squadFrame = squads[k];
				squads[k] = new SquadFrame(squadFrame.Team, squadFrame.Center, squadFrame.Destination, squadFrame.MoveOrder, FormationMotion.Engaged);
			}
		}
		positionCommitMilliseconds = (flag ? ElapsedMilliseconds(startTime) : 0.0);
	}

	private float2 WeavingTarget(float2 position, FormationSlot slot, SquadFrame squad, SquadPassage passage)
	{
		if (passage == null)
		{
			return DetourAroundParkedSquads(slot.Squad, position, squad.Destination + slot.Offset);
		}
		float2 @float = passage.LookAhead(2.4f);
		if (passage.IsAtMarchLimit || @float.Equals(squad.Destination))
		{
			return @float + slot.Offset;
		}
		float2 float2 = math.normalizesafe(@float - squad.Center);
		float2 float3 = new float2(0f - float2.y, float2.x);
		float num = math.dot(math.abs(float3), definitions[slot.Squad].HalfExtents);
		float num2 = math.clamp(math.dot(position - squad.Center, float3), 0f - num, num);
		float2 float4 = @float + float3 * num2;
		if (!map.CanTraverse(position, float4))
		{
			return @float;
		}
		return float4;
	}

	private float2 DetourAroundParkedSquads(int squad, float2 start, float2 goal)
	{
		for (int i = 0; i < squads.Length; i++)
		{
			if (i != squad && squads[i].FormationMotion == FormationMotion.Holding && !(definitions[i].Spacing >= 1.6f))
			{
				float2 center = squads[i].Center;
				float2 @float = definitions[i].HalfExtents + 0.8f;
				float2 float2 = center - @float;
				float2 float3 = center + @float;
				if (BattlefieldMap.IntersectsBox(start, goal - start, float2, float3) && math.any((start < float2) | (start > float3)))
				{
					goal = DetourAroundBox(start, goal, float2, float3);
				}
			}
		}
		return goal;
	}

	private float2 DetourAroundBox(float2 start, float2 goal, float2 min, float2 max)
	{
		float2 @float = min - 0.15f;
		float2 float2 = max + 0.15f;
		Span<float2> span = stackalloc float2[4]
		{
			@float,
			new float2(@float.x, float2.y),
			float2,
			new float2(float2.x, @float.y)
		};
		float num = float.PositiveInfinity;
		float2 result = goal;
		for (int i = 0; i < span.Length; i++)
		{
			float2 float3 = span[i];
			if (math.distancesq(start, float3) < 0.01f || !ClearOfBox(start, float3, min, max))
			{
				continue;
			}
			for (int j = 0; j < span.Length; j++)
			{
				float2 float4 = span[j];
				if (ClearOfBox(float3, float4, min, max) && ClearOfBox(float4, goal, min, max))
				{
					float num2 = math.distance(start, float3) + math.distance(float3, float4) + math.distance(float4, goal);
					if (num2 < num)
					{
						num = num2;
						result = float3;
					}
				}
			}
		}
		return result;
	}

	private bool ClearOfBox(float2 start, float2 goal, float2 min, float2 max)
	{
		if (!BattlefieldMap.IntersectsBox(start, goal - start, min, max))
		{
			if (map != null)
			{
				return map.CanTraverse(start, goal);
			}
			return true;
		}
		return false;
	}

	private void UpdatePassages()
	{
		for (int i = 0; i < passages.Length; i++)
		{
			SquadPassage squadPassage = passages[i];
			if (squadPassage == null)
			{
				continue;
			}
			if (squadPassage.FinishTick())
			{
				NativeArray<FormationSlot>.ReadOnly formations = units.Formations;
				for (int j = 0; j < units.Count; j++)
				{
					FormationSlot slot = formations[j];
					if (slot.Squad == i)
					{
						units.SetFormationSlot(j, squadPassage.ReformedSlot(slot));
					}
				}
			}
			if (squadPassage.IsComplete)
			{
				passages[i] = null;
				if (passageOwner == i)
				{
					passageOwner = -1;
				}
			}
		}
	}

	private void RestoreStalledFormations()
	{
		for (int i = 0; i < squads.Length; i++)
		{
			SquadPassage squadPassage = passages[i];
			SquadFrame squadFrame = squads[i];
			bool flag = ((squadPassage == null) ? squadFrame.Center.Equals(squadFrame.Destination) : (squadPassage.IsInFormation && squadPassage.IsAtMarchLimit));
			if (formationReady[i] || !flag)
			{
				ticksOutOfFormation[i] = 0;
			}
			else if (++ticksOutOfFormation[i] == 40)
			{
				FormationRestoration.Assign(units, i, definitions[i], squadPassage?.Center ?? squadFrame.Center, map);
				ticksOutOfFormation[i] = 0;
			}
		}
	}

	private void ThrowIfDisposed()
	{
		if (disposed)
		{
			throw new ObjectDisposedException("BattleSimulation");
		}
	}

	public void Dispose()
	{
		if (!disposed)
		{
			disposed = true;
			commands.Clear();
			passageQueue.Clear();
			DisposeSteering();
			combat.Dispose();
			avoidance.Dispose();
			grid.Dispose();
			units.Dispose();
		}
	}
}
}
