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
		{
			throw new ArgumentException("A wall requires finite, ordered bounds.");
		}
		Min = min;
		Max = max;
	}
}
}
