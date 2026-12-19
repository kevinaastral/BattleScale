using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal readonly struct BattlefieldMapView
{
	private readonly bool hasBounds;

	private readonly float2 min;

	private readonly float2 max;

	private readonly NativeArray<BattlefieldWall>.ReadOnly walls;
	private readonly float2 clearColumn;

	internal bool HasBounds => hasBounds;

	internal int WallCount => walls.Length;

	public BattlefieldMapView(bool hasBounds, float2 min, float2 max, NativeArray<BattlefieldWall>.ReadOnly walls, float2 clearColumn)
	{
		this.hasBounds = hasBounds;
		this.min = min;
		this.max = max;
		this.walls = walls;
		this.clearColumn = clearColumn;
	}

	internal int WriteWallConstraints(float2 position, float travel, Span<OrcaVelocity.Plane> planes)
	{
		if (position.x - travel > clearColumn.x && position.x + travel < clearColumn.y) return 0;
		int result = 0;
		for (int i = 0; i < walls.Length; i++)
		{
			BattlefieldWall battlefieldWall = walls[i];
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

	internal float2 ConstrainMotion(float2 from, float2 to)
	{
		if (!hasBounds || CanTraverse(from, to))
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

	internal bool CanTraverse(float2 from, float2 to)
	{
		if (!hasBounds)
		{
			return true;
		}
		float2 @float = min + 0.4f;
		float2 float2 = max - 0.4f;
		if (math.any(math.min(from, to) < @float) || math.any(math.max(from, to) > float2))
		{
			return false;
		}
		float left = math.min(from.x, to.x);
		float right = math.max(from.x, to.x);
		if (left > clearColumn.x && right < clearColumn.y) return true;
		float2 displacement = to - from;
		for (int i = 0; i < walls.Length; i++)
		{
			BattlefieldWall battlefieldWall = walls[i];
			if (right < battlefieldWall.Min.x - 0.4f || left > battlefieldWall.Max.x + 0.4f) continue;
			float2 lower = battlefieldWall.Min - 0.4f;
			float2 upper = battlefieldWall.Max + 0.4f;
			if (IntersectsBox(from, displacement, lower, upper))
			{
				return false;
			}
		}
		return true;
	}

	private static bool IntersectsBox(float2 start, float2 displacement, float2 lower, float2 upper)
	{
		float enter = 0f;
		float exit = 1f;
		if (ClipAxis(start.x, displacement.x, lower.x, upper.x, ref enter, ref exit))
		{
			return ClipAxis(start.y, displacement.y, lower.y, upper.y, ref enter, ref exit);
		}
		return false;
	}

	private static bool ClipAxis(float start, float delta, float lower, float upper, ref float enter, ref float exit)
	{
		if (delta == 0f)
		{
			if (start >= lower)
			{
				return start <= upper;
			}
			return false;
		}
		float x = (lower - start) / delta;
		float y = (upper - start) / delta;
		enter = math.max(enter, math.min(x, y));
		exit = math.min(exit, math.max(x, y));
		return enter <= exit;
	}
}
}
