using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal readonly struct UnitSpatialGridView
{
	private readonly NativeArray<float2>.ReadOnly positions;

	private readonly NativeArray<int>.ReadOnly starts;

	private readonly NativeArray<int>.ReadOnly rows;

	private readonly float2 origin;

	private readonly int2 size;

	private readonly float cellWidth;

	public UnitSpatialGridView(NativeArray<float2>.ReadOnly positions, NativeArray<int>.ReadOnly starts, NativeArray<int>.ReadOnly rows, float2 origin, int2 size, float cellWidth)
	{
		this.positions = positions;
		this.starts = starts;
		this.rows = rows;
		this.origin = origin;
		this.size = size;
		this.cellWidth = cellWidth;
	}

	// Iterate cell spans directly. The caller checks the new positions after motion.
	internal int NearestAtImpact(float2 center, float radius, NativeArray<int>.ReadOnly slots)
	{
		float extent = radius + BattleSimulation.MaxTravelPerTick + 0.0001f;
		int2 lo = CellOf(center - extent);
		int2 hi = CellOf(center + extent);
		int nearest = -1;
		float best = radius * radius;
		for (int y = lo.y; y <= hi.y; y++)
		{
			int first = starts[y * size.x + lo.x];
			int end = starts[y * size.x + hi.x + 1];
			for (int i = first; i < end; i++)
			{
				int row = rows[i];
				float d = math.distancesq(positions[row], center);
				if (d > best || (d == best && nearest >= 0 && slots[row] >= slots[nearest])) continue;
				nearest = row;
				best = d;
			}
		}
		return nearest;
	}

	public RadiusQuery QueryRadius(float2 center, float radius)
	{
		if (!math.all(math.isfinite(center)) || !math.isfinite(radius) || radius < 0f)
		{
			return default(RadiusQuery);
		}
		double2 @double = center;
		return new RadiusQuery(positions, starts, rows, CellOf(@double - radius), CellOf(@double + radius), size.x, @double, radius);
	}

	private int2 CellOf(double2 point)
	{
		return (int2)math.clamp(math.floor((point - origin) / cellWidth), new double2(0), new double2(size.x - 1, size.y - 1));
	}
}
}
