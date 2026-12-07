using System;
using Unity.Mathematics;
using Unity.Collections;

namespace BattleScale.Simulation
{
    public readonly struct BattlefieldWall
    {
        public readonly float2 Min;
        public readonly float2 Max;

        public BattlefieldWall(float2 min, float2 max)
        {
            if (!math.all(math.isfinite(min)) || !math.all(math.isfinite(max)) || math.any(min >= max))
                throw new ArgumentException("A wall requires finite, ordered bounds.");

            Min = min;
            Max = max;
        }
    }

    public sealed class BattlefieldMap
    {
        public const float UnitRadius = 0.4f;
        public readonly float2 Min;
        public readonly float2 Max;
        private readonly BattlefieldWall[] walls;

        public BattlefieldMap(float2 min, float2 max, params BattlefieldWall[] walls)
        {
            if (!math.all(math.isfinite(min)) || !math.all(math.isfinite(max)) ||
                math.any(max - min < 2 * UnitRadius))
                throw new ArgumentException("A battlefield requires finite bounds with room for a unit.");

            Min = min;
            Max = max;
            this.walls = (BattlefieldWall[])walls.Clone();
        }

        public ReadOnlySpan<BattlefieldWall> Walls => walls;

        internal int WriteWallConstraints(float2 position, float travel, Span<OrcaVelocity.Plane> planes)
        {
            int count = 0;
            foreach (var wall in walls)
            {
                float2 lower = wall.Min - UnitRadius - position;
                float2 upper = position - wall.Max - UnitRadius;
                float2 gap = math.max(lower, upper);
                if (math.cmax(gap) >= travel)
                    continue;

                // Keep the one separating axis with the greatest clearance.
                bool horizontal = gap.x >= gap.y;
                float2 normal = horizontal
                    ? new float2(lower.x > upper.x ? -1 : 1, 0)
                    : new float2(0, lower.y > upper.y ? -1 : 1);
                planes[count++] = new OrcaVelocity.Plane(normal, -math.max(0, math.cmax(gap) - 0.0001f));
            }
            return count;
        }

        internal bool CanTraverse(float2 from, float2 to)
        {
            float2 min = Min + UnitRadius;
            float2 max = Max - UnitRadius;
            if (math.any(math.min(from, to) < min) || math.any(math.max(from, to) > max))
                return false;

            float2 delta = to - from;
            foreach (var wall in walls)
            {
                float2 lower = wall.Min - UnitRadius;
                float2 upper = wall.Max + UnitRadius;
                if (IntersectsBox(from, delta, lower, upper))
                    return false;
            }

            return true;
        }

        internal static bool IntersectsBox(float2 start, float2 displacement, float2 min, float2 max)
        {
            float enter = 0;
            float exit = 1;
            return ClipAxis(start.x, displacement.x, min.x, max.x, ref enter, ref exit) &&
                ClipAxis(start.y, displacement.y, min.y, max.y, ref enter, ref exit);
        }

        internal float2 ConstrainMotion(float2 from, float2 to)
        {
            if (CanTraverse(from, to))
                return to - from;

            var horizontal = new float2(to.x, from.y);
            var vertical = new float2(from.x, to.y);
            bool canMoveX = CanTraverse(from, horizontal);
            bool canMoveY = CanTraverse(from, vertical);
            if (canMoveX && (!canMoveY || math.abs(to.x - from.x) >= math.abs(to.y - from.y)))
                return horizontal - from;
            return canMoveY ? vertical - from : default;
        }

        internal ReadOnlyView AsReadOnlyView(NativeArray<BattlefieldWall>.ReadOnly jobWalls, int wallCount) =>
            new ReadOnlyView(Min, Max, jobWalls, wallCount);

        internal readonly struct ReadOnlyView
        {
            private readonly float2 min;
            private readonly float2 max;
            private readonly NativeArray<BattlefieldWall>.ReadOnly walls;
            private readonly int wallCount;

            internal ReadOnlyView(float2 min, float2 max, NativeArray<BattlefieldWall>.ReadOnly walls, int wallCount)
            {
                this.min = min;
                this.max = max;
                this.walls = walls;
                this.wallCount = wallCount;
            }

            internal int WriteWallConstraints(float2 position, float travel,
                ref FixedList512Bytes<OrcaVelocity.Plane> planes)
            {
                int count = 0;
                for (int index = 0; index < wallCount; index++)
                {
                    BattlefieldWall wall = walls[index];
                    float2 lower = wall.Min - UnitRadius - position;
                    float2 upper = position - wall.Max - UnitRadius;
                    float2 gap = math.max(lower, upper);
                    if (math.cmax(gap) >= travel)
                        continue;

                    bool horizontal = gap.x >= gap.y;
                    float2 normal = horizontal
                        ? new float2(lower.x > upper.x ? -1 : 1, 0)
                        : new float2(0, lower.y > upper.y ? -1 : 1);
                    planes.Add(new OrcaVelocity.Plane(normal, -math.max(0, math.cmax(gap) - 0.0001f)));
                    count++;
                }
                return count;
            }

            internal float2 ConstrainMotion(float2 from, float2 to)
            {
                if (CanTraverse(from, to))
                    return to - from;

                var horizontal = new float2(to.x, from.y);
                var vertical = new float2(from.x, to.y);
                bool canMoveX = CanTraverse(from, horizontal);
                bool canMoveY = CanTraverse(from, vertical);
                if (canMoveX && (!canMoveY || math.abs(to.x - from.x) >= math.abs(to.y - from.y)))
                    return horizontal - from;
                return canMoveY ? vertical - from : default;
            }

            private bool CanTraverse(float2 from, float2 to)
            {
                float2 allowedMin = min + UnitRadius;
                float2 allowedMax = max - UnitRadius;
                if (math.any(math.min(from, to) < allowedMin) || math.any(math.max(from, to) > allowedMax))
                    return false;

                float2 delta = to - from;
                for (int index = 0; index < wallCount; index++)
                {
                    BattlefieldWall wall = walls[index];
                    if (IntersectsBox(from, delta, wall.Min - UnitRadius, wall.Max + UnitRadius))
                        return false;
                }
                return true;
            }
        }

        // Intersect the sweep with the wall expanded by the unit radius on both axes.
        private static bool ClipAxis(float start, float delta, float min, float max, ref float enter, ref float exit)
        {
            if (delta == 0)
                return start >= min && start <= max;

            float a = (min - start) / delta;
            float b = (max - start) / delta;
            enter = math.max(enter, math.min(a, b));
            exit = math.min(exit, math.max(a, b));
            return enter <= exit;
        }
    }
}
