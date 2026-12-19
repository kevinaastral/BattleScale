using System;
using System.Diagnostics;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling.LowLevel.Unsafe;

namespace BattleScale.Simulation
{
internal sealed class UnitAvoidance : IDisposable
{
	private struct ChooseMetrics
	{
		public long CandidatesExamined;

		public long NeighborCandidates;

		public double ChooseMilliseconds;

		public double NeighborSearchMilliseconds;

		public double OrcaSolveMilliseconds;

		public OrcaVelocity.SolveMetrics OrcaMetrics;

		public int ManagedFallback;
		public long NeighborTicks, ConstraintTicks, SolveTicks;
		public int Samples;
	}

	private struct ChooseParallelDiagnosticJob : IJobParallelFor
	{
		[ReadOnly]
		public NativeArray<float2>.ReadOnly Positions;

		[ReadOnly]
		public NativeArray<float2>.ReadOnly Velocities;

		[ReadOnly]
		public NativeArray<FormationSlot>.ReadOnly Formations;

		[ReadOnly]
		public NativeArray<float2>.ReadOnly Preferred;

		[ReadOnly]
		public NativeArray<bool>.ReadOnly Marching;

		[ReadOnly]
		public NativeArray<bool>.ReadOnly Holding;

		[WriteOnly]
		public NativeArray<float2> Chosen;

		[WriteOnly]
		public NativeArray<ChooseMetrics> Metrics;

		[ReadOnly]
		public NativeArray<float2>.ReadOnly GridPositions;

		[ReadOnly]
		public NativeArray<int>.ReadOnly GridStarts;

		[ReadOnly]
		public NativeArray<int>.ReadOnly GridRows;

		[ReadOnly]
		public NativeArray<BattlefieldWall>.ReadOnly Walls;

		public float2 GridOrigin;

		public int2 GridSize;

		public float GridCellWidth;

		public bool HasMap;

		public float2 MapMin;

		public float2 MapMax;
		public float2 ClearColumn;

		public float MaxTravel;

		public bool CollectMetrics;

		public void Execute(int row)
		{
			long startTime = (CollectMetrics ? Stopwatch.GetTimestamp() : 0);
			UnitSpatialGridView grid = new UnitSpatialGridView(GridPositions, GridStarts, GridRows, GridOrigin, GridSize, GridCellWidth);
			BattlefieldMapView map = new BattlefieldMapView(HasMap, MapMin, MapMax, Walls, ClearColumn);
			ChooseMetrics metrics = default(ChooseMetrics);
			Span<(int, float)> nearest = stackalloc(int, float)[16];
			Span<OrcaVelocity.Plane> planes = stackalloc OrcaVelocity.Plane[16 + map.WallCount];
			Chosen[row] = (CollectMetrics ? ChooseCoreDiagnostic(row, Positions, Velocities, Formations, Preferred, Marching, Holding, grid, map, MaxTravel, nearest, planes, ref metrics) : ChooseCore(row, Positions, Velocities, Formations, Preferred, Marching, Holding, grid, map, MaxTravel, nearest, planes, ref metrics));
			if (CollectMetrics)
			{
				metrics.ChooseMilliseconds = ElapsedMilliseconds(startTime);
			}
			Metrics[row] = metrics;
		}
	}

	[BurstCompile(CompileSynchronously = true)]
	private struct ChooseParallelJob : IJobParallelFor
	{
		public int SampleOffset;
		[ReadOnly]
		public NativeArray<float2>.ReadOnly Positions;

		[ReadOnly]
		public NativeArray<float2>.ReadOnly Velocities;

		[ReadOnly]
		public NativeArray<FormationSlot>.ReadOnly Formations;

		[ReadOnly]
		public NativeArray<float2>.ReadOnly Preferred;

		[ReadOnly]
		public NativeArray<bool>.ReadOnly Marching;

		[ReadOnly]
		public NativeArray<bool>.ReadOnly Holding;

		[WriteOnly]
		public NativeArray<float2> Chosen;

		[WriteOnly]
		public NativeArray<ChooseMetrics> Metrics;

		[ReadOnly]
		public NativeArray<float2>.ReadOnly GridPositions;

		[ReadOnly]
		public NativeArray<int>.ReadOnly GridStarts;

		[ReadOnly]
		public NativeArray<int>.ReadOnly GridRows;

		[ReadOnly]
		public NativeArray<BattlefieldWall>.ReadOnly Walls;

		public float2 GridOrigin;

		public int2 GridSize;

		public float GridCellWidth;

		public bool HasMap;

		public float2 MapMin;

		public float2 MapMax;
		public float2 ClearColumn;

		public float MaxTravel;

