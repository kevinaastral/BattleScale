using System;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    internal sealed class SquadPassage
    {
        private const float SampleStep = 0.25f;
        private const float ArrivalTolerance = 0.0001f;
        private enum Phase { Approach, Passage, Departure, Complete }

        private readonly float2[] points;
        private readonly float[] distances;
        private readonly float[] progress;
        private readonly float[] planned;
        private readonly int[] predecessor;
        private readonly int[] rank;
        private readonly int[] exitSlots;
        private readonly SquadSpawn formation;
        private readonly float spacing;
        private readonly float approachEnd;
        private readonly float departureStart;
        private readonly float entrance;
        private readonly float exit;
        private readonly bool requiresPassage;
        private float march;
        private Phase phase;
        private int cleared;
        private int entered;

        public SquadPassage(float2[] points, SquadSpawn formation, BattlefieldMap map)
        {
            this.points = points;
            this.formation = formation;
            spacing = formation.Spacing;
            distances = new float[points.Length];
            for (int index = 1; index < points.Length; index++)
                distances[index] = distances[index - 1] + math.distance(points[index - 1], points[index]);

            float forwardLimit = FindMarchLimit(0, 1, formation, map);
            float backwardLimit = FindMarchLimit(Length, -1, formation, map);
            requiresPassage = forwardLimit < backwardLimit;
            if (!requiresPassage)
                phase = Phase.Departure;

            approachEnd = math.max(0, forwardLimit - 2f);
            departureStart = math.min(Length, backwardLimit + 2f);
            float middle = (approachEnd + departureStart) * 0.5f;
            entrance = FindMergePoint(approachEnd, middle, 1, formation, map);
            exit = FindMergePoint(departureStart, middle, -1, formation, map);

            progress = new float[formation.MemberCount];
            planned = new float[formation.MemberCount];
            predecessor = new int[formation.MemberCount];
            rank = new int[formation.MemberCount];
            exitSlots = new int[formation.MemberCount];
            Array.Fill(progress, -1f);
            Array.Fill(planned, -1f);
            var order = new (float Distance, int Member)[formation.MemberCount];
            var exitOrder = new (float NegDistance, int Member)[formation.MemberCount];
            float2 ingress = PointAt(entrance) - PointAt(approachEnd);
            float2 egress = PointAt(exit) - PointAt(departureStart);
            for (int member = 0; member < order.Length; member++)
            {
                order[member] = (math.distancesq(formation.OffsetAt(member), ingress), member);
                exitOrder[member] = (-math.distancesq(formation.OffsetAt(member), egress), member);
            }
            Array.Sort(order);
            Array.Sort(exitOrder);
            for (int index = 0; index < order.Length; index++)
            {
                predecessor[order[index].Member] = index == 0 ? -1 : order[index - 1].Member;
                rank[order[index].Member] = index;
                exitSlots[order[index].Member] = exitOrder[index].Member;
            }
        }

        private float Length => distances[distances.Length - 1];
        public bool IsComplete => phase == Phase.Complete;
        public bool RequiresPassage => requiresPassage;
        public bool IsInFormation => phase != Phase.Passage;
        public bool IsDeparting => phase == Phase.Departure && requiresPassage;
        public bool IsAtMarchLimit => march == (phase == Phase.Approach ? approachEnd : Length);
        public float2 Center => PointAt(march);
        public ReadOnlySpan<float2> Points => points;
        public FormationSlot ReformedSlot(FormationSlot slot)
        {
            int member = exitSlots[slot.Member];
            return new FormationSlot(slot.Squad, formation.OffsetAt(member), member);
        }

        public float2 LookAhead(float distance)
        {
            float end = phase == Phase.Approach ? approachEnd : Length;
            return PointAt(math.min(end, Forward(march, distance)));
        }

        public bool IntersectsPassageLane(float2 min, float2 max)
        {
            float distance = entrance;
            float2 start = PointAt(distance);
            while (distance < exit)
            {
                int segment = SegmentEnd(distance);
                float next = math.min(exit, distances[segment]);
                float2 end = PointAt(next);
                if (BattlefieldMap.IntersectsBox(start, end - start, min, max))
                    return true;
                start = end;
                distance = next;
            }
            return math.all(start >= min & start <= max);
        }

        public void Advance(float maxTravel, bool formationReady, bool flexible, bool canEnter = true)
        {
            if (!formationReady && (!flexible || IsAtMarchLimit))
                return;

            if (phase == Phase.Approach)
            {
                if (march < approachEnd)
                    march = math.min(approachEnd, Forward(march, maxTravel));
                else if (canEnter)
                    phase = Phase.Passage;
            }
            else if (phase == Phase.Departure)
            {
                if (march == Length)
                    phase = Phase.Complete;
                else
                    march = Forward(march, maxTravel);
            }
        }

        public float2 Target(int member, float2 offset, float maxTravel)
        {
            if (IsInFormation)
                return Center + offset;

            float distance = progress[member];
            planned[member] = distance;
            if (distance < 0)
            {
                int previous = predecessor[member];
                int placesBack = rank[member] - entered;
                float2 mergePoint = PointAt(entrance);
                if (placesBack == 0 && (previous < 0 || progress[previous] >= math.min(entrance + spacing, exit)))
                {
                    planned[member] = entrance;
                    return mergePoint;
                }

                float2 slot = PointAt(approachEnd) + offset;
                if (placesBack > 2)
                    return slot;

                // Let the next few members stage before the merge point without entering the lane.
                return MoveTowards(mergePoint, slot, (placesBack + 1) * spacing);
            }

            if (distance < exit)
            {
                int previous = predecessor[member];
                float limit = previous < 0 || progress[previous] >= exit ? exit : progress[previous] - spacing;
                // Keep pursuing the same waypoint if ORCA shortened the previous step.
                if (planned[member] <= distance)
                    planned[member] = math.clamp(Forward(distance, maxTravel), distance, math.max(distance, limit));
                return PointAt(planned[member]);
            }

            planned[member] = float.PositiveInfinity;
            return PointAt(departureStart) + formation.OffsetAt(exitSlots[member]);
        }

        public void CommitMember(int member, float2 position, float2 target)
        {
            if (phase != Phase.Passage || planned[member] == progress[member])
                return;

            float reached = planned[member];
            if (math.distancesq(position, target) > ArrivalTolerance * ArrivalTolerance)
            {
                if (!math.isfinite(reached) || reached < 0)
                    return;
                reached = ReachedLaneDistance(position, reached);
                if (reached < planned[member])
                    return;
            }
            if (progress[member] < 0)
                entered++;
            if (progress[member] < exit && reached >= exit)
                cleared++;
            progress[member] = reached;
        }

        private float ReachedLaneDistance(float2 position, float distance)
        {
            if (distance >= Length)
                return -1;

            int next = SegmentEnd(distance);
            float2 start = PointAt(distance);
            float2 tangent = math.normalizesafe(points[next] - start);
            float offset = math.dot(position - start, tangent);
            if (offset < 0 || math.distancesq(position, start + offset * tangent) >
                BattlefieldMap.UnitRadius * BattlefieldMap.UnitRadius)
                return -1;

            return math.min(math.min(exit, distances[next]), distance + offset);
        }

        public bool FinishTick()
        {
            if (phase == Phase.Passage && cleared == progress.Length)
            {
                phase = Phase.Departure;
                march = departureStart;
                return true;
            }
            return false;
        }

        private float FindMarchLimit(float start, int direction, SquadSpawn formation, BattlefieldMap map)
        {
            float distance = start;
            while (true)
            {
                float next = direction > 0 ? Forward(distance, SampleStep) : Backward(distance, SampleStep);
                if (next == distance || !CanMoveFormation(PointAt(distance), PointAt(next), formation, map))
                    return distance;

                distance = next;
            }
        }

        private float FindMergePoint(float start, float middle, int direction, SquadSpawn formation, BattlefieldMap map)
        {
            float distance = start;
            float2 formationCenter = PointAt(start);
            while (distance != middle)
            {
                float next = direction > 0 ? math.min(middle, distance + SampleStep) : math.max(middle, distance - SampleStep);
                float2 target = PointAt(next);
                for (int member = 0; member < formation.MemberCount; member++)
                {
                    if (!map.CanTraverse(formationCenter + formation.OffsetAt(member), target))
                        return distance;
                }

                distance = next;
            }
            return distance;
        }

        private static bool CanMoveFormation(float2 from, float2 to, SquadSpawn formation, BattlefieldMap map)
        {
            for (int member = 0; member < formation.MemberCount; member++)
            {
                float2 offset = formation.OffsetAt(member);
                if (!map.CanTraverse(from + offset, to + offset))
                    return false;
            }
            return true;
        }

        private float Forward(float distance, float step)
        {
            if (distance >= Length)
                return Length;
            return math.min(distances[SegmentEnd(distance)], distance + step);
        }

        private float Backward(float distance, float step)
        {
            if (distance <= 0)
                return 0;
            int index = Array.BinarySearch(distances, distance);
            int previous = index >= 0 ? index - 1 : ~index - 1;
            return math.max(distances[previous], distance - step);
        }

        private int SegmentEnd(float distance)
        {
            int index = Array.BinarySearch(distances, distance);
            return index < 0 ? ~index : index + 1;
        }

        private float2 PointAt(float distance)
        {
            if (distance >= Length)
                return points[points.Length - 1];

            int end = SegmentEnd(distance);
            float fraction = (distance - distances[end - 1]) / (distances[end] - distances[end - 1]);
            return math.lerp(points[end - 1], points[end], fraction);
        }

        internal static float2 MoveTowards(float2 from, float2 to, float limit)
        {
            float2 delta = to - from;
            float distance = math.length(delta);
            return distance > limit ? from + delta / distance * limit : to;
        }
    }
}
