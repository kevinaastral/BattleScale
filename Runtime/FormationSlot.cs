using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal readonly struct FormationSlot
{
	public readonly int Squad;

	public readonly float2 Offset;

	public readonly int Member;

	public readonly int Lane;

	public FormationSlot(int squad, float2 offset, int member = 0, int lane = 0)
	{
		Squad = squad;
		Offset = offset;
		Member = member;
		Lane = lane;
	}
}
}
