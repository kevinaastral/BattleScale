using Unity.Mathematics;

namespace BattleScale.Simulation
{
public readonly struct KillEvent
{
	public readonly int KillerTeam;

	public readonly int VictimTeam;

	public readonly UnitKind VictimKind;

	public readonly float2 Position;

	public readonly long VictimId;

	internal KillEvent(int killerTeam, int victimTeam, UnitKind victimKind, float2 position, long victimId)
	{
		KillerTeam = killerTeam;
		VictimTeam = victimTeam;
		VictimKind = victimKind;
		Position = position;
		VictimId = victimId;
	}
}
}
