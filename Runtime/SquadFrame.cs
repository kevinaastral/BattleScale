using Unity.Mathematics;

namespace BattleScale.Simulation
{
public readonly struct SquadFrame
{
	public readonly int Team;

	public readonly float2 Center;

	public readonly float2 Destination;

	public readonly MoveOrderStatus MoveOrder;

	public readonly FormationMotion FormationMotion;

	internal SquadFrame(int team, float2 center, float2 destination, MoveOrderStatus moveOrder = MoveOrderStatus.None, FormationMotion formationMotion = FormationMotion.Holding)
	{
		Team = team;
		Center = center;
		Destination = destination;
		MoveOrder = moveOrder;
		FormationMotion = formationMotion;
	}
}
}
