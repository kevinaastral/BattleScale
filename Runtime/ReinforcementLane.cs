using Unity.Mathematics;

namespace BattleScale.Simulation
{
    // Horizontal approach. The entry and exit bracket the physical gate.
    public readonly struct ReinforcementLane
    {
        public readonly int Squad;
        public readonly float2 Spawn;
        public readonly float EntryX;
        public readonly float ExitX;
        public readonly float MergeX;

        public ReinforcementLane(int squad, float2 spawn, float entryX, float exitX, float? mergeX = null)
        {
            Squad = squad;
            Spawn = spawn;
            EntryX = entryX;
            ExitX = exitX;
            MergeX = mergeX ?? (exitX - math.sign(spawn.x - exitX) * 8f);
        }

        internal float2 Target(float2 position, float2 offset)
        {
            float sign = math.sign(Spawn.x - ExitX);
            float approach = (position.x - EntryX) * sign;
            float beyond = (ExitX - position.x) * sign;
            float release = (ExitX - MergeX) * sign;
            // Keep the narrow columns through the rear ranks, then open them for the final approach.
            float spread = math.saturate(math.max(approach - 2f, beyond - (release - 8f)) / 8f);
            float lateral = Spawn.y + offset.y * math.lerp(0.47f, 1f, spread);
            float x = approach > 0 && math.abs(position.y - Spawn.y) > 1.35f
                ? EntryX : position.x - sign * 3f;
            return new float2(x, lateral);
        }
    }
}
