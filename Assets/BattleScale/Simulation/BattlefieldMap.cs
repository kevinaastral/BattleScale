using System;
using Unity.Mathematics;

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
                float enter = 0;
                float exit = 1;
                if (ClipAxis(from.x, delta.x, lower.x, upper.x, ref enter, ref exit) &&
                    ClipAxis(from.y, delta.y, lower.y, upper.y, ref enter, ref exit))
                    return false;
            }

            return true;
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
