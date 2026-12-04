using System;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    // Agent-agent ORCA half planes and the speed-bounded linear program.
    internal static class OrcaVelocity
    {
        private const float Epsilon = 0.000001f;

        internal readonly struct Plane
        {
            public readonly float2 Normal;
            public readonly float Minimum;

            public Plane(float2 normal, float minimum)
            {
                Normal = normal;
                Minimum = minimum;
            }
        }

        public static Plane AgentConstraint(float2 separation, float2 selfVelocity, float2 otherVelocity,
            float combinedRadius, float horizon, float responsibility = 0.5f)
        {
            float2 relative = selfVelocity - otherVelocity;
            float distanceSquared = math.lengthsq(separation);
            float radiusSquared = combinedRadius * combinedRadius;
            float inverseTime = distanceSquared > radiusSquared ? 1 / horizon : 1;
            float2 circleOffset = relative - inverseTime * separation;
            float projection = math.dot(circleOffset, separation);
            float2 normal, correction;

            if (distanceSquared <= radiusSquared ||
                (projection < 0 && projection * projection > radiusSquared * math.lengthsq(circleOffset)))
            {
                float length = math.length(circleOffset);
                normal = length > Epsilon ? circleOffset / length : math.normalizesafe(-separation, new float2(1, 0));
                correction = (combinedRadius * inverseTime - length) * normal;
            }
            else
            {
                float leg = math.sqrt(math.max(0, distanceSquared - radiusSquared));
                float2 perpendicular = LeftOf(separation);
                float2 tangent = Cross(separation, circleOffset) > 0
                    ? (leg * separation + combinedRadius * perpendicular) / distanceSquared
                    : (-leg * separation + combinedRadius * perpendicular) / distanceSquared;
                normal = LeftOf(tangent);
                correction = math.dot(relative, tangent) * tangent - relative;
            }

            return new Plane(normal, math.dot(normal, selfVelocity + responsibility * correction));
        }

        public static float2 Solve(ReadOnlySpan<Plane> constraints, float2 preferred, float speed, int fixedConstraints = 0)
        {
            if (TrySolve(constraints, preferred, speed, fixedConstraints, 0, out float2 result))
                return result;

            // In a crowded, infeasible case minimize the maximum violation, then the goal error.
            float lower = 0;
            float upper = 0;
            foreach (var plane in constraints)
                upper = math.max(upper, plane.Minimum);
            TrySolve(constraints, preferred, speed, fixedConstraints, upper, out result);
            for (int step = 0; step < 16; step++)
            {
                float slack = (lower + upper) * 0.5f;
                if (TrySolve(constraints, preferred, speed, fixedConstraints, slack, out float2 candidate))
                {
                    upper = slack;
                    result = candidate;
                }
                else
                {
                    lower = slack;
                }
            }
            return result;
        }

        private static bool TrySolve(ReadOnlySpan<Plane> planes, float2 preferred, float speed, int fixedConstraints,
            float slack, out float2 result)
        {
            result = math.lengthsq(preferred) > speed * speed ? math.normalizesafe(preferred) * speed : preferred;
            for (int index = 0; index < planes.Length; index++)
            {
                Plane plane = planes[index];
                float boundary = plane.Minimum - (index < fixedConstraints ? 0 : slack);
                if (math.dot(plane.Normal, result) >= boundary - Epsilon)
                    continue;

                float remaining = speed * speed - boundary * boundary;
                if (remaining < -Epsilon)
                    return false;

                float2 anchor = plane.Normal * boundary;
                float2 tangent = LeftOf(plane.Normal);
                float lower = -math.sqrt(math.max(0, remaining));
                float upper = -lower;
                for (int earlier = 0; earlier < index; earlier++)
                {
                    Plane previous = planes[earlier];
                    float slope = math.dot(previous.Normal, tangent);
                    float gap = previous.Minimum - (earlier < fixedConstraints ? 0 : slack) - math.dot(previous.Normal, anchor);
                    if (slope > Epsilon)
                        lower = math.max(lower, gap / slope);
                    else if (slope < -Epsilon)
                        upper = math.min(upper, gap / slope);
                    else if (gap > Epsilon)
                        return false;
                }
                if (lower > upper)
                    return false;

                result = anchor + tangent * math.clamp(math.dot(preferred - anchor, tangent), lower, upper);
            }
            return true;
        }

        private static float2 LeftOf(float2 vector) => new float2(-vector.y, vector.x);
        private static float Cross(float2 a, float2 b) => a.x * b.y - a.y * b.x;
    }
}
