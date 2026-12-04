using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    internal sealed class SquadPathfinder
    {
        private const float Diagonal = 1.41421356f;
        private readonly BattlefieldMap map;
        private readonly int2 size;
        private readonly bool[] walkable;
        private readonly bool[] closed;
        private readonly float[] costs;
        private readonly int[] parents;
        private readonly SortedSet<(float Score, int Cell)> open = new();

        public SquadPathfinder(BattlefieldMap map)
        {
            this.map = map;
            size = (int2)math.ceil(map.Max - map.Min);
            int count = checked(size.x * size.y);
            walkable = new bool[count];
            closed = new bool[count];
            costs = new float[count];
            parents = new int[count];
            for (int cell = 0; cell < count; cell++)
            {
                float2 point = Center(Coordinate(cell));
                walkable[cell] = map.CanTraverse(point, point);
            }
        }

        public float2[] FindRoute(float2 from, float2 destination)
        {
            int start = FindConnectedCell(from);
            int finish = FindConnectedCell(destination);
            if (start < 0 || finish < 0)
                return null;

            Array.Fill(costs, float.PositiveInfinity);
            Array.Clear(closed, 0, closed.Length);
            open.Clear();
            costs[start] = 0;
            parents[start] = -1;
            int2 goal = Coordinate(finish);
            open.Add((Estimate(Coordinate(start), goal), start));
            while (open.Count > 0)
            {
                var next = open.Min;
                open.Remove(next);
                if (closed[next.Cell])
                    continue;
                if (next.Cell == finish)
                    return Reconstruct(finish, from, destination);

                closed[next.Cell] = true;
                VisitNeighbors(next.Cell, goal);
            }

            return null;
        }

        private void VisitNeighbors(int cell, int2 goal)
        {
            int2 current = Coordinate(cell);
            float2 center = Center(current);
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    if (x == 0 && y == 0)
                        continue;

                    int2 next = current + new int2(x, y);
                    if (!IsWalkable(next))
                        continue;

                    bool diagonal = x != 0 && y != 0;
                    if (diagonal && (!IsWalkable(current + new int2(x, 0)) ||
                        !IsWalkable(current + new int2(0, y))))
                        continue;

                    int index = Index(next);
                    float cost = costs[cell] + (diagonal ? Diagonal : 1f);
                    if (closed[index] || cost >= costs[index] || !map.CanTraverse(center, Center(next)))
                        continue;

                    costs[index] = cost;
                    parents[index] = cell;
                    open.Add((cost + Estimate(next, goal), index));
                }
            }
        }

        private int FindConnectedCell(float2 point)
        {
            int2 around = (int2)math.floor(point - map.Min);
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    int2 candidate = around + new int2(x, y);
                    if (!IsWalkable(candidate))
                        continue;

                    float2 center = Center(candidate);
                    float distance = math.distancesq(point, center);
                    if (distance < bestDistance && map.CanTraverse(point, center))
                    {
                        bestDistance = distance;
                        best = Index(candidate);
                    }
                }
            }

            return best;
        }

        private float2[] Reconstruct(int goal, float2 from, float2 destination)
        {
            var reversePath = new List<float2> { destination };
            for (int cell = goal; cell >= 0; cell = parents[cell])
                reversePath.Add(Center(Coordinate(cell)));

            var route = new List<float2> { from };
            int waypoint = reversePath.Count - 1;
            while (waypoint >= 0)
            {
                int visible = 0;
                while (visible < waypoint && !map.CanTraverse(route[route.Count - 1], reversePath[visible]))
                    visible++;

                float2 point = reversePath[visible];
                if (!route[route.Count - 1].Equals(point))
                    route.Add(point);
                waypoint = visible - 1;
            }

            return route.ToArray();
        }

        private bool IsWalkable(int2 cell) => math.all(cell >= 0) && math.all(cell < size) && walkable[Index(cell)];
        private int Index(int2 cell) => cell.y * size.x + cell.x;
        private int2 Coordinate(int cell) => new int2(cell % size.x, cell / size.x);
        private float2 Center(int2 cell) => map.Min + (float2)cell + 0.5f;

        private static float Estimate(int2 from, int2 to)
        {
            int2 delta = math.abs(from - to);
            return math.cmax(delta) + (Diagonal - 1f) * math.cmin(delta);
        }
    }
}
