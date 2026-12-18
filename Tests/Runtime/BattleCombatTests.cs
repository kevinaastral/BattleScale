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
        public void ArchersApproachThenDamageOnlyOnArrival()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-17, 0), 1, 1, 1, UnitKind.Archer),
                new SquadSpawn(1, new float2(17, 0), 1, 1, 1, UnitKind.Archer)
            });
            Assert.That(battle.StartBattle(), Is.True);
            battle.Step();
            Assert.That(battle.ReadFrame().Attacks.Length, Is.Zero);
            for (int i = 0; i < 10 && battle.ReadFrame().Attacks.Length == 0; i++) battle.Step();
            Assert.That(battle.ReadFrame().ArrowCount, Is.EqualTo(2));
            Assert.That(battle.ReadFrame().GetUnitHealth(0), Is.EqualTo(60));
        }

        [Test]
        public void StationaryVolleyHitsOnTickTwentyAndFiresAgainOnTickTwentyFour()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-5, 0), 1, 1, 1, UnitKind.Archer),
                new SquadSpawn(1, new float2(5, 0), 1, 1, 1, UnitKind.Archer)
            });
            battle.StartBattle();
            for (int age = 0; age <= 24; age++)
            {
                battle.Step();
                var frame = battle.ReadFrame();
                Assert.That(frame.Attacks.Length, Is.EqualTo(age % 24 == 0 ? 2 : 0));
                Assert.That(frame.ArrowHits.Length, Is.EqualTo(age == 20 ? 2 : 0));
                Assert.That(frame.GetUnitHealth(0), Is.EqualTo(age < 20 ? 60 : 45));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DepartedTargetCanDodgeOrBeReplacedAtImpact(bool replacement)
        {
            using var c = new CombatHarness(new[] { new float2(-5, 0), float2.zero, new float2(1.1f, 0) },
                new[] { 0, 1, 1 });
            var shots = c.Store.Projectiles;
            shots.Launch(new float2(-5, 0), new float2(-1, 0), new float2(1, 0), 0, 15, 0);
            c.Store.CommitMotion(1, new float2(-0.8f, 0), default);
            if (replacement) c.Store.CommitMotion(2, new float2(0.51f, 0), default);
            var damage = new float[3];
            shots.ResolveDue(20, c.Store, c.Grid, damage);
            Assert.That(damage, Is.EqualTo(new float[] { 0, 0, replacement ? 15 : 0 }));
            Assert.That(shots.Count, Is.Zero);
        }

        [Test]
        public void GuardianArmorLetsItSurviveMoreSameTargetDamageThanInfantry()
        {
            float infantryHealth = HealthAfterVolleys(UnitKind.Infantry, 2);
            float guardianHealth = HealthAfterVolleys(UnitKind.Guardian, 2);

            Assert.That(infantryHealth, Is.EqualTo(0));
            Assert.That(guardianHealth, Is.EqualTo(108));
        }

        [Test]
        public void GuardianDealsConfiguredDamageAndArmorCannotReduceDamageBelowZero()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-0.75f, 0), 1, 1, 1, UnitKind.Guardian),
                new SquadSpawn(1, new float2(0.75f, 0), 1, 1, 1)
            });
            Assert.That(battle.StartBattle(), Is.True);

            BattleFrame frame = default;
            for (int tick = 0; tick < 4 && frame.Attacks.Length == 0; tick++)
            {
                battle.Step();
                frame = battle.ReadFrame();
            }

            Assert.That(frame.Attacks.Length, Is.GreaterThan(0));
            bool guardianHit = false;
            for (int i = 0; i < frame.Attacks.Length; i++)
                guardianHit |= frame.Attacks[i].Kind == UnitKind.Guardian && frame.Attacks[i].Damage == 24;
            Assert.That(guardianHit, Is.True);
            Assert.That(frame.GetUnitHealth(1), Is.EqualTo(76));
            Assert.That(CombatSystem.DamageAfterArmor(2, 6), Is.Zero);
            Assert.That(CombatSystem.DamageAfterArmor(20, 6), Is.EqualTo(14));
        }

        [Test]
        public void GuardianDeathEndsBattleAndFullGuardianTraceIsDeterministic()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-5, 0), 20, 5, 1, UnitKind.Archer),
                new SquadSpawn(1, new float2(5, 0), 1, 1, 1, UnitKind.Guardian)
            });
            Assert.That(battle.StartBattle(), Is.True);

            var frame = battle.ReadFrame();
            for (int tick = 0; tick < 1200 && frame.Outcome == BattleOutcome.Ongoing; tick++)
            {
                battle.Step();
                frame = battle.ReadFrame();
            }

            Assert.That(frame.Outcome, Is.EqualTo(BattleOutcome.Team0Wins));
            Assert.That(frame.GetLivingCount(1), Is.Zero);
            Assert.That(RunGuardianTrace(), Is.EqualTo(RunGuardianTrace()));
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
            for (int tick = 0; tick < 300 && frame.Outcome == BattleOutcome.Ongoing; tick++)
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

        [Test]
        public void FailedSearchesAreStaggeredAndUnitsEnteringSightAreFoundWithinFiveTicks()
        {
            using var combat = new CombatHarness(new[] { new float2(-20, 0), new float2(20, 0) }, new[] { 0, 1 });
            combat.Prepare(0);
            Assert.That(combat.System.TargetSearchesThisTick, Is.EqualTo(2));
            Assert.That(combat.System.HasTarget(0), Is.False);

            combat.Store.CommitMotion(1, new float2(5, 0), default);
            combat.Grid.Rebuild(combat.Store.Positions, combat.Store.Formations, combat.SquadFrames);
            int foundAt0 = -1, foundAt1 = -1;
            for (int tick = 1; tick <= 5; tick++)
            {
                combat.Prepare(tick);
                if (foundAt0 < 0 && combat.System.HasTarget(0)) foundAt0 = tick;
                if (foundAt1 < 0 && combat.System.HasTarget(1)) foundAt1 = tick;
            }

            Assert.That(foundAt0, Is.InRange(1, 5));
            Assert.That(foundAt1, Is.InRange(1, 5));
        }

        [Test]
        public void ValidTargetIsRetainedWithoutAnotherFullSearch()
        {
            using var combat = new CombatHarness(new[] { new float2(-2, 0), new float2(2, 0) }, new[] { 0, 1 });
            combat.Prepare(0);
            Assert.That(combat.System.HasTarget(0), Is.True);
            Assert.That(combat.System.TargetSearchesThisTick, Is.EqualTo(2));

            combat.Prepare(1);

            Assert.That(combat.System.HasTarget(0), Is.True);
            Assert.That(combat.System.TargetSearchesThisTick, Is.Zero);
        }

        [Test]
        public void DeadStoredTargetIsReacquiredImmediately()
        {
            using var combat = new CombatHarness(
                new[] { float2.zero, new float2(2, 0), new float2(5, 0) }, new[] { 0, 1, 1 });
            EntityId firstTarget = combat.Store.GetEntityAtRow(1);
            EntityId secondTarget = combat.Store.GetEntityAtRow(2);
            combat.Prepare(0);
            Assert.That(combat.Store.Combat[0].Target, Is.EqualTo(firstTarget));

            Assert.That(combat.Store.TryRemove(firstTarget), Is.True);
            combat.Grid.Rebuild(combat.Store.Positions, combat.Store.Formations, combat.SquadFrames);
            combat.Prepare(1);

            Assert.That(combat.System.TargetSearchesThisTick, Is.EqualTo(1));
            Assert.That(combat.Store.Combat[0].Target, Is.EqualTo(secondTarget));
        }

        [Test]
        public void FailedSearchCadenceIsDeterministicAcrossIdenticalRuns()
        {
            int[] first = SearchSequence();
            int[] second = SearchSequence();
            Assert.That(second, Is.EqualTo(first));
            Assert.That(first, Is.EqualTo(new[] { 4, 0, 0, 2, 1, 1, 2, 0, 1, 2, 1, 0 }));
        }

        [Test]
        public void RepeatedBattleProducesTheSameCombatAndOutcomeTrace()
        {
            Assert.That(RunCombatTrace(), Is.EqualTo(RunCombatTrace()));
        }

        private static int[] RunCombatTrace()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-3, 0), 4, 2, 1),
                new SquadSpawn(1, new float2(3, 0), 4, 2, 1)
            });
            battle.StartBattle();
            var trace = new int[60 * 4];
            for (int tick = 0; tick < 60; tick++)
            {
                battle.Step();
                var frame = battle.ReadFrame();
                trace[tick * 4] = (int)frame.Outcome;
                trace[tick * 4 + 1] = frame.GetLivingCount(0);
                trace[tick * 4 + 2] = frame.GetLivingCount(1);
                trace[tick * 4 + 3] = frame.Attacks.Length;
            }
            return trace;
        }

        private static int[] SearchSequence()
        {
            using var combat = new CombatHarness(
                new[] { new float2(-20, 0), new float2(20, 0), new float2(-25, 0), new float2(25, 0) },
                new[] { 0, 1, 0, 1 });
            var searches = new int[12];
            for (int tick = 0; tick < searches.Length; tick++)
            {
                combat.Prepare(tick);
                searches[tick] = combat.System.TargetSearchesThisTick;
            }
            return searches;
        }

        private static float HealthAfterVolleys(UnitKind defenderKind, int volleys)
        {
            var positions = new[]
            {
                new float2(-6, -0.3f), new float2(-6, -0.1f), new float2(-6, 0.1f), new float2(-6, 0.3f), float2.zero
            };
            var teams = new[] { 0, 0, 0, 0, 1 };
            var kinds = new[] { UnitKind.Archer, UnitKind.Archer, UnitKind.Archer, UnitKind.Archer, defenderKind };
            using var combat = new CombatHarness(positions, teams, kinds);
            for (int tick = 0; tick < volleys * 24; tick++)
            {
                combat.Prepare(tick);
                combat.System.Resolve(combat.Store, combat.SquadFrames, combat.LivingUnits, combat.Grid, tick);
                combat.Grid.Rebuild(combat.Store.Positions, combat.Store.Formations, combat.SquadFrames);
            }
            return combat.Store.Count > 4 ? combat.Store.Combat[4].Health : 0;
        }

        private static int[] RunGuardianTrace()
        {
            using var battle = new BattleSimulation(new[]
            {
                new SquadSpawn(0, new float2(-5, 0), 20, 5, 1, UnitKind.Archer),
                new SquadSpawn(1, new float2(5, 0), 1, 1, 1, UnitKind.Guardian)
            });
            battle.StartBattle();
            var trace = new int[1200 * 4];
            int ticks = 0;
            var frame = battle.ReadFrame();
            while (ticks < 1200 && frame.Outcome == BattleOutcome.Ongoing)
            {
                battle.Step();
                frame = battle.ReadFrame();
                trace[ticks * 4] = (int)frame.Outcome;
                trace[ticks * 4 + 1] = frame.GetLivingCount(0);
                trace[ticks * 4 + 2] = frame.GetLivingCount(1);
                trace[ticks * 4 + 3] = frame.Attacks.Length;
                ticks++;
            }
            System.Array.Resize(ref trace, ticks * 4);
            return trace;
        }

        private sealed class CombatHarness : System.IDisposable
        {
            public readonly UnitStore Store;
            public readonly UnitSpatialGrid Grid;
            public readonly CombatSystem System;
            private readonly SquadFrame[] squads;
            private readonly SquadPassage[] passages;
            private readonly bool[] formationReady;
            public readonly SquadFrame[] SquadFrames;
            public readonly int[] LivingUnits = new int[2];

            public CombatHarness(float2[] positions, int[] teams, UnitKind[] kinds = null)
            {
                Store = new UnitStore(positions.Length);
                Grid = new UnitSpatialGrid(new float2(-50), new int2(50), 2, positions.Length);
                System = new CombatSystem(positions.Length, positions.Length);
                squads = new SquadFrame[positions.Length];
                SquadFrames = squads;
                passages = new SquadPassage[positions.Length];
                formationReady = new bool[positions.Length];
                for (int i = 0; i < positions.Length; i++)
                {
                    Store.TryCreate(positions[i], default, out _, new FormationSlot(i, default), kinds == null ? UnitKind.Infantry : kinds[i]);
                    squads[i] = new SquadFrame(teams[i], positions[i], positions[i]);
                    LivingUnits[teams[i]]++;
                    formationReady[i] = true;
                }
                System.StartBattle();
                Grid.Rebuild(Store.Positions, Store.Formations, squads);
            }

            public void Prepare(long tick) => System.Prepare(Store, Grid, squads, passages, formationReady, tick);

            public void Dispose()
            {
                System.Dispose();
                Grid.Dispose();
                Store.Dispose();
            }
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
