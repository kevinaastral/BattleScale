using System;

namespace BattleScale.Simulation
{
internal readonly struct UnitStats
{
	public readonly float Health;

	public readonly float Armor;

	public readonly float Damage;

	public readonly float Range;

	public readonly int CooldownTicks;

	public readonly float SightRange;

	private UnitStats(float health, float armor, float damage, float range, int cooldownTicks, float sightRange)
	{
		Health = health;
		Armor = armor;
		Damage = damage;
		Range = range;
		CooldownTicks = cooldownTicks;
		SightRange = sightRange;
	}

	public static UnitStats For(UnitKind kind)
	{
		return kind switch
		{
			UnitKind.Infantry => new UnitStats(100f, 0f, 20f, 1.4f, 16, 32f), 
			UnitKind.Archer => new UnitStats(60f, 0f, 15f, 32f, 24, 80f),
			UnitKind.Guardian => new UnitStats(180f, 6f, 24f, 1.4f, 20, 32f), 
			_ => throw new ArgumentOutOfRangeException("kind"), 
		};
	}
}
}
