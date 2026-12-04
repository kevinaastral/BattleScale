using System;
using BattleScale.Simulation;
using NUnit.Framework;
using Unity.Mathematics;

namespace BattleScale.Tests
{
    public class UnitStoreTests
    {
        [Test]
        public void FullStorePreservesExistingData()
        {
            using var store = new UnitStore(1);
            Assert.That(store.TryCreate(new float2(1, 2), new float2(3, 4), out var first), Is.True);
            Assert.That(store.TryCreate(default, default, out var rejected), Is.False);
            Assert.That(store.TryGetRow(rejected, out _), Is.False);
            Assert.That(store.TryGetRow(first, out int row), Is.True);
            Assert.That(store.Positions[row], Is.EqualTo(new float2(1, 2)));
            Assert.That(store.Velocities[row], Is.EqualTo(new float2(3, 4)));
            Assert.That(store.Count, Is.EqualTo(1));
        }

        [Test]
        public void RemovingMiddleRowMovesEveryColumnAndReusesSlotWithNewGeneration()
        {
            using var store = new UnitStore(3);
            store.TryCreate(default, default, out var first);
            store.TryCreate(default, default, out var middle);
            store.TryCreate(new float2(4, 6), default, out var last, new FormationSlot(2, new float2(3, 4)), UnitKind.Archer);
            store.CommitMotion(2, new float2(5, 6), new float2(7, 8));
            var combat = store.Combat;
            combat[2] = new CombatState { Health = 37, CooldownTicks = 9, Target = first };

            Assert.That(store.TryRemove(middle), Is.True);
            Assert.That(store.TryGetRow(last, out int row), Is.True);
            Assert.That(row, Is.EqualTo(1));
            Assert.That(store.Positions[row], Is.EqualTo(new float2(5, 6)));
            Assert.That(store.PreviousPositions[row], Is.EqualTo(new float2(4, 6)));
            Assert.That(store.Velocities[row], Is.EqualTo(new float2(7, 8)));
            Assert.That(store.Formations[row].Squad, Is.EqualTo(2));
            Assert.That(store.Formations[row].Offset, Is.EqualTo(new float2(3, 4)));
            Assert.That(store.Kinds[row], Is.EqualTo(UnitKind.Archer));
            Assert.That(store.Combat[row].Health, Is.EqualTo(37));
            Assert.That(store.Combat[row].CooldownTicks, Is.EqualTo(9));
            Assert.That(store.Combat[row].Target, Is.EqualTo(first));
            Assert.That(store.Positions.Length, Is.EqualTo(2));

            Assert.That(store.TryCreate(default, default, out var replacement), Is.True);
            Assert.That(replacement.Slot, Is.EqualTo(middle.Slot));
            Assert.That(replacement.Generation, Is.Not.EqualTo(middle.Generation));
            Assert.That(store.TryRemove(middle), Is.False);
            Assert.That(store.TryGetRow(replacement, out _), Is.True);
            Assert.That(store.TryGetRow(first, out _), Is.True);
        }

        [Test]
        public void PendingRemovalsResolveHandlesAfterEarlierMoves()
        {
            using var store = new UnitStore(3);
            store.TryCreate(default, default, out var first);
            store.TryCreate(default, default, out var second);
            store.TryCreate(default, default, out var third);
            foreach (var id in new[] { first, third, second })
                Assert.That(store.TryRemove(id), Is.True);

            Assert.That(store.Count, Is.Zero);
            Assert.That(store.TryRemove(second), Is.False);
            Assert.That(store.TryGetRow(new EntityId(-1, 1), out _), Is.False);
        }

        [Test]
        public void DisposeIsRepeatableAndClosesTheStore()
        {
            using var store = new UnitStore(1);
            store.Dispose();
            Assert.Throws<ObjectDisposedException>(() => store.TryCreate(default, default, out _));
        }
    }
}