		public void Execute(int row)
		{
			UnitSpatialGridView grid = new UnitSpatialGridView(GridPositions, GridStarts, GridRows, GridOrigin, GridSize, GridCellWidth);
			BattlefieldMapView map = new BattlefieldMapView(HasMap, MapMin, MapMax, Walls, ClearColumn);
			ChooseMetrics metrics = default(ChooseMetrics);
			MarkManagedFallback(ref metrics);
			Span<(int, float)> nearest = stackalloc(int, float)[16];
			Span<OrcaVelocity.Plane> planes = stackalloc OrcaVelocity.Plane[16 + map.WallCount];
			Chosen[row] = ChooseCore(row, Positions, Velocities, Formations, Preferred, Marching, Holding, grid, map, MaxTravel, nearest, planes, ref metrics, (row & 31) == SampleOffset);
			Metrics[row] = metrics;
		}
	}

	[BurstCompile(CompileSynchronously = true)]
	private struct ConflictScanJob : IJobParallelFor
	{
		[ReadOnly]
		public NativeArray<float2>.ReadOnly Positions;

		[ReadOnly]
		public NativeArray<float2>.ReadOnly Chosen;

		[WriteOnly]
		public NativeArray<byte> ConflictFlags;

		[WriteOnly]
		public NativeArray<byte> ManagedFallback;

		[WriteOnly]
		public NativeArray<int> CandidateCounts;

		[ReadOnly]
		public UnitSpatialGridView Grid;

		public float QueryRadius;

		public void Execute(int row)
		{
			byte fallback = 0;
			MarkConflictManagedFallback(ref fallback);
			ConflictFlags[row] = 0;
			ManagedFallback[row] = fallback;
			CandidateCounts[row] = 0;
			float2 @float = Chosen[row];
			if (math.lengthsq(@float) == 0f)
			{
				return;
			}
			float2 float2 = Positions[row];
			RadiusQuery radiusQuery = Grid.QueryRadius(float2, QueryRadius);
			while (radiusQuery.MoveNext())
			{
				int current = radiusQuery.Current;
				if (current != row)
				{
					double2 @double = (double2)Positions[current] - (double2)float2;
					double2 double2 = (double2)(Positions[current] + Chosen[current]) - (double2)(float2 + @float);
					if (Overlaps(@double, double2 - @double))
					{
						ConflictFlags[row] = 1;
					}
				}
			}
			CandidateCounts[row] = radiusQuery.CandidatesExamined;
		}
	}

	private const float Diameter = 0.8f;

	private const float OrcaDiameter = 0.801f;

	private const float Horizon = 6f;

	internal const int MaxNeighbors = 16;

	private readonly float maxTravel;

	private NativeArray<float2> preferred;

	private NativeArray<float2> chosen;

	private readonly bool[] blocked;

	private readonly int[] conflictQueue;

	private NativeArray<bool> marching;

	private NativeArray<bool> holding;

	private NativeArray<ChooseMetrics> chooseMetrics;

	private NativeArray<byte> conflictFlags;

	private NativeArray<byte> conflictManagedFallback;

	private NativeArray<int> conflictCandidateCounts;

	private NativeArray<BattlefieldWall> jobWalls;
	private readonly float2 clearColumn;

	private NativeArray<int> stalled;
	private NativeArray<int2> recoveryCounts;

	private readonly (int Row, float Distance)[] nearest = new(int, float)[16];

	private readonly OrcaVelocity.Plane[] planes;

	private readonly bool hasMap;

	private readonly float2 mapMin;

	private readonly float2 mapMax;

	private bool disposed;

	private int recoveryStart;

	private bool collectMetrics;

	private bool collectPhaseMetrics;

	private double chooseMilliseconds;

	private double neighborSearchMilliseconds;

	private long neighborCandidates;

	private double orcaSolveMilliseconds;

	private OrcaVelocity.SolveMetrics orcaMetrics;

	private double conflictClosureMilliseconds;

	private double parallelScheduleCompleteMilliseconds;

	private long conflictSweeps;

	private long conflictCandidates;

	private double recoveryMilliseconds;

	private double chooseWallMilliseconds;
	private double constraintSampleMilliseconds;
	private int sampledOrcaRows;
	private int nextSampleOffset;

	private long recoveryAttempts;

	private long recoveryCandidates;

	internal static bool UseParallelChoose { get; set; } = true;

	internal static bool UseParallelConflictClosure { get; set; } = true;

	internal bool LastChooseUsedBurst { get; private set; }

	internal bool LastChooseHadManagedFallback { get; private set; }

	internal bool LastConflictClosureUsedBurst { get; private set; }

	internal bool LastConflictClosureHadManagedFallback { get; private set; }

	public long CandidatesExamined { get; private set; }

	public AvoidanceStepMetrics Diagnostics => new AvoidanceStepMetrics(chooseMilliseconds, neighborSearchMilliseconds, neighborCandidates, orcaSolveMilliseconds, orcaMetrics.DirectSolves, orcaMetrics.Fallbacks, orcaMetrics.TrySolveCalls, conflictClosureMilliseconds, conflictSweeps, conflictCandidates, recoveryMilliseconds, recoveryAttempts, recoveryCandidates, parallelScheduleCompleteMilliseconds, chooseWallMilliseconds, constraintSampleMilliseconds, sampledOrcaRows);

