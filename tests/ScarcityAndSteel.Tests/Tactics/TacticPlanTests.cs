using System.Linq;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Tactics;
using Xunit;

namespace ScarcityAndSteel.Tests.Tactics
{
    public class TacticPlanTests
    {
        private static TacticThresholds DefaultThresholds()
        {
            var d = SettingsValues.Defaults();
            return new TacticThresholds
            {
                CommitEnemyLossPercent = d.Get(K.TacticsCommitEnemyLoss),
                CommitSeconds = d.Get(K.TacticsCommitSeconds),
                AssaultEnemyLossPercent = d.Get(K.TacticsAssaultEnemyLoss),
                AssaultSeconds = d.Get(K.TacticsAssaultSeconds),
                FallbackRatio = d.Get(K.TacticsFallbackRatio)
            };
        }

        private static TacticSituation Situation(double seconds, double enemyLoss, double ratio = 1, double startRatio = 1)
        {
            return new TacticSituation
            {
                ElapsedSeconds = seconds,
                EnemyLossFraction = enemyLoss,
                OwnToEnemyRatio = ratio,
                StartOwnToEnemyRatio = startRatio
            };
        }

        [Fact]
        public void Every_template_has_a_plan_and_every_plan_a_template()
        {
            // One list of plans serves both worlds, so a template's id may not come twice.
            var templates = ArmyTemplates.Of(Edition.Calradia).Concat(ArmyTemplates.Of(Edition.MiddleEarth)).Select(t => t.Id).ToList();
            Assert.Equal(templates.Count, templates.Distinct().Count());
            Assert.Equal(templates.OrderBy(id => id), TacticPlans.All.Select(p => p.TemplateId).OrderBy(id => id));
            Assert.Null(TacticPlans.For("nope"));
        }

        [Fact]
        public void Twelve_templates_share_six_plan_styles()
        {
            Assert.Equal(6, TacticPlans.All.Select(p => p.Style).Distinct().Count());
        }

        [Fact]
        public void Plans_follow_their_template_tactics()
        {
            // Shield walls hold or advance as a wall with ranged troops behind.
            Assert.Equal(InfantryOrder.Hold, TacticPlans.For("empire_legion").Opening.Infantry);
            Assert.Equal(RangedOrder.BehindInfantry, TacticPlans.For("empire_legion").Opening.Ranged);
            Assert.Equal(InfantryOrder.CautiousAdvance, TacticPlans.For("sturgia_shieldwall").Opening.Infantry);
            // Horse archer armies harass and keep the melee cavalry back until the enemy is weakened.
            Assert.Equal(HorseArcherOrder.Harass, TacticPlans.For("khuzait_horde").Opening.HorseArchers);
            Assert.Equal(CavalryOrder.Reserve, TacticPlans.For("khuzait_horde").Opening.Cavalry);
            Assert.Equal(CavalryOrder.Charge, TacticPlans.For("khuzait_horde").Commit.Cavalry);
            // Knights stay together and charge flanks repeatedly.
            Assert.True(TacticPlans.For("vlandia_knights").KeepCavalryTogether);
            Assert.Equal(CavalryOrder.RepeatedCharge, TacticPlans.For("vlandia_knights").Commit.Cavalry);
            // Fians hold the high ground behind an infantry screen.
            Assert.Equal(InfantryOrder.HoldHighGround, TacticPlans.For("battania_fian").Opening.Infantry);
            Assert.Equal(RangedOrder.BehindInfantry, TacticPlans.For("battania_fian").Opening.Ranged);
            // Battanian infantry advances only once the enemy is weakened.
            Assert.Equal(InfantryOrder.Hold, TacticPlans.For("battania_infantry").Opening.Infantry);
            Assert.Equal(InfantryOrder.Advance, TacticPlans.For("battania_infantry").Commit.Infantry);
            // Everybody charges in the assault phase.
            foreach (var p in TacticPlans.All)
            {
                Assert.Equal(InfantryOrder.Charge, p.OrdersFor(TacticPhase.Assault).Infantry);
                Assert.Equal(CavalryOrder.Charge, p.OrdersFor(TacticPhase.Assault).Cavalry);
            }
        }

        [Theory]
        [InlineData("vlandia", 15, 5, 10, 70, 0, "vlandia_knights")]
        [InlineData("vlandia", 30, 10, 30, 30, 0, "vlandia_combined")]
        [InlineData("vlandia", 40, 10, 40, 10, 0, "vlandia_combined")]
        [InlineData("khuzait", 0, 0, 0, 20, 80, "khuzait_horde")]
        [InlineData("khuzait", 40, 10, 0, 10, 40, "khuzait_mounted")]
        [InlineData("battania", 25, 65, 0, 10, 0, "battania_fian")]
        [InlineData("battania", 60, 30, 0, 10, 0, "battania_infantry")]
        [InlineData("empire", 70, 15, 5, 10, 0, "empire_legion")]
        [InlineData("empire", 40, 10, 10, 40, 0, "empire_cataphract")]
        [InlineData("sturgia", 75, 20, 0, 5, 0, "sturgia_shieldwall")]
        [InlineData("sturgia", 70, 20, 0, 10, 0, "sturgia_shieldwall")]
        [InlineData("sturgia", 60, 5, 0, 35, 0, "sturgia_shock")]
        [InlineData("sturgia", 60, 10, 0, 30, 0, "sturgia_shock")]
        [InlineData("aserai", 10, 10, 0, 50, 30, "aserai_cavalry")]
        [InlineData("aserai", 40, 25, 0, 20, 15, "aserai_combined")]
        public void Commander_uses_the_culture_template_closest_to_the_army(string culture, int inf, int arch, int xbow,
            int cav, int ha, string expected)
        {
            var t = TacticSelector.Select(culture, new double[] { inf, arch, xbow, cav, ha }, false);
            Assert.Equal(expected, t.Id);
        }

