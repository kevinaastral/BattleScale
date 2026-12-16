using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal sealed class SquadPathfinder
{
	private const float Diagonal = 1.4142135f;

	private readonly BattlefieldMap map;

	private readonly int2 size;

	private readonly bool[] walkable;

	private readonly bool[] closed;

	private readonly float[] costs;

	private readonly int[] parents;

	private readonly SortedSet<(float Score, int Cell)> open = new SortedSet<(float, int)>();

	public SquadPathfinder(BattlefieldMap map)
	{
		this.map = map;
		size = (int2)math.ceil(map.Max - map.Min);
		int num = checked(size.x * size.y);
		walkable = new bool[num];
		closed = new bool[num];
		costs = new float[num];
		parents = new int[num];
		for (int i = 0; i < num; i++)
		{
			float2 @float = Center(Coordinate(i));
			walkable[i] = map.CanTraverse(@float, @float);
		}
	}

	public float2[] FindRoute(float2 from, float2 destination)
	{
		int num = FindConnectedCell(from);
		int num2 = FindConnectedCell(destination);
		if (num < 0 || num2 < 0)
		{
			return null;
		}
		Array.Fill(costs, float.PositiveInfinity);
		Array.Clear(closed, 0, closed.Length);
		open.Clear();
		costs[num] = 0f;
		parents[num] = -1;
		int2 @int = Coordinate(num2);
		open.Add((Estimate(Coordinate(num), @int), num));
		while (open.Count > 0)
		{
			(float, int) min = open.Min;
			open.Remove(min);
			if (!closed[min.Item2])
			{
				if (min.Item2 == num2)
				{
					return Reconstruct(num2, from, destination);
				}
				closed[min.Item2] = true;
				VisitNeighbors(min.Item2, @int);
			}
		}
		return null;
	}

	private void VisitNeighbors(int cell, int2 goal)
	{
		int2 @int = Coordinate(cell);
		float2 @float = Center(@int);
		for (int i = -1; i <= 1; i++)
		{
			for (int j = -1; j <= 1; j++)
			{
				if (j == 0 && i == 0)
				{
					continue;
				}
				int2 int2 = @int + new int2(j, i);
				if (!IsWalkable(int2))
				{
					continue;
				}
				bool flag = j != 0 && i != 0;
				if (!flag || (IsWalkable(@int + new int2(j, 0)) && IsWalkable(@int + new int2(0, i))))
				{
					int num = Index(int2);
					float num2 = costs[cell] + (flag ? 1.4142135f : 1f);
					if (!closed[num] && !(num2 >= costs[num]) && map.CanTraverse(@float, Center(int2)))
					{
						costs[num] = num2;
						parents[num] = cell;
						open.Add((num2 + Estimate(int2, goal), num));
					}
				}
			}
		}
	}

	private int FindConnectedCell(float2 point)
	{
		int2 @int = (int2)math.floor(point - map.Min);
		int result = -1;
		float num = float.PositiveInfinity;
		for (int i = -1; i <= 1; i++)
		{
			for (int j = -1; j <= 1; j++)
			{
				int2 cell = @int + new int2(j, i);
				if (IsWalkable(cell))
				{
					float2 @float = Center(cell);
					float num2 = math.distancesq(point, @float);
					if (num2 < num && map.CanTraverse(point, @float))
					{
						num = num2;
						result = Index(cell);
					}
				}
			}
		}
		return result;
	}

	private float2[] Reconstruct(int goal, float2 from, float2 destination)
	{
		List<float2> list = new List<float2> { destination };
		for (int num = goal; num >= 0; num = parents[num])
		{
			list.Add(Center(Coordinate(num)));
		}
		List<float2> list2 = new List<float2> { from };
		int num2 = list.Count - 1;
		while (num2 >= 0)
		{
			int i;
			for (i = 0; i < num2 && !map.CanTraverse(list2[list2.Count - 1], list[i]); i++)
			{
			}
			float2 @float = list[i];
			if (!list2[list2.Count - 1].Equals(@float))
			{
				list2.Add(@float);
			}
			num2 = i - 1;
		}
		return list2.ToArray();
	}

	private bool IsWalkable(int2 cell)
	{
		if (math.all(cell >= 0) && math.all(cell < size))
		{
			return walkable[Index(cell)];
		}
		return false;
	}

	private int Index(int2 cell)
	{
		return cell.y * size.x + cell.x;
	}

	private int2 Coordinate(int cell)
	{
		return new int2(cell % size.x, cell / size.x);
	}

	private float2 Center(int2 cell)
	{
		return map.Min + cell + 0.5f;
	}

	private static float Estimate(int2 from, int2 to)
	{
		int2 x = math.abs(from - to);
		return (float)math.cmax(x) + 0.41421354f * (float)math.cmin(x);
	}
}
}
