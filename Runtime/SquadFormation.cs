using Unity.Mathematics;

namespace BattleScale.Simulation
{
    public enum UnitKind
    {
        Infantry,
        Archer,
        Guardian
    }

    public readonly struct SquadSpawn
    {
        public readonly int Team;
        public readonly float2 Center;
        public readonly int MemberCount;
        public readonly int Columns;
        public readonly float Spacing;
        public readonly UnitKind Kind;

        public SquadSpawn(int team, float2 center, int memberCount, int columns, float spacing,
            UnitKind kind = UnitKind.Infantry)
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
            int rows = (MemberCount - 1) / Columns + 1;
            int row = memberIndex / Columns;
            int rowWidth = math.min(Columns, MemberCount - row * Columns);
            return new float2(memberIndex % Columns - (rowWidth - 1) * 0.5f,
                row - (rows - 1) * 0.5f) * Spacing;
        }

        internal float2 HalfExtents => new float2(math.min(Columns, MemberCount) - 1,
            (MemberCount - 1) / Columns) * (Spacing * 0.5f);
    }

    internal readonly struct FormationSlot
    {
        public readonly int Squad;
        public readonly float2 Offset;
        public readonly int Member;

        public FormationSlot(int squad, float2 offset, int member = 0)
        {
            Squad = squad;
            Offset = offset;
            Member = member;
        }
    }
}
