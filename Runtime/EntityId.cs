namespace BattleScale.Simulation
{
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
