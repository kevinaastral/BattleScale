using Unity.Mathematics;

namespace BattleScale.Simulation
{
    public enum BattleOutcome
    {
        NotStarted,
        Ongoing,
        Team0Wins,
        Team1Wins,
        Draw
    }

    public readonly struct AttackEvent
    {
        public readonly float2 Start;
        public readonly float2 End;
        public readonly float Damage;
        public readonly int Team;
        public readonly UnitKind Kind;

        internal AttackEvent(float2 start, float2 end, float damage, int team, UnitKind kind)
        {
            Start = start;
            End = end;
            Damage = damage;
            Team = team;
            Kind = kind;
        }
    }

    internal struct CombatState
    {
        public EntityId Target;
        public float Health;
        public int CooldownTicks;
        public int TargetSearchDelayTicks;
    }

    internal readonly struct UnitStats
    {
        public readonly float Health;
        public readonly float Damage;
        public readonly float Range;
        public readonly int CooldownTicks;
        public readonly float SightRange;

        private UnitStats(float health, float damage, float range, int cooldownTicks, float sightRange)
        {
            Health = health;
            Damage = damage;
            Range = range;
            CooldownTicks = cooldownTicks;
            SightRange = sightRange;
        }

        public static UnitStats For(UnitKind kind) => kind switch
        {
            UnitKind.Infantry => new UnitStats(100, 20, 1.4f, 16, 32),
            UnitKind.Archer => new UnitStats(60, 15, 8, 24, 32),
            _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
        };
    }
}
