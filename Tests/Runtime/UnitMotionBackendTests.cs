using BattleScale.Simulation;
using NUnit.Framework;
using Unity.Mathematics;

namespace BattleScale.Tests
{
    public class UnitMotionBackendTests
    {
        [Test]
        public void JobsMatchSerialMovementAndKeepSweepsCollisionFree()
        {
            const int members = 32;
            const int columns = 6;
            float halfWidth = (columns - 1) * 0.5f;
            float halfHeight = (members - 1) / columns * 0.5f;
            float startX = halfWidth + 17.5f;
            var map = new BattlefieldMap(new float2(-startX - 2 * halfWidth - 10, -2 * halfHeight - 20),
                new float2(startX + 2 * halfWidth + 10, 2 * halfHeight + 20));
            var spawns = new[]
            {
                new SquadSpawn(0, new float2(-startX, -halfHeight), members, columns, 1),
                new SquadSpawn(1, new float2(startX, halfHeight), members, columns, 1)
            };
            using var serial = new BattleSimulation(spawns, map, MotionBackend.Serial);
            using var jobs = new BattleSimulation(spawns, map, MotionBackend.Jobs);
            serial.EnablePhaseTimings();
            jobs.EnablePhaseTimings();
            float2 destination0 = new float2(startX, -halfHeight - 3);
            float2 destination1 = new float2(-startX, halfHeight + 3);

            for (int tick = 0; tick < 60; tick++)
            {
                if (tick == 0)
                {
                    Assert.That(serial.TryQueueMove(0, destination0), Is.True);
                    Assert.That(serial.TryQueueMove(1, destination1), Is.True);
                    Assert.That(jobs.TryQueueMove(0, destination0), Is.True);
                    Assert.That(jobs.TryQueueMove(1, destination1), Is.True);
                }
                serial.Step();
                jobs.Step();
                BattleFrame reference = serial.ReadFrame();
                BattleFrame jobFrame = jobs.ReadFrame();
                AssertMovementMatch(reference, jobFrame);
                AssertNoPenetration(jobFrame);
                Assert.That(jobFrame.PhaseTimings.MotionJobSchedule, Is.GreaterThanOrEqualTo(0));
                Assert.That(jobFrame.PhaseTimings.MotionJobCompletionWait, Is.GreaterThanOrEqualTo(0));
            }

            BattleFrame arrived = serial.ReadFrame();
            Assert.That(arrived.GetSquad(0).Center.x, Is.GreaterThan(spawns[0].Center.x));
            Assert.That(arrived.GetSquad(1).Center.x, Is.LessThan(spawns[1].Center.x));
        }

        [Test]
        public void JobsPreserveDenseMeleeCombatInvariants()
        {
            const int eachTeam = 32;
            int columns = (int)math.ceil(math.sqrt(eachTeam));
            float halfWidth = (math.min(columns, eachTeam) - 1) * 0.5f;
            float centerGap = 2 * (halfWidth + BattlefieldMap.UnitRadius) + 12;
            float halfHeight = (eachTeam - 1) / columns * 0.5f;
            float2 extent = new float2(centerGap * 0.5f + halfWidth + 50, halfHeight + 20);
            var map = new BattlefieldMap(-extent, extent);
            var spawns = new[]
            {
                new SquadSpawn(0, new float2(-centerGap * 0.5f, 0), eachTeam, columns, 1),
                new SquadSpawn(1, new float2(centerGap * 0.5f, 0), eachTeam, columns, 1)
            };
            using var serial = new BattleSimulation(spawns, map, MotionBackend.Serial);
            using var jobs = new BattleSimulation(spawns, map, MotionBackend.Jobs);
            Assert.That(serial.StartBattle(), Is.True);
            Assert.That(jobs.StartBattle(), Is.True);
            serial.EnablePhaseTimings();
            jobs.EnablePhaseTimings();
            int[] attacks = new int[4];

            for (int tick = 0; tick < 180; tick++)
            {
                serial.Step();
                jobs.Step();
                BattleFrame reference = serial.ReadFrame();
                BattleFrame jobFrame = jobs.ReadFrame();
                AssertMovementMatch(reference, jobFrame);
                AssertNoPenetration(jobFrame);
                CountAttacks(reference, attacks, 0);
                CountAttacks(jobFrame, attacks, 2);
            }

            for (int mode = 0; mode < 2; mode++)
            {
                Assert.That(attacks[mode * 2], Is.GreaterThan(0), $"mode {mode} team 0 did not attack");
                Assert.That(attacks[mode * 2 + 1], Is.GreaterThan(0), $"mode {mode} team 1 did not attack");
            }
            Assert.That(attacks[0], Is.EqualTo(attacks[2]));
            Assert.That(jobs.ReadFrame().GetLivingCount(0) + jobs.ReadFrame().GetLivingCount(1), Is.LessThanOrEqualTo(eachTeam * 2));
        }