        [Fact]
        public void Cultures_without_templates_use_vanilla_unless_borrowing_is_allowed()
        {
            var composition = new double[] { 0, 0, 0, 20, 80 };
            Assert.Null(TacticSelector.Select("looters", composition, false));
            Assert.Null(TacticSelector.Select(null, composition, false));
            Assert.Equal("khuzait_horde", TacticSelector.Select("looters", composition, true).Id);
            Assert.False(SettingsValues.Defaults().GetBool(K.TacticsOtherCultures));
        }

        [Fact]
        public void Selection_is_deterministic_for_ties()
        {
            var empty = new double[5];
            Assert.Equal(TacticSelector.Select("empire", empty, false).Id, TacticSelector.Select("empire", empty, false).Id);
            Assert.Equal("empire_legion", TacticSelector.Select("empire", empty, false).Id);
        }

        [Theory]
        [InlineData(false, false, false, TroopRole.Infantry)]
        [InlineData(false, true, false, TroopRole.Archer)]
        [InlineData(false, false, true, TroopRole.Crossbow)]
        [InlineData(true, false, false, TroopRole.Cavalry)]
        [InlineData(true, true, false, TroopRole.HorseArcher)]
        [InlineData(true, false, true, TroopRole.HorseArcher)]
        public void Soldiers_are_counted_by_role(bool mounted, bool bow, bool crossbow, TroopRole expected)
        {
            Assert.Equal(expected, TacticSelector.RoleOf(mounted, bow, crossbow));
        }

        [Fact]
        public void Plan_commits_when_the_enemy_is_weakened_or_time_runs_out()
        {
            var plan = TacticPlans.For("empire_legion"); // scale 1
            var t = DefaultThresholds();
            Assert.Equal(TacticPhase.Opening, TacticBrain.NextPhase(plan, TacticPhase.Opening, Situation(10, 0.1), t));
            Assert.Equal(TacticPhase.Commit, TacticBrain.NextPhase(plan, TacticPhase.Opening, Situation(10, 0.3), t));
            Assert.Equal(TacticPhase.Commit, TacticBrain.NextPhase(plan, TacticPhase.Opening, Situation(150, 0.0), t));
            Assert.Equal(TacticPhase.Assault, TacticBrain.NextPhase(plan, TacticPhase.Commit, Situation(160, 0.6), t));
            Assert.Equal(TacticPhase.Assault, TacticBrain.NextPhase(plan, TacticPhase.Opening, Situation(300, 0.0), t));
            // Phases never go back.
            Assert.Equal(TacticPhase.Commit, TacticBrain.NextPhase(plan, TacticPhase.Commit, Situation(0, 0.0), t));
        }

        [Fact]
        public void Aggressive_plans_commit_earlier_patient_ones_later()
        {
            var t = DefaultThresholds();
            var s = Situation(100, 0.2);
            Assert.Equal(TacticPhase.Commit, TacticBrain.NextPhase(TacticPlans.For("sturgia_shock"), TacticPhase.Opening, s, t));
            Assert.Equal(TacticPhase.Opening, TacticBrain.NextPhase(TacticPlans.For("empire_legion"), TacticPhase.Opening, s, t));
            Assert.Equal(TacticPhase.Opening,
                TacticBrain.NextPhase(TacticPlans.For("battania_fian"), TacticPhase.Opening, Situation(160, 0.3), t));
        }

        [Fact]
        public void Losing_side_hands_back_to_vanilla_and_stays_there()
        {
            var plan = TacticPlans.For("vlandia_combined");
            var t = DefaultThresholds();
            Assert.Equal(TacticPhase.Fallback, TacticBrain.NextPhase(plan, TacticPhase.Commit, Situation(60, 0.1, 0.3, 1.0), t));
            Assert.Equal(TacticPhase.Fallback, TacticBrain.NextPhase(plan, TacticPhase.Fallback, Situation(60, 0.9, 3.0, 1.0), t));
            // Outnumbered from the start but holding its own: keep the plan.
            Assert.Equal(TacticPhase.Opening, TacticBrain.NextPhase(plan, TacticPhase.Opening, Situation(10, 0.0, 0.3, 0.3), t));
            Assert.Equal(0f, TacticBrain.Weight(true, TacticPhase.Fallback));
            Assert.Equal(0f, TacticBrain.Weight(false, TacticPhase.Opening));
            Assert.Equal(TacticBrain.PlanWeight, TacticBrain.Weight(true, TacticPhase.Commit));
        }
    }
}
