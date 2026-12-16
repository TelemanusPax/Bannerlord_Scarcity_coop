using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Co-op: the other human player grants or refuses recruiting rights at their fiefs in-game, over Coop's
    /// server-routed direct chat (Core: <see cref="RightsChat"/>, <see cref="PartnerRightsTable"/>).
    /// <list type="bullet">
    /// <item>Requester client: town/village menu option "Ask {LORD} for recruiting rights" sends a tagged direct message.</item>
    /// <item>Server: validates tagged messages (ServerChatHandler.RouteMessage prefix), records answers in its table
    ///   and stamps the message as confirmed; anything invalid is dropped with a chat note. Ordinary chat passes untouched.</item>
    /// <item>Owner client: a confirmed request opens a pop-up (grant here / grant at all my fiefs / refuse; closing it
    ///   changes nothing). Answers can be changed later in the fief's menu or by typing !grant / !refuse / !withdraw.</item>
    /// <item>Both clients record confirmed answers when the message reaches them; later joiners get the server's table
    ///   with the save (key <c>sns_partner_rights_v1</c>).</item>
    /// <item>Rules: a granted fief is open without a fee (the recruiting premium still goes to its owner), a refused one
    ///   is refused; with no answer the partner policy setting decides (<see cref="RightsService"/>).</item>
    /// </list>
    /// </summary>
    public sealed class PartnerRightsFeature : Feature
    {
        internal const string FeatureId = CoopChat.FeatureId;

        public override string Id => FeatureId;
        public override string ToggleKey => K.RecruitRightsPartnerRequests;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            PartnerRights.Reset();
            PartnerRightsUi.Reset();
            starter.AddBehavior(new PartnerRightsBehavior());
        }

        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.IsCoopClient) return;
            PartnerRightsUi.Tick();
        }

        public override void OnGameEnd(Game game)
        {
            PartnerRights.Reset();
            PartnerRightsUi.Reset();
            CoopChat.Release();
        }

        public override string Describe()
            => (NetworkRole.CoopActive ? CoopChat.Status() : "single-player (no other player)")
               + ", " + PartnerRights.Table.Count + " answer(s) recorded, fee pass-through for Coop purchases "
               + (CoopRecruitFeePatch.Hooked ? "on" : "off");
    }

    /// <summary>Saves the answers table (one string) and adds the fief menu options on machines with a player.</summary>
    internal sealed class PartnerRightsBehavior : CampaignBehaviorBase
    {
        internal const string SaveKey = "sns_partner_rights_v1";

        public override void RegisterEvents()
            => CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                var text = dataStore.IsSaving ? PartnerRights.Table.Serialize() : null;
                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (dataStore.IsLoading) PartnerRights.Load(text);
            }
            catch (Exception ex)
            {
                Log.Error(PartnerRightsFeature.FeatureId, ex, "SyncData");
            }
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (!NetworkRole.HasLocalPlayer) return;
            try
            {
                PartnerRightsUi.AddMenuOptions(starter);
            }
            catch (Exception ex)
            {
                Log.Error(PartnerRightsFeature.FeatureId, ex, "menu options");
            }
        }
    }

    /// <summary>The answers table of this machine and the game-side facts the rules and the server's checks need.</summary>
    internal static class PartnerRights
    {
        internal static readonly PartnerRightsTable Table = new PartnerRightsTable();

        internal static void Reset() => Table.Clear();

        /// <summary>The owner's answer to <paramref name="requester"/> at <paramref name="settlement"/> (none if unanswered).</summary>
        internal static PartnerDecision Lookup(Hero owner, Hero requester, Settlement settlement)
        {
            if (owner == null || requester == null || settlement == null) return PartnerDecision.None;
            return Table.Get(owner.StringId, requester.StringId, settlement.StringId);
        }

        /// <summary>Records a confirmed answer (grant, refuse or withdraw). False for a request or unusable ids.</summary>
        internal static bool Apply(RightsChatTag tag)
            => tag.IsAnswer && Table.Set(tag.OwnerId, tag.RequesterId, tag.SettlementId, tag.Decision, tag.Day);

        internal static void Load(string text)
        {
            var loaded = PartnerRightsTable.Parse(text, out var problem);
            if (problem != null)
                Log.Warn("[" + PartnerRightsFeature.FeatureId + "] saved recruiting-rights answers: " + problem
                         + "; those answers are gone and the partner policy decides there.");
            Table.ReplaceWith(loaded);
            if (loaded.Count > 0) Log.Info("[" + PartnerRightsFeature.FeatureId + "] " + loaded.Count + " recruiting-rights answer(s) loaded.");
        }

        /// <summary>
        /// The settlements whose notables offer recruits: towns and villages, and a castle where it has notables (in
        /// Middle-earth all do, in the game's own world none).
        /// </summary>
        internal static bool IsFief(Settlement settlement)
            => settlement != null && (settlement.IsTown || settlement.IsVillage || (settlement.IsCastle && settlement.Notables.Count > 0));

        /// <summary>The settlement's lord as the rights rules see it: the owner clan's leader.</summary>
        internal static Hero LordOf(Settlement settlement) => settlement?.OwnerClan?.Leader;

        internal static bool HoldsAnyFief(Hero hero)
        {
            if (hero == null) return false;
            foreach (var settlement in Settlement.All)
                if (IsFief(settlement) && LordOf(settlement) == hero) return true;
            return false;
        }

        /// <summary>The places with recruits <paramref name="hero"/> is lord of, by name.</summary>
        internal static List<Settlement> OwnFiefs(Hero hero)
        {
            var result = new List<Settlement>();
            if (hero == null) return result;
            foreach (var settlement in Settlement.All)
                if (IsFief(settlement) && LordOf(settlement) == hero) result.Add(settlement);
            result.Sort((a, b) => string.Compare(a.Name?.ToString(), b.Name?.ToString(), StringComparison.CurrentCultureIgnoreCase));
            return result;
        }

        internal static int Today
        {
            get
            {
                try
                {
                    var days = CampaignTime.Now.ToDays;
                    return days > 0 && days < int.MaxValue ? (int)days : 0;
                }
                catch
                {
                    return 0;
                }
            }
        }

        internal static string NameOf(Hero hero, string fallbackId) => hero?.Name?.ToString() ?? fallbackId ?? "?";

        internal static string NameOfSettlement(string settlementId)
        {
            if (settlementId == PartnerRightsTable.AllFiefs) return null;
            var settlement = string.IsNullOrEmpty(settlementId) ? null : Settlement.Find(settlementId);
            return settlement?.Name?.ToString() ?? settlementId;
        }
    }
}
