using System;
using System.Diagnostics;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal sealed class UnitSpatialGrid : IDisposable
{
	private readonly float2 origin;

	private readonly int2 size;

	private readonly float cellWidth;

	private NativeArray<int> starts;

	private NativeArray<int> writeHeads;

	private NativeArray<int> rows;

	private NativeArray<int> teamStarts;

	private NativeArray<int> teamWriteHeads;

	private NativeArray<int> teamRows;
	private NativeArray<int> cellByRow;
	private NativeArray<int> squadTeams;
	private NativeArray<int> buildError;
	private NativeArray<FormationSlot> emptyFormations;

	private readonly int cellCount;

	private bool hasTeamPartition;

	private NativeArray<float2>.ReadOnly positions;

	public double BuildMilliseconds { get; private set; }

	internal float2 Origin => origin;

	internal int2 Size => size;

	internal float CellWidth => cellWidth;

	internal NativeArray<int>.ReadOnly Starts => starts.AsReadOnly();

	internal NativeArray<int>.ReadOnly Rows => rows.AsReadOnly();

	internal NativeArray<int>.ReadOnly TeamRows => teamRows.AsReadOnly();

	public UnitSpatialGrid(float2 origin, int2 size, float cellWidth, int capacity)
	{
		if (!math.all(math.isfinite(origin)) || math.any(size <= 0) || !math.isfinite(cellWidth) || cellWidth <= 0f || capacity <= 0)
		{
			throw new ArgumentException("The grid requires finite bounds and a positive cell size and capacity.");
		}
		this.origin = origin;
		this.size = size;
		this.cellWidth = cellWidth;
		checked
		{
			cellCount = size.x * size.y;
			try
			{
				starts = new NativeArray<int>(cellCount + 1, Allocator.Persistent);
				writeHeads = new NativeArray<int>(cellCount, Allocator.Persistent);
				rows = new NativeArray<int>(capacity, Allocator.Persistent);
				teamStarts = new NativeArray<int>((cellCount + 1) * 2, Allocator.Persistent);
				teamWriteHeads = new NativeArray<int>(cellCount * 2, Allocator.Persistent);
				teamRows = new NativeArray<int>(capacity, Allocator.Persistent);
				cellByRow = new NativeArray<int>(capacity, Allocator.Persistent);
				squadTeams = new NativeArray<int>(capacity, Allocator.Persistent);
				buildError = new NativeArray<int>(1, Allocator.Persistent);
				emptyFormations = new NativeArray<FormationSlot>(0, Allocator.Persistent);
			}
			catch
			{
				Dispose();
				throw;
			}
		}
	}

	public void Rebuild(NativeArray<float2>.ReadOnly snapshot)
	{
		if (snapshot.Length > rows.Length)
		{
			throw new ArgumentException("The snapshot exceeds grid capacity.", "snapshot");
		}
		RebuildCore(snapshot, default(NativeArray<FormationSlot>.ReadOnly), null, buildTeams: false, useBurst: false);
	}

	public void Rebuild(NativeArray<float2>.ReadOnly snapshot, NativeArray<FormationSlot>.ReadOnly formations, SquadFrame[] squads, bool useBurst = false)
	{
		if (snapshot.Length > rows.Length)
		{
			throw new ArgumentException("The snapshot exceeds grid capacity.", "snapshot");
		}
		if (formations.Length != snapshot.Length || squads == null || squads.Length == 0)
		{
			throw new ArgumentException("Team indexing requires one formation per unit and at least one squad.");
		}
		RebuildCore(snapshot, formations, squads, buildTeams: true, useBurst: useBurst);
	}

	private void RebuildCore(NativeArray<float2>.ReadOnly snapshot, NativeArray<FormationSlot>.ReadOnly formations, SquadFrame[] squads, bool buildTeams, bool useBurst)
	{
		long timestamp = Stopwatch.GetTimestamp();
		positions = snapshot;
		hasTeamPartition = false;
		int squadCount = buildTeams ? squads.Length : 0;
		if (squadTeams.Length < squadCount)
		{
			var storage = new NativeArray<int>(squadCount, Allocator.Persistent);
			squadTeams.Dispose();
			squadTeams = storage;
		}
		for (int i = 0; i < squadCount; i++) squadTeams[i] = squads[i].Team;
		var build = new BuildGridJob
		{
			Positions = positions, Formations = buildTeams ? formations : emptyFormations.AsReadOnly(),
			Origin = origin, Size = size, CellWidth = cellWidth, CellCount = cellCount,
			Starts = starts, Heads = writeHeads, Rows = rows, CellByRow = cellByRow,
			SquadCount = squadCount, SquadTeams = squadTeams.AsReadOnly(),
			TeamStarts = teamStarts, TeamHeads = teamWriteHeads, TeamRows = teamRows, Error = buildError
		};
		if (useBurst) build.Run();
		else build.Execute();
		if (buildError[0] != 0)
			throw new ArgumentException("Team indexing requires valid squad and team identifiers.");
		hasTeamPartition = buildTeams;
		BuildMilliseconds = (double)(Stopwatch.GetTimestamp() - timestamp) * 1000.0 / Stopwatch.Frequency;
	}

	[BurstCompile(CompileSynchronously = true)]
	private struct BuildGridJob : IJob
	{
		[ReadOnly] public NativeArray<float2>.ReadOnly Positions;
		[ReadOnly] public NativeArray<FormationSlot>.ReadOnly Formations;
		[ReadOnly] public NativeArray<int>.ReadOnly SquadTeams;
		public float2 Origin;
		public int2 Size;
		public float CellWidth;
		public int CellCount;
		public int SquadCount;
		public NativeArray<int> Starts, Heads, Rows, CellByRow;
		public NativeArray<int> TeamStarts, TeamHeads, TeamRows;
		[WriteOnly] public NativeArray<int> Error;

		public void Execute()
		{
			Error[0] = 0;
			for (int i = 0; i < Heads.Length; i++) Heads[i] = 0;
			if (SquadCount > 0)
				for (int i = 0; i < TeamHeads.Length; i++) TeamHeads[i] = 0;

			for (int row = 0; row < Positions.Length; row++)
			{
				float2 position = Positions[row];
				if (!math.all(math.isfinite(position)))
				{
					CellByRow[row] = -1;
					continue;
				}
				int2 xy = (int2)math.clamp(math.floor(((double2)position - Origin) / CellWidth),
					new double2(0), new double2(Size.x - 1, Size.y - 1));
				int cell = xy.y * Size.x + xy.x;
				CellByRow[row] = cell;
				Heads[cell]++;
				if (SquadCount == 0) continue;
				int squad = Formations[row].Squad;
				if ((uint)squad >= (uint)SquadCount || (uint)SquadTeams[squad] >= 2u)
				{
					Error[0] = 1;
					return;
				}
				TeamHeads[SquadTeams[squad] * CellCount + cell]++;
			}

			Prefix(Heads, Starts, 0, 0, CellCount, 0);
			if (SquadCount > 0)
			{
				int secondTeam = Prefix(TeamHeads, TeamStarts, 0, 0, CellCount, 0);
				Prefix(TeamHeads, TeamStarts, CellCount, CellCount + 1, CellCount, secondTeam);
			}

			// Scatter in original row order for deterministic equal-distance lookups.
			for (int row = 0; row < Positions.Length; row++)
			{
				int cell = CellByRow[row];
				if (cell < 0) continue;
				Rows[Heads[cell]++] = row;
				if (SquadCount > 0)
				{
					int key = SquadTeams[Formations[row].Squad] * CellCount + cell;
					TeamRows[TeamHeads[key]++] = row;
				}
			}
		}

		private static int Prefix(NativeArray<int> counts, NativeArray<int> output,
			int countOffset, int outputOffset, int length, int next)
		{
			for (int i = 0; i < length; i++)
			{
				int count = counts[countOffset + i];
				output[outputOffset + i] = next;
				counts[countOffset + i] = next;
				next += count;
			}
			output[outputOffset + length] = next;
			return next;
		}
	}

	public RadiusQuery QueryRadius(float2 center, float radius)
	{
		if (!math.all(math.isfinite(center)) || !math.isfinite(radius) || radius < 0f)
		{
			return default(RadiusQuery);
		}
		return CreateView().QueryRadius(center, radius);
	}

	internal UnitSpatialGridView CreateView()
	{
		return new UnitSpatialGridView(positions, starts.AsReadOnly(), rows.AsReadOnly(), origin, size, cellWidth);
	}

	internal UnitSpatialGridView CreateTeamView(int team)
	{
		return new UnitSpatialGridView(positions, TeamStarts(team), teamRows.AsReadOnly(), origin, size, cellWidth);
	}

	internal NativeArray<int>.ReadOnly TeamStarts(int team)
	{
		if (!hasTeamPartition)
		{
			throw new InvalidOperationException("The grid has not been rebuilt with team data.");
		}
		if ((uint)team >= 2u)
		{
			throw new ArgumentOutOfRangeException("team");
		}
		return teamStarts.GetSubArray(team * (cellCount + 1), cellCount + 1).AsReadOnly();
	}

	public void Dispose()
	{
		if (cellByRow.IsCreated) cellByRow.Dispose();
		if (squadTeams.IsCreated) squadTeams.Dispose();
		if (buildError.IsCreated) buildError.Dispose();
		if (emptyFormations.IsCreated) emptyFormations.Dispose();
		if (teamRows.IsCreated)
		{
			teamRows.Dispose();
		}
		if (teamWriteHeads.IsCreated)
		{
			teamWriteHeads.Dispose();
		}
		if (teamStarts.IsCreated)
		{
			teamStarts.Dispose();
		}
		if (rows.IsCreated)
		{
			rows.Dispose();
		}
		if (writeHeads.IsCreated)
		{
			writeHeads.Dispose();
		}
		if (starts.IsCreated)
		{
			starts.Dispose();
		}
		positions = default(NativeArray<float2>.ReadOnly);
	}
}
}
