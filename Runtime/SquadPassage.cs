using System;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal sealed class SquadPassage
{
	private enum Phase
	{
		Approach,
		Passage,
		Departure,
		Complete
	}

	private const float SampleStep = 0.25f;

	private const float ArrivalTolerance = 0.0001f;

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

	private float Length => distances[distances.Length - 1];

	public bool IsComplete => phase == Phase.Complete;

	public bool RequiresPassage => requiresPassage;

	public bool IsInFormation => phase != Phase.Passage;

	public bool IsDeparting
	{
		get
		{
			if (phase == Phase.Departure)
			{
				return requiresPassage;
			}
			return false;
		}
	}

	public bool IsAtMarchLimit => march == ((phase == Phase.Approach) ? approachEnd : Length);

	public float2 Center => PointAt(march);

	public ReadOnlySpan<float2> Points => points;

	public SquadPassage(float2[] points, SquadSpawn formation, BattlefieldMap map)
	{
		this.points = points;
		this.formation = formation;
		spacing = formation.Spacing;
		distances = new float[points.Length];
		for (int i = 1; i < points.Length; i++)
		{
			distances[i] = distances[i - 1] + math.distance(points[i - 1], points[i]);
		}
		float num = FindMarchLimit(0f, 1, formation, map);
		float num2 = FindMarchLimit(Length, -1, formation, map);
		requiresPassage = num < num2;
		if (!requiresPassage)
		{
			phase = Phase.Departure;
		}
		approachEnd = math.max(0f, num - 2f);
		departureStart = math.min(Length, num2 + 2f);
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
		(float, int)[] array = new(float, int)[formation.MemberCount];
		(float, int)[] array2 = new(float, int)[formation.MemberCount];
		float2 y = PointAt(entrance) - PointAt(approachEnd);
		float2 y2 = PointAt(exit) - PointAt(departureStart);
		for (int j = 0; j < array.Length; j++)
		{
			array[j] = (math.distancesq(formation.OffsetAt(j), y), j);
			array2[j] = (0f - math.distancesq(formation.OffsetAt(j), y2), j);
		}
		Array.Sort(array);
		Array.Sort(array2);
		for (int k = 0; k < array.Length; k++)
		{
			predecessor[array[k].Item2] = ((k == 0) ? (-1) : array[k - 1].Item2);
			rank[array[k].Item2] = k;
			exitSlots[array[k].Item2] = array2[k].Item2;
		}
	}

	public FormationSlot ReformedSlot(FormationSlot slot)
	{
		int num = exitSlots[slot.Member];
		return new FormationSlot(slot.Squad, formation.OffsetAt(num), num);
	}

	public float2 LookAhead(float distance)
	{
		float x = ((phase == Phase.Approach) ? approachEnd : Length);
		return PointAt(math.min(x, Forward(march, distance)));
	}

	public bool IntersectsRemainingCorridor(float2 min, float2 max)
	{
		float2 @float = Center;
		for (int i = ((march < Length) ? SegmentEnd(march) : points.Length); i < points.Length; i++)
		{
			float2 float2 = points[i];
			if (BattlefieldMap.IntersectsBox(@float, float2 - @float, min, max))
			{
				return true;
			}
			@float = float2;
		}
		return math.all((@float >= min) & (@float <= max));
	}

	public void Advance(float maxTravel, bool formationReady, bool flexible, bool canEnter = true)
	{
		if (!formationReady && (!flexible || IsAtMarchLimit))
		{
			return;
		}
		if (phase == Phase.Approach)
		{
			if (march < approachEnd)
			{
				march = math.min(approachEnd, Forward(march, maxTravel));
			}
			else if (canEnter)
			{
				phase = Phase.Passage;
			}
		}
		else if (phase == Phase.Departure)
		{
			if (march == Length)
			{
				phase = Phase.Complete;
			}
			else
			{
				march = Forward(march, maxTravel);
			}
		}
	}

	public float2 Target(int member, float2 offset, float maxTravel)
	{
		if (IsInFormation)
		{
			return Center + offset;
		}
		float num = progress[member];
		planned[member] = num;
		if (num < 0f)
		{
			int num2 = predecessor[member];
			int num3 = rank[member] - entered;
			float2 @float = PointAt(entrance);
			if (num3 == 0 && (num2 < 0 || progress[num2] >= math.min(entrance + spacing, exit)))
			{
				planned[member] = entrance;
				return @float;
			}
			float2 float2 = PointAt(approachEnd) + offset;
			if (num3 > 2)
			{
				return float2;
			}
			return MoveTowards(@float, float2, (float)(num3 + 1) * spacing);
		}
		if (num < exit)
		{
			int num4 = predecessor[member];
			float y = ((num4 < 0 || progress[num4] >= exit) ? exit : (progress[num4] - spacing));
			if (planned[member] <= num)
			{
				planned[member] = math.clamp(Forward(num, maxTravel), num, math.max(num, y));
			}
			return PointAt(planned[member]);
		}
		planned[member] = float.PositiveInfinity;
		return PointAt(departureStart) + formation.OffsetAt(exitSlots[member]);
	}

	public void CommitMember(int member, float2 position, float2 target)
	{
		if (phase != Phase.Passage || planned[member] == progress[member])
		{
			return;
		}
		float num = planned[member];
		if (math.distancesq(position, target) > 9.999999E-09f)
		{
			if (!math.isfinite(num) || num < 0f)
			{
				return;
			}
			num = ReachedLaneDistance(position, num);
			if (num < planned[member])
			{
				return;
			}
		}
		if (progress[member] < 0f)
		{
			entered++;
		}
		if (progress[member] < exit && num >= exit)
		{
			cleared++;
		}
		progress[member] = num;
	}

	private float ReachedLaneDistance(float2 position, float distance)
	{
		if (distance >= Length)
		{
			return -1f;
		}
		int num = SegmentEnd(distance);
		float2 @float = PointAt(distance);
		float2 float2 = math.normalizesafe(points[num] - @float);
		float num2 = math.dot(position - @float, float2);
		if (num2 < 0f || math.distancesq(position, @float + num2 * float2) > 0.16000001f)
		{
			return -1f;
		}
		return math.min(math.min(exit, distances[num]), distance + num2);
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
		float num = start;
		while (true)
		{
			float num2 = ((direction > 0) ? Forward(num, 0.25f) : Backward(num, 0.25f));
			if (num2 == num || !CanMoveFormation(PointAt(num), PointAt(num2), formation, map))
			{
				break;
			}
			num = num2;
		}
		return num;
	}

	private float FindMergePoint(float start, float middle, int direction, SquadSpawn formation, BattlefieldMap map)
	{
		float num = start;
		float2 @float = PointAt(start);
		while (num != middle)
		{
			float num2 = ((direction > 0) ? math.min(middle, num + 0.25f) : math.max(middle, num - 0.25f));
			float2 to = PointAt(num2);
			for (int i = 0; i < formation.MemberCount; i++)
			{
				if (!map.CanTraverse(@float + formation.OffsetAt(i), to))
				{
					return num;
				}
			}
			num = num2;
		}
		return num;
	}

	private static bool CanMoveFormation(float2 from, float2 to, SquadSpawn formation, BattlefieldMap map)
	{
		for (int i = 0; i < formation.MemberCount; i++)
		{
			float2 @float = formation.OffsetAt(i);
			if (!map.CanTraverse(from + @float, to + @float))
			{
				return false;
			}
		}
		return true;
	}

	private float Forward(float distance, float step)
	{
		if (distance >= Length)
		{
			return Length;
		}
		return math.min(distances[SegmentEnd(distance)], distance + step);
	}

	private float Backward(float distance, float step)
	{
		if (distance <= 0f)
		{
			return 0f;
		}
		int num = Array.BinarySearch(distances, distance);
		int num2 = ((num >= 0) ? (num - 1) : (~num - 1));
		return math.max(distances[num2], distance - step);
	}

	private int SegmentEnd(float distance)
	{
		int num = Array.BinarySearch(distances, distance);
		if (num >= 0)
		{
			return num + 1;
		}
		return ~num;
	}

	private float2 PointAt(float distance)
	{
		if (distance >= Length)
		{
			return points[points.Length - 1];
		}
		int num = SegmentEnd(distance);
		float t = (distance - distances[num - 1]) / (distances[num] - distances[num - 1]);
		return math.lerp(points[num - 1], points[num], t);
	}

	internal static float2 MoveTowards(float2 from, float2 to, float limit)
	{
		float2 @float = to - from;
		float num = math.length(@float);
		if (!(num > limit))
		{
			return to;
		}
		return from + @float / num * limit;
	}
}
}
