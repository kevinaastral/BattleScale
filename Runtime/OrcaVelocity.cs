using System;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal static class OrcaVelocity
{
	internal struct SolveMetrics
	{
		public long DirectSolves;

		public long Fallbacks;

		public long TrySolveCalls;
	}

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

	private const float Epsilon = 1E-06f;

	public static Plane AgentConstraint(float2 separation, float2 selfVelocity, float2 otherVelocity, float combinedRadius, float horizon, float responsibility = 0.5f)
	{
		float2 @float = selfVelocity - otherVelocity;
		float num = math.lengthsq(separation);
		float num2 = combinedRadius * combinedRadius;
		float num3 = ((num > num2) ? (1f / horizon) : 1f);
		float2 float2 = @float - num3 * separation;
		float num4 = math.dot(float2, separation);
		float2 float3;
		float2 float4;
		if (num <= num2 || (num4 < 0f && num4 * num4 > num2 * math.lengthsq(float2)))
		{
			float num5 = math.length(float2);
			float3 = ((num5 > 1E-06f) ? (float2 / num5) : math.normalizesafe(-separation, new float2(1f, 0f)));
			float4 = (combinedRadius * num3 - num5) * float3;
		}
		else
		{
			float num6 = math.sqrt(math.max(0f, num - num2));
			float2 float5 = LeftOf(separation);
			float2 float6 = ((Cross(separation, float2) > 0f) ? ((num6 * separation + combinedRadius * float5) / num) : (((0f - num6) * separation + combinedRadius * float5) / num));
			float3 = LeftOf(float6);
			float4 = math.dot(@float, float6) * float6 - @float;
		}
		return new Plane(float3, math.dot(float3, selfVelocity + responsibility * float4));
	}

	public static float2 Solve(ReadOnlySpan<Plane> constraints, float2 preferred, float speed, int fixedConstraints = 0)
	{
		if (TrySolve(constraints, preferred, speed, fixedConstraints, 0f, out var result))
		{
			return result;
		}
		float num = 0f;
		float num2 = 0f;
		ReadOnlySpan<Plane> readOnlySpan = constraints;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			Plane plane = readOnlySpan[i];
			num2 = math.max(num2, plane.Minimum);
		}
		TrySolve(constraints, preferred, speed, fixedConstraints, num2, out result);
		for (int j = 0; j < 16; j++)
		{
			float num3 = (num + num2) * 0.5f;
			if (TrySolve(constraints, preferred, speed, fixedConstraints, num3, out var result2))
			{
				num2 = num3;
				result = result2;
			}
			else
			{
				num = num3;
			}
		}
		return result;
	}

	internal static float2 Solve(ReadOnlySpan<Plane> constraints, float2 preferred, float speed, int fixedConstraints, ref SolveMetrics metrics)
	{
		metrics.TrySolveCalls++;
		if (TrySolve(constraints, preferred, speed, fixedConstraints, 0f, out var result))
		{
			metrics.DirectSolves++;
			return result;
		}
		metrics.Fallbacks++;
		float num = 0f;
		float num2 = 0f;
		ReadOnlySpan<Plane> readOnlySpan = constraints;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			Plane plane = readOnlySpan[i];
			num2 = math.max(num2, plane.Minimum);
		}
		metrics.TrySolveCalls++;
		TrySolve(constraints, preferred, speed, fixedConstraints, num2, out result);
		for (int j = 0; j < 16; j++)
		{
			float num3 = (num + num2) * 0.5f;
			metrics.TrySolveCalls++;
			if (TrySolve(constraints, preferred, speed, fixedConstraints, num3, out var result2))
			{
				num2 = num3;
				result = result2;
			}
			else
			{
				num = num3;
			}
		}
		return result;
	}

	private static bool TrySolve(ReadOnlySpan<Plane> planes, float2 preferred, float speed, int fixedConstraints, float slack, out float2 result)
	{
		result = ((math.lengthsq(preferred) > speed * speed) ? (math.normalizesafe(preferred) * speed) : preferred);
		for (int i = 0; i < planes.Length; i++)
		{
			Plane plane = planes[i];
			float num = plane.Minimum - ((i < fixedConstraints) ? 0f : slack);
			if (math.dot(plane.Normal, result) >= num - 1E-06f)
			{
				continue;
			}
			float num2 = speed * speed - num * num;
			if (num2 < -1E-06f)
			{
				return false;
			}
			float2 @float = plane.Normal * num;
			float2 float2 = LeftOf(plane.Normal);
			float num3 = 0f - math.sqrt(math.max(0f, num2));
			float num4 = 0f - num3;
			for (int j = 0; j < i; j++)
			{
				Plane plane2 = planes[j];
				float num5 = math.dot(plane2.Normal, float2);
				float num6 = plane2.Minimum - ((j < fixedConstraints) ? 0f : slack) - math.dot(plane2.Normal, @float);
				if (num5 > 1E-06f)
				{
					num3 = math.max(num3, num6 / num5);
				}
				else if (num5 < -1E-06f)
				{
					num4 = math.min(num4, num6 / num5);
				}
				else if (num6 > 1E-06f)
				{
					return false;
				}
			}
			if (num3 > num4)
			{
				return false;
			}
			result = @float + float2 * math.clamp(math.dot(preferred - @float, float2), num3, num4);
		}
		return true;
	}

	private static float2 LeftOf(float2 vector)
	{
		return new float2(0f - vector.y, vector.x);
	}

	private static float Cross(float2 a, float2 b)
	{
		return a.x * b.y - a.y * b.x;
	}
}
}
