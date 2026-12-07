using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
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
        private NativeArray<float2> previousPositions;
        private NativeArray<float2> positions;
        private NativeArray<float2> velocities;
        private NativeArray<FormationSlot> formations;
        private NativeArray<UnitKind> kinds;
        private NativeArray<CombatState> combat;
        private long nativePayloadBytes;

        public int Count { get; private set; }
        public NativeArray<float2>.ReadOnly PreviousPositions => previousPositions.GetSubArray(0, Count).AsReadOnly();
        public NativeArray<float2>.ReadOnly Positions => positions.GetSubArray(0, Count).AsReadOnly();
        public NativeArray<float2>.ReadOnly Velocities => velocities.GetSubArray(0, Count).AsReadOnly();
        public NativeArray<FormationSlot>.ReadOnly Formations => formations.GetSubArray(0, Count).AsReadOnly();
        public NativeArray<UnitKind>.ReadOnly Kinds => kinds.GetSubArray(0, Count).AsReadOnly();
        public NativeArray<CombatState> Combat => combat.GetSubArray(0, Count);
        public long NativePayloadBytes => nativePayloadBytes;

        public UnitStore(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            try
            {
                slots = new NativeArray<Slot>(capacity, Allocator.Persistent);
                slotByRow = new NativeArray<int>(capacity, Allocator.Persistent);
                previousPositions = new NativeArray<float2>(capacity, Allocator.Persistent);
                positions = new NativeArray<float2>(capacity, Allocator.Persistent);
                velocities = new NativeArray<float2>(capacity, Allocator.Persistent);
                formations = new NativeArray<FormationSlot>(capacity, Allocator.Persistent);
                kinds = new NativeArray<UnitKind>(capacity, Allocator.Persistent);
                combat = new NativeArray<CombatState>(capacity, Allocator.Persistent);
                nativePayloadBytes =
                    (long)slots.Length * UnsafeUtility.SizeOf<Slot>() +
                    (long)slotByRow.Length * UnsafeUtility.SizeOf<int>() +
                    (long)previousPositions.Length * UnsafeUtility.SizeOf<float2>() +
                    (long)positions.Length * UnsafeUtility.SizeOf<float2>() +
                    (long)velocities.Length * UnsafeUtility.SizeOf<float2>() +
                    (long)formations.Length * UnsafeUtility.SizeOf<FormationSlot>() +
                    (long)kinds.Length * UnsafeUtility.SizeOf<UnitKind>() +
                    (long)combat.Length * UnsafeUtility.SizeOf<CombatState>();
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

        public bool TryCreate(float2 position, float2 velocity, out EntityId entity,
            FormationSlot formation = default, UnitKind kind = UnitKind.Infantry)
        {
            ThrowIfDisposed();
            if (Count == slots.Length)
            {
                entity = default;
                return false;
            }

            int slot = slotByRow[Count];
            previousPositions[Count] = position;
            positions[Count] = position;
            velocities[Count] = velocity;
            formations[Count] = formation;
            kinds[Count] = kind;
            combat[Count] = new CombatState { Health = UnitStats.For(kind).Health };
            entity = new EntityId(slot, slots[slot].Generation);
            Count++;
            return true;
        }

        public EntityId GetEntityAtRow(int row)
        {
            int slot = slotByRow[row];
            return new EntityId(slot, slots[slot].Generation);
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
                previousPositions[row] = previousPositions[last];
                positions[row] = positions[last];
                velocities[row] = velocities[last];
                formations[row] = formations[last];
                kinds[row] = kinds[last];
                combat[row] = combat[last];
            }

            slots[entity.Slot] = freed;
            slotByRow[last] = entity.Slot;
            Count = last;
            return true;
        }

        public void CommitMotion(int row, float2 position, float2 velocity)
        {
            previousPositions[row] = positions[row];
            positions[row] = position;
            velocities[row] = velocity;
        }

        public void SetFormationSlot(int row, FormationSlot slot) => formations[row] = slot;

        private void ThrowIfDisposed()
        {
            if (!slots.IsCreated)
                throw new ObjectDisposedException(nameof(UnitStore));
        }

        public void Dispose()
        {
            if (formations.IsCreated) formations.Dispose();
            if (combat.IsCreated) combat.Dispose();
            if (kinds.IsCreated) kinds.Dispose();
            if (velocities.IsCreated) velocities.Dispose();
            if (positions.IsCreated) positions.Dispose();
            if (previousPositions.IsCreated) previousPositions.Dispose();
            if (slotByRow.IsCreated) slotByRow.Dispose();
            if (slots.IsCreated) slots.Dispose();
            Count = 0;
            nativePayloadBytes = 0;
        }
    }
}
