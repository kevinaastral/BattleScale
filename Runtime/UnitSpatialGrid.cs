using System;
using System.Diagnostics;
using Unity.Collections;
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
		RebuildCore(snapshot, default(NativeArray<FormationSlot>.ReadOnly), null, buildTeams: false);
	}

	public void Rebuild(NativeArray<float2>.ReadOnly snapshot, NativeArray<FormationSlot>.ReadOnly formations, SquadFrame[] squads)
	{
		if (snapshot.Length > rows.Length)
		{
			throw new ArgumentException("The snapshot exceeds grid capacity.", "snapshot");
		}
		if (formations.Length != snapshot.Length || squads == null || squads.Length == 0)
		{
			throw new ArgumentException("Team indexing requires one formation per unit and at least one squad.");
		}
		RebuildCore(snapshot, formations, squads, buildTeams: true);
	}

	private void RebuildCore(NativeArray<float2>.ReadOnly snapshot, NativeArray<FormationSlot>.ReadOnly formations, SquadFrame[] squads, bool buildTeams)
	{
		long timestamp = Stopwatch.GetTimestamp();
		positions = snapshot;
		hasTeamPartition = false;
		for (int i = 0; i < writeHeads.Length; i++)
		{
			writeHeads[i] = 0;
		}
		if (buildTeams)
		{
			for (int j = 0; j < teamWriteHeads.Length; j++)
			{
				teamWriteHeads[j] = 0;
			}
		}
		for (int k = 0; k < positions.Length; k++)
		{
			if (!math.all(math.isfinite(positions[k])))
			{
				continue;
			}
			int num = CellIndex(positions[k]);
			writeHeads[num]++;
			if (buildTeams)
			{
				int squad = formations[k].Squad;
				if ((uint)squad >= (uint)squads.Length || (uint)squads[squad].Team >= 2u)
				{
					throw new ArgumentException("Team indexing requires valid squad and team identifiers.");
				}
				teamWriteHeads[squads[squad].Team * cellCount + num]++;
			}
		}
		int num2 = 0;
		for (int l = 0; l < writeHeads.Length; l++)
		{
			starts[l] = num2;
			num2 += writeHeads[l];
			writeHeads[l] = starts[l];
		}
		starts[writeHeads.Length] = num2;
		if (buildTeams)
		{
			int num3 = 0;
			for (int m = 0; m < 2; m++)
			{
				int num4 = m * (cellCount + 1);
				int num5 = m * cellCount;
				for (int n = 0; n < cellCount; n++)
				{
					teamStarts[num4 + n] = num3;
					num3 += teamWriteHeads[num5 + n];
					teamWriteHeads[num5 + n] = teamStarts[num4 + n];
				}
				teamStarts[num4 + cellCount] = num3;
			}
		}
		for (int num6 = 0; num6 < positions.Length; num6++)
		{
			if (math.all(math.isfinite(positions[num6])))
			{
				int num7 = CellIndex(positions[num6]);
				int num8 = writeHeads[num7];
				rows[num8] = num6;
				writeHeads[num7] = num8 + 1;
				if (buildTeams)
				{
					int index = squads[formations[num6].Squad].Team * cellCount + num7;
					int num9 = teamWriteHeads[index];
					teamRows[num9] = num6;
					teamWriteHeads[index] = num9 + 1;
				}
			}
		}
		hasTeamPartition = buildTeams;
		BuildMilliseconds = (double)(Stopwatch.GetTimestamp() - timestamp) * (1000.0 / (double)Stopwatch.Frequency);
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

	private int CellIndex(float2 point)
	{
		int2 @int = CellOf(point);
		return @int.y * size.x + @int.x;
	}

	private int2 CellOf(double2 point)
	{
		return (int2)math.clamp(math.floor((point - origin) / cellWidth), new double2(0), new double2(size.x - 1, size.y - 1));
	}

	public void Dispose()
	{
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
