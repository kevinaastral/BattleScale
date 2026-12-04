using System.Collections.Generic;
using BattleScale.Simulation;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BattleScale.Tests
{
    public class UnitSpatialGridTests
    {
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(8)]
        public void RandomQueriesMatchFullScan(int cellWidth)
        {
            const int count = 1000;
            var values = new float2[count];
            var random = new Random(45647u);
            for (int row = 0; row < count; row++)
                values[row] = random.NextFloat2(new float2(-57, -41), new float2(57, 41));

            using var positions = new NativeArray<float2>(values, Allocator.Temp);
            using var grid = new UnitSpatialGrid(new float2(-56, -40),
                new int2(112 / cellWidth, 80 / cellWidth), cellWidth, count);

            grid.Rebuild(positions.AsReadOnly());
            int candidates = 0;
            const int queries = 128;
            for (int index = 0; index < queries; index++)
            {
                float2 center = random.NextFloat2(new float2(-60, -44), new float2(60, 44));
                var radius = random.NextFloat(0, 12);
                candidates += AssertMatchesScan(grid, positions.AsReadOnly(), center, radius);
            }

            Assert.That(candidates, Is.LessThan(queries * count));
            const int builds = 32;
            double buildTime = 0;
            for (int sample = 0; sample < builds; sample++)
            {
                grid.Rebuild(positions.AsReadOnly());
                buildTime += grid.BuildMilliseconds;
            }
            TestContext.WriteLine($"{cellWidth} m grid: {candidates} candidates in {queries} queries, " +
                $"{buildTime / builds:F3} ms mean rebuild");
        }

        [Test]
        public void ClosedRadiusIncludesDuplicatesAndCrossesCellEdges()
        {
            using var positions = new NativeArray<float2>(new[]
            {
                new float2(-4, -4), new float2(-2, -4), new float2(-2, -4),
                new float2(-2, -2), new float2(2, 2), new float2(2, 4)
            }, Allocator.Temp);
            using var grid = new UnitSpatialGrid(new float2(-4), new int2(3), 2, positions.Length);
            grid.Rebuild(positions.AsReadOnly());

            AssertMatchesScan(grid, positions.AsReadOnly(), new float2(-2, -4), 0);
            AssertMatchesScan(grid, positions.AsReadOnly(), new float2(-4), 2);
            AssertMatchesScan(grid, positions.AsReadOnly(), new float2(2, 5), 1);
            AssertMatchesScan(grid, positions.AsReadOnly(), new float2(-100), 2);
        }

        [Test]
        public void RebuildUsesRowsAfterSwapBackAndHandlesEmptySnapshot()
        {
            using var units = new UnitStore(3);
            units.TryCreate(new float2(0), default, out var first);
            units.TryCreate(new float2(1), default, out var second);
            units.TryCreate(new float2(5), default, out var third);
            using var grid = new UnitSpatialGrid(new float2(-4), new int2(8), 2, 3);
            grid.Rebuild(units.Positions);

            Assert.That(units.TryRemove(first), Is.True);
            grid.Rebuild(units.Positions);
            var moved = grid.QueryRadius(new float2(5), 0);
            Assert.That(moved.MoveNext(), Is.True);
            Assert.That(moved.Current, Is.Zero);
            Assert.That(moved.MoveNext(), Is.False);
            AssertMatchesScan(grid, units.Positions, new float2(0), 20);

            Assert.That(units.TryRemove(second), Is.True);
            Assert.That(units.TryRemove(third), Is.True);
            grid.Rebuild(units.Positions);
            Assert.That(grid.QueryRadius(new float2(0), 20).MoveNext(), Is.False);
        }

        [Test]
        public void FramePublishesGridForCommittedPositionsAndTracksInspectedUnit()
        {
            using var battle = new BattleSimulation(new[] { new SquadSpawn(0, default, 1, 1, 1) });
            battle.InspectUnit(default, 0);
            Assert.That(battle.ReadFrame().InspectedUnitRow, Is.Zero);
            Assert.That(battle.TryQueueMove(0, new float2(3, 0)), Is.True);
            for (int tick = 0; tick < 10; tick++)
                battle.Step();

            var frame = battle.ReadFrame();
            Assert.That(frame.InspectedUnitRow, Is.Zero);
            var query = frame.QueryRadius(new float2(3, 0), 0);
            Assert.That(query.MoveNext(), Is.True);
            Assert.That(query.Current, Is.Zero);
            Assert.That(frame.QueryRadius(default, 0).MoveNext(), Is.False);
            Assert.That(frame.GridBuildMilliseconds, Is.GreaterThanOrEqualTo(0));
        }

        private static int AssertMatchesScan(UnitSpatialGrid grid, NativeArray<float2>.ReadOnly positions,
            float2 center, float radius)
        {
            var expected = new List<int>();
            for (int row = 0; row < positions.Length; row++)
            {
                if (math.distancesq((double2)positions[row], (double2)center) <= (double)radius * radius)
                    expected.Add(row);
            }

            var actual = new List<int>();
            var query = grid.QueryRadius(center, radius);
            while (query.MoveNext())
                actual.Add(query.Current);

            Assert.That(actual, Is.EquivalentTo(expected));
            return query.CandidatesExamined;
        }
    }
}
