using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Co-op: a player's recruit purchase runs on the server in Coop's TroopRosterInterface.HandleOnRecruitmentDone
    /// (the same in Coop v0.1.8 and v0.1.9, found by reflection). Its price includes the recruiting premium and the rights fee
    /// (our PartyWageModel decorator) but it fires no troop-recruited event, so nothing passed them on to the lord. This
    /// prefix replays Coop's own checks read-only before anything changes (party, seller, troop and slot, each slot once)
    /// and adds up premium and fee per settlement; the postfix pays each lord only if the buyer's gold actually dropped
    /// (the purchase went through). When the method can't be found they stay a gold sink, and the log says so once.
    /// </summary>
    [HarmonyPatch]
    internal static class CoopRecruitFeePatch
    {
        private const string FeatureId = RecruitingRightsFeature.FeatureId;
        private const string Where = "Coop recruitment purchase";

        private static readonly Dictionary<Type, MethodInfo> Lookups = new Dictionary<Type, MethodInfo>();
        private static bool _resolved;
        private static MethodInfo _target;
        private static FieldInfo _objectManager;
        private static MethodInfo _tryGetObject;
        private static FieldInfo _sellerId;
        private static FieldInfo _troopId;
        private static FieldInfo _slotIndex;

        /// <summary>The fee pass-through is installed.</summary>
        internal static bool Hooked { get; private set; }

        internal sealed class Purchase
        {
            public Hero Buyer;
            public RecruitFeeLedger<Hero, Settlement> Ledger;
        }

        private static bool Prepare()
        {
            // Module load, before any Coop session can exist (see CoopChat's Prepare methods): Coop being loaded is
            // enough. Before() checks the role when a purchase runs.
            if (!NetworkRole.CoopEnabled) return false;
            Resolve();
            Hooked = _target != null;
            return Hooked;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Prefix(object __instance, object[] __args, out Purchase __state)
        {
            __state = null;
            try
            {
                __state = Before(__instance, __args);
            }
            catch (Exception ex)
            {
                __state = null;
                CoopChat.ErrorOnce(Where + " (before)", ex, FeatureId);
            }
        }

        private static void Postfix(Purchase __state)
        {
            if (__state == null) return;
            try
            {
                if (!RecruitFeeLedger<Hero, Settlement>.PurchaseCommitted(__state.Ledger.GoldBefore, __state.Buyer.Gold)) return;
                foreach (var fee in __state.Ledger.Fees) RecruitingRightsBehavior.PayOwner(fee.Key, fee.Value);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce(Where + " (after)", ex, FeatureId);
            }
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                var type = AccessTools.TypeByName("GameInterface.Services.TroopRosters.Interfaces.TroopRosterInterface");
                var method = type?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "HandleOnRecruitmentDone" && m.GetParameters().Length == 2
                                         && m.GetParameters()[0].ParameterType == typeof(string)
                                         && m.GetParameters()[1].ParameterType.IsArray);
                var info = method?.GetParameters()[1].ParameterType.GetElementType();
                _sellerId = info?.GetField("RecruiterHeroId");
                _troopId = info?.GetField("CharacterObjectId");
                _slotIndex = info?.GetField("TroopIndex");
                if (method != null && _sellerId?.FieldType == typeof(string) && _troopId?.FieldType == typeof(string)
                    && _slotIndex?.FieldType == typeof(int))
                    _target = method;

                _objectManager = type == null ? null : AccessTools.Field(type, "objectManager");
                _tryGetObject = _objectManager?.FieldType.GetMethods().FirstOrDefault(m => m.Name == "TryGetObject"
                    && m.IsGenericMethodDefinition && m.ReturnType == typeof(bool) && m.GetParameters().Length == 2
                    && m.GetParameters()[0].ParameterType == typeof(string) && m.GetParameters()[1].ParameterType.IsByRef);
            }
            catch (Exception ex)
            {
                _target = null;
                Log.Error(FeatureId, ex, "resolve " + Where);
            }

            if (_target == null)
                CoopChat.Unavailable("recruitment purchase (TroopRosterInterface.HandleOnRecruitmentDone)",
                    "recruiting premiums and rights fees in co-op player purchases are charged but not passed on to the lord", FeatureId);
            else if (_tryGetObject == null)
                Log.Warn("[" + FeatureId + "] Coop's object manager was not found; co-op purchases match sellers and troops by id instead.");
        }

        private static Purchase Before(object instance, object[] args)
        {
            if (!NetworkRole.IsAuthority || !Settings.On(K.RecruitRights)) return null;
            var model = SnsRightsRecruitCostModel.Instance;
            if (model == null || args == null || args.Length < 2) return null;
            var partyId = args[0] as string;
            var cart = args[1] as Array;
            if (string.IsNullOrEmpty(partyId) || cart == null || cart.Length == 0) return null;

            var objects = _tryGetObject == null ? null : _objectManager?.GetValue(instance);
            var party = objects != null ? Lookup<MobileParty>(objects, partyId) : FindParty(partyId);
            var buyer = party?.LeaderHero;
            if (buyer == null) return null;
            var here = buyer.PartyBelongedTo?.CurrentSettlement ?? buyer.CurrentSettlement;

            var purchase = new Purchase { Buyer = buyer, Ledger = new RecruitFeeLedger<Hero, Settlement> { GoldBefore = buyer.Gold } };
            foreach (var item in cart)
            {
                if (item == null) continue;
                var sellerId = _sellerId.GetValue(item) as string;
                var troopId = _troopId.GetValue(item) as string;
                var index = (int)_slotIndex.GetValue(item);
                if (string.IsNullOrEmpty(sellerId) || string.IsNullOrEmpty(troopId)) continue;

                var seller = objects != null ? Lookup<Hero>(objects, sellerId) : FindNotable(here, sellerId);
                var slots = seller?.VolunteerTypes;
                if (slots == null || index < 0 || index >= slots.Length) continue;
                var troop = slots[index];
                if (troop == null) continue;
                var sameTroop = objects != null
                    ? Lookup<CharacterObject>(objects, troopId) == troop
                    : SameId(troopId, troop.StringId, "CharacterObject_");
                if (!sameTroop || !purchase.Ledger.TryClaimSlot(seller, index)) continue;

                // Only a premium or fee that is part of the price Coop charges (the settlement the buyer stands in).
                var settlement = seller.CurrentSettlement;
                if (settlement == null || SnsRightsRecruitCostModel.SettlementForFee(troop, buyer) != settlement) continue;
                purchase.Ledger.AddFee(settlement,
                    SnsRightsRecruitCostModel.PaidToLordFor(troop, buyer, model.BasePrice(troop, buyer), settlement));
            }

            return purchase.Ledger.HasFees ? purchase : null;
        }

        private static T Lookup<T>(object objects, string id) where T : class
        {
            MethodInfo method;
            lock (Lookups)
            {
                if (!Lookups.TryGetValue(typeof(T), out method))
                {
                    method = _tryGetObject.MakeGenericMethod(typeof(T));
                    Lookups[typeof(T)] = method;
                }
            }

            var args = new object[] { id, null };
            return (bool)method.Invoke(objects, args) ? args[1] as T : null;
        }

        /// <summary>Fallback without Coop's object manager: its ids are the StringId, optionally with a "Type_" prefix.</summary>
        private static bool SameId(string id, string stringId, string prefix)
            => !string.IsNullOrEmpty(stringId) && (id == stringId || id == prefix + stringId);

        private static MobileParty FindParty(string id)
        {
            foreach (var party in MobileParty.All)
                if (party != null && SameId(id, party.StringId, "MobileParty_")) return party;
            return null;
        }

        private static Hero FindNotable(Settlement settlement, string id)
        {
            if (settlement == null) return null;
            foreach (var notable in settlement.Notables)
                if (notable != null && SameId(id, notable.StringId, "Hero_")) return notable;
            return null;
        }
    }
}
