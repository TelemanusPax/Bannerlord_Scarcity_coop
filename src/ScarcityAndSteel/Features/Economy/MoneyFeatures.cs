using System;
using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Economy
{
    /// <summary>
    /// Spec 8, wages x0.2 for players and AI. Scales PartyWageModel.GetTotalWage exactly (every vanilla line is kept
    /// in the tooltip). Per-troop wage displays (GetCharacterWage) stay vanilla: scaling small integers by 0.2 would
    /// round most of them to 0. Model: every machine, deterministic.
    /// </summary>
    public sealed class WageFeature : Feature
    {
        internal const string FeatureId = "economy.wages";

        public override string Id => FeatureId;
        public override string ToggleKey => K.EconomyWages;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsPartyWageModel());

        public override string Describe() => "party wages x" + Settings.Double(K.EconomyWageMult).ToString("0.##");
    }

    public sealed class SnsPartyWageModel : PartyWageModel
    {
        private static readonly TextObject WageText = new TextObject("{=!}Scarcity & Steel wage rate");

        public override int MaxWagePaymentLimit => BaseModel.MaxWagePaymentLimit;

        public override int GetCharacterWage(CharacterObject character) => BaseModel.GetCharacterWage(character);

        public override ExplainedNumber GetTroopRecruitmentCost(CharacterObject troop, Hero buyerHero, bool withoutItemCost = false)
            => BaseModel.GetTroopRecruitmentCost(troop, buyerHero, withoutItemCost);

        public override ExplainedNumber GetTotalWage(MobileParty mobileParty, TroopRoster troopRoster, bool includeDescriptions = false)
        {
            var result = BaseModel.GetTotalWage(mobileParty, troopRoster, includeDescriptions);
            try
            {
                if (Settings.On(K.EconomyWages)) ExplainedNumbers.Scale(ref result, Settings.Float(K.EconomyWageMult), WageText);
            }
            catch (Exception ex)
            {
                Log.Error(WageFeature.FeatureId, ex, "GetTotalWage");
            }
            return result;
        }
    }

    /// <summary>Spec 8, troop upgrade gold cost x7 (players and AI). Model: every machine, deterministic.</summary>
    public sealed class UpgradeCostFeature : Feature
    {
        internal const string FeatureId = "economy.upgrade";

        public override string Id => FeatureId;
        public override string ToggleKey => K.EconomyUpgrade;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsUpgradeCostModel());

        public override string Describe() => "upgrade cost x" + Settings.Double(K.EconomyUpgradeMult).ToString("0.##");
    }

    public sealed class SnsUpgradeCostModel : PartyTroopUpgradeModel
    {
        private static readonly TextObject UpgradeText = new TextObject("{=!}Scarcity & Steel upgrade cost");

        public override bool CanPartyUpgradeTroopToTarget(PartyBase party, CharacterObject character, CharacterObject target)
            => BaseModel.CanPartyUpgradeTroopToTarget(party, character, target);

        public override bool IsTroopUpgradeable(PartyBase party, CharacterObject character)
            => BaseModel.IsTroopUpgradeable(party, character);

        public override bool DoesPartyHaveRequiredItemsForUpgrade(PartyBase party, CharacterObject upgradeTarget)
            => BaseModel.DoesPartyHaveRequiredItemsForUpgrade(party, upgradeTarget);

        public override bool DoesPartyHaveRequiredPerksForUpgrade(PartyBase party, CharacterObject character,
            CharacterObject upgradeTarget, out PerkObject requiredPerk)
            => BaseModel.DoesPartyHaveRequiredPerksForUpgrade(party, character, upgradeTarget, out requiredPerk);

        public override int GetXpCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget)
            => BaseModel.GetXpCostForUpgrade(party, characterObject, upgradeTarget);

        public override int GetSkillXpFromUpgradingTroops(PartyBase party, CharacterObject troop, int numberOfTroops)
            => BaseModel.GetSkillXpFromUpgradingTroops(party, troop, numberOfTroops);

        public override float GetUpgradeChanceForTroopUpgrade(PartyBase party, CharacterObject troop, int upgradeTargetIndex)
            => BaseModel.GetUpgradeChanceForTroopUpgrade(party, troop, upgradeTargetIndex);

        public override ExplainedNumber GetGoldCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget)
        {
            var result = BaseModel.GetGoldCostForUpgrade(party, characterObject, upgradeTarget);
            try
            {
                if (Settings.On(K.EconomyUpgrade)) ExplainedNumbers.Scale(ref result, Settings.Float(K.EconomyUpgradeMult), UpgradeText);
            }
            catch (Exception ex)
            {
                Log.Error(UpgradeCostFeature.FeatureId, ex, "GetGoldCostForUpgrade");
            }
            return result;
        }
    }

    /// <summary>
    /// Spec 8, workshop revenue x15. What pays a workshop's owner in vanilla: once a day ClanFinanceModel pays the
    /// clan leader <c>max(0, capital - initial capital) / RevenueSmoothenFraction</c> per owned workshop and withdraws
    /// the same amount from the workshop (DefaultClanFinanceModel.CalculateHeroIncomeFromWorkshops). The decorator
    /// keeps that withdrawal vanilla (workshops don't go bankrupt) and adds (mult - 1) times the payout as a separate
    /// "Workshop revenue bonus" line of the clan's daily income, which ClanVariablesCampaignBehavior pays on the
    /// authority. Model: every machine (the clan finance tooltip shows the same bonus).
    /// </summary>
    public sealed class WorkshopFeature : Feature
    {
        internal const string FeatureId = "economy.workshop";

        public override string Id => FeatureId;
        public override string ToggleKey => K.EconomyWorkshop;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsClanFinanceModel());

        public override string Describe() => "workshop income x" + Settings.Double(K.EconomyWorkshopMult).ToString("0.##");
    }

    public sealed class SnsClanFinanceModel : ClanFinanceModel
    {
        private static readonly TextObject BonusText = new TextObject("{=!}Workshop revenue bonus");

        public override int PartyGoldLowerThreshold => BaseModel.PartyGoldLowerThreshold;

        public override ExplainedNumber CalculateClanGoldChange(Clan clan, bool includeDescriptions = false,
            bool applyWithdrawals = false, bool includeDetails = false)
        {
            var bonus = WorkshopBonus(clan); // before the base call: with applyWithdrawals it empties the workshops' profit
            var result = BaseModel.CalculateClanGoldChange(clan, includeDescriptions, applyWithdrawals, includeDetails);
            AddBonus(ref result, bonus);
            return result;
        }

        public override ExplainedNumber CalculateClanIncome(Clan clan, bool includeDescriptions = false,
            bool applyWithdrawals = false, bool includeDetails = false)
        {
            var bonus = WorkshopBonus(clan);
            var result = BaseModel.CalculateClanIncome(clan, includeDescriptions, applyWithdrawals, includeDetails);
            AddBonus(ref result, bonus);
            return result;
        }

        public override ExplainedNumber CalculateClanExpenses(Clan clan, bool includeDescriptions = false,
            bool applyWithdrawals = false, bool includeDetails = false)
            => BaseModel.CalculateClanExpenses(clan, includeDescriptions, applyWithdrawals, includeDetails);

        public override ExplainedNumber CalculateTownIncomeFromTariffs(Clan clan, Town town, bool applyWithdrawals = false)
            => BaseModel.CalculateTownIncomeFromTariffs(clan, town, applyWithdrawals);

        public override int CalculateTownIncomeFromProjects(Town town) => BaseModel.CalculateTownIncomeFromProjects(town);

        public override int CalculateNotableDailyGoldChange(Hero hero, bool applyWithdrawals)
            => BaseModel.CalculateNotableDailyGoldChange(hero, applyWithdrawals);

        public override int CalculateVillageIncome(Clan clan, Village village, bool applyWithdrawals = false)
            => BaseModel.CalculateVillageIncome(clan, village, applyWithdrawals);

        public override int CalculateOwnerIncomeFromCaravan(MobileParty caravan) => BaseModel.CalculateOwnerIncomeFromCaravan(caravan);

        public override int CalculateOwnerIncomeFromWorkshop(Workshop workshop) => BaseModel.CalculateOwnerIncomeFromWorkshop(workshop);

        public override float RevenueSmoothenFraction() => BaseModel.RevenueSmoothenFraction();

        /// <summary>Extra income for the clan leader's workshops (vanilla counts only the leader's).</summary>
        private int WorkshopBonus(Clan clan)
        {
            try
            {
                if (!Settings.On(K.EconomyWorkshop)) return 0;
                var workshops = clan?.Leader?.OwnedWorkshops;
                if (workshops == null || workshops.Count == 0) return 0;
                var mult = Settings.Double(K.EconomyWorkshopMult);
                long sum = 0;
                foreach (var workshop in workshops)
                {
                    if (workshop == null) continue;
                    sum += EconomyMath.WorkshopBonus(BaseModel.CalculateOwnerIncomeFromWorkshop(workshop), mult);
                }
                return sum > int.MaxValue ? int.MaxValue : sum < int.MinValue ? int.MinValue : (int)sum;
            }
            catch (Exception ex)
            {
                Log.Error(WorkshopFeature.FeatureId, ex, "workshop bonus");
                return 0;
            }
        }

        private static void AddBonus(ref ExplainedNumber result, int bonus)
        {
            if (bonus == 0) return;
            try
            {
                ExplainedNumbers.AddToResult(ref result, bonus, BonusText);
            }
            catch (Exception ex)
            {
                Log.Error(WorkshopFeature.FeatureId, ex, "add workshop bonus");
            }
        }
    }
}
