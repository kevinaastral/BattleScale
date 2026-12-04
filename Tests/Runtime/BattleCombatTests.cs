using BattleScale.Simulation;
using NUnit.Framework;
using Unity.Mathematics;

namespace BattleScale.Tests
{
    public class BattleCombatTests
    {
        [Test]
        public void InfantryUsesMeleeRangeAndTheConfiguredCooldown()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-0.75f, 0), 1, 1, 1),
                new SquadSpawn(1, new float2(0.75f, 0), 1, 1, 1)
            });
            Assert.That(battle.StartBattle(), Is.True);
            Assert.That(battle.StartBattle(), Is.False);

            BattleFrame frame = default;
            for (int tick = 0; tick < 4 && frame.Attacks.Length == 0; tick++)
            {
                battle.Step();
                frame = battle.ReadFrame();
            }

            Assert.That(frame.Attacks.Length, Is.EqualTo(2), "Both units should hit in the same Tick.");
            Assert.That(frame.GetUnitHealth(0), Is.EqualTo(80));
            Assert.That(frame.GetUnitHealth(1), Is.EqualTo(80));
            for (int tick = 0; tick < 15; tick++)
            {
                battle.Step();
                Assert.That(battle.ReadFrame().Attacks.Length, Is.Zero);
            }
            Assert.That(battle.ReadFrame().GetUnitHealth(0), Is.EqualTo(80));

            battle.Step();
            frame = battle.ReadFrame();
            Assert.That(frame.Attacks.Length, Is.EqualTo(2));
            Assert.That(frame.GetUnitHealth(0), Is.EqualTo(60));
            Assert.That(frame.GetUnitHealth(1), Is.EqualTo(60));
        }

        [Test]
        public void ArchersApproachTheirRangeBeforeFiringAndRespectCooldown()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-5, 0), 1, 1, 1, UnitKind.Archer),
                new SquadSpawn(1, new float2(5, 0), 1, 1, 1, UnitKind.Archer)
            });
            Assert.That(battle.StartBattle(), Is.True);

            battle.Step();
            var outsideRange = battle.ReadFrame();
            Assert.That(outsideRange.Attacks.Length, Is.Zero);
            Assert.That(outsideRange.GetUnitHealth(0), Is.EqualTo(60));

            battle.Step();
            var firstVolley = battle.ReadFrame();
            Assert.That(firstVolley.Attacks.Length, Is.EqualTo(2));
            Assert.That(firstVolley.GetUnitHealth(0), Is.EqualTo(45));
            for (int tick = 0; tick < 23; tick++)
            {
                battle.Step();
                Assert.That(battle.ReadFrame().Attacks.Length, Is.Zero);
            }
            battle.Step();
            Assert.That(battle.ReadFrame().GetUnitHealth(0), Is.EqualTo(30));
        }

        [Test]
        public void MutualLethalHitsResolveTogetherAsADraw()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-0.75f, 0), 1, 1, 1),
                new SquadSpawn(1, new float2(0.75f, 0), 1, 1, 1)
            });
            Assert.That(battle.StartBattle(), Is.True);

            BattleFrame frame = battle.ReadFrame();
            for (int tick = 0; tick < 100 && frame.Outcome == BattleOutcome.Ongoing; tick++)
            {
                battle.Step();
                frame = battle.ReadFrame();
            }

            Assert.That(frame.Outcome, Is.EqualTo(BattleOutcome.Draw));
            Assert.That(frame.Attacks.Length, Is.EqualTo(2));
            Assert.That(frame.GetLivingCount(0), Is.Zero);
            Assert.That(frame.GetLivingCount(1), Is.Zero);
            Assert.That(frame.Positions.Length, Is.Zero);
            Assert.That(battle.TryQueueMove(0, new float2(10)), Is.False);
        }

        [Test]
        public void FocusFireReacquiresAfterTheSelectedEntityDies()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, default, 7, 7, 1, UnitKind.Archer),
                new SquadSpawn(1, new float2(8, 0), 1, 1, 1),
                new SquadSpawn(1, new float2(10, 0), 1, 1, 1)
            });
            Assert.That(battle.StartBattle(), Is.True);

            bool firstTargetRemoved = false;
            for (int tick = 0; tick < 300; tick++)
            {
                battle.Step();
                var frame = battle.ReadFrame();
                UnitAvoidanceTests.AssertNoSweptPenetration(frame);
                if (CountSquadUnits(frame, 1) == 0)
                    firstTargetRemoved = true;
                if (firstTargetRemoved && CountSquadUnits(frame, 2) == 1 && HealthOfSquad(frame, 2) < 100)
                    return;
            }

            Assert.Fail("The archer squad should reacquire the next enemy after its original target is removed.");
        }

        [Test]
        public void OverwhelmingArmyEndsTheBattleAndReportsTheWinner()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-5, 0), 20, 20, 1, UnitKind.Archer),
                new SquadSpawn(1, new float2(6, 0), 1, 1, 1)
            });
            Assert.That(battle.StartBattle(), Is.True);

            BattleFrame frame = battle.ReadFrame();
            for (int tick = 0; tick < 20 && frame.Outcome == BattleOutcome.Ongoing; tick++)
            {
                battle.Step();
                frame = battle.ReadFrame();
            }

            Assert.That(frame.Outcome, Is.EqualTo(BattleOutcome.Team0Wins));
            Assert.That(frame.GetLivingCount(0), Is.GreaterThan(0));
            Assert.That(frame.GetLivingCount(1), Is.Zero);
        }

        [Test]
        public void CompletedMoveOrderEnablesAutomaticEngagement()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-4, 0), 1, 1, 1),
                new SquadSpawn(1, new float2(8, 0), 1, 1, 1)
            });
            Assert.That(battle.StartBattle(), Is.True);
            Assert.That(battle.TryQueueMove(0, new float2(-2, 0)), Is.True);
            Assert.That(battle.TryQueueMove(1, new float2(6, 0)), Is.True);

            var frame = battle.ReadFrame();
            bool observedCombat = false;
            for (int tick = 0; tick < 60 && !observedCombat; tick++)
            {
                battle.Step();
                frame = battle.ReadFrame();
                observedCombat = frame.Attacks.Length > 0;
            }

            Assert.That(frame.GetSquad(0).Center, Is.EqualTo(new float2(-2, 0)));
            Assert.That(frame.GetSquad(1).Center, Is.EqualTo(new float2(6, 0)));
            Assert.That(observedCombat, Is.True, "Units should re-engage after both staging moves finish.");
        }

        private static int CountSquadUnits(BattleFrame frame, int squad)
        {
            int count = 0;
            for (int row = 0; row < frame.Positions.Length; row++)
                count += frame.GetUnitSquad(row) == squad ? 1 : 0;
            return count;
        }

        private static float HealthOfSquad(BattleFrame frame, int squad)
        {
            for (int row = 0; row < frame.Positions.Length; row++)
                if (frame.GetUnitSquad(row) == squad)
                    return frame.GetUnitHealth(row);
            return 0;
        }
    }
}
