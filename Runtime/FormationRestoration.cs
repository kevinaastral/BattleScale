using System;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    internal static class FormationRestoration
    {
        public static void Assign(UnitStore units, int squad, SquadSpawn definition, float2 center, BattlefieldMap map)
        {
            int count = definition.MemberCount;
            var members = new int[count];
            var slots = units.Formations;
            int index = 0;
            for (int row = 0; row < slots.Length; row++)
            {
                if (slots[row].Squad == squad)
                    members[index++] = row;
            }
            if (index != count)
                return;

            var positions = units.Positions;
            var costs = new double[count, count];
            for (int member = 0; member < count; member++)
            {
                for (int slot = 0; slot < count; slot++)
                {
                    float2 start = positions[members[member]];
                    float2 goal = center + definition.OffsetAt(slot);
                    double cost = math.distancesq((double2)start, (double2)goal);
                    costs[member, slot] = map == null || map.CanTraverse(start, goal) ? cost : cost + 1e12;
                }
            }

            // One-based shortest augmenting path version of the Hungarian assignment.
            var match = new int[count + 1];
            var previous = new int[count + 1];
            var rowPotential = new double[count + 1];
            var slotPotential = new double[count + 1];
            var distance = new double[count + 1];
            var reached = new bool[count + 1];
            for (int member = 1; member <= count; member++)
            {
                Array.Clear(reached, 0, reached.Length);
                Array.Fill(distance, double.PositiveInfinity);
                match[0] = member;
                int current = 0;
                do
                {
                    reached[current] = true;
                    int row = match[current];
                    int next = 0;
                    double step = double.PositiveInfinity;
                    for (int slot = 1; slot <= count; slot++)
                    {
                        if (reached[slot])
                            continue;
                        double candidate = costs[row - 1, slot - 1] - rowPotential[row] - slotPotential[slot];
                        if (candidate < distance[slot])
                        {
                            distance[slot] = candidate;
                            previous[slot] = current;
                        }
                        if (distance[slot] < step)
                        {
                            step = distance[slot];
                            next = slot;
                        }
                    }
                    for (int slot = 0; slot <= count; slot++)
                    {
                        if (reached[slot])
                        {
                            rowPotential[match[slot]] += step;
                            slotPotential[slot] -= step;
                        }
                        else
                            distance[slot] -= step;
                    }
                    current = next;
                } while (match[current] != 0);

                while (current != 0)
                {
                    match[current] = match[previous[current]];
                    current = previous[current];
                }
            }

            for (int slot = 1; slot <= count; slot++)
                units.SetFormationSlot(members[match[slot] - 1], new FormationSlot(squad, definition.OffsetAt(slot - 1), slot - 1));
        }
    }
}
