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
        public void PhaseTimingsAreZeroByDefaultAndCollectedOnlyWhenEnabled()
        {
            using var ordinary = new BattleSimulation(new[] { new SquadSpawn(0, default, 1, 1, 1f) });
            ordinary.Step();
            TickPhaseTimings empty = ordinary.ReadFrame().PhaseTimings;
            Assert.That(empty.CommandsAndPathPlanning, Is.Zero);
            Assert.That(empty.GridRebuild, Is.Zero);

            using var profiled = new BattleSimulation(new[] { new SquadSpawn(0, default, 1, 1, 1f) });
            profiled.EnablePhaseTimings();
            profiled.Step();
            TickPhaseTimings timings = profiled.ReadFrame().PhaseTimings;
            Assert.That(timings.CommandsAndPathPlanning, Is.GreaterThanOrEqualTo(0));
            Assert.That(timings.PassageAdmission, Is.GreaterThanOrEqualTo(0));
            Assert.That(timings.SquadAdvance, Is.GreaterThanOrEqualTo(0));
            Assert.That(timings.CombatPrepare, Is.GreaterThanOrEqualTo(0));
            Assert.That(timings.UnitMotionAndAvoidance, Is.GreaterThanOrEqualTo(0));
            Assert.That(timings.CombatResolve, Is.GreaterThanOrEqualTo(0));
            Assert.That(timings.PassageUpdate, Is.GreaterThanOrEqualTo(0));
            Assert.That(timings.FormationRecovery, Is.GreaterThanOrEqualTo(0));
            Assert.That(timings.GridRebuild, Is.GreaterThanOrEqualTo(0));
            Assert.That(timings.GridRebuild + timings.CommandsAndPathPlanning + timings.PassageAdmission +
                timings.SquadAdvance + timings.CombatPrepare + timings.UnitMotionAndAvoidance + timings.CombatResolve +
                timings.PassageUpdate + timings.FormationRecovery, Is.GreaterThan(0));
        }

        [Test]
        public void NativePayloadBytesArePositiveAndScaleWithUnitCapacity()
        {
            long small;
            using (var battle = new BattleSimulation(new[] { new SquadSpawn(0, default, 2, 2, 1f) }))
            {
                battle.Step();
                small = battle.ReadFrame().SimulationNativePayloadBytes;
            }

            using var larger = new BattleSimulation(new[] { new SquadSpawn(0, default, 20, 5, 1f) });
            larger.Step();
            long large = larger.ReadFrame().SimulationNativePayloadBytes;
            Assert.That(small, Is.GreaterThan(0));
            Assert.That(large, Is.GreaterThan(small));

        }

        [Test]
        public void JobsNativePayloadIncludesPersistentMotionBuffers()
        {
            const int members = 8;
            var spawns = new[] { new SquadSpawn(0, default, members, 4, 1f) };
            using var serial = new BattleSimulation(spawns);
            using var jobs = new BattleSimulation(spawns, null, MotionBackend.Jobs);

            long serialBytes = serial.ReadFrame().SimulationNativePayloadBytes;
            long jobsBytes = jobs.ReadFrame().SimulationNativePayloadBytes;

            Assert.That(jobsBytes - serialBytes, Is.GreaterThanOrEqualTo(members * 22 + 16));
        }
    }
}