	public UnitAvoidance(int capacity, float maxTravel, BattlefieldMap map)
	{
		this.maxTravel = maxTravel;
		hasMap = map != null;
		mapMin = map?.Min ?? default(float2);
		mapMax = map?.Max ?? default(float2);
		clearColumn = map?.ClearColumn ?? default;
		blocked = new bool[capacity];
		conflictQueue = new int[capacity];
		int num = map?.Walls.Length ?? 0;
		planes = new OrcaVelocity.Plane[16 + num];
		try
		{
			stalled = new NativeArray<int>(capacity, Allocator.Persistent);
			recoveryCounts = new NativeArray<int2>(1, Allocator.Persistent);
			preferred = new NativeArray<float2>(capacity, Allocator.Persistent);
			chosen = new NativeArray<float2>(capacity, Allocator.Persistent);
			marching = new NativeArray<bool>(capacity, Allocator.Persistent);
			holding = new NativeArray<bool>(capacity, Allocator.Persistent);
			chooseMetrics = new NativeArray<ChooseMetrics>(capacity, Allocator.Persistent);
			conflictFlags = new NativeArray<byte>(capacity, Allocator.Persistent);
			conflictManagedFallback = new NativeArray<byte>(capacity, Allocator.Persistent);
			conflictCandidateCounts = new NativeArray<int>(capacity, Allocator.Persistent);
			jobWalls = new NativeArray<BattlefieldWall>(num, Allocator.Persistent);
			if (num > 0)
			{
				for (int i = 0; i < num; i++)
				{
					jobWalls[i] = map.Walls[i];
				}
			}
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	public void Dispose()
	{
		if (!disposed)
		{
			disposed = true;
			if (stalled.IsCreated) stalled.Dispose();
			if (recoveryCounts.IsCreated) recoveryCounts.Dispose();
			if (jobWalls.IsCreated)
			{
				jobWalls.Dispose();
			}
			if (conflictCandidateCounts.IsCreated)
			{
				conflictCandidateCounts.Dispose();
			}
			if (conflictManagedFallback.IsCreated)
			{
				conflictManagedFallback.Dispose();
			}
			if (conflictFlags.IsCreated)
			{
				conflictFlags.Dispose();
			}
			if (chooseMetrics.IsCreated)
			{
				chooseMetrics.Dispose();
			}
			if (holding.IsCreated)
			{
				holding.Dispose();
			}
			if (marching.IsCreated)
			{
				marching.Dispose();
			}
			if (chosen.IsCreated)
			{
				chosen.Dispose();
			}
			if (preferred.IsCreated)
			{
				preferred.Dispose();
			}
		}
	}

	public void ValidateSpawn(NativeArray<float2>.ReadOnly positions, UnitSpatialGrid grid)
	{
		for (int i = 0; i < positions.Length; i++)
		{
			RadiusQuery radiusQuery = grid.QueryRadius(positions[i], 0.8f);
			while (radiusQuery.MoveNext())
			{
				if (radiusQuery.Current > i && Overlaps((double2)positions[radiusQuery.Current] - (double2)positions[i], default(double2)))
				{
					throw new ArgumentException("The starting formations contain overlapping units.");
				}
			}
		}
	}

	internal void ScheduleBattleSteering(BattleSteeringJob job, int count)
	{
		job.Map = new BattlefieldMapView(hasMap, mapMin, mapMax, jobWalls.AsReadOnly(), clearColumn);
		job.Preferred = preferred;
		job.Marching = marching;
		job.Holding = holding;
		job.Schedule(count, 64).Complete();
	}

	public void SetPreferred(int row, float2 position, float2 target, FormationMotion motion, BattlefieldMap map)
	{
		holding[row] = motion switch
		{
			FormationMotion.WaitingForPassage => math.distancesq(position, target) <= 1E-08f, 
			FormationMotion.Holding => true, 
			_ => false, 
		};
		preferred[row] = (holding[row] ? default(float2) : (map?.ConstrainMotion(position, target) ?? (target - position)));
		marching[row] = motion == FormationMotion.Marching;
	}

	public float2 GetDisplacement(int row)
	{
		return chosen[row];
	}

	public void Solve(NativeArray<float2>.ReadOnly positions, NativeArray<float2>.ReadOnly velocities, NativeArray<FormationSlot>.ReadOnly formations, UnitSpatialGrid grid, BattlefieldMap map)
	{
		collectMetrics = BattleSimulation.HotspotMetricsEnabled;
		collectPhaseMetrics = BattleSimulation.PhaseMetricsEnabled || collectMetrics;
		CandidatesExamined = 0L;
		chooseMilliseconds = 0.0;
		chooseWallMilliseconds = 0.0;
		constraintSampleMilliseconds = 0.0;
		sampledOrcaRows = 0;
		neighborSearchMilliseconds = 0.0;
		neighborCandidates = 0L;
		orcaSolveMilliseconds = 0.0;
		orcaMetrics = default(OrcaVelocity.SolveMetrics);
		conflictClosureMilliseconds = 0.0;
		parallelScheduleCompleteMilliseconds = 0.0;
		conflictSweeps = 0L;
		conflictCandidates = 0L;
		recoveryMilliseconds = 0.0;
		recoveryAttempts = 0L;
		recoveryCandidates = 0L;
		long startTime = (collectPhaseMetrics ? Stopwatch.GetTimestamp() : 0);
		if (UseParallelChoose && positions.Length > 1)
		{
			LastChooseUsedBurst = !collectMetrics && BurstCompiler.IsEnabled;
			LastChooseHadManagedFallback = false;
			if (LastChooseUsedBurst)
			{
				ChooseBurstParallel(positions, velocities, formations, grid);
			}
			else
			{
				ChooseParallel(positions, velocities, formations, grid, collectMetrics);
			}
		}
		else
		{
			LastChooseUsedBurst = false;
			LastChooseHadManagedFallback = false;
			for (int i = 0; i < positions.Length; i++)
			{
				long startTime2 = (collectMetrics ? Stopwatch.GetTimestamp() : 0);
				chosen[i] = Choose(i, positions, velocities, formations, grid);
				if (collectMetrics)
				{
					chooseMilliseconds += ElapsedMilliseconds(startTime2);
				}
			}
		}
		if (collectPhaseMetrics)
		{
			chooseWallMilliseconds = ElapsedMilliseconds(startTime);
		}
		long startTime3 = (collectPhaseMetrics ? Stopwatch.GetTimestamp() : 0);
		CloseConflictingMoves(positions, grid);
		if (collectPhaseMetrics)
		{
			conflictClosureMilliseconds = ElapsedMilliseconds(startTime3);
		}
		long startTime4 = (collectPhaseMetrics ? Stopwatch.GetTimestamp() : 0);
		RecoverStalledMoves(positions, grid);
		if (collectPhaseMetrics)
		{
			recoveryMilliseconds = ElapsedMilliseconds(startTime4);
		}
	}

	private static double ElapsedMilliseconds(long startTime)
	{
		return (double)(Stopwatch.GetTimestamp() - startTime) * (1000.0 / (double)Stopwatch.Frequency);
	}

	private void RecoverStalledMoves(NativeArray<float2>.ReadOnly positions, UnitSpatialGrid grid)
	{
		if (positions.Length == 0) return;
		new RecoveryJob
		{
			Positions = positions, Preferred = preferred.AsReadOnly(), Chosen = chosen,
			Stalled = stalled, Grid = grid.CreateView(), Counts = recoveryCounts,
			Map = new BattlefieldMapView(hasMap, mapMin, mapMax, jobWalls.AsReadOnly(), clearColumn),
			Start = recoveryStart, MaxTravel = maxTravel
		}.Run();
		recoveryStart = (recoveryStart + 1) % positions.Length;
		CandidatesExamined += recoveryCounts[0].y;
		if (collectMetrics)
		{
			recoveryAttempts = recoveryCounts[0].x;
			recoveryCandidates = recoveryCounts[0].y;
		}
	}

	// Sequential by design. Later moves must see the accepted displacements of earlier rows.
	[BurstCompile(CompileSynchronously = true)]
	private struct RecoveryJob : IJob
	{
		private const int StalledThreshold = 8;
		[ReadOnly] public NativeArray<float2>.ReadOnly Positions;
		[ReadOnly] public NativeArray<float2>.ReadOnly Preferred;
		[ReadOnly] public UnitSpatialGridView Grid;
		[ReadOnly] public BattlefieldMapView Map;
		public NativeArray<float2> Chosen;
		public NativeArray<int> Stalled;
		[WriteOnly] public NativeArray<int2> Counts;
		public int Start;
		public float MaxTravel;

		public void Execute()
		{
			int2 counts = default;
			Span<float2> candidates = stackalloc float2[5];
			for (int i = 0; i < Positions.Length; i++)
			{
				int row = (Start + i) % Positions.Length;
				float2 desired = Preferred[row];
				if (math.lengthsq(desired) < 2.5E-05f || math.lengthsq(Chosen[row]) >= 2.5E-05f)
				{
					Stalled[row] = 0;
					continue;
				}
				int stalledTicks = Stalled[row];
				if (stalledTicks > StalledThreshold)
				{
					Stalled[row] = stalledTicks - 1;
					continue;
				}
				if (stalledTicks < StalledThreshold)
				{
					Stalled[row] = ++stalledTicks;
					if (stalledTicks < StalledThreshold) continue;
				}
				float2 forward = math.normalizesafe(desired);
				float2 right = new float2(forward.y, -forward.x);
				float step = math.min(MaxTravel * 0.45f, math.length(desired));
				candidates[0] = forward * step;
				candidates[1] = math.normalizesafe(forward + right) * step;
				candidates[2] = math.normalizesafe(forward - right) * step;
				candidates[3] = right * step;
				candidates[4] = -right * step;
				if (!Recover(row, candidates, ref counts))
					// Local avoidance still runs each Tick. Stagger failed recovery probes.
					Stalled[row] = StalledThreshold + 1 + (row & 3);
			}
			Counts[0] = counts;
		}

		private bool Recover(int row, Span<float2> candidates, ref int2 counts)
		{
			float2 start = Positions[row];
			int possible = 0;
			for (int i = 0; i < candidates.Length; i++)
			{
				counts.x++;
				if (Map.CanTraverse(start, start + candidates[i]))
					possible |= 1 << i;
			}
			if (possible == 0) return false;

			var query = Grid.QueryRadius(start, 0.8f + 1.5f * MaxTravel + 0.0001f);
			while (possible != 0 && query.MoveNext())
			{
				int other = query.Current;
				if (other == row) continue;
				double2 offset = (double2)Positions[other] - (double2)start;
				float2 otherEnd = Positions[other] + Chosen[other];
				for (int remaining = possible; remaining != 0; remaining &= remaining - 1)
				{
					int i = math.tzcnt((uint)remaining);
					double2 finalOffset = (double2)otherEnd - (double2)(start + candidates[i]);
					if (Overlaps(offset, finalOffset - offset)) possible &= ~(1 << i);
				}
			}
			counts.y += query.CandidatesExamined;
			if (possible == 0) return false;
			Chosen[row] = candidates[math.tzcnt((uint)possible)];
			return true;
		}
	}

	private float2 Choose(int row, NativeArray<float2>.ReadOnly positions, NativeArray<float2>.ReadOnly velocities, NativeArray<FormationSlot>.ReadOnly formations, UnitSpatialGrid grid)
	{
		ChooseMetrics metrics = default(ChooseMetrics);
		BattlefieldMapView map = new BattlefieldMapView(hasMap, mapMin, mapMax, jobWalls.AsReadOnly(), clearColumn);
		float2 result = (collectMetrics ? ChooseCoreDiagnostic(row, positions, velocities, formations, preferred.AsReadOnly(), marching.AsReadOnly(), holding.AsReadOnly(), grid.CreateView(), map, maxTravel, nearest.AsSpan(), planes.AsSpan(), ref metrics) : ChooseCore(row, positions, velocities, formations, preferred.AsReadOnly(), marching.AsReadOnly(), holding.AsReadOnly(), grid.CreateView(), map, maxTravel, nearest.AsSpan(), planes.AsSpan(), ref metrics));
		CandidatesExamined += metrics.CandidatesExamined;
		if (collectMetrics)
		{
			neighborCandidates += metrics.NeighborCandidates;
			neighborSearchMilliseconds += metrics.NeighborSearchMilliseconds;
			orcaSolveMilliseconds += metrics.OrcaSolveMilliseconds;
			orcaMetrics.DirectSolves += metrics.OrcaMetrics.DirectSolves;
			orcaMetrics.Fallbacks += metrics.OrcaMetrics.Fallbacks;
			orcaMetrics.TrySolveCalls += metrics.OrcaMetrics.TrySolveCalls;
		}
		return result;
	}

	private void ChooseParallel(NativeArray<float2>.ReadOnly positions, NativeArray<float2>.ReadOnly velocities, NativeArray<FormationSlot>.ReadOnly formations, UnitSpatialGrid grid, bool collectMetrics)
	{
		ChooseParallelDiagnosticJob jobData = new ChooseParallelDiagnosticJob
		{
			Positions = positions,
			Velocities = velocities,
			Formations = formations,
			Preferred = preferred.AsReadOnly(),
			Marching = marching.AsReadOnly(),
			Holding = holding.AsReadOnly(),
			Chosen = chosen,
			Metrics = this.chooseMetrics,
			GridPositions = positions,
			GridStarts = grid.Starts,
			GridRows = grid.Rows,
			GridOrigin = grid.Origin,
			GridSize = grid.Size,
			GridCellWidth = grid.CellWidth,
			HasMap = hasMap,
			MapMin = mapMin,
			MapMax = mapMax,
			ClearColumn = clearColumn,
			Walls = (jobWalls.IsCreated ? jobWalls.AsReadOnly() : default(NativeArray<BattlefieldWall>.ReadOnly)),
			MaxTravel = maxTravel,
			CollectMetrics = collectMetrics
		};
		long startTime = (collectMetrics ? Stopwatch.GetTimestamp() : 0);
		IJobParallelForExtensions.Schedule(jobData, positions.Length, 32).Complete();
		if (collectMetrics)
		{
			parallelScheduleCompleteMilliseconds = ElapsedMilliseconds(startTime);
		}
		for (int i = 0; i < positions.Length; i++)
		{
			ChooseMetrics chooseMetrics = this.chooseMetrics[i];
			CandidatesExamined += chooseMetrics.CandidatesExamined;
			if (collectMetrics)
			{
				chooseMilliseconds += chooseMetrics.ChooseMilliseconds;
				neighborSearchMilliseconds += chooseMetrics.NeighborSearchMilliseconds;
				neighborCandidates += chooseMetrics.NeighborCandidates;
				orcaSolveMilliseconds += chooseMetrics.OrcaSolveMilliseconds;
				orcaMetrics.DirectSolves += chooseMetrics.OrcaMetrics.DirectSolves;
				orcaMetrics.Fallbacks += chooseMetrics.OrcaMetrics.Fallbacks;
				orcaMetrics.TrySolveCalls += chooseMetrics.OrcaMetrics.TrySolveCalls;
			}
		}
	}

	private void ChooseBurstParallel(NativeArray<float2>.ReadOnly positions, NativeArray<float2>.ReadOnly velocities, NativeArray<FormationSlot>.ReadOnly formations, UnitSpatialGrid grid)
	{
		IJobParallelForExtensions.Schedule(new ChooseParallelJob
		{
			SampleOffset = BattleSimulation.OrcaSamplingEnabled ? (nextSampleOffset++ & 31) : -1,
			Positions = positions,
			Velocities = velocities,
			Formations = formations,
			Preferred = preferred.AsReadOnly(),
			Marching = marching.AsReadOnly(),
			Holding = holding.AsReadOnly(),
			Chosen = chosen,
			Metrics = this.chooseMetrics,
			GridPositions = positions,
			GridStarts = grid.Starts,
			GridRows = grid.Rows,
			GridOrigin = grid.Origin,
			GridSize = grid.Size,
			GridCellWidth = grid.CellWidth,
			HasMap = hasMap,
			MapMin = mapMin,
			MapMax = mapMax,
			ClearColumn = clearColumn,
			Walls = (jobWalls.IsCreated ? jobWalls.AsReadOnly() : default(NativeArray<BattlefieldWall>.ReadOnly)),
			MaxTravel = maxTravel
		}, positions.Length, 32).Complete();
		for (int i = 0; i < positions.Length; i++)
		{
			ChooseMetrics chooseMetrics = this.chooseMetrics[i];
			CandidatesExamined += chooseMetrics.CandidatesExamined;
			LastChooseHadManagedFallback |= chooseMetrics.ManagedFallback != 0;
		}
		if (BattleSimulation.OrcaSamplingEnabled)
		{
			var ratio = ProfilerUnsafeUtility.TimestampToNanosecondsConversionRatio;
			double ms = (double)ratio.Numerator / ratio.Denominator * 0.000001;
			int offset = (nextSampleOffset - 1) & 31;
			for (int row = offset; row < positions.Length; row += 32)
			{
				ChooseMetrics m = chooseMetrics[row];
				neighborSearchMilliseconds += m.NeighborTicks * ms;
				constraintSampleMilliseconds += m.ConstraintTicks * ms;
				orcaSolveMilliseconds += m.SolveTicks * ms;
				sampledOrcaRows += m.Samples;
				orcaMetrics.Fallbacks += m.OrcaMetrics.Fallbacks;
			}
		}
	}

	private static float2 ChooseCore(int row, NativeArray<float2>.ReadOnly positions, NativeArray<float2>.ReadOnly velocities, NativeArray<FormationSlot>.ReadOnly formations, NativeArray<float2>.ReadOnly preferred, NativeArray<bool>.ReadOnly marching, NativeArray<bool>.ReadOnly holding, UnitSpatialGridView grid, BattlefieldMapView map, float maxTravel, Span<(int Row, float Distance)> nearest, Span<OrcaVelocity.Plane> planes, ref ChooseMetrics metrics, bool sample = false)
	{
		if (holding[row])
		{
			return default(float2);
		}
		float2 @float = positions[row];
		float2 desired = preferred[row];
		long start = sample ? ProfilerUnsafeUtility.Timestamp : 0;
		int num = PrepareNeighbors(row, @float, grid, maxTravel, nearest, ref metrics);
		long afterNeighbors = sample ? ProfilerUnsafeUtility.Timestamp : 0;
		int num2 = BuildConstraints(row, @float, positions, ref desired, velocities, formations, preferred, marching, holding, map, maxTravel, num, nearest, planes);
		long afterConstraints = sample ? ProfilerUnsafeUtility.Timestamp : 0;
		float2 float2 = sample
			? OrcaVelocity.Solve(planes.Slice(0, num2 + num), desired, maxTravel, num2, ref metrics.OrcaMetrics)
			: OrcaVelocity.Solve(planes.Slice(0, num2 + num), desired, maxTravel, num2);
		if (sample)
		{
			metrics.NeighborTicks = afterNeighbors - start;
			metrics.ConstraintTicks = afterConstraints - afterNeighbors;
			metrics.SolveTicks = ProfilerUnsafeUtility.Timestamp - afterConstraints;
			metrics.Samples = 1;
		}
		if (!map.HasBounds)
		{
			return float2;
		}
		return map.ConstrainMotion(@float, @float + float2);
	}

	private static float2 ChooseCoreDiagnostic(int row, NativeArray<float2>.ReadOnly positions, NativeArray<float2>.ReadOnly velocities, NativeArray<FormationSlot>.ReadOnly formations, NativeArray<float2>.ReadOnly preferred, NativeArray<bool>.ReadOnly marching, NativeArray<bool>.ReadOnly holding, UnitSpatialGridView grid, BattlefieldMapView map, float maxTravel, Span<(int Row, float Distance)> nearest, Span<OrcaVelocity.Plane> planes, ref ChooseMetrics metrics, bool sample = false)
	{
		if (holding[row])
		{
			return default(float2);
		}
		float2 @float = positions[row];
		float2 desired = preferred[row];
		long timestamp = Stopwatch.GetTimestamp();
		int num = PrepareNeighbors(row, @float, grid, maxTravel, nearest, ref metrics);
		metrics.NeighborSearchMilliseconds += ElapsedMilliseconds(timestamp);
		int num2 = BuildConstraints(row, @float, positions, ref desired, velocities, formations, preferred, marching, holding, map, maxTravel, num, nearest, planes);
		long timestamp2 = Stopwatch.GetTimestamp();
		float2 float2 = OrcaVelocity.Solve(planes.Slice(0, num2 + num), desired, maxTravel, num2, ref metrics.OrcaMetrics);
		metrics.OrcaSolveMilliseconds += ElapsedMilliseconds(timestamp2);
		if (!map.HasBounds)
		{
			return float2;
		}
		return map.ConstrainMotion(@float, @float + float2);
	}

	private static int PrepareNeighbors(int row, float2 position, UnitSpatialGridView grid, float maxTravel, Span<(int Row, float Distance)> nearest, ref ChooseMetrics metrics)
	{
		float num = 0.8f + 3f * maxTravel;
		int num2 = FindNearest(row, position, grid, num, nearest, ref metrics);
		if (num2 < 16)
		{
			num2 = FindNearest(row, position, grid, 0.8f + 2f * maxTravel * 6f, nearest, ref metrics, num2, num);
		}
		return num2;
	}

	private static int BuildConstraints(int row, float2 position, NativeArray<float2>.ReadOnly positions, ref float2 desired, NativeArray<float2>.ReadOnly velocities, NativeArray<FormationSlot>.ReadOnly formations, NativeArray<float2>.ReadOnly preferred, NativeArray<bool>.ReadOnly marching, NativeArray<bool>.ReadOnly holding, BattlefieldMapView map, float maxTravel, int count, Span<(int Row, float Distance)> nearest, Span<OrcaVelocity.Plane> planes)
	{
		int num = map.WriteWallConstraints(position, maxTravel, planes);
		bool flag = false;
		float2 @float = velocities[row] * 0.05f;
		for (int num2 = 0; num2 < count; num2++)
		{
			int item = nearest[num2].Row;
			float2 float2 = positions[item] - position;
			bool flag2 = formations[row].Squad == formations[item].Squad;
			int num3;
			float2 float3;
			if (flag2 && marching[row])
			{
				num3 = (marching[item] ? 1 : 0);
				if (num3 != 0)
				{
					float3 = desired;
					goto IL_008e;
				}
			}
			else
			{
				num3 = 0;
			}
			float3 = @float;
			goto IL_008e;
			IL_008e:
			float2 selfVelocity = float3;
			float2 otherVelocity = ((num3 != 0) ? preferred[item] : (velocities[item] * 0.05f));
			if (holding[item])
			{
				otherVelocity = default(float2);
			}
			planes[num + num2] = OrcaVelocity.AgentConstraint(float2, selfVelocity, otherVelocity, 0.801f, 6f, holding[item] ? 1f : 0.5f);
			flag |= (!flag2 || !marching[row] || !marching[item]) && math.dot(desired, preferred[item]) < 0f && math.dot(desired, float2) > 0f && Overlaps(float2, (preferred[item] - desired) * 6f);
		}
		if (flag)
		{
			desired += math.normalizesafe(new float2(desired.y, 0f - desired.x)) * (maxTravel * 0.25f);
		}
		return num;
	}

	private static int FindNearest(int row, float2 position, UnitSpatialGridView grid, float radius, Span<(int Row, float Distance)> nearest, ref ChooseMetrics metrics, int count = 0, float skipThroughRadius = 0f)
	{
		long examined = 0;
		count = grid.FindNearestNeighbors(row, position, radius, skipThroughRadius, nearest, count, ref examined);
		metrics.CandidatesExamined += examined;
		metrics.NeighborCandidates += examined;
		return count;
	}

	internal static bool InsertNearest(Span<(int Row, float Distance)> nearest, ref int count, int row, float distance)
	{
		if (count == 16 && distance >= nearest[15].Distance)
		{
			return false;
		}
		int num = count;
		while (num > 0 && distance < nearest[num - 1].Distance)
		{
			num--;
		}
		if (num == 16)
		{
			return false;
		}
		count = math.min(count + 1, 16);
		for (int num2 = count - 1; num2 > num; num2--)
		{
			nearest[num2] = nearest[num2 - 1];
		}
		nearest[num] = (Row: row, Distance: distance);
		return true;
	}

	[BurstDiscard]
	private static void MarkManagedFallback(ref ChooseMetrics metrics)
	{
		metrics.ManagedFallback = 1;
	}

	[BurstDiscard]
	private static void MarkConflictManagedFallback(ref byte fallback)
	{
		fallback = 1;
	}

	private void CloseConflictingMoves(NativeArray<float2>.ReadOnly positions, UnitSpatialGrid grid)
	{
		LastConflictClosureUsedBurst = false;
		LastConflictClosureHadManagedFallback = false;
		if (collectMetrics)
		{
			conflictSweeps++;
		}
		Array.Clear(blocked, 0, positions.Length);
		int queueCount = 0;
		if (UseParallelConflictClosure && !collectMetrics && positions.Length > 1 && BurstCompiler.IsEnabled)
		{
			IJobParallelForExtensions.Schedule(new ConflictScanJob
			{
				Positions = positions,
				Chosen = chosen.AsReadOnly(),
				Grid = grid.CreateView(),
				ConflictFlags = conflictFlags,
				ManagedFallback = conflictManagedFallback,
				CandidateCounts = conflictCandidateCounts,
				QueryRadius = 0.8f + 2f * maxTravel + 0.0001f
			}, positions.Length, 32).Complete();
			LastConflictClosureUsedBurst = true;
			for (int i = 0; i < positions.Length; i++)
			{
				CandidatesExamined += conflictCandidateCounts[i];
				LastConflictClosureHadManagedFallback |= conflictManagedFallback[i] != 0;
				if (conflictFlags[i] != 0)
				{
					QueueStop(i, ref queueCount);
				}
			}
		}
		else
		{
			ScanConflictsSerial(positions, grid, ref queueCount);
		}
		for (int j = 0; j < queueCount; j++)
		{
			chosen[conflictQueue[j]] = default(float2);
		}
		int num = 0;
		while (num < queueCount)
		{
			if (collectMetrics)
			{
				conflictSweeps++;
			}
			int num2 = queueCount;
			for (int k = num; k < num2; k++)
			{
				int index = conflictQueue[k];
				float2 @float = positions[index];
				RadiusQuery radiusQuery = grid.QueryRadius(@float, 0.8f + 1.1f * maxTravel + 0.0001f);
				while (radiusQuery.MoveNext())
				{
					int current = radiusQuery.Current;
					if (!blocked[current] && math.lengthsq(chosen[current]) != 0f && Overlaps((double2)@float - (double2)positions[current], -(double2)chosen[current]))
					{
						QueueStop(current, ref queueCount);
						chosen[current] = default(float2);
					}
				}
				CandidatesExamined += radiusQuery.CandidatesExamined;
				if (collectMetrics)
				{
					conflictCandidates += radiusQuery.CandidatesExamined;
				}
			}
			num = num2;
		}
	}

	private void ScanConflictsSerial(NativeArray<float2>.ReadOnly positions, UnitSpatialGrid grid, ref int queueCount)
	{
		for (int i = 0; i < positions.Length; i++)
		{
			if (math.lengthsq(chosen[i]) == 0f)
			{
				continue;
			}
			float2 @float = positions[i];
			RadiusQuery radiusQuery = grid.QueryRadius(@float, 0.8f + 2f * maxTravel + 0.0001f);
			while (radiusQuery.MoveNext())
			{
				int current = radiusQuery.Current;
				if (!IsDuplicateConflict(i, current, chosen))
				{
					double2 @double = (double2)positions[current] - (double2)@float;
					double2 double2 = (double2)(positions[current] + chosen[current]) - (double2)(@float + chosen[i]);
					if (Overlaps(@double, double2 - @double))
					{
						QueueStop(i, ref queueCount);
						QueueStop(current, ref queueCount);
					}
				}
			}
			CandidatesExamined += radiusQuery.CandidatesExamined;
			if (collectMetrics)
			{
				conflictCandidates += radiusQuery.CandidatesExamined;
			}
		}
	}

	private void QueueStop(int row, ref int queueCount)
	{
		if (!blocked[row] && math.lengthsq(chosen[row]) != 0f)
		{
			blocked[row] = true;
			conflictQueue[queueCount++] = row;
		}
	}

	internal static bool IsDuplicateConflict(int row, int other, float2[] displacements)
	{
		if (other != row)
		{
			if (other < row)
			{
				return math.lengthsq(displacements[other]) > 0f;
			}
			return false;
		}
		return true;
	}

	private static bool IsDuplicateConflict(int row, int other, NativeArray<float2> displacements)
	{
		if (other != row)
		{
			if (other < row)
			{
				return math.lengthsq(displacements[other]) > 0f;
			}
			return false;
		}
		return true;
	}

	private static bool Overlaps(double2 offset, double2 relativeMove)
	{
		double num = math.lengthsq(relativeMove);
		double num2 = ((num > 0.0) ? math.saturate((0.0 - math.dot(offset, relativeMove)) / num) : 0.0);
		return math.lengthsq(offset + relativeMove * num2) < 0.6400000190734865;
	}
}
}
