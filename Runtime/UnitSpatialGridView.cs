using System;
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

	internal int FindNearestTarget(int self, float2 center, float radius, NativeArray<int>.ReadOnly slots, ref long examined)
	{
		double2 preciseCenter = center;
		int2 lo = CellOf(preciseCenter - radius);
		int2 hi = CellOf(preciseCenter + radius);
		double radiusSquared = (double)radius * radius;
		float bestDistance = radius * radius;
		int bestRow = -1;
		int bestSlot = int.MaxValue;
		for (int y = lo.y; y <= hi.y; y++)
		{
			double dy = DistanceToCellAxis(preciseCenter.y, origin.y, y, size.y);
			double dySquared = dy * dy;
			for (int x = lo.x; x <= hi.x; x++)
			{
				int cell = y * size.x + x;
				int first = starts[cell], end = starts[cell + 1];
				if (first == end) continue;
				double dx = DistanceToCellAxis(preciseCenter.x, origin.x, x, size.x);
				// Include equal-distance candidates and allow for float rounding in the ranking.
				double cutoff = math.min(radiusSquared, (double)bestDistance + math.max(0.00001, bestDistance * 0.000001));
				if (dx * dx + dySquared > cutoff) continue;

				examined += end - first;
				for (int i = first; i < end; i++)
				{
					int row = rows[i];
					if (row == self) continue;
					float2 position = positions[row];
					float distance = math.distancesq(center, position);
					if (distance > bestDistance || math.lengthsq(position - preciseCenter) > radiusSquared) continue;
					int slot = slots[row];
					if (distance == bestDistance && slot >= bestSlot) continue;
					bestDistance = distance;
					bestRow = row;
					bestSlot = slot;
				}
			}
		}
		return bestRow;
	}

	internal int FindNearestNeighbors(int self, float2 center, float radius, float innerRadius,
		Span<(int Row, float Distance)> nearest, int count, ref long examined)
	{
		double2 originPoint = center;
		int2 lo = CellOf(originPoint - radius);
		int2 hi = CellOf(originPoint + radius);
		double maxSquared = (double)radius * radius;
		float innerSquared = innerRadius * innerRadius;
		for (int y = lo.y; y <= hi.y; y++)
		{
			double dy = DistanceToCellAxis(originPoint.y, origin.y, y, size.y);
			for (int x = lo.x; x <= hi.x; x++)
			{
				int cell = y * size.x + x;
				int first = starts[cell], end = starts[cell + 1];
				if (first == end) continue;
				double dx = DistanceToCellAxis(originPoint.x, origin.x, x, size.x);
				double cutoff = maxSquared;
				if (count == nearest.Length)
				{
					// Cell bounds use double precision. Keep roundoff room for the float distance used to rank units.
					double farthest = nearest[count - 1].Distance;
					cutoff = math.min(cutoff, farthest + math.max(0.00001, farthest * 0.000001));
				}
				if (dx * dx + dy * dy > cutoff) continue;

				examined += end - first;
				for (int i = first; i < end; i++)
				{
					int row = rows[i];
					if (row == self) continue;
					float2 position = positions[row];
					float distance = math.distancesq(position, center);
					if ((innerRadius > 0 && distance <= innerSquared) ||
						(count == nearest.Length && distance >= nearest[count - 1].Distance) ||
						math.lengthsq(position - originPoint) > maxSquared) continue;
					UnitAvoidance.InsertNearest(nearest, ref count, row, distance);
				}
			}
		}
		return count;
	}

	private double DistanceToCellAxis(double point, double gridOrigin, int cell, int length)
	{
		// Positions outside the grid are clamped into the outer cells.
		double low = cell == 0 ? double.NegativeInfinity : gridOrigin + (double)cell * cellWidth;
		double high = cell == length - 1 ? double.PositiveInfinity : gridOrigin + (double)(cell + 1) * cellWidth;
		return math.max(0.0, math.max(low - point, point - high));
	}

	private int2 CellOf(double2 point)
	{
		return (int2)math.clamp(math.floor((point - origin) / cellWidth), new double2(0), new double2(size.x - 1, size.y - 1));
	}
}
}
