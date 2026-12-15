using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Economy;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Spec 1, tavern mercenaries (playtest Imp #3: "more common, but 3x more recruitment costs than vanilla").
    /// <list type="bullet">
    /// <item>Supply (authority): a tavern has a group on 1/<c>recruit.mercenaries.rarity</c> of the days (5 since 1.6.0,
    ///   DECISIONS RE43; 1 = vanilla, always): a fresh group appears with the chance
    ///   <see cref="MercenarySupply.ChanceForRarity"/> gives, and group sizes and daily growth are multiplied by
    ///   <c>recruit.mercenaries.size_mult</c> (1 = vanilla). See <see cref="MercenarySupply"/> for the vanilla mechanics. RecruitmentCampaignBehavior runs
    ///   only on the authority; Coop compares each town's mercenary stock before and after DailyTickTown /
    ///   CheckRecruiting on the server and sends changes (and a full snapshot when a client joins).</item>
    /// <item>Price (every machine): <see cref="SnsMercenaryPriceModel"/> multiplies the hiring price of tavern troops by
    ///   <c>recruit.mercenaries.price_mult</c> (3). v1.5.7 prices every tavern hire with
    ///   PartyWageModel.GetTroopRecruitmentCost: the player's tavern menu and the mercenary conversation
    ///   (buy_mercenaries_condition / _on_consequence, BuyMercenaries, conversation_mercenary_*), AI caravans and
    ///   lords in RecruitmentCampaignBehavior.CheckRecruiting, and the gold taken in RecruitAction.ApplyInternal. Coop
    ///   v0.1.8 and v0.1.9 price a client's hire on the client (its BuyMercenaries prefix) and again on the server
    ///   (MercenaryHireHandler.ApplyHireMercenaries) with the same model call, so both see the same price.</item>
    /// </list>
    /// </summary>
    public sealed class MercenaryFeature : Feature
    {
        internal const string FeatureId = "recruit.mercenaries";

        public override string Id => FeatureId;
        public override string ToggleKey => K.RecruitMercenaries;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsMercenaryPriceModel());

        public override void OnGameEnd(Game game) => TavernTroops.Forget();

        public override string Describe()
            => "rarity x" + Settings.Double(K.RecruitMercenaryRarity).ToString("0.##")
               + " (fresh group chance " + MercenarySupply.ChanceForRarity(Settings.Double(K.RecruitMercenaryRarity)).ToString("0.###") + ")"
               + ", size x" + Settings.Double(K.RecruitMercenarySizeMult).ToString("0.##")
               + ", price x" + Settings.Double(K.RecruitMercenaryPriceMult).ToString("0.##");
    }

    /// <summary>
    /// PartyWageModel decorator: tavern mercenaries cost <c>recruit.mercenaries.price_mult</c> times the price of the
    /// models below it, for players and AI parties alike. A deterministic function of the troop, the buyer and
    /// synchronised state, so a co-op client and the server compute the same price.
    /// </summary>
    public sealed class SnsMercenaryPriceModel : PartyWageModel
    {
        private static readonly TextObject PriceText = new TextObject("{=!}Tavern mercenary price (Scarcity & Steel)");

        public override int MaxWagePaymentLimit => BaseModel.MaxWagePaymentLimit;

        public override int GetCharacterWage(CharacterObject character) => BaseModel.GetCharacterWage(character);

        public override ExplainedNumber GetTotalWage(MobileParty mobileParty, TroopRoster troopRoster, bool includeDescriptions = false)
            => BaseModel.GetTotalWage(mobileParty, troopRoster, includeDescriptions);

        public override ExplainedNumber GetTroopRecruitmentCost(CharacterObject troop, Hero buyerHero, bool withoutItemCost = false)
        {
            var result = BaseModel.GetTroopRecruitmentCost(troop, buyerHero, withoutItemCost);
            try
            {
                if (!Settings.On(K.RecruitMercenaries) || troop == null || troop.IsHero) return result;
                var mult = Settings.Double(K.RecruitMercenaryPriceMult);
                if (!IsTavernHire(troop, buyerHero, mult)) return result;
                ExplainedNumbers.Scale(ref result, (float)mult, PriceText);
            }
            catch (Exception ex)
            {
                Log.Error(MercenaryFeature.FeatureId, ex, "GetTroopRecruitmentCost");
            }
            return result;
        }

        /// <summary>
        /// The price asked is for hiring <paramref name="troop"/> from a tavern: a troop of the tavern lines, priced
        /// outside the places vanilla uses recruitment prices as a yardstick (upgrade costs, ransoms, garrison
        /// auto-recruitment) and outside volunteer recruiting (an AI party at a notable, or a human player buying a
        /// troop that a notable where they stand offers).
        /// </summary>
        private static bool IsTavernHire(CharacterObject troop, Hero buyer, double mult)
        {
            if (Math.Abs(mult - 1.0) < 1e-9 || RecruitContext.Suppressed || RecruitContext.Current != null) return false;
            if (!TavernTroops.Contains(troop)) return false;
            return !(PlayerHeroes.IsHumanPlayer(buyer) && RightsService.FindOfferingSettlement(buyer, troop) != null);
        }
    }

    /// <summary>
    /// The troops a tavern can offer (v1.5.7 RecruitmentCampaignBehavior.UpdateCurrentMercenaryTroopAndCount): a random
    /// troop of the upgrade tree of one of the town culture's BasicMercenaryTroops, or of its CaravanGuard line. Built
    /// once per campaign from the XML-defined cultures, so it is the same on every machine.
    /// </summary>
    internal static class TavernTroops
    {
        private static readonly object Gate = new object();
        private static Campaign _campaign;
        private static HashSet<CharacterObject> _troops;

        /// <summary>At the campaign's end, so nothing of it stays in memory (DECISIONS PF5).</summary>
        internal static void Forget()
        {
            lock (Gate)
            {
                _campaign = null;
                _troops = null;
            }
        }

        public static bool Contains(CharacterObject troop)
        {
            if (troop == null) return false;
            var troops = Current();
            return troops != null && troops.Contains(troop);
        }

        private static HashSet<CharacterObject> Current()
        {
            var campaign = Campaign.Current;
            if (campaign == null) return null;
            lock (Gate)
            {
                if (_campaign == campaign && _troops != null) return _troops;
                var troops = new HashSet<CharacterObject>();
                var cultures = MBObjectManager.Instance?.GetObjectTypeList<CultureObject>();
                if (cultures != null)
                {
                    foreach (var culture in cultures)
                    {
                        if (culture == null) continue;
                        var regulars = culture.BasicMercenaryTroops;
                        if (regulars != null)
                            foreach (var regular in regulars)
                                AddTree(troops, regular);
                        AddTree(troops, culture.CaravanGuard);
                    }
                }

                // Don't cache an empty set: the cultures may not be loaded yet.
                if (troops.Count == 0) return troops;
                _campaign = campaign;
                _troops = troops;
                Log.Debug("[" + MercenaryFeature.FeatureId + "] " + troops.Count + " tavern troop types");
                return troops;
            }
        }

        private static void AddTree(HashSet<CharacterObject> troops, CharacterObject root)
        {
            if (root == null) return;
            var pending = new Stack<CharacterObject>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                var troop = pending.Pop();
                if (troop == null || troop.IsHero || !troops.Add(troop)) continue;
                var upgrades = troop.UpgradeTargets;
                if (upgrades == null) continue;
                foreach (var upgrade in upgrades) pending.Push(upgrade);
            }
        }
    }

    /// <summary>Authority: fresh-group chance and group size of tavern mercenaries.</summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "FindNumberOfMercenariesWillBeAdded")]
    internal static class MercenaryCountPatch
    {
        private static void Postfix(bool dailyUpdate, ref int __result)
        {
            if (!Settings.On(K.RecruitMercenaries) || !NetworkRole.IsAuthority || __result <= 0) return;
            try
            {
                var chance = MercenarySupply.ChanceForRarity(Settings.Double(K.RecruitMercenaryRarity));
                var size = Settings.Double(K.RecruitMercenarySizeMult);
                if (MercenarySupply.IsVanilla(chance, size)) return; // no extra random draws at the vanilla values
                __result = MercenarySupply.AdjustCount(__result, dailyUpdate, chance, size,
                    MBRandom.RandomFloat, MBRandom.RandomFloat);
            }
            catch (Exception ex)
            {
                Log.Error(MercenaryFeature.FeatureId, ex, "FindNumberOfMercenariesWillBeAdded");
            }
        }
    }
}
