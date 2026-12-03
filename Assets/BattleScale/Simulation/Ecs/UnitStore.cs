using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Simulation
{
    internal sealed class UnitStore : IDisposable
    {
        private struct Slot
        {
            public int Row;
            public uint Generation;
        }

        private NativeArray<Slot> slots;
        // The prefix contains live slots. The suffix doubles as the free list.
        private NativeArray<int> slotByRow;
        private NativeArray<float2> positions;
        private NativeArray<float2> velocities;

        public int Count { get; private set; }
        public NativeArray<float2>.ReadOnly Positions => positions.GetSubArray(0, Count).AsReadOnly();
        public NativeArray<float2>.ReadOnly Velocities => velocities.GetSubArray(0, Count).AsReadOnly();

        public UnitStore(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            try
            {
                slots = new NativeArray<Slot>(capacity, Allocator.Persistent);
                slotByRow = new NativeArray<int>(capacity, Allocator.Persistent);
                positions = new NativeArray<float2>(capacity, Allocator.Persistent);
                velocities = new NativeArray<float2>(capacity, Allocator.Persistent);
                for (int i = 0; i < capacity; i++)
                {
                    slots[i] = new Slot { Row = i, Generation = 1 };
                    slotByRow[i] = i;
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public bool TryCreate(float2 position, float2 velocity, out EntityId entity)
        {
            ThrowIfDisposed();
            if (Count == slots.Length)
            {
                entity = default;
                return false;
            }

            int slot = slotByRow[Count];
            positions[Count] = position;
            velocities[Count] = velocity;
            entity = new EntityId(slot, slots[slot].Generation);
            Count++;
            return true;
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
            if (!TryGetRow(entity, out int row))
                return false;

            int last = Count - 1;
            Slot freed = new Slot { Row = last, Generation = checked(entity.Generation + 1) };
            if (row != last)
            {
                int movedId = slotByRow[last];
                Slot moved = slots[movedId];
                moved.Row = row;
                slots[movedId] = moved;
                slotByRow[row] = movedId;
                positions[row] = positions[last];
                velocities[row] = velocities[last];
            }

            slots[entity.Slot] = freed;
            slotByRow[last] = entity.Slot;
            Count = last;
            return true;
        }

        private void ThrowIfDisposed()
        {
            if (!slots.IsCreated)
                throw new ObjectDisposedException(nameof(UnitStore));
        }

        public void Dispose()
        {
            if (velocities.IsCreated) velocities.Dispose();
            if (positions.IsCreated) positions.Dispose();
            if (slotByRow.IsCreated) slotByRow.Dispose();
            if (slots.IsCreated) slots.Dispose();
            Count = 0;
        }
    }
}
