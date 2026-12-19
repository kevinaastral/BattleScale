using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
internal sealed class UnitStore : IDisposable
{
	internal struct Slot
	{
		public int Row;

		public uint Generation;
	}

	internal readonly ProjectileSystem Projectiles;

	private NativeArray<Slot> slots;

	private NativeArray<int> slotByRow;

	private NativeArray<float2> previousPositions;

	private NativeArray<float2> positions;

	private NativeArray<float2> velocities;

	private NativeArray<FormationSlot> formations;

	private NativeArray<UnitKind> kinds;

	private NativeArray<CombatState> combat;

	public int Count { get; private set; }

	public int Capacity => slots.Length;

	public NativeArray<float2>.ReadOnly PreviousPositions => previousPositions.GetSubArray(0, Count).AsReadOnly();

	public NativeArray<float2>.ReadOnly Positions => positions.GetSubArray(0, Count).AsReadOnly();

	public NativeArray<float2>.ReadOnly Velocities => velocities.GetSubArray(0, Count).AsReadOnly();

	public NativeArray<FormationSlot>.ReadOnly Formations => formations.GetSubArray(0, Count).AsReadOnly();

	public NativeArray<UnitKind>.ReadOnly Kinds => kinds.GetSubArray(0, Count).AsReadOnly();

	public NativeArray<CombatState> Combat => combat.GetSubArray(0, Count);

	internal NativeArray<Slot>.ReadOnly Slots => slots.AsReadOnly();

	internal NativeArray<int>.ReadOnly SlotByRow => slotByRow.AsReadOnly();

	public UnitStore(int capacity)
	{
		if (capacity <= 0)
		{
			throw new ArgumentOutOfRangeException("capacity");
		}
		try
		{
			Projectiles = new ProjectileSystem(capacity);
			slots = new NativeArray<Slot>(capacity, Allocator.Persistent);
			slotByRow = new NativeArray<int>(capacity, Allocator.Persistent);
			previousPositions = new NativeArray<float2>(capacity, Allocator.Persistent);
			positions = new NativeArray<float2>(capacity, Allocator.Persistent);
			velocities = new NativeArray<float2>(capacity, Allocator.Persistent);
			formations = new NativeArray<FormationSlot>(capacity, Allocator.Persistent);
			kinds = new NativeArray<UnitKind>(capacity, Allocator.Persistent);
			combat = new NativeArray<CombatState>(capacity, Allocator.Persistent);
			for (int i = 0; i < capacity; i++)
			{
				slots[i] = new Slot
				{
					Row = i,
					Generation = 1u
				};
				slotByRow[i] = i;
			}
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	public bool TryCreate(float2 position, float2 velocity, out EntityId entity, FormationSlot formation = default(FormationSlot), UnitKind kind = UnitKind.Infantry)
	{
		ThrowIfDisposed();
		if (Count == slots.Length)
		{
			entity = default(EntityId);
			return false;
		}
		int num = slotByRow[Count];
		previousPositions[Count] = position;
		positions[Count] = position;
		velocities[Count] = velocity;
		formations[Count] = formation;
		kinds[Count] = kind;
		combat[Count] = new CombatState
		{
			Health = UnitStats.For(kind).Health
		};
		entity = new EntityId(num, slots[num].Generation);
		Count++;
		return true;
	}

	public EntityId GetEntityAtRow(int row)
	{
		int num = slotByRow[row];
		return new EntityId(num, slots[num].Generation);
	}

	public bool TryGetRow(EntityId entity, out int row)
	{
		ThrowIfDisposed();
		if ((uint)entity.Slot < (uint)slots.Length)
		{
			Slot slot = slots[entity.Slot];
			if (slot.Row < Count && slot.Generation == entity.Generation)
			{
				row = slot.Row;
				return true;
			}
		}
		row = -1;
		return false;
	}

	public bool TryRemove(EntityId entity)
	{
		if (!TryGetRow(entity, out var row))
		{
			return false;
		}
		int num = Count - 1;
		Slot value = new Slot
		{
			Row = num,
			Generation = checked(entity.Generation + 1)
		};
		if (row != num)
		{
			int num2 = slotByRow[num];
			Slot value2 = slots[num2];
			value2.Row = row;
			slots[num2] = value2;
			slotByRow[row] = num2;
			previousPositions[row] = previousPositions[num];
			positions[row] = positions[num];
			velocities[row] = velocities[num];
			formations[row] = formations[num];
			kinds[row] = kinds[num];
			combat[row] = combat[num];
		}
		slots[entity.Slot] = value;
		slotByRow[num] = entity.Slot;
		Count = num;
		return true;
	}

	public void CommitMotion(int row, float2 position, float2 velocity)
	{
		previousPositions[row] = positions[row];
		positions[row] = position;
		velocities[row] = velocity;
	}

	public void SetFormationSlot(int row, FormationSlot slot)
	{
		formations[row] = slot;
	}

	private void ThrowIfDisposed()
	{
		if (!slots.IsCreated)
		{
			throw new ObjectDisposedException("UnitStore");
		}
	}

	public void Dispose()
	{
		Projectiles?.Dispose();
		if (formations.IsCreated)
		{
			formations.Dispose();
		}
		if (combat.IsCreated)
		{
			combat.Dispose();
		}
		if (kinds.IsCreated)
		{
			kinds.Dispose();
		}
		if (velocities.IsCreated)
		{
			velocities.Dispose();
		}
		if (positions.IsCreated)
		{
			positions.Dispose();
		}
		if (previousPositions.IsCreated)
		{
			previousPositions.Dispose();
		}
		if (slotByRow.IsCreated)
		{
			slotByRow.Dispose();
		}
		if (slots.IsCreated)
		{
			slots.Dispose();
		}
		Count = 0;
	}
}
}
