using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// A player keeps the recruits of their fiefs to their own clan (recruit.lord_access, DECISIONS RE45). On the Clan
    /// screen's Fiefs page (<see cref="FiefRecruitingPanel"/>) the clan's leader allows or denies everybody else, for all
    /// the clan's fiefs at once or for single towns and villages.
    /// <list type="bullet">
    /// <item>Denied: lords of other clans get no volunteers there and don't count them when they choose where to go (both
    ///   through <see cref="RightsService.Check"/>), and their parties and caravans hire no tavern mercenaries
    ///   (<see cref="ClosedTavernPatch"/>). The owner's own clan always may; another player may once the owner has granted
    ///   them recruiting rights in-game.</item>
    /// <item>The choice holds whether the recruiting rights rules are on or off.</item>
    /// <item>The authority keeps the choices (save key <c>sns_fief_recruiting_v1</c>). A player's game sends a change as a
    ///   "recruit.access" request and reads a clan's choices back with a query; a joining player has them with the save.</item>
    /// </list>
    /// </summary>
    public sealed class FiefRecruitingFeature : Feature
    {
        internal const string FeatureId = "recruit.lord_access";

        public override string Id => FeatureId;

        public override string ToggleKey => K.RecruitLordAccess;

        public override void OnLoad(Harmony harmony)
        {
            SnsNet.OnRequest(FiefRecruiting.Topic, FiefRecruiting.HandleRequest);
            SnsNet.OnQuery(FiefRecruiting.Topic, FiefRecruiting.HandleQuery);
            SnsNet.StateReceived += FiefRecruiting.OnStateReceived;
        }

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            FiefRecruiting.Reset();
            starter.AddBehavior(new FiefRecruitingBehavior());
        }

        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.HasLocalPlayer) return;
            FiefRecruiting.Tick();
            FiefRecruitingPanel.Tick();
        }

        public override void OnGameEnd(Game game)
        {
            FiefRecruitingPanel.Reset();
            FiefRecruiting.Reset();
        }

        public override string Describe()
            => FiefRecruiting.Table.IsEmpty ? "no fief is closed to other clans" : FiefRecruiting.Table.Count + " choice(s) of clans who keep fiefs to themselves";
    }

    /// <summary>Saves the choices (one string).</summary>
    internal sealed class FiefRecruitingBehavior : CampaignBehaviorBase
    {
        internal const string SaveKey = "sns_fief_recruiting_v1";

        public override void RegisterEvents()
        {
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                var text = dataStore.IsSaving ? FiefRecruiting.Table.Serialize() : null;
                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (dataStore.IsLoading) FiefRecruiting.Load(text);
            }
            catch (Exception ex)
            {
                Log.Error(FiefRecruitingFeature.FeatureId, ex, "SyncData");
            }
        }
    }

    /// <summary>This machine's copy of the choices, and how a player's choice reaches the authority.</summary>
    internal static class FiefRecruiting
    {
        internal const string Topic = "recruit.access";
        internal const string Closed = "closed";
        internal const string Open = "open";

        /// <summary>A player's game asks again for another player's choices no sooner than this.</summary>
        private const double AskAgainSeconds = 15;

        internal static readonly FiefRecruitingTable Table = new FiefRecruitingTable();

        private static readonly Dictionary<string, DateTime> AskedAt = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private static bool _refreshMenu;

        internal static void Reset()
        {
            Table.Clear();
            AskedAt.Clear();
            _refreshMenu = false;
        }

        internal static void Load(string text)
        {
            var loaded = FiefRecruitingTable.Parse(text, out var problem);
            if (problem != null)
                Log.Warn("[" + FiefRecruitingFeature.FeatureId + "] saved choices about recruiting in own fiefs: " + problem + "; those fiefs are open to other clans again.");
            Table.ReplaceWith(loaded);
            if (!loaded.IsEmpty) Log.Info("[" + FiefRecruitingFeature.FeatureId + "] " + loaded.Count + " choice(s) loaded about who recruits in players' fiefs.");
        }

        /// <summary>The owner keeps this town or village to their own clan. Safe to ask from the AI's worker threads.</summary>
        internal static bool IsClosed(Settlement settlement)
        {
            if (Table.IsEmpty || settlement == null || !Settings.On(K.RecruitLordAccess)) return false;
            var clan = settlement.OwnerClan;
            return clan != null && Table.IsClosed(clan.StringId, settlement.StringId);
        }

        /// <summary>The clan closed all its fiefs, so one without a choice of its own is closed.</summary>
        internal static bool IsClosedByDefault(Clan clan)
            => clan != null && Settings.On(K.RecruitLordAccess) && Table.IsClosedByDefault(clan.StringId);

        /// <summary>The town's owner keeps its tavern's mercenaries from this party (any party of another clan, or of none).</summary>
        internal static bool IsClosedTo(MobileParty party, Settlement settlement)
        {
            if (!IsClosed(settlement)) return false;
            var clan = party?.ActualClan ?? party?.LeaderHero?.Clan;
            return clan != settlement.OwnerClan;
        }

        // ------------------------------------------------------------------ authority

        /// <summary>
        /// "recruit.access": key = settlement StringId or <see cref="FiefRecruitingTable.AllFiefs"/>, body = closed or
        /// open. Only the leader of the clan that owns the fief.
        /// </summary>
        internal static string HandleRequest(SnsRequest request)
        {
            if (!Settings.On(K.RecruitLordAccess)) return "allowing and denying lords is switched off in this game's settings";
            var clan = request.Sender?.Clan;
            if (clan == null || clan.Leader != request.Sender) return "only the leader of a clan decides who recruits in its fiefs";
            if (request.Body != Closed && request.Body != Open) return "'" + request.Body + "' is neither open nor closed";
            string where;
            if (request.Key == FiefRecruitingTable.AllFiefs)
            {
                where = "all fiefs";
            }
            else
            {
                var settlement = string.IsNullOrEmpty(request.Key) ? null : Settlement.Find(request.Key);
                if (!PartnerRights.IsFief(settlement)) return "no place with recruits '" + request.Key + "'";
                if (settlement.OwnerClan != clan) return settlement.Name + " doesn't belong to your clan";
                where = settlement.Name.ToString();
            }

            if (!Table.Set(clan.StringId, request.Key, request.Body == Closed)) return "'" + request.Key + "' can't be stored";
            Log.Info("[" + FiefRecruitingFeature.FeatureId + "] " + clan.Name + ": " + where + (request.Body == Closed ? " kept to the clan's own recruiters." : " open to other clans' recruiters."));
            return null;
        }

        /// <summary>"recruit.access": key = clan StringId, answer = that clan's choices (<see cref="FiefRecruitingTable.Serialize"/>).</summary>
        internal static string HandleQuery(SnsRequest request) => Table.Serialize(request.Key);

        // ------------------------------------------------------------------ players' games

        /// <summary>The player's choice: sent to the authority; a co-op player's own copy shows it at once and is then checked.</summary>
        internal static void Choose(Clan clan, string settlementId, bool closed)
        {
            if (clan == null) return;
            var problem = SnsNet.Send(Topic, settlementId, closed ? Closed : Open);
            if (problem != null)
            {
                InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel: who recruits in your fiefs stays as it was: " + problem + ".", Colors.Red));
                return;
            }

            if (!NetworkRole.IsCoopClient) return;
            Table.Set(clan.StringId, settlementId, closed);
            SnsNet.Query(Topic, clan.StringId);
        }

        /// <summary>
        /// Co-op: another player may have opened or closed a fief since this game joined (nothing is pushed), so whoever
        /// shows that fief asks for its owner's choices; an answer that changes something refreshes the open menu.
        /// </summary>
        internal static void KeepCurrent(Settlement settlement)
        {
            if (!NetworkRole.IsCoopClient || !Settings.On(K.RecruitLordAccess)) return;
            var clan = settlement?.OwnerClan;
            if (clan == null || clan.Leader == null || clan.Leader == Hero.MainHero || !PlayerHeroes.IsHumanPlayer(clan.Leader)) return;
            var now = DateTime.UtcNow;
            if (AskedAt.TryGetValue(clan.StringId, out var asked) && (now - asked).TotalSeconds < AskAgainSeconds) return;
            AskedAt[clan.StringId] = now;
            SnsNet.Query(Topic, clan.StringId);
        }

        internal static void OnStateReceived(string topic, string key)
        {
            if (topic != Topic || NetworkRole.IsAuthority) return;
            try
            {
                var answer = FiefRecruitingTable.Parse(SnsNet.Cached(topic, key), out var problem);
                if (problem != null) Log.Warn("[" + FiefRecruitingFeature.FeatureId + "] the host's answer about a clan's fiefs: " + problem + ".");
                else if (Table.ReplaceClan(key, answer)) _refreshMenu = true;
            }
            catch (Exception ex)
            {
                Log.Error(FiefRecruitingFeature.FeatureId, ex, "answer");
            }
        }

        /// <summary>Every frame in a player's game: a fief's menu shows a changed choice.</summary>
        internal static void Tick()
        {
            if (!_refreshMenu) return;
            _refreshMenu = false;
            PartnerRightsUi.RefreshMenu();
        }
    }

    /// <summary>
    /// The tavern mercenaries of a town whose owner keeps it to their own clan: lords' parties and caravans of other clans
    /// hire none. ApplyRecruitMercenary is called for AI parties only (RecruitmentCampaignBehavior.CheckRecruiting, on the
    /// authority); without it the party simply goes on to the town's notables, where the volunteer model refuses it too.
    /// </summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "ApplyRecruitMercenary")]
    internal static class ClosedTavernPatch
    {
        private static bool Prefix(MobileParty side1Party, Settlement side2Party)
        {
            try
            {
                return !FiefRecruiting.IsClosedTo(side1Party, side2Party);
            }
            catch (Exception ex)
            {
                Log.Error(FiefRecruitingFeature.FeatureId, ex, "tavern mercenaries");
                return true;
            }
        }
    }
}
