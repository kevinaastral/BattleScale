using BattleScale.Simulation;
using NUnit.Framework;
using Unity.Mathematics;

namespace BattleScale.Tests
{
    public class BattleSimulationTests
    {
        [Test]
        public void MoveStartsAtTickBoundaryAndCarriesEachSlotToTheDestination()
        {
            using IBattleSimulation battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, default, 5, 3, 2f),
                new SquadSpawn(1, new float2(10, 0), 1, 1, 2f)
            });
            var offsets = new[] { new float2(-2, -1), new float2(0, -1), new float2(2, -1),
                new float2(-1, 1), new float2(1, 1) };
            float2 destination = new float2(1, 0);

            Assert.That(battle.TryQueueMove(0, destination), Is.True);
            Assert.That(battle.ReadFrame().GetSquad(0).Destination, Is.EqualTo(float2.zero));
            battle.Step();
            var first = battle.ReadFrame();
            Assert.That(first.Tick, Is.EqualTo(1));
            Assert.That(first.GetSquad(0).Center.x, Is.EqualTo(0.6f).Within(0.0001f));
            for (int row = 0; row < offsets.Length; row++)
                Assert.That(first.PreviousPositions[row], Is.EqualTo(offsets[row]));

            battle.Step();
            battle.Step();
            var arrived = battle.ReadFrame();
            Assert.That(arrived.GetSquad(0).Center, Is.EqualTo(destination));
            for (int row = 0; row < offsets.Length; row++)
            {
                Assert.That(arrived.Positions[row], Is.EqualTo(destination + offsets[row]));
                Assert.That(arrived.PreviousPositions[row], Is.EqualTo(arrived.Positions[row]));
            }
            Assert.That(arrived.GetUnitSquad(5), Is.EqualTo(1));
            Assert.That(arrived.Positions[5], Is.EqualTo(new float2(10, 0)));
        }

        [Test]
        public void LastAcceptedOrderInTheTickWins()
        {
            using var battle = new BattleSimulation(new[] { new SquadSpawn(0, default, 1, 1, 1f) });
            Assert.That(battle.TryQueueMove(-1, new float2(1)), Is.False);
            Assert.That(battle.TryQueueMove(0, new float2(float.NaN)), Is.False);
            Assert.That(battle.TryQueueMove(0, new float2(-4, 0)), Is.True);
            Assert.That(battle.TryQueueMove(0, new float2(4, 0)), Is.True);
            battle.Step();

            var frame = battle.ReadFrame();
            Assert.That(frame.GetSquad(0).Destination, Is.EqualTo(new float2(4, 0)));
            Assert.That(frame.Positions[0].x, Is.GreaterThan(0));
        }

        [Test]
        public void StepMetricsAreZeroByDefaultAndCollectedOnlyWhenEnabled()
        {
            bool previous = BattleSimulation.PhaseMetricsEnabled;
            try
            {
                BattleSimulation.PhaseMetricsEnabled = false;
                using var ordinary = new BattleSimulation(new[] { new SquadSpawn(0, default, 1, 1, 1f) });
                ordinary.Step();
                BattleStepMetrics empty = ordinary.ReadFrame().StepMetrics;
                Assert.That(empty.TargetPreparationMilliseconds, Is.Zero);
                Assert.That(empty.UnitMotionMilliseconds, Is.Zero);
                Assert.That(empty.GridAndRemainingMilliseconds, Is.Zero);

                BattleSimulation.PhaseMetricsEnabled = true;
                using var profiled = new BattleSimulation(new[] { new SquadSpawn(0, default, 1, 1, 1f) });
                profiled.Step();
                BattleStepMetrics timings = profiled.ReadFrame().StepMetrics;
                Assert.That(timings.TargetPreparationMilliseconds, Is.GreaterThanOrEqualTo(0));
                Assert.That(timings.UnitMotionMilliseconds, Is.GreaterThanOrEqualTo(0));
                Assert.That(timings.CombatResolveMilliseconds, Is.GreaterThanOrEqualTo(0));
                Assert.That(timings.GridAndRemainingMilliseconds, Is.GreaterThanOrEqualTo(0));
                Assert.That(timings.PreferredTargetMilliseconds, Is.GreaterThanOrEqualTo(0));
                Assert.That(timings.AvoidanceSolveMilliseconds, Is.GreaterThanOrEqualTo(0));
                Assert.That(timings.PositionCommitMilliseconds, Is.GreaterThanOrEqualTo(0));
                Assert.That(timings.TargetPreparationMilliseconds + timings.UnitMotionMilliseconds +
                    timings.CombatResolveMilliseconds + timings.GridAndRemainingMilliseconds, Is.GreaterThan(0));
            }
            finally
            {
                BattleSimulation.PhaseMetricsEnabled = previous;
            }
        }
    }
}
