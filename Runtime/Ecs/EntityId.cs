using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("BattleScale.Tests")]

namespace BattleScale.Simulation
{
    // Valid only in the store that issued it.
    internal readonly struct EntityId
    {
        public readonly int Slot;
        public readonly uint Generation;

        public EntityId(int slot, uint generation)
        {
            Slot = slot;
            Generation = generation;
        }
    }
}
