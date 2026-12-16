using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Spec 1, no spawning. After the starting armies, lord parties (AI, minor-faction and rebel clans included) and
    /// garrisons get no free troops. Paths closed once the campaign has started:
    /// <list type="bullet">
    /// <item>respawned / new lord parties filled from their clan's party template
    ///   (PartySizeLimitModel.FindAppropriateInitialRosterForMobileParty, decorator, every machine);</item>
    /// <item>free daily garrison growth (SettlementGarrisonModel.CalculateBaseGarrisonChange capped at 0; garrison
    ///   auto-recruitment from notables' volunteers stays);</item>
    /// <item>the 75 troops a successful rebellion adds to the rebel garrison (authority postfix);</item>
    /// <item>hourly "recruit from the map" of minor-faction parties (authority prefix);</item>
    /// <item>the troop a lord gets with a completed smithing order (authority prefix);</item>
    /// <item>the troops a kingdom gives a new vassal (VassalRewardsModel, every machine).</item>
    /// </list>
    /// Lords still take troops from their own garrisons (vanilla GarrisonTroopsCampaignBehavior). Bandits, deserters,
    /// caravans, villagers, militia and patrol parties are untouched. In Middle-earth the starting armies include those its
    /// added realms raise on the first day (<see cref="CampaignState.Opening"/>).
    /// </summary>
    public sealed class NoSpawnFeature : Feature
    {
        internal const string FeatureId = "recruit.no_spawn";

        public override string Id => FeatureId;
        public override string ToggleKey => K.RecruitNoSpawn;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsNoSpawnRosterModel());
            starter.AddModel(new SnsNoSpawnGarrisonModel());
            starter.AddModel(new SnsNoSpawnVassalRewardsModel());
        }

        /// <summary>True when free troops must be withheld now.</summary>
        internal static bool Active => Settings.On(K.RecruitNoSpawn) && CampaignState.Started;
    }

    /// <summary>Lord parties created after the campaign started begin with no template troops.</summary>
    public sealed class SnsNoSpawnRosterModel : PartySizeLimitModel
    {
        public override int MinimumNumberOfVillagersAtVillagerParty => BaseModel.MinimumNumberOfVillagersAtVillagerParty;

        public override ExplainedNumber GetPartyMemberSizeLimit(PartyBase party, bool isCurrentlyAtSea, bool includeDescriptions = false)
            => BaseModel.GetPartyMemberSizeLimit(party, isCurrentlyAtSea, includeDescriptions);

        public override ExplainedNumber GetPartyPrisonerSizeLimit(PartyBase party, bool includeDescriptions = false)
            => BaseModel.GetPartyPrisonerSizeLimit(party, includeDescriptions);

        public override ExplainedNumber CalculateGarrisonPartySizeLimit(Settlement settlement, bool includeDescriptions = false)
            => BaseModel.CalculateGarrisonPartySizeLimit(settlement, includeDescriptions);

        public override int GetClanTierPartySizeEffectForHero(Hero hero) => BaseModel.GetClanTierPartySizeEffectForHero(hero);

        public override int GetNextClanTierPartySizeEffectChangeForHero(Hero hero)
            => BaseModel.GetNextClanTierPartySizeEffectChangeForHero(hero);

        public override int GetAssumedPartySizeForLordParty(Hero leaderHero, IFaction partyMapFaction, Clan actualClan)
            => BaseModel.GetAssumedPartySizeForLordParty(leaderHero, partyMapFaction, actualClan);

        public override int GetIdealVillagerPartySize(Village village) => BaseModel.GetIdealVillagerPartySize(village);

        public override List<Ship> FindAppropriateInitialShipsForMobileParty(MobileParty party, PartyTemplateObject partyTemplate)
            => BaseModel.FindAppropriateInitialShipsForMobileParty(party, partyTemplate);

        public override TroopRoster FindAppropriateInitialRosterForMobileParty(MobileParty party, PartyTemplateObject partyTemplate)
        {
            try
            {
                // IsLordParty is set by MobileParty.CreateParty before the party component initialises the roster.
                if (party != null && party.IsLordParty && NoSpawnFeature.Active && !StartingArmy(party))
                {
                    Log.Debug("[" + NoSpawnFeature.FeatureId + "] no template troops for " + party.Name);
                    return TroopRoster.CreateDummyTroopRoster();
                }
            }
            catch (Exception ex)
            {
                Log.Error(NoSpawnFeature.FeatureId, ex, "FindAppropriateInitialRosterForMobileParty");
            }
            return BaseModel.FindAppropriateInitialRosterForMobileParty(party, partyTemplate);
        }

        /// <summary>
        /// Middle-earth's added realms raise their lords' starting armies on the campaign's first day instead of while it is
        /// created (DECISIONS ME6). A player's own clan never gets troops for nothing.
        /// </summary>
        private static bool StartingArmy(MobileParty party)
            => CampaignState.Opening && !PlayerHeroes.IsPlayersClan(party.LordPartyComponent?.Owner?.Clan ?? party.ActualClan);
    }

    /// <summary>Garrisons no longer grow for free (rebel clans' +2/day, issue effects); losses stay vanilla.</summary>
    public sealed class SnsNoSpawnGarrisonModel : SettlementGarrisonModel
    {
        private static readonly TextObject NoFreeTroopsText = new TextObject("{=!}Scarcity & Steel: no free garrison troops");

        private static readonly DefaultSettlementGarrisonModel GamesOwn = new DefaultSettlementGarrisonModel();

        /// <summary>
        /// What Tales from the Age of Men adds to the game's own garrison change for some peoples (the goblins of Blue Craig breed two a day):
        /// part of that people's character there, so it stays.
        /// </summary>
        private static float PeoplesOwn(Settlement settlement, float change)
            => GameWorld.MiddleEarth ? change - GamesOwn.CalculateBaseGarrisonChange(settlement).ResultNumber : 0f;

        public override ExplainedNumber GetMaximumDailyAutoRecruitmentCount(Town town, bool includeDescriptions = false)
            => BaseModel.GetMaximumDailyAutoRecruitmentCount(town, includeDescriptions);

        public override int FindNumberOfTroopsToTakeFromGarrison(MobileParty mobileParty, Settlement settlement,
            float idealGarrisonStrengthPerWalledCenter = 0f)
            => BaseModel.FindNumberOfTroopsToTakeFromGarrison(mobileParty, settlement, idealGarrisonStrengthPerWalledCenter);

        public override float GetMaximumDailyRepairAmount(Settlement settlement) => BaseModel.GetMaximumDailyRepairAmount(settlement);

        public override ExplainedNumber CalculateBaseGarrisonChange(Settlement settlement, bool includeDescriptions = false)
        {
            var result = BaseModel.CalculateBaseGarrisonChange(settlement, includeDescriptions);
            try
            {
                if (NoSpawnFeature.Active && result.ResultNumber > 0f) result.LimitMax(Math.Max(0f, PeoplesOwn(settlement, result.ResultNumber)), NoFreeTroopsText);
            }
            catch (Exception ex)
            {
                Log.Error(NoSpawnFeature.FeatureId, ex, "CalculateBaseGarrisonChange");
            }
            return result;
        }
    }

    /// <summary>A kingdom gives a new vassal no free troops (the equipment reward stays).</summary>
    public sealed class SnsNoSpawnVassalRewardsModel : VassalRewardsModel
    {
        public override float InfluenceReward => BaseModel.InfluenceReward;

        public override int RelationRewardWithLeader => BaseModel.RelationRewardWithLeader;

        public override ItemRoster GetEquipmentRewardsForJoiningKingdom(Kingdom kingdom)
            => BaseModel.GetEquipmentRewardsForJoiningKingdom(kingdom);

        public override TroopRoster GetTroopRewardsForJoiningKingdom(Kingdom kingdom)
        {
            try
            {
                if (NoSpawnFeature.Active) return TroopRoster.CreateDummyTroopRoster();
            }
            catch (Exception ex)
            {
                Log.Error(NoSpawnFeature.FeatureId, ex, "GetTroopRewardsForJoiningKingdom");
            }
            return BaseModel.GetTroopRewardsForJoiningKingdom(kingdom);
        }
    }

    /// <summary>Removes the 50 basic + 25 upgraded troops vanilla adds to a settlement taken over by rebels.</summary>
    [HarmonyPatch(typeof(RebellionsCampaignBehavior), "ApplyRebellionConsequencesToSettlement")]
    internal static class RebellionGarrisonPatch
    {
        private const int VanillaBasicTroops = 50;
        private const int VanillaUpgradedTroops = 25;

        private static void Postfix(Settlement settlement)
        {
            if (!NoSpawnFeature.Active || !NetworkRole.IsAuthority) return;
            try
            {
                var roster = settlement?.Town?.GarrisonParty?.MemberRoster;
                var basic = settlement?.OwnerClan?.Culture?.BasicTroop;
                if (roster == null || basic == null) return;
                var removed = Remove(roster, basic, VanillaBasicTroops);
                var upgradedLeft = VanillaUpgradedTroops;
                var targets = basic.UpgradeTargets;
                if (targets != null && targets.Length > 0)
                {
                    foreach (var target in targets) upgradedLeft -= Remove(roster, target, upgradedLeft);
                }
                else
                {
                    upgradedLeft -= Remove(roster, basic, upgradedLeft);
                }
                removed += VanillaUpgradedTroops - upgradedLeft;
                Log.Debug("[" + NoSpawnFeature.FeatureId + "] removed " + removed + " spawned rebel troops at " + settlement.Name);
            }
            catch (Exception ex)
            {
                Log.Error(NoSpawnFeature.FeatureId, ex, "rebellion garrison");
            }
        }

        private static int Remove(TroopRoster roster, CharacterObject troop, int max)
        {
            if (troop == null || max <= 0) return 0;
            var count = Math.Min(max, roster.GetTroopCount(troop));
            if (count > 0) roster.AddToCounts(troop, -count);
            return count;
        }
    }

    /// <summary>
    /// Minor-faction lord parties hire troops "from the map" every hour (no volunteer pool involved). Skipped under
    /// no-spawn: the effect must not happen at all. (Coop already disables the calling hourly tick.)
    /// </summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "GetRecruitVolunteerFromMap")]
    internal static class MapRecruitPatch
    {
        private static bool Prefix(MobileParty side1Party)
        {
            try
            {
                if (NoSpawnFeature.Active && NetworkRole.IsAuthority && side1Party != null && side1Party.IsLordParty)
                    return false;
            }
            catch (Exception ex)
            {
                Log.Error(NoSpawnFeature.FeatureId, ex, "GetRecruitVolunteerFromMap");
            }
            return true;
        }
    }

    /// <summary>A completed smithing order no longer gives the noble a free troop (the effect must not happen at all).</summary>
    [HarmonyPatch(typeof(CraftingCampaignBehavior), "GiveTroopToNobleAtWeaponTier")]
    internal static class CraftingTroopPatch
    {
        private static bool Prefix()
        {
            try
            {
                if (NoSpawnFeature.Active && NetworkRole.IsAuthority) return false;
            }
            catch (Exception ex)
            {
                Log.Error(NoSpawnFeature.FeatureId, ex, "GiveTroopToNobleAtWeaponTier");
            }
            return true;
        }
    }
}
