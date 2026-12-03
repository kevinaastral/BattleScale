using BattleScale.Simulation;
using NUnit.Framework;
using Unity.Mathematics;

namespace BattleScale.Tests
{
    public class SquadNavigationTests
    {
        [Test]
        public void AFullSquadSharesOneRouteThroughTheGateAndReforms()
        {
            var map = new BattlefieldMap(new float2(-40, -30), new float2(40, 30),
                new BattlefieldWall(new float2(-2, -30), new float2(2, 2)),
                new BattlefieldWall(new float2(-2, 5), new float2(2, 30)));
            var spawn = new SquadSpawn(0, new float2(-19, 0), 100, 10, 1);
            using var battle = new BattleSimulation(new[] { spawn }, map);
            var destination = new float2(18, 0);
            Assert.That(battle.TryQueueMove(0, destination), Is.True);

            bool usedGate = false;
            long reformTick = 0;
            const float maxMovement = 0.601f;
            for (int tick = 0; tick < 560; tick++)
            {
                battle.Step();
                var frame = battle.ReadFrame();
                if (tick == 0)
                {
                    Assert.That(frame.GetSquad(0).MoveOrder, Is.EqualTo(MoveOrderStatus.Accepted));
                    Assert.That(frame.GetSquadRoute(0).Length, Is.GreaterThan(2));
                }
                if (tick == 1)
                    Assert.That(battle.TryQueueMove(0, destination + new float2(2, 0)), Is.True);
                if (tick == 2)
                {
                    Assert.That(frame.GetSquad(0).MoveOrder, Is.EqualTo(MoveOrderStatus.PassageInProgress));
                    Assert.That(frame.GetSquad(0).Destination, Is.EqualTo(destination));
                }

                for (int row = 0; row < frame.Positions.Length; row++)
                {
                    float2 position = frame.Positions[row];
                    float2 previous = frame.PreviousPositions[row];
                    Assert.That(math.distance(previous, position), Is.LessThanOrEqualTo(maxMovement));
                    Assert.That(map.CanTraverse(previous, position), Is.True);
                    if (math.abs(position.x) <= 2)
                    {
                        usedGate = true;
                        Assert.That(position.y, Is.InRange(2.4f, 4.6f));
                    }
                }

                if (frame.GetSquadRoute(0).IsEmpty)
                {
                    reformTick = frame.Tick;
                    Assert.That(frame.GetSquad(0).Center, Is.EqualTo(destination));
                    for (int row = 0; row < spawn.MemberCount; row++)
                        Assert.That(frame.Positions[row], Is.EqualTo(destination + spawn.OffsetAt(row)));
                    break;
                }
            }

            var finalFrame = battle.ReadFrame();
            Assert.That(usedGate, Is.True, "The route must pass through the gate.");
            Assert.That(reformTick, Is.GreaterThan(0), $"Tail position after {finalFrame.Tick} ticks: {finalFrame.Positions[99]}");
            TestContext.WriteLine($"100 units reformed after {reformTick} ticks.");
            Assert.That(battle.ReadFrame().PathSearches, Is.EqualTo(1));
        }

        [Test]
        public void BlockedAndDisconnectedOrdersPreservePreviousMovement()
        {
            var map = new BattlefieldMap(new float2(-20), new float2(20),
                new BattlefieldWall(new float2(-1, -20), new float2(1, 20)));
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-10, 0), 4, 2, 1)
            }, map);
            var valid = new float2(-8, 0);
            Assert.That(battle.TryQueueMove(0, valid), Is.True);
            battle.Step();
            var first = battle.ReadFrame().GetSquad(0);

            Assert.That(battle.TryQueueMove(0, new float2(-1.8f, 0)), Is.True);
            battle.Step();
            var blocked = battle.ReadFrame().GetSquad(0);
            Assert.That(blocked.MoveOrder, Is.EqualTo(MoveOrderStatus.DestinationBlocked));
            Assert.That(blocked.Destination, Is.EqualTo(valid));
            Assert.That(blocked.Center.x, Is.GreaterThan(first.Center.x));

            Assert.That(battle.TryQueueMove(0, new float2(8, 0)), Is.True);
            battle.Step();
            var unreachable = battle.ReadFrame().GetSquad(0);
            Assert.That(unreachable.MoveOrder, Is.EqualTo(MoveOrderStatus.NoRoute));
            Assert.That(unreachable.Destination, Is.EqualTo(valid));
            Assert.That(unreachable.Center.x, Is.GreaterThan(blocked.Center.x));
        }
    }
}
