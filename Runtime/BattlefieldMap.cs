using System;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
public sealed class BattlefieldMap
{
	public const float UnitRadius = 0.4f;

	public readonly float2 Min;

	public readonly float2 Max;

	private readonly BattlefieldWall[] walls;
	private readonly float clearMinX;
	private readonly float clearMaxX;

	internal float2 ClearColumn => new float2(clearMinX, clearMaxX);

	public ReadOnlySpan<BattlefieldWall> Walls => walls;

	public BattlefieldMap(float2 min, float2 max, params BattlefieldWall[] walls)
	{
		if (!math.all(math.isfinite(min)) || !math.all(math.isfinite(max)) || math.any(max - min < 0.8f))
		{
			throw new ArgumentException("A battlefield requires finite bounds with room for a unit.");
		}
		Min = min;
		Max = max;
		this.walls = (BattlefieldWall[])walls.Clone();
		// Largest wall-free X interval around the field center, including unit clearance.
		float center = (min.x + max.x) * 0.5f;
		clearMinX = min.x;
		clearMaxX = max.x;
		foreach (var wall in walls)
		{
			if (wall.Min.x <= center) clearMinX = math.max(clearMinX, wall.Max.x + UnitRadius);
			if (wall.Max.x >= center) clearMaxX = math.min(clearMaxX, wall.Min.x - UnitRadius);
		}
	}

	internal int WriteWallConstraints(float2 position, float travel, Span<OrcaVelocity.Plane> planes)
	{
		int result = 0;
		BattlefieldWall[] array = walls;
		for (int i = 0; i < array.Length; i++)
		{
			BattlefieldWall battlefieldWall = array[i];
			float2 x = battlefieldWall.Min - 0.4f - position;
			float2 y = position - battlefieldWall.Max - 0.4f;
			float2 x2 = math.max(x, y);
			if (!(math.cmax(x2) >= travel))
			{
				float2 normal = ((x2.x >= x2.y) ? new float2((!(x.x > y.x)) ? 1 : (-1), 0f) : new float2(0f, (!(x.y > y.y)) ? 1 : (-1)));
				planes[result++] = new OrcaVelocity.Plane(normal, 0f - math.max(0f, math.cmax(x2) - 0.0001f));
			}
		}
		return result;
	}

	internal bool CanTraverse(float2 from, float2 to)
	{
		float2 @float = Min + 0.4f;
		float2 float2 = Max - 0.4f;
		if (math.any(math.min(from, to) < @float) || math.any(math.max(from, to) > float2))
		{
			return false;
		}
		float left = math.min(from.x, to.x);
		float right = math.max(from.x, to.x);
		if (left > clearMinX && right < clearMaxX) return true;
		float2 displacement = to - from;
		BattlefieldWall[] array = walls;
		for (int i = 0; i < array.Length; i++)
		{
			BattlefieldWall battlefieldWall = array[i];
			if (right < battlefieldWall.Min.x - UnitRadius || left > battlefieldWall.Max.x + UnitRadius) continue;
			float2 min = battlefieldWall.Min - 0.4f;
			float2 max = battlefieldWall.Max + 0.4f;
			if (IntersectsBox(from, displacement, min, max))
			{
				return false;
			}
		}
		return true;
	}

	internal static bool IntersectsBox(float2 start, float2 displacement, float2 min, float2 max)
	{
		float enter = 0f;
		float exit = 1f;
		if (ClipAxis(start.x, displacement.x, min.x, max.x, ref enter, ref exit))
		{
			return ClipAxis(start.y, displacement.y, min.y, max.y, ref enter, ref exit);
		}
		return false;
	}

	internal float2 ConstrainMotion(float2 from, float2 to)
	{
		if (CanTraverse(from, to))
		{
			return to - from;
		}
		float2 @float = new float2(to.x, from.y);
		float2 float2 = new float2(from.x, to.y);
		bool num = CanTraverse(from, @float);
		bool flag = CanTraverse(from, float2);
		if (num && (!flag || math.abs(to.x - from.x) >= math.abs(to.y - from.y)))
		{
			return @float - from;
		}
		if (!flag)
		{
			return default(float2);
		}
		return float2 - from;
	}

	private static bool ClipAxis(float start, float delta, float min, float max, ref float enter, ref float exit)
	{
		if (delta == 0f)
		{
			if (start >= min)
			{
				return start <= max;
			}
			return false;
		}
		float x = (min - start) / delta;
		float y = (max - start) / delta;
		enter = math.max(enter, math.min(x, y));
		exit = math.min(exit, math.max(x, y));
		return enter <= exit;
	}
}
}
