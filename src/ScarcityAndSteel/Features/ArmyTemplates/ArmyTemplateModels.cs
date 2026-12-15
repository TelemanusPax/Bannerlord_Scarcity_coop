using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Culture;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.CultureArmies
{
    /// <summary>Culture army templates, campaign side (spec section 5): recruiting (Harmony) and upgrading (model).</summary>
    public sealed class ArmyTemplatesFeature : Feature
    {
        public override string Id => "army.templates";

        public override string ToggleKey => K.ArmyTemplates;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsTroopUpgradeModel());
        }

        public override void OnGameEnd(Game game) => TroopCatalog.Forget();
    }

    /// <summary>Template recruit rarities (spec section 5): which recruit types notables offer.</summary>
    public sealed class RecruitRarityFeature : Feature
    {
        public override string Id => "army.rarity";

        public override string ToggleKey => K.ArmyRarity;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsVolunteerModel());
        }

        public override void OnGameEnd(Game game)
        {
            RecruitRarity.Forget();
            TroopCatalog.Forget();
        }

        public override string Describe() => Campaign.Current == null ? null : "noble recruit shares " + RecruitRarity.DescribeShares();
    }

    /// <summary>
    /// AI lords upgrade along the branch that best fills their template's gaps (when one branch is clearly better);
    /// otherwise the game's own preference stands. Everything else is delegated.
    /// </summary>
    internal sealed class SnsTroopUpgradeModel : PartyTroopUpgradeModel
    {
        public override bool CanPartyUpgradeTroopToTarget(PartyBase party, CharacterObject character, CharacterObject target)
            => BaseModel.CanPartyUpgradeTroopToTarget(party, character, target);

        public override bool IsTroopUpgradeable(PartyBase party, CharacterObject character)
            => BaseModel.IsTroopUpgradeable(party, character);

        public override bool DoesPartyHaveRequiredItemsForUpgrade(PartyBase party, CharacterObject upgradeTarget)
            => BaseModel.DoesPartyHaveRequiredItemsForUpgrade(party, upgradeTarget);

        public override bool DoesPartyHaveRequiredPerksForUpgrade(PartyBase party, CharacterObject character, CharacterObject upgradeTarget,
            out PerkObject requiredPerk)
            => BaseModel.DoesPartyHaveRequiredPerksForUpgrade(party, character, upgradeTarget, out requiredPerk);

        public override ExplainedNumber GetGoldCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget)
            => BaseModel.GetGoldCostForUpgrade(party, characterObject, upgradeTarget);

        public override int GetXpCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget)
            => BaseModel.GetXpCostForUpgrade(party, characterObject, upgradeTarget);

        public override int GetSkillXpFromUpgradingTroops(PartyBase party, CharacterObject troop, int numberOfTroops)
            => BaseModel.GetSkillXpFromUpgradingTroops(party, troop, numberOfTroops);

        public override float GetUpgradeChanceForTroopUpgrade(PartyBase party, CharacterObject troop, int upgradeTargetIndex)
        {
            var result = BaseModel.GetUpgradeChanceForTroopUpgrade(party, troop, upgradeTargetIndex);
            if (!Settings.On(K.ArmyTemplates) || !Settings.On(K.ArmyTemplatesUpgrades)) return result;
            try
            {
                var best = TemplateRecruiting.BestUpgradeBranch(party, troop);
                if (best >= 0) return upgradeTargetIndex == best ? 9999f : 1f;
            }
            catch (Exception ex)
            {
                Log.Error("army.templates", ex, "upgrade choice");
            }

            return result;
        }
    }

    /// <summary>
    /// Chooses which of its culture's two recruit lines a notable offers today (only the type; how many recruits
    /// appear stays with the volunteer production rate). Everything else is delegated, so it chains with other
    /// VolunteerModel decorators.
    /// </summary>
    internal sealed class SnsVolunteerModel : VolunteerModel
    {
        public override int MaxVolunteerTier => BaseModel.MaxVolunteerTier;

        public override int MaximumIndexHeroCanRecruitFromHero(Hero buyerHero, Hero sellerHero, int useValueAsRelation = -101)
            => BaseModel.MaximumIndexHeroCanRecruitFromHero(buyerHero, sellerHero, useValueAsRelation);

        public override int MaximumIndexGarrisonCanRecruitFromHero(Settlement settlement, Hero sellerHero)
            => BaseModel.MaximumIndexGarrisonCanRecruitFromHero(settlement, sellerHero);

        public override float GetDailyVolunteerProductionProbability(Hero hero, int index, Settlement settlement)
            => BaseModel.GetDailyVolunteerProductionProbability(hero, index, settlement);

        public override bool CanHaveRecruits(Hero hero) => BaseModel.CanHaveRecruits(hero);

        public override CharacterObject GetBasicVolunteer(Hero hero)
        {
            var result = BaseModel.GetBasicVolunteer(hero);
            if (!Settings.On(K.ArmyRarity)) return result;
            try
            {
                return RecruitRarity.Choose(hero, result) ?? result;
            }
            catch (Exception ex)
            {
                Log.Error("army.rarity", ex, "GetBasicVolunteer");
                return result;
            }
        }
    }

    /// <summary>
    /// Recruit rarities. In the game, a notable offers his culture's noble line (e.g. Khuzait Noble's Son) only in a
    /// castle's village, which is what makes a Horse Archer Horde so hard to raise. Here each culture gets the noble
    /// share that fits the average of its two templates best (within limits); castle villages still give nobles first
    /// and the rest of the share is spread over every other notable. The total number of recruits is untouched.
    /// Deterministic: the daily choice is a hash of the notable and the day.
    /// </summary>
    internal static class RecruitRarity
    {
        private static readonly object Gate = new object();
        private static Campaign _campaign;
        private static long _day = long.MinValue;
        private static Dictionary<string, double> _castleVillageFraction = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>At the campaign's end, so nothing of it stays in memory (DECISIONS PF5).</summary>
        internal static void Forget()
        {
            lock (Gate)
            {
                _campaign = null;
                _day = long.MinValue;
                _castleVillageFraction = new Dictionary<string, double>(StringComparer.Ordinal);
            }
        }

        public static CharacterObject Choose(Hero hero, CharacterObject gameChoice)
        {
            var culture = hero?.Culture;
            if (culture == null || gameChoice == null || !culture.IsMainCulture) return gameChoice;
            var basic = culture.BasicTroop;
            var elite = culture.EliteBasicTroop;
            if (basic == null || elite == null || basic == elite) return gameChoice;
            if (gameChoice != basic && gameChoice != elite) return gameChoice; // something else chose a special troop: keep it

            var share = TroopCatalog.EliteShare(culture, Settings.Double(K.ArmyRarityMinElite), Settings.Double(K.ArmyRarityMaxElite));
            if (double.IsNaN(share)) return gameChoice;
            RecruitMix.SplitByCastleVillages(share, CastleVillageFraction(culture), out var castleVillageChance, out var otherChance);
            var settlement = hero.CurrentSettlement;
            var inCastleVillage = hero.IsRuralNotable && settlement != null && settlement.IsVillage && settlement.Village?.Bound != null &&
                                  settlement.Village.Bound.IsCastle;
            var gameChance = gameChoice == elite ? 1.0 : 0.0;
            var chance = RecruitMix.Blend(gameChance, inCastleVillage ? castleVillageChance : otherChance, Settings.Double(K.ArmyRarityStrength));
            return RecruitMix.Roll(hero.StringId + ":" + CultureCommon.Today().ToString(CultureInfo.InvariantCulture), chance) ? elite : basic;
        }

        /// <summary>Share of a culture's recruit-giving notables that live in castle villages (recounted once a day).</summary>
        private static double CastleVillageFraction(CultureObject culture)
        {
            lock (Gate)
            {
                var today = CultureCommon.Today();
                if (_day != today || !ReferenceEquals(_campaign, Campaign.Current))
                {
                    _day = today;
                    _campaign = Campaign.Current;
                    _castleVillageFraction = CountCastleVillageFractions();
                }

                return _castleVillageFraction.TryGetValue(culture.StringId, out var v) ? v : 0;
            }
        }

        private static Dictionary<string, double> CountCastleVillageFractions()
        {
            var all = new Dictionary<string, int>(StringComparer.Ordinal);
            var inCastleVillages = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var settlement in Settlement.All)
            {
                if (settlement == null || (!settlement.IsTown && !settlement.IsVillage)) continue;
                var castleVillage = settlement.IsVillage && settlement.Village?.Bound != null && settlement.Village.Bound.IsCastle;
                foreach (var notable in settlement.Notables)
                {
                    if (notable == null || !notable.IsAlive || !notable.CanHaveRecruits || notable.Culture == null) continue;
                    var id = notable.Culture.StringId;
                    all.TryGetValue(id, out var n);
                    all[id] = n + 1;
                    if (!castleVillage || !notable.IsRuralNotable) continue;
                    inCastleVillages.TryGetValue(id, out var c);
                    inCastleVillages[id] = c + 1;
                }
            }

            var result = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var kv in all)
            {
                inCastleVillages.TryGetValue(kv.Key, out var c);
                result[kv.Key] = kv.Value > 0 ? c / (double)kv.Value : 0;
            }

            return result;
        }

        /// <summary>For sns.status: each templated culture's noble share at the current settings.</summary>
        public static string DescribeShares()
        {
            var sb = new StringBuilder();
            var cultures = MBObjectManager.Instance?.GetObjectTypeList<CultureObject>();
            if (cultures == null) return string.Empty;
            var list = new List<CultureObject>();
            foreach (var c in cultures)
            {
                if (c != null && c.IsMainCulture && ArmyTemplates.ForCulture(c.StringId).Count > 0) list.Add(c);
            }

            list.Sort((a, b) => string.CompareOrdinal(a.StringId, b.StringId));
            foreach (var c in list)
            {
                var share = TroopCatalog.EliteShare(c, Settings.Double(K.ArmyRarityMinElite), Settings.Double(K.ArmyRarityMaxElite));
                if (double.IsNaN(share)) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(c.StringId).Append(' ').Append((share * 100).ToString("0", CultureInfo.InvariantCulture)).Append('%');
            }

            return sb.ToString();
        }
    }
}
