using Unity.Mathematics;

namespace BattleScale.Simulation
{
public readonly struct AttackEvent
{
	public readonly float2 Start;

	public readonly float2 End;

	public readonly float Damage;

	public readonly int Team;

	public readonly UnitKind Kind;

	public readonly long AttackerId;

	internal AttackEvent(float2 start, float2 end, float damage, int team, UnitKind kind, long attackerId = 0)
	{
		Start = start;
		End = end;
		Damage = damage;
		Team = team;
		Kind = kind;
		AttackerId = attackerId;
	}
}
}
