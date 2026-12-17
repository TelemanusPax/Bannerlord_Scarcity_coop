using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Economy;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Recruitment;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Spec 1, recruiting rights. The settlement's own lord grants rights (Core: <see cref="RecruitingRights"/>):
    /// own clan always; players need clan tier 2; refused at war or below relation -10; paid between -10 and 10
    /// (fee = 100% of the recruit price, paid to the lord); without a fee from relation 10. Wherever another lord
    /// grants them, the recruiting premium (spec 1.7, 50% of the price) also goes to him.
    /// <list type="bullet">
    /// <item>Player UI (every machine, local decision on synchronised state): the town/village "Recruit troops" option
    ///   is disabled with the spec's message (SettlementAccessModel decorator), and the notables' slots are locked
    ///   (VolunteerModel decorator).</item>
    /// <item>Price: the premium and fee are added to the recruit price, and the own-fief price (spec 1.6,
    ///   <see cref="OwnFiefPriceFeature"/>) applied (PartyWageModel decorator), so the recruitment screen, the
    ///   single-player purchase and Coop's server-side purchase all charge them.</item>
    /// <item>Owner payment (authority): AI recruits via the troop-recruited event, single-player player recruits via
    ///   RecruitmentVM.OnDone, co-op player recruits around Coop's server-side purchase (<see cref="CoopRecruitFeePatch"/>,
    ///   which fires no event).</item>
    /// <item>The other human player's fiefs: their in-game answer, else the partner policy (<see cref="PartnerRightsFeature"/>).</item>
    /// <item>AI (authority): no recruiting without rights (VolunteerModel decorator) and settlements without rights
    ///   score no volunteers when AI parties choose where to go (AiVisitSettlementBehavior postfix).</item>
    /// </list>
    /// </summary>
    public sealed class RecruitingRightsFeature : Feature
    {
        internal const string FeatureId = "recruit.rights";

        public override string Id => FeatureId;
        public override string ToggleKey => K.RecruitRights;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsRightsVolunteerModel());
            starter.AddModel(new SnsRightsRecruitCostModel());
            starter.AddModel(new SnsRecruitAccessModel());
            starter.AddBehavior(new RecruitingRightsBehavior());
        }

        public override void OnGameEnd(Game game) => SnsRightsRecruitCostModel.Forget();

        public override string Describe()
        {
            var rules = RightsService.CurrentRules();
            return "no fee from relation " + rules.FreeRelation + ", paid from " + rules.PaidRelation + " (" + rules.FeePercent.ToString("0")
                   + "% fee), premium " + RecruitPrices.CurrentRules().PremiumPercent.ToString("0.##") + "% wherever granted"
                   + ", players from clan tier " + rules.PlayerMinTier + ", partner " + rules.Partner
                   + (rules.PartnerRequests ? " until they answer" : string.Empty)
                   + (Settings.On(K.RecruitRightsAiRespects) ? ", AI respects" : ", AI ignores");
        }
    }

    /// <summary>No volunteer slot is available to a requester without rights (player UI and AI recruiting).</summary>
    public sealed class SnsRightsVolunteerModel : VolunteerModel
    {
        public override int MaxVolunteerTier => BaseModel.MaxVolunteerTier;

        public override int MaximumIndexGarrisonCanRecruitFromHero(Settlement settlement, Hero sellerHero)
            => BaseModel.MaximumIndexGarrisonCanRecruitFromHero(settlement, sellerHero);

        public override float GetDailyVolunteerProductionProbability(Hero hero, int index, Settlement settlement)
            => BaseModel.GetDailyVolunteerProductionProbability(hero, index, settlement);

        public override CharacterObject GetBasicVolunteer(Hero hero) => BaseModel.GetBasicVolunteer(hero);

        public override bool CanHaveRecruits(Hero hero) => BaseModel.CanHaveRecruits(hero);

        public override int MaximumIndexHeroCanRecruitFromHero(Hero buyerHero, Hero sellerHero, int useValueAsRelation = -101)
        {
            var index = BaseModel.MaximumIndexHeroCanRecruitFromHero(buyerHero, sellerHero, useValueAsRelation);
            try
            {
                if (index < 0 || buyerHero == null || sellerHero == null) return index;
                var settlement = sellerHero.CurrentSettlement;
                if (settlement == null) return index;
                if (!RightsService.Check(buyerHero, settlement, PlayerHeroes.IsHumanPlayer(buyerHero)).CanRecruit) return -1;
            }
            catch (Exception ex)
            {
                Log.Error(RecruitingRightsFeature.FeatureId, ex, "MaximumIndexHeroCanRecruitFromHero");
            }
            return index;
        }
    }

    /// <summary>
    /// The price of a volunteer at a notable (PartyWageModel decorator, outermost of the mod's; Core:
    /// <see cref="RecruitPricing"/>): in the buyer's own fief the own-fief price (spec 1.6, <c>recruit.own_fief.*</c>);
    /// in another lord's fief where the rights are granted the recruiting premium (spec 1.7), plus the rights fee in the
    /// paid band, both paid to that lord. The same on every machine (synchronised state and settings only). Prices asked
    /// outside a notable purchase (no recruiting context, no notable offering the troop) and the yardstick scopes
    /// (<see cref="RecruitContext.Suppressed"/>: upgrade costs, ransom values, garrison auto-recruitment) stay unchanged.
    /// </summary>
    public sealed class SnsRightsRecruitCostModel : PartyWageModel
    {
        private static readonly TextObject OwnFiefText = new TextObject("{=!}Own fief (Scarcity & Steel)");
        private static readonly TextObject PremiumText = new TextObject("{=!}Recruiting premium (Scarcity & Steel)");
        private static readonly TextObject FeeText = new TextObject("{=!}Recruiting rights fee");

        /// <summary>The decorator of the running campaign (used to price a recruit without the mod's adjustments).</summary>
        internal static SnsRightsRecruitCostModel Instance { get; private set; }

        internal static void Forget() => Instance = null;

        public SnsRightsRecruitCostModel()
        {
            Instance = this;
        }

        public override int MaxWagePaymentLimit => BaseModel.MaxWagePaymentLimit;

        public override int GetCharacterWage(CharacterObject character) => BaseModel.GetCharacterWage(character);

        public override ExplainedNumber GetTotalWage(MobileParty mobileParty, TroopRoster troopRoster, bool includeDescriptions = false)
            => BaseModel.GetTotalWage(mobileParty, troopRoster, includeDescriptions);

        public override ExplainedNumber GetTroopRecruitmentCost(CharacterObject troop, Hero buyerHero, bool withoutItemCost = false)
        {
            var result = BaseModel.GetTroopRecruitmentCost(troop, buyerHero, withoutItemCost);
            try
            {
                if (troop == null || buyerHero == null || RecruitContext.Suppressed || !RecruitPrices.AnyOn) return result;
                var settlement = SettlementForFee(troop, buyerHero);
                if (settlement == null) return result;
                var price = RecruitPrices.Compute(troop, buyerHero, result.RoundedResultNumber, settlement);
                if (price.Changed) Apply(ref result, price);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitingRightsFeature.FeatureId, ex, "GetTroopRecruitmentCost");
            }
            return result;
        }

        /// <summary>
        /// Puts the composed price into the game's number: one line per adjustment, then the game's minimum of 1 lifted
        /// for a free recruit, and the result made exactly the composed whole price (the game's own price may be
        /// fractional and it rounds halves to even), so the premium and fee the lord receives are exactly what the buyer
        /// paid on top.
        /// </summary>
        private static void Apply(ref ExplainedNumber result, RecruitPrice price)
        {
            if (price.Discount > 0) ExplainedNumbers.AddToResult(ref result, -price.Discount, OwnFiefText);
            if (price.Premium > 0) ExplainedNumbers.AddToResult(ref result, price.Premium, PremiumText);
            if (price.Fee > 0) ExplainedNumbers.AddToResult(ref result, price.Fee, FeeText);
            if (price.Free) result.LimitMin(0f);
            var unclamped = result.BaseNumber + result.BaseNumber * result.SumOfFactors;
            var drift = price.Total - unclamped;
            if (Math.Abs(drift) > 0.001f)
                ExplainedNumbers.AddToResult(ref result, drift, price.Discount > 0 ? OwnFiefText : price.Premium > 0 ? PremiumText : FeeText);
        }

        /// <summary>
        /// The settlement whose terms the price must include: the AI recruiting context, or, for a human player, the
        /// settlement they stand in when one of its notables offers the troop (the recruitment screen in single-player
        /// and on a co-op client, and Coop's server-side purchase, which recomputes the price the same way).
        /// </summary>
        internal static Settlement SettlementForFee(CharacterObject troop, Hero buyer)
        {
            var context = RecruitContext.Current;
            if (context != null) return context;
            return PlayerHeroes.IsHumanPlayer(buyer) ? RightsService.FindOfferingSettlement(buyer, troop) : null;
        }

        /// <summary>Price of a recruit before the mod's own-fief price, premium and fee (the models below this one).</summary>
        internal int BasePrice(CharacterObject troop, Hero buyer)
            => BaseModel.GetTroopRecruitmentCost(troop, buyer).RoundedResultNumber;

        /// <summary>
        /// What the settlement's lord receives for one recruit of <paramref name="troop"/> bought by
        /// <paramref name="buyer"/>: the recruiting premium and, in the paid band, the rights fee in its price (0 in the
        /// buyer's own fief, where rights are refused, or with the rights off). <paramref name="basePrice"/> is
        /// <see cref="BasePrice"/>.
        /// </summary>
        internal static int PaidToLordFor(CharacterObject troop, Hero buyer, int basePrice, Settlement settlement)
        {
            if (troop == null || buyer == null || settlement == null || troop.IsHero || !Settings.On(K.RecruitRights)) return 0;
            return RecruitPrices.Compute(troop, buyer, basePrice, settlement).ToLord;
        }
    }

    /// <summary>
    /// Disables the town/village "Recruit troops" menu option with the reason in plain words.
    /// <para>Bug fix (playtest: "You don't have high enough relation to acquire this troop. You have 0. You need 0."):
    /// the option must be refused by returning <c>false</c> with <c>disableOption</c> set. MenuHelper.SetOptionProperties
    /// (v1.5.7 IL) ignores <c>disableOption</c> and the text whenever the model returns <c>true</c>, so the option used to
    /// stay enabled and the recruitment screen opened with every slot locked by <see cref="SnsRightsVolunteerModel"/>
    /// (maximum index -1). The screen's vanilla hint only knows relation locks: "You have" is the relation with the
    /// notable (0) and "You need" is the first relation in -100..99 that would unlock the slot, which stays at its
    /// default 0 because no relation lifts a -1 lock.</para>
    /// </summary>
    public sealed class SnsRecruitAccessModel : SettlementAccessModel
    {
        public override void CanMainHeroEnterSettlement(Settlement settlement, out AccessDetails accessDetails)
            => BaseModel.CanMainHeroEnterSettlement(settlement, out accessDetails);

        public override void CanMainHeroEnterLordsHall(Settlement settlement, out AccessDetails accessDetails)
            => BaseModel.CanMainHeroEnterLordsHall(settlement, out accessDetails);

        public override void CanMainHeroEnterDungeon(Settlement settlement, out AccessDetails accessDetails)
            => BaseModel.CanMainHeroEnterDungeon(settlement, out accessDetails);

        public override bool CanMainHeroAccessLocation(Settlement settlement, string locationId, out bool disableOption,
            out TextObject disabledText)
            => BaseModel.CanMainHeroAccessLocation(settlement, locationId, out disableOption, out disabledText);

        public override bool IsRequestMeetingOptionAvailable(Settlement settlement, out bool disableOption, out TextObject disabledText)
            => BaseModel.IsRequestMeetingOptionAvailable(settlement, out disableOption, out disabledText);

        public override bool CanMainHeroDoSettlementAction(Settlement settlement, SettlementAction settlementAction,
            out bool disableOption, out TextObject disabledText)
        {
            var result = BaseModel.CanMainHeroDoSettlementAction(settlement, settlementAction, out disableOption, out disabledText);
            try
            {
                if (!result || disableOption || settlementAction != SettlementAction.RecruitTroops) return result;
                var main = Hero.MainHero;
                if (main == null || settlement == null) return result;
                FiefRecruiting.KeepCurrent(settlement);
                var decision = RightsService.Check(main, settlement, true);
                if (decision.CanRecruit) return result;
                disableOption = true;
                disabledText = new TextObject("{=!}" + RefusalMessage(decision, settlement, main));
                return false; // shown, but disabled with the reason (true would keep it enabled)
            }
            catch (Exception ex)
            {
                Log.Error(RecruitingRightsFeature.FeatureId, ex, "CanMainHeroDoSettlementAction");
            }
            return result;
        }

        /// <summary>The refusal in plain words: the clan-tier rule, or the lord's refusal and its reason.</summary>
        internal static string RefusalMessage(RightsDecision decision, Settlement settlement, Hero requester)
        {
            var owner = settlement?.OwnerClan?.Leader;
            var relation = owner != null && requester != null && owner != requester ? owner.GetRelation(requester) : 0;
            var partnerAnswered = decision.Refusal == RightsRefusal.PartnerRefuses && owner != null && requester != null
                                  && Settings.On(K.RecruitRightsPartnerRequests)
                                  && PartnerRights.Lookup(owner, requester, settlement) == PartnerDecision.Refused;
            var ruler = GameWorld.MiddleEarth ? (settlement?.MapFaction as Kingdom)?.Leader : null;
            if (ruler == owner || ruler == requester) ruler = null;
            return RecruitingRights.RefusalMessage(decision.Refusal, owner?.Name?.ToString() ?? "", owner != null && owner.IsFemale,
                settlement != null && settlement.IsVillage, relation, RightsService.CurrentRules(), requester?.Clan?.Tier ?? 0,
                partnerAnswered, ruler?.Name?.ToString(), ruler != null && requester != null ? ruler.GetRelation(requester) : 0);
        }
    }

    /// <summary>
    /// The recruitment screen's hint for a slot locked by recruiting rights names the real reason instead of vanilla's
    /// relation text ("You have 0. You need 0."). Defence in depth: <see cref="SnsRecruitAccessModel"/> already keeps the
    /// screen closed while the rights refuse, but other ways into the screen (other mods, the rights changing while it
    /// is open) still get a truthful hint. UI only, local, no state changes.
    /// </summary>
    [HarmonyPatch(typeof(RecruitVolunteerTroopVM), nameof(RecruitVolunteerTroopVM.ExecuteBeginHint))]
    internal static class RightsLockedHintPatch
    {
        private static void Postfix(RecruitVolunteerTroopVM __instance)
        {
            try
            {
                if (__instance == null || __instance.PlayerHasEnoughRelation) return;
                var main = Hero.MainHero;
                var settlement = __instance.Owner?.OwnerHero?.CurrentSettlement;
                if (main == null || settlement == null) return;
                var decision = RightsService.Check(main, settlement, true);
                if (decision.CanRecruit) return; // a real relation lock: vanilla's hint is right
                var reason = SnsRecruitAccessModel.RefusalMessage(decision, settlement, main);
                var name = __instance.Character?.Name?.ToString();
                MBInformationManager.ShowHint(string.IsNullOrEmpty(name) ? reason : name + "\n" + reason);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitingRightsFeature.FeatureId, ex, "recruitment slot hint");
            }
        }
    }

    /// <summary>Authority: pays the settlement's lord the premium and rights fee AI parties paid with their recruits.</summary>
    internal sealed class RecruitingRightsBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
            => CampaignEvents.OnTroopRecruitedEvent.AddNonSerializedListener(this, OnTroopRecruited);

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnTroopRecruited(Hero recruiter, Settlement settlement, Hero recruitmentSource,
            CharacterObject troop, int count)
        {
            // Mercenaries (no source hero) and map recruits (no settlement) carry no premium or fee.
            if (!NetworkRole.IsAuthority || recruiter == null || settlement == null || recruitmentSource == null
                || troop == null || count <= 0 || !Settings.On(K.RecruitRights)) return;
            try
            {
                var model = SnsRightsRecruitCostModel.Instance;
                // Only pass on a premium or fee that was part of the price paid.
                if (model == null || SnsRightsRecruitCostModel.SettlementForFee(troop, recruiter) != settlement) return;
                var toLord = SnsRightsRecruitCostModel.PaidToLordFor(troop, recruiter, model.BasePrice(troop, recruiter), settlement);
                if (toLord > 0) PayOwner(settlement, (long)toLord * count);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitingRightsFeature.FeatureId, ex, "OnTroopRecruited");
            }
        }

        /// <summary>The premium and fee were already taken from the buyer with the price (gold sink); the lord receives them.</summary>
        internal static void PayOwner(Settlement settlement, long amount)
        {
            var owner = settlement?.OwnerClan?.Leader;
            if (owner == null || !owner.IsAlive || amount <= 0) return;
            var gold = amount > int.MaxValue ? int.MaxValue : (int)amount;
            GiveGoldAction.ApplyBetweenCharacters(null, owner, gold, !PlayerHeroes.IsHumanPlayer(owner));
            Log.Debug("[" + RecruitingRightsFeature.FeatureId + "] recruiting premium and fee " + gold + " to " + owner.Name + " (" + settlement.Name + ")");
        }
    }

    /// <summary>Marks the settlement an AI party recruits volunteers in, for the own-fief price, premium and fee in the price.</summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "RecruitVolunteersFromNotable")]
    internal static class RecruitContextPatch
    {
        private static void Prefix(Settlement settlement) => RecruitContext.Enter(settlement);

        private static void Finalizer() => RecruitContext.Exit();
    }

    /// <summary>Upgrade costs are differences of recruitment prices: no own-fief price, premium or fee in them.</summary>
    [HarmonyPatch(typeof(DefaultPartyTroopUpgradeModel), "GetGoldCostForUpgrade")]
    internal static class UpgradeCostNoFeePatch
    {
        private static void Prefix() => RecruitContext.Suppress();

        private static void Finalizer() => RecruitContext.Unsuppress();
    }

    /// <summary>Ransom values are based on recruitment prices: no own-fief price, premium or fee in them.</summary>
    [HarmonyPatch(typeof(DefaultRansomValueCalculationModel), "PrisonerRansomValue")]
    internal static class RansomNoFeePatch
    {
        private static void Prefix() => RecruitContext.Suppress();

        private static void Finalizer() => RecruitContext.Unsuppress();
    }

    /// <summary>
    /// TAOM's supply orders (Middle-earth, single-player) sell soldiers of other places and parties at a price of TAOM's own
    /// that starts from the recruitment price. The player may stand in a town whose notables offer the same troop, and that
    /// town's own-fief price, premium or fee has nothing to do with them.
    /// </summary>
    [HarmonyPatch]
    internal static class SupplyOrderNoFeePatch
    {
        private static MethodBase _target;

        private static bool Prepare()
        {
            if (!GameWorld.MiddleEarth) return false;
            _target = _target ?? TaomMethods.Find("TAOM.Features.SupplyLines.SupplySourceService", "TroopUnitPrice",
                "soldiers ordered from elsewhere cost what the town the player stands in would ask");
            return _target != null;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Prefix() => RecruitContext.Suppress();

        private static void Finalizer() => RecruitContext.Unsuppress();
    }

    /// <summary>A garrison's automatic recruiting happens in its owner's own fiefs: no own-fief price, premium or fee.</summary>
    [HarmonyPatch(typeof(GarrisonRecruitmentCampaignBehavior), "TickAutoRecruitmentGarrisonChange")]
    internal static class GarrisonRecruitNoFeePatch
    {
        private static void Prefix() => RecruitContext.Suppress();

        private static void Finalizer() => RecruitContext.Unsuppress();
    }

    /// <summary>AI parties don't count volunteers they have no rights to when they choose a settlement to visit.</summary>
    [HarmonyPatch(typeof(AiVisitSettlementBehavior), "GetApproximateVolunteersCanBeRecruitedDataFromSettlement")]
    internal static class AiVisitRightsPatch
    {
        private static void Postfix(Hero hero, Settlement settlement, ref ValueTuple<int, float> __result)
        {
            if (__result.Item1 <= 0 || hero == null || settlement == null) return;
            try
            {
                if (PlayerHeroes.IsHumanPlayer(hero)) return;
                if (!RightsService.Check(hero, settlement, false).CanRecruit) __result = new ValueTuple<int, float>(0, 0f);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitingRightsFeature.FeatureId, ex, "AI visit scoring");
            }
        }
    }

    /// <summary>
    /// Single-player: after the player buys recruits, the lords of the fiefs they recruited in receive the premiums and
    /// fees. (In co-op Coop replaces OnDone with a request to the server; <see cref="CoopRecruitFeePatch"/> pays the
    /// lords there.)
    /// </summary>
    [HarmonyPatch(typeof(RecruitmentVM), "OnDone")]
    internal static class PlayerRecruitFeePatch
    {
        internal sealed class PendingFees
        {
            public int GoldBefore;
            public readonly Dictionary<Settlement, long> Fees = new Dictionary<Settlement, long>();
        }

        private static void Prefix(RecruitmentVM __instance, out PendingFees __state)
        {
            __state = null;
            if (NetworkRole.CoopActive || !Settings.On(K.RecruitRights)) return;
            try
            {
                var main = Hero.MainHero;
                var model = SnsRightsRecruitCostModel.Instance;
                var cart = __instance?.TroopsInCart;
                if (main == null || model == null || cart == null) return;
                foreach (var item in cart)
                {
                    var troop = item?.Character;
                    var settlement = item?.Owner?.OwnerHero?.CurrentSettlement;
                    if (troop == null || settlement == null) continue;
                    var fee = SnsRightsRecruitCostModel.PaidToLordFor(troop, main, model.BasePrice(troop, main), settlement);
                    if (fee <= 0) continue;
                    if (__state == null) __state = new PendingFees { GoldBefore = main.Gold };
                    __state.Fees.TryGetValue(settlement, out var sum);
                    __state.Fees[settlement] = sum + fee;
                }
            }
            catch (Exception ex)
            {
                __state = null;
                Log.Error(RecruitingRightsFeature.FeatureId, ex, "RecruitmentVM.OnDone prefix");
            }
        }

        private static void Postfix(PendingFees __state)
        {
            if (__state == null) return;
            try
            {
                var main = Hero.MainHero;
                if (main == null || main.Gold >= __state.GoldBefore) return; // nothing was bought
                foreach (var pair in __state.Fees) RecruitingRightsBehavior.PayOwner(pair.Key, pair.Value);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitingRightsFeature.FeatureId, ex, "RecruitmentVM.OnDone postfix");
            }
        }
    }
}