        [Test]
        public void JobsKeepWallClearanceWhileRoutingAroundStaticObstacle()
        {
            var wall = new BattlefieldWall(new float2(-1, -4), new float2(1, 4));
            var map = new BattlefieldMap(new float2(-20, -15), new float2(20, 15), wall);
            var spawns = new[] { new SquadSpawn(0, new float2(-10, 0), 16, 4, 1) };
            using var serial = new BattleSimulation(spawns, map, MotionBackend.Serial);
            using var jobs = new BattleSimulation(spawns, map, MotionBackend.Jobs);
            Assert.That(serial.TryQueueMove(0, new float2(10, 0)), Is.True);
            Assert.That(jobs.TryQueueMove(0, new float2(10, 0)), Is.True);

            for (int tick = 0; tick < 100; tick++)
            {
                serial.Step();
                jobs.Step();
                BattleFrame reference = serial.ReadFrame();
                BattleFrame candidate = jobs.ReadFrame();
                AssertMovementMatch(reference, candidate);
                AssertNoPenetration(candidate);
                for (int row = 0; row < candidate.Positions.Length; row++)
                {
                    float2 position = candidate.Positions[row];
                    bool overlapsWall = position.x > wall.Min.x - BattlefieldMap.UnitRadius &&
                        position.x < wall.Max.x + BattlefieldMap.UnitRadius &&
                        position.y > wall.Min.y - BattlefieldMap.UnitRadius &&
                        position.y < wall.Max.y + BattlefieldMap.UnitRadius;
                    Assert.That(overlapsWall, Is.False, $"unit {row} overlapped the wall at Tick {candidate.Tick}");
                }
            }

            Assert.That(math.distance(jobs.ReadFrame().GetSquad(0).Center, spawns[0].Center), Is.GreaterThan(4));
        }

        [Test]
        public void JobsFallbackPreservesBehaviorForWallHeavyMaps()
        {
            var walls = new BattlefieldWall[24];
            for (int index = 0; index < walls.Length; index++)
            {
                float x = 20 + index * 2;
                walls[index] = new BattlefieldWall(new float2(x, 20), new float2(x + 1, 21));
            }
            var map = new BattlefieldMap(new float2(-20, -20), new float2(100, 100), walls);
            var spawns = new[] { new SquadSpawn(0, new float2(-10, 0), 16, 4, 1) };
            using var serial = new BattleSimulation(spawns, map, MotionBackend.Serial);
            using var candidate = new BattleSimulation(spawns, map, MotionBackend.Jobs);
            serial.EnablePhaseTimings();
            candidate.EnablePhaseTimings();
            Assert.That(serial.TryQueueMove(0, new float2(10, 0)), Is.True);
            Assert.That(candidate.TryQueueMove(0, new float2(10, 0)), Is.True);

            for (int tick = 0; tick < 5; tick++)
            {
                serial.Step();
                candidate.Step();
                BattleFrame expected = serial.ReadFrame();
                BattleFrame actual = candidate.ReadFrame();
                AssertMovementMatch(expected, actual);
                Assert.That(actual.PhaseTimings.MotionJobSchedule, Is.EqualTo(0));
            }
        }

        private static void AssertMovementMatch(BattleFrame expected, BattleFrame actual)
        {
            Assert.That(actual.Positions.Length, Is.EqualTo(expected.Positions.Length));
            for (int row = 0; row < expected.Positions.Length; row++)
            {
                Assert.That(math.all(math.isfinite(actual.Positions[row])), Is.True);
                Assert.That(math.distance(actual.Positions[row], expected.Positions[row]), Is.LessThan(0.05f),
                    $"row {row} diverged at Tick {expected.Tick}");
            }
        }

        private static void AssertNoPenetration(BattleFrame frame)
        {
            for (int first = 0; first < frame.Positions.Length; first++)
                for (int second = first + 1; second < frame.Positions.Length; second++)
                    Assert.That(math.distancesq(frame.Positions[first], frame.Positions[second]),
                        Is.GreaterThanOrEqualTo(0.64f - 0.0001f), $"units {first}/{second} penetrated at Tick {frame.Tick}");
        }

        private static void CountAttacks(BattleFrame frame, int[] totals, int offset)
        {
            foreach (AttackEvent attack in frame.Attacks)
                totals[offset + attack.Team]++;
        }
    }
}
