using BattleScale.Simulation;
using NUnit.Framework;
using Unity.Mathematics;

namespace BattleScale.Tests
{
    public class UnitAvoidanceTests
    {
        [Test]
        public void OrcaSplitsTheCutoffCorrectionInHalf()
        {
            var left = OrcaVelocity.AgentConstraint(new float2(1, 0), default, default, 0.8f, 4);
            var right = OrcaVelocity.AgentConstraint(new float2(-1, 0), default, default, 0.8f, 4);
            Assert.That(left.Normal, Is.EqualTo(new float2(-1, 0)));
            Assert.That(right.Normal, Is.EqualTo(new float2(1, 0)));
            Assert.That(left.Minimum, Is.EqualTo(-0.025f).Within(0.000001f));
            float2 motion = OrcaVelocity.Solve(new[] { left }, new float2(0.6f, 0.2f), 0.6f);
            Assert.That(motion.x, Is.EqualTo(0.025f).Within(0.000001f));
            Assert.That(motion.y, Is.EqualTo(0.2f).Within(0.000001f));
        }

        [Test]
        public void OrcaProjectsOntoTheVelocityObstacleLegWhenAlreadyClosing()
        {
            var line = OrcaVelocity.AgentConstraint(new float2(1, 0), new float2(0.5f, 0),
                new float2(-0.5f, 0), 0.8f, 4);
            float2 velocity = OrcaVelocity.Solve(new[] { line }, new float2(0.5f, 0), 0.6f);
            Assert.That(velocity.x, Is.EqualTo(0.18f).Within(0.000001f));
            Assert.That(velocity.y, Is.EqualTo(-0.24f).Within(0.000001f));
        }

        [Test]
        public void HeadOnAgentsPassWithoutSwappingThroughEachOther()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-2, 0), 1, 1, 1),
                new SquadSpawn(1, new float2(2, 0), 1, 1, 1)
            });
            battle.TryQueueMove(0, new float2(2, 0));
            battle.TryQueueMove(1, new float2(-2, 0));
            bool movedAside = false;
            for (int tick = 0; tick < 120; tick++)
            {
                battle.Step();
                var frame = battle.ReadFrame();
                AssertNoSweptPenetration(frame);
                movedAside |= math.abs(frame.Positions[0].y) > 0.2f && math.abs(frame.Positions[1].y) > 0.2f;
            }
            var result = battle.ReadFrame();
            Assert.That(movedAside, Is.True);
            Assert.That(math.distance(result.Positions[0], new float2(2, 0)), Is.LessThan(0.05f));
            Assert.That(math.distance(result.Positions[1], new float2(-2, 0)), Is.LessThan(0.05f));
        }

        internal static void AssertNoSweptPenetration(BattleFrame frame)
        {
            for (int first = 0; first < frame.Positions.Length; first++)
            {
                for (int second = first + 1; second < frame.Positions.Length; second++)
                    AssertPairSweep(frame, first, second);
            }
        }

        internal static void AssertPairSweep(BattleFrame frame, int first, int second)
        {
            const double minimumSquared = 0.7999 * 0.7999;
            double2 start = (double2)frame.PreviousPositions[first] - frame.PreviousPositions[second];
            double2 end = (double2)frame.Positions[first] - frame.Positions[second];
            double2 delta = end - start;
            double length = math.lengthsq(delta);
            double time = length == 0 ? 0 : math.saturate(-math.dot(start, delta) / length);
            if (math.lengthsq(start + time * delta) < minimumSquared)
                Assert.Fail($"Units {first} and {second} passed through each other on tick {frame.Tick}.");
        }
    }
}
