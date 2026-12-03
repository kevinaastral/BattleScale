using System;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    internal sealed class SquadPassage
    {
        private readonly float2[] points;
        private readonly float[] distances;
        private readonly float[] progress;
        private readonly float spacing;
        private int reformed;

        public SquadPassage(float2[] points, int memberCount, float spacing)
        {
            this.points = points;
            this.spacing = spacing;
            distances = new float[points.Length];
            for (int index = 1; index < points.Length; index++)
                distances[index] = distances[index - 1] + math.distance(points[index - 1], points[index]);

            progress = new float[memberCount];
            Array.Fill(progress, -1f);
        }

        private float Length => distances[distances.Length - 1];
        public bool IsComplete => reformed == progress.Length;
        public float2 Lead => PointAt(math.max(0, progress[0]));
        public ReadOnlySpan<float2> Points => points;

        public float2 AdvanceMember(int member, float2 position, float2 formationGoal, float maxTravel, BattlefieldMap map)
        {
            float distance = progress[member];
            if (distance < 0)
            {
                bool canEnter = member == 0 || progress[member - 1] >= math.min(spacing, Length);
                float travel = canEnter ? maxTravel
                    : math.clamp(math.distance(position, points[0]) - spacing, 0, maxTravel);
                float2 next = MoveTowards(position, points[0], travel);
                if (!map.CanTraverse(position, next))
                    return position;
                if (canEnter && next.Equals(points[0]))
                    progress[member] = 0;
                return next;
            }

            if (distance < Length)
            {
                int waypoint = SegmentEnd(distance);
                float limit = distances[waypoint];
                if (member > 0 && progress[member - 1] < Length)
                    limit = math.min(limit, math.max(distance, progress[member - 1] - spacing));

                float advanced = math.min(limit, distance + maxTravel);
                float2 next = PointAt(advanced);
                if (!map.CanTraverse(position, next))
                    return position;

                progress[member] = advanced;
                return next;
            }

            if (distance > Length)
                return position;

            float2 rejoining = MoveTowards(position, formationGoal, maxTravel);
            if (!map.CanTraverse(position, rejoining))
                return position;
            if (rejoining.Equals(formationGoal))
            {
                progress[member] = float.PositiveInfinity;
                reformed++;
            }
            return rejoining;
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
