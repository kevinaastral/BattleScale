using System.Collections.Generic;
using BattleScale.Simulation;
using NUnit.Framework;
using Unity.Mathematics;

namespace BattleScale.Tests
{
    public class CrowdTrafficTests
    {
        [TestCase(0f)]
        [TestCase(0.3f)]
        [TestCase(-0.3f)]
        [TestCase(1.2f)]
        [TestCase(-1.2f)]
        public void CrossingSquadsCompleteInOpenGround(float offset)
        {
            var spawns = new[]
            {
                new SquadSpawn(0, new float2(-10, offset), 16, 4, 1),
                new SquadSpawn(1, new float2(0, -10), 16, 4, 1)
            };
            RunScenario(spawns, new[] { new float2(10, offset), new float2(0, 10) }, null, 400);
        }

        [TestCase(false, 0)]
        [TestCase(false, 8)]
        [TestCase(true, 0)]
        [TestCase(true, 12)]
        [TestCase(false, 20)]
        [TestCase(true, 24)]
        public void TwoSquadsClearTheGate(bool sameSide, int secondOrderDelay)
        {
            var map = new BattlefieldMap(new float2(-40, -25), new float2(40, 25),
                new BattlefieldWall(new float2(-2, -25), new float2(2, 2)),
                new BattlefieldWall(new float2(-2, 5), new float2(2, 25)));
            var spawns = new[]
            {
                new SquadSpawn(0, new float2(-24, -5), 16, 4, 1),
                new SquadSpawn(1, new float2(sameSide ? -24 : 24, 10), 16, 4, 1)
            };
            RunScenario(spawns, new[] { new float2(17, -6), new float2(sameSide ? 17 : -17, 10) },
                map, 700, secondOrderDelay);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void OpposingHundredUnitSquadsClearTheGateInTheThousandUnitLayout(int secondOrderDelay)
        {
            var map = new BattlefieldMap(new float2(-55, -38), new float2(55, 38),
                new BattlefieldWall(new float2(-2, -38), new float2(2, 2)),
                new BattlefieldWall(new float2(-2, 5), new float2(2, 38)));
            var spawns = new List<SquadSpawn>
            {
                new SquadSpawn(0, new float2(-31, 0), 100, 10, 1),
                new SquadSpawn(1, new float2(31, 0), 100, 10, 1)
            };
            for (int team = 0; team < 2; team++)
            {
                for (int rank = -2; rank <= 2; rank++)
                {
                    if (rank != 0)
                        spawns.Add(new SquadSpawn(team, new float2(team == 0 ? -31 : 31, rank * 13), 100, 10, 1));
                }
            }

            RunScenario(spawns.ToArray(), new[] { new float2(17, -6), new float2(-17, 6) }, map, 2200, secondOrderDelay);
        }

        [Test]
        public void OccupiedFormationDestinationReceivesExplicitFeedback()
        {
            var map = new BattlefieldMap(new float2(-20), new float2(20));
            var spawns = new[]
            {
                new SquadSpawn(0, new float2(-10, 0), 4, 2, 1),
                new SquadSpawn(1, new float2(10, 0), 4, 2, 1)
            };
            using var battle = new BattleSimulation(spawns, map);
            Assert.That(battle.TryQueueMove(0, spawns[1].Center), Is.True);
            battle.Step();
            var first = battle.ReadFrame().GetSquad(0);
            Assert.That(first.MoveOrder, Is.EqualTo(MoveOrderStatus.DestinationOccupied));
            Assert.That(first.Destination, Is.EqualTo(spawns[0].Center));
        }

        [Test]
        public void WallCornerClipsDiagonalMotionAndAllowsTheNextStep()
        {
            var map = new BattlefieldMap(new float2(-20), new float2(20),
                new BattlefieldWall(new float2(-2, -20), new float2(2, 2)));
            var start = new float2(-2.4001f, 2.1677f);
            var waypoint = new float2(-2.004f, 2.4573f);
            Assert.That(map.CanTraverse(start, waypoint), Is.False);
            float2 slide = map.ConstrainMotion(start, waypoint);
            Assert.That(slide.x, Is.Zero);
            Assert.That(slide.y, Is.GreaterThan(0));
            Assert.That(map.CanTraverse(start, start + slide), Is.True);
            Assert.That(map.CanTraverse(start + slide, waypoint), Is.True);
        }

        private static void RunScenario(SquadSpawn[] spawns, float2[] destinations, BattlefieldMap map,
            int tickLimit, int secondOrderDelay = 0)
        {
            using var battle = new BattleSimulation(spawns, map);
            if (secondOrderDelay < 0)
                Assert.That(battle.TryQueueMove(1, destinations[1]), Is.True);
            Assert.That(battle.TryQueueMove(0, destinations[0]), Is.True);
            int occupiedFirst = 0;
            int occupiedSecond = 0;
            long firstArrival = 0;
            long secondArrival = 0;
            int settledTicks = 0;
            bool observedQueue = false;
            for (int tick = 0; tick < tickLimit; tick++)
            {
                if (tick == secondOrderDelay)
                    Assert.That(battle.TryQueueMove(1, destinations[1]), Is.True);

                battle.Step();
                var frame = battle.ReadFrame();
                if (frame.Positions.Length > 100)
                    AssertNearbySweeps(frame, 2.001f);
                else
                    UnitAvoidanceTests.AssertNoSweptPenetration(frame);
                Assert.That(frame.IsPassingInSingleFile(0) && frame.IsPassingInSingleFile(1), Is.False);
                observedQueue |= frame.IsWaitingForPassage(0) || frame.IsWaitingForPassage(1);
                occupiedFirst = CountArrived(frame, spawns[0], 0, destinations[0]);
                occupiedSecond = CountArrived(frame, spawns[1], 1, destinations[1]);
                bool firstSettled = occupiedFirst == spawns[0].MemberCount && frame.GetSquadRoute(0).IsEmpty;
                bool secondSettled = occupiedSecond == spawns[1].MemberCount && frame.GetSquadRoute(1).IsEmpty;
                if (firstArrival == 0 && firstSettled)
                    firstArrival = frame.Tick;
                if (secondArrival == 0 && secondSettled)
                    secondArrival = frame.Tick;
                settledTicks = firstSettled && secondSettled ? settledTicks + 1 : 0;
                if (settledTicks == 8)
                {
                    Assert.That(observedQueue, Is.EqualTo(map != null));
                    TestContext.WriteLine($"Arrival ticks {firstArrival} and {secondArrival}.");
                    return;
                }
            }

            var final = battle.ReadFrame();
            Assert.Fail($"Tick {final.Tick}: arrived {occupiedFirst}/{spawns[0].MemberCount} and " +
                $"{occupiedSecond}/{spawns[1].MemberCount}; centers {final.GetSquad(0).Center}, {final.GetSquad(1).Center}; " +
                $"single file {final.IsPassingInSingleFile(0)}, {final.IsPassingInSingleFile(1)}; " +
                $"orders {final.GetSquad(0).MoveOrder}, {final.GetSquad(1).MoveOrder}");
        }

        private static void AssertNearbySweeps(BattleFrame frame, float searchRadius)
        {
            for (int row = 0; row < frame.Positions.Length; row++)
            {
                // Even opposite full-speed steps cannot separate a contacting pair by more than this range.
                var query = frame.QueryRadius(frame.Positions[row], searchRadius);
                while (query.MoveNext())
                {
                    if (query.Current > row)
                        UnitAvoidanceTests.AssertPairSweep(frame, row, query.Current);
                }
            }
        }

        private static int CountArrived(BattleFrame frame, SquadSpawn spawn, int squad, float2 destination)
        {
            int count = 0;
            for (int member = 0; member < spawn.MemberCount; member++)
            {
                var query = frame.QueryRadius(destination + spawn.OffsetAt(member), 0.05f);
                while (query.MoveNext())
                {
                    if (frame.GetUnitSquad(query.Current) == squad)
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }
    }
}
