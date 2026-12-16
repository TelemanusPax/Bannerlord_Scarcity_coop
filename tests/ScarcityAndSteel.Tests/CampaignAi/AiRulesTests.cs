using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.CampaignAi
{
    public class AiRulesTests
    {
        private static readonly AiTuning Defaults = AiTuning.From(SettingsValues.Defaults());

        private static AiTuning With(string key, double value) => AiTuning.From(SettingsValues.Defaults().With(key, value));

        private static PlaceFacts Place(bool enemyLand = false, int enemies = 0, int friends = 0, bool strongFriend = false,
            bool border = false, bool village = false) =>
            new PlaceFacts
            {
                EnemyLand = enemyLand,
                EnemyTroops = enemies,
                FriendTroops = friends,
                StrongFriendNear = strongFriend,
                OwnBorder = border,
                IsVillage = village
            };

        [Theory]
        [InlineData(0f, 0)]
        [InlineData(-5f, 0)]
        [InlineData(float.NaN, 0)]
        [InlineData(110f, 100)]
        [InlineData(230f, 209)]    // 80 elves of Mirkwood
        [InlineData(145f, 132)]    // 100 orcs of Mordor
        public void Strength_counts_in_ordinary_soldiers(float strength, int expected)
        {
            Assert.Equal(expected, AiRules.OrdinarySoldiers(strength));
        }

        [Fact]
        public void Defaults_match_the_spec_and_every_rule_is_on()
        {
            Assert.True(Defaults.Cohesion);
            Assert.True(Defaults.Frontline);
            Assert.True(Defaults.SmallParty);
            Assert.Equal(50, Defaults.SmallThreshold);
            Assert.True(Defaults.AnyEnabled);
            Assert.True(Defaults.AlonePenalty < 1f);
            Assert.True(Defaults.TogetherBonus > 1f);
            Assert.True(Defaults.DefendVillageMult > 1f);
            Assert.True(Defaults.BorderPatrolMult > 1f);
            Assert.True(Defaults.EnemyLandPenalty < Defaults.AlonePenalty);
            Assert.True(Defaults.FollowWeight > 1f);
            Assert.True(Defaults.RegroupWeight < 1f);
        }

        [Fact]
        public void Ranges_convert_days_to_map_units()
        {
            var r = new AiRanges(Defaults, 80f);
            Assert.Equal(Defaults.CohesionRadiusDays * 80f, r.Company, 3);
            Assert.Equal(Defaults.SafeDepthDays * 80f, r.SafeDepth, 3);
            Assert.Equal(Defaults.BorderDepthDays * 80f, r.Border, 3);
            Assert.Equal(Defaults.SupportRadiusDays * 80f, r.Support, 3);
            Assert.Equal(Defaults.FollowMaxDays * 80f, r.Follow, 3);
            Assert.Equal(Defaults.RegroupMaxDays * 80f, r.Regroup, 3);
        }

        [Theory]
        [InlineData(49, 50, true)]
        [InlineData(50, 50, false)]
        [InlineData(0, 50, true)]
        [InlineData(10, 0, false)]
        public void Small_means_fewer_healthy_troops_than_the_threshold(int troops, int threshold, bool expected)
        {
            Assert.Equal(expected, AiRules.IsSmall(troops, threshold));
        }

        [Fact]
        public void Outnumbered_compares_enemies_with_own_plus_friendly_troops()
        {
            Assert.False(AiRules.IsOutnumbered(0, 0, 0, 1f));
            Assert.True(AiRules.IsOutnumbered(101, 100, 0, 1f));
            Assert.False(AiRules.IsOutnumbered(100, 100, 0, 1f));
            Assert.False(AiRules.IsOutnumbered(150, 100, 60, 1f));
            Assert.True(AiRules.IsOutnumbered(150, 100, 60, 0.5f));
        }

        [Fact]
        public void Cohesion_leaves_safe_places_alone()
        {
            Assert.Equal(1f, AiRules.CohesionFactor(Place(), 100, Defaults));
            Assert.Equal(1f, AiRules.CohesionFactor(Place(friends: 300), 100, Defaults));
        }

        [Fact]
        public void Cohesion_holds_back_outnumbered_or_lonely_lords_and_rewards_company()
        {
            // Outnumbered, alone or with too few friends.
            Assert.Equal(Defaults.AlonePenalty, AiRules.CohesionFactor(Place(enemies: 300), 100, Defaults));
            Assert.Equal(Defaults.AlonePenalty, AiRules.CohesionFactor(Place(enemies: 300, friends: 100), 100, Defaults));
            // Contested but with enough company.
            Assert.Equal(Defaults.TogetherBonus, AiRules.CohesionFactor(Place(enemies: 300, friends: 250), 100, Defaults));
            Assert.Equal(Defaults.TogetherBonus, AiRules.CohesionFactor(Place(enemyLand: true, friends: 50), 100, Defaults));
            // Alone in enemy land: held back even when no enemy lord is near.
            Assert.Equal(Defaults.AlonePenalty, AiRules.CohesionFactor(Place(enemyLand: true), 100, Defaults));
            // Alone on own soil with only weaker enemies about: tolerated.
            Assert.Equal(1f, AiRules.CohesionFactor(Place(enemies: 50), 100, Defaults));
        }

        [Fact]
        public void Cohesion_judges_field_actions_and_village_visits_only()
        {
            Assert.True(AiRules.CohesionApplies(AiOptionKind.Patrol, false));
            Assert.True(AiRules.CohesionApplies(AiOptionKind.Raid, true));
            Assert.True(AiRules.CohesionApplies(AiOptionKind.Besiege, false));
            Assert.True(AiRules.CohesionApplies(AiOptionKind.Defend, true));
            Assert.True(AiRules.CohesionApplies(AiOptionKind.Visit, true));
            Assert.False(AiRules.CohesionApplies(AiOptionKind.Visit, false));
            Assert.False(AiRules.CohesionApplies(AiOptionKind.Engage, false));
            Assert.False(AiRules.CohesionApplies(AiOptionKind.Escort, false));
            Assert.False(AiRules.CohesionApplies(AiOptionKind.Other, false));
        }

        [Fact]
        public void Nothing_changes_in_peacetime()
        {
            var raidAlone = Place(enemyLand: true, enemies: 900);
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Raid, raidAlone, 20, true, false, Defaults));
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Defend, Place(village: true), 20, true, false, Defaults));
        }

        [Fact]
        public void Front_line_boosts_village_defence_and_border_patrols()
        {
            Assert.Equal(Defaults.DefendVillageMult,
                AiRules.OptionMultiplier(AiOptionKind.Defend, Place(village: true), 100, false, true, Defaults), 4);
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Defend, Place(), 100, false, true, Defaults), 4);
            Assert.Equal(Defaults.BorderPatrolMult,
                AiRules.OptionMultiplier(AiOptionKind.Patrol, Place(border: true), 100, false, true, Defaults), 4);
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Patrol, Place(), 100, false, true, Defaults), 4);
            // With company at a contested border village the two rules combine.
            Assert.Equal(Defaults.DefendVillageMult * Defaults.TogetherBonus,
                AiRules.OptionMultiplier(AiOptionKind.Defend, Place(village: true, enemies: 80, friends: 100), 100, false, true,
                    Defaults), 4);
        }

        [Fact]
        public void Small_parties_avoid_enemy_land_unless_a_strong_friend_is_there()
        {
            var alone = Place(enemyLand: true);
            var withArmy = Place(enemyLand: true, strongFriend: true, friends: 600);
            Assert.Equal(Defaults.AlonePenalty * Defaults.EnemyLandPenalty,
                AiRules.OptionMultiplier(AiOptionKind.Raid, alone, 30, true, true, Defaults), 4);
            Assert.Equal(Defaults.TogetherBonus,
                AiRules.OptionMultiplier(AiOptionKind.Raid, withArmy, 30, true, true, Defaults), 4);
            // Chasing a party into enemy land is held back too; at home it is not.
            Assert.Equal(Defaults.EnemyLandPenalty,
                AiRules.OptionMultiplier(AiOptionKind.Engage, alone, 30, true, true, Defaults), 4);
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Engage, Place(), 30, true, true, Defaults), 4);
            // Following is never penalised; big parties are not small.
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Escort, alone, 30, true, true, Defaults), 4);
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Engage, alone, 30, false, true, Defaults), 4);
        }

        [Fact]
        public void Each_toggle_switches_its_rule_off()
        {
            var noFront = With(K.AiFrontline, 0);
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Defend, Place(village: true), 100, false, true, noFront));

            var noCohesion = With(K.AiCohesion, 0);
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Raid, Place(enemyLand: true, enemies: 900), 100, false, true,
                noCohesion));
            Assert.False(AiRules.NeedsRegroup(Place(enemies: 900), 100, noCohesion));

            var noSmall = With(K.AiSmallParty, 0);
            Assert.Equal(1f, AiRules.OptionMultiplier(AiOptionKind.Engage, Place(enemyLand: true), 10, true, true, noSmall));

            var none = AiTuning.From(SettingsValues.Defaults().With(K.AiFrontline, 0).With(K.AiCohesion, 0)
                .With(K.AiSmallParty, 0));
            Assert.False(none.AnyEnabled);
        }

        [Fact]
        public void Boosts_never_overtake_army_gathering_but_penalties_always_apply()
        {
            // No gathering option: plain multiplication.
            Assert.Equal(3f, AiRules.Apply(2f, 1.5f, 0f), 4);
            // Below a gathering option: the boost stops just under it.
            Assert.Equal(2.5f * AiRules.GatherMargin, AiRules.Apply(2f, 1.5f, 2.5f), 4);
            // Already above the gathering option: free to grow.
            Assert.Equal(4.5f, AiRules.Apply(3f, 1.5f, 2.5f), 4);
            // A capped boost never lowers the score.
            Assert.Equal(2.49f, AiRules.Apply(2.49f, 1.5f, 2.5f), 4);
            // Penalties ignore the cap.
            Assert.Equal(1f, AiRules.Apply(2f, 0.5f, 2.5f), 4);
            // Unchanged cases.
            Assert.Equal(2f, AiRules.Apply(2f, 1f, 2.5f), 4);
            Assert.Equal(0f, AiRules.Apply(0f, 3f, 0f), 4);
        }

        [Fact]
        public void Added_options_score_relative_to_the_best_field_action()
        {
            Assert.Equal(2.4f, AiRules.AddedScore(2f, 1.2f, 0f), 4);
            Assert.Equal(AiRules.NeutralScore * 0.9f, AiRules.AddedScore(0f, 0.9f, 0f), 4);
            Assert.Equal(0f, AiRules.AddedScore(2f, 0f, 0f), 4);
            // Kept below a better army-gathering option.
            Assert.Equal(2.2f * AiRules.GatherMargin, AiRules.AddedScore(2f, 1.2f, 2.2f), 4);
            // Not capped when the field action already beat gathering.
            Assert.Equal(3.6f, AiRules.AddedScore(3f, 1.2f, 2.2f), 4);
        }

        [Fact]
        public void Regroup_when_outnumbered_or_alone_in_enemy_land()
        {
            Assert.True(AiRules.NeedsRegroup(Place(enemies: 300), 100, Defaults));
            Assert.True(AiRules.NeedsRegroup(Place(enemyLand: true), 100, Defaults));
            Assert.False(AiRules.NeedsRegroup(Place(enemyLand: true, friends: 80), 100, Defaults));
            Assert.False(AiRules.NeedsRegroup(Place(enemies: 50), 100, Defaults));
            Assert.False(AiRules.NeedsRegroup(Place(), 100, Defaults));
            Assert.False(AiRules.NeedsRegroup(Place(enemies: 300), 100, With(K.AiCohesionRegroupWeight, 0)));
        }

        [Fact]
        public void Survey_measures_enemies_friends_and_support_around_a_place()
        {
            // Groups: 0 = us, 1 = enemy.
            var war = new[] { false, true, true, false };
            var anchors = new PointSet();
            var self = anchors.Add(0, 0, 30, 0, 0);                         // the asking party
            anchors.Add(20, 0, 40, 0, 0);                                   // small friend close by
            anchors.Add(300, 0, 0, 0, 500, 0, PointSet.FlagArmy);           // friendly army heading here
            anchors.Add(60, 0, 200, 1, 0);                                  // enemy lord within a day
            anchors.Add(400, 0, 900, 1, PointSet.FlagArmy);                 // enemy army far away
            var r = new AiRanges(Defaults, 80f);                            // company 40, safe depth 80, support 40

            var f = AiRules.Survey(anchors, war, 2, 0, self, 0, 0, r, 50, false, true, true);
            Assert.Equal(200, f.EnemyTroops);
            Assert.Equal(540, f.FriendTroops);
            Assert.True(f.StrongFriendNear);
            Assert.True(f.OwnBorder);
            Assert.True(f.IsVillage);
            Assert.False(f.EnemyLand);

            // Far out in the open: nobody around.
            var g = AiRules.Survey(anchors, war, 2, 0, self, 0, 1000, r, 50, true, false, false);
            Assert.Equal(0, g.EnemyTroops);
            Assert.Equal(0, g.FriendTroops);
            Assert.False(g.StrongFriendNear);
            Assert.True(g.EnemyLand);
        }

        [Fact]
        public void Enemy_land_is_decided_by_the_nearest_settlement()
        {
            var war = new[] { false, true, true, false };
            var settlements = new PointSet();
            settlements.Add(0, 0, 0, 0, 0);
            settlements.Add(100, 0, 0, 1, 0);
            Assert.False(AiRules.IsEnemyLand(settlements, war, 2, 0, 30, 0));
            Assert.True(AiRules.IsEnemyLand(settlements, war, 2, 0, 70, 0));
            Assert.False(AiRules.IsEnemyLand(new PointSet(), war, 2, 0, 70, 0));
            Assert.False(AiRules.IsAtWar(war, 2, 0, -1));
            Assert.True(AiRules.IsAtWar(war, 2, 1, 0));
        }
    }
}
