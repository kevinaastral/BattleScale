using Unity.Mathematics;

namespace BattleScale.Simulation
{
public readonly struct SquadSpawn
{
	public readonly int Team;

	public readonly float2 Center;

	public readonly int MemberCount;

	public readonly int Columns;

	public readonly float Spacing;

	public readonly UnitKind Kind;

	internal float2 HalfExtents => new float2(math.min(Columns, MemberCount) - 1, (MemberCount - 1) / Columns) * (Spacing * 0.5f);

	public SquadSpawn(int team, float2 center, int memberCount, int columns, float spacing, UnitKind kind = UnitKind.Infantry)
	{
		Team = team;
		Center = center;
		MemberCount = memberCount;
		Columns = columns;
		Spacing = spacing;
		Kind = kind;
	}

	internal float2 OffsetAt(int memberIndex)
	{
		int num = (MemberCount - 1) / Columns + 1;
		int num2 = memberIndex / Columns;
		int num3 = math.min(Columns, MemberCount - num2 * Columns);
		return new float2((float)(memberIndex % Columns) - (float)(num3 - 1) * 0.5f, (float)num2 - (float)(num - 1) * 0.5f) * Spacing;
	}
}
}
