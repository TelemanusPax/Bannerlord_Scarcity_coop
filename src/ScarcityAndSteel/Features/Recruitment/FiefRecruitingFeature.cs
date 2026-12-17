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
    /// <item>Middle-earth (DECISIONS ME18): a human player's fiefs are denied until they allow them, and the player allows
    ///   realms, clans and lords by name in all their fiefs (<see cref="RecruitAllowUi"/>; save key
    ///   <c>sns_recruit_allowed_v1</c>, request and query "recruit.allow").</item>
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
            SnsNet.OnRequest(FiefRecruiting.AllowTopic, FiefRecruiting.HandleAllowRequest);
            SnsNet.OnQuery(FiefRecruiting.AllowTopic, FiefRecruiting.HandleAllowQuery);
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
            => (FiefRecruiting.Table.IsEmpty ? "no choice about fiefs" : FiefRecruiting.Table.Count + " choice(s) of clans who keep fiefs to themselves")
               + (GameWorld.MiddleEarth ? "; players' fiefs denied until opened, " + FiefRecruiting.Allowed.Count + " realm(s), clan(s) or lord(s) allowed by name" : string.Empty);
    }

    /// <summary>Saves the choices (one string).</summary>
    internal sealed class FiefRecruitingBehavior : CampaignBehaviorBase
    {
        internal const string SaveKey = "sns_fief_recruiting_v1";
        internal const string AllowedSaveKey = "sns_recruit_allowed_v1";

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
                // Calradia's saves stay as they were: only Middle-earth has the lists.
                if (!GameWorld.MiddleEarth) return;
                var allowed = dataStore.IsSaving ? FiefRecruiting.Allowed.Serialize() : null;
                SavedTextStore.Sync(dataStore, AllowedSaveKey, ref allowed);
                if (dataStore.IsLoading) FiefRecruiting.LoadAllowed(allowed);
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
        internal const string AllowTopic = "recruit.allow";
        internal const string Closed = "closed";
        internal const string Open = "open";
        internal const string Allow = "allow";
        internal const string Deny = "deny";

        /// <summary>A player's game asks again for another player's choices no sooner than this.</summary>
        private const double AskAgainSeconds = 15;

        internal static readonly FiefRecruitingTable Table = new FiefRecruitingTable();

        /// <summary>Middle-earth: the realms, clans and lords each player's clan allows in all its fiefs.</summary>
        internal static readonly RecruitAllowTable Allowed = new RecruitAllowTable();

        private static readonly Dictionary<string, DateTime> AskedAt = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private static bool _refreshMenu;

        internal static void Reset()
        {
            Table.Clear();
            Allowed.Clear();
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

        internal static void LoadAllowed(string text)
        {
            var loaded = RecruitAllowTable.Parse(text, out var problem);
            if (problem != null)
                Log.Warn("[" + FiefRecruitingFeature.FeatureId + "] saved realms, clans and lords allowed in players' fiefs: " + problem + ".");
            Allowed.ReplaceWith(loaded);
            if (!loaded.IsEmpty) Log.Info("[" + FiefRecruitingFeature.FeatureId + "] " + loaded.Count + " realm(s), clan(s) or lord(s) allowed by name in players' fiefs.");
        }

        /// <summary>
        /// What holds for <paramref name="clan"/>'s fiefs without a choice: in Middle-earth a human player's fiefs are kept
        /// to their clan until they open them (DECISIONS ME18); everywhere else they are open.
        /// </summary>
        internal static bool DefaultClosed(Clan clan) => GameWorld.MiddleEarth && clan != null && PlayerHeroes.IsPlayersClan(clan);

        /// <summary>The owner keeps this town or village to their own clan. Safe to ask from the AI's worker threads.</summary>
        internal static bool IsClosed(Settlement settlement)
        {
            if (settlement == null || !Settings.On(K.RecruitLordAccess)) return false;
            var clan = settlement.OwnerClan;
            if (clan == null) return false;
            var defaultClosed = DefaultClosed(clan);
            if (Table.IsEmpty) return defaultClosed;
            return Table.IsClosed(clan.StringId, settlement.StringId, defaultClosed);
        }

        /// <summary>The clan closed all its fiefs (in Middle-earth a player's until they open them), so one without a choice of its own is closed.</summary>
        internal static bool IsClosedByDefault(Clan clan)
            => clan != null && Settings.On(K.RecruitLordAccess) && Table.IsClosedByDefault(clan.StringId, DefaultClosed(clan));

        /// <summary>
        /// Middle-earth: <paramref name="owner"/> allows <paramref name="requester"/> by name, by clan or by realm. Safe to
        /// ask from the AI's worker threads.
        /// </summary>
        internal static bool Allows(Clan owner, Hero requester)
        {
            if (!GameWorld.MiddleEarth || owner == null || requester == null || Allowed.IsEmpty) return false;
            var clan = requester.Clan;
            return Allowed.Allows(owner.StringId, requester.StringId, clan?.StringId, clan?.Kingdom?.StringId);
        }

        /// <summary>Middle-earth: <paramref name="owner"/> allows this party's leader, its clan or the clan's realm (caravans by their clan).</summary>
        internal static bool AllowsParty(Clan owner, MobileParty party)
        {
            if (!GameWorld.MiddleEarth || owner == null || party == null || Allowed.IsEmpty) return false;
            var clan = party.ActualClan ?? party.LeaderHero?.Clan;
            return Allowed.Allows(owner.StringId, party.LeaderHero?.StringId, clan?.StringId, clan?.Kingdom?.StringId);
        }

        /// <summary>The town's owner keeps its tavern's mercenaries from this party (any party of another clan, or of none).</summary>
        internal static bool IsClosedTo(MobileParty party, Settlement settlement)
        {
            if (!IsClosed(settlement)) return false;
            var clan = party?.ActualClan ?? party?.LeaderHero?.Clan;
            return clan != settlement.OwnerClan && !AllowsParty(settlement.OwnerClan, party);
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

            if (!Table.Set(clan.StringId, request.Key, request.Body == Closed, DefaultClosed(clan))) return "'" + request.Key + "' can't be stored";
            Log.Info("[" + FiefRecruitingFeature.FeatureId + "] " + clan.Name + ": " + where + (request.Body == Closed ? " kept to the clan's own recruiters." : " open to other clans' recruiters."));
            return null;
        }

        /// <summary>"recruit.access": key = clan StringId, answer = that clan's choices (<see cref="FiefRecruitingTable.Serialize"/>).</summary>
        internal static string HandleQuery(SnsRequest request) => Table.Serialize(request.Key);

        /// <summary>
        /// "recruit.allow" (Middle-earth): key = <see cref="RecruitAllowTable.Key"/> of a realm, clan or lord, body = allow
        /// or deny. Only the leader of a clan, for all of its fiefs.
        /// </summary>
        internal static string HandleAllowRequest(SnsRequest request)
        {
            if (!GameWorld.MiddleEarth) return "allowing realms, clans and lords by name is only in Middle-earth";
            if (!Settings.On(K.RecruitLordAccess)) return "allowing and denying lords is switched off in this game's settings";
            var clan = request.Sender?.Clan;
            if (clan == null || clan.Leader != request.Sender) return "only the leader of a clan decides who recruits in its fiefs";
            if (request.Body != Allow && request.Body != Deny) return "'" + request.Body + "' is neither allow nor deny";
            if (!RecruitAllowTable.TryParseKey(request.Key, out var kind, out var id)) return "'" + request.Key + "' names nobody";
            var name = RecruitAllowUi.NameOf(kind, id);
            if (name == null && request.Body == Allow) return "no realm, clan or lord '" + id + "' in this game";
            if (!Allowed.Set(clan.StringId, kind, id, request.Body == Allow)) return "'" + request.Key + "' can't be stored";
            Log.Info("[" + FiefRecruitingFeature.FeatureId + "] " + clan.Name + (request.Body == Allow ? " allows " : " no longer allows ") + (name ?? id) + " to recruit in its fiefs.");
            return null;
        }

        /// <summary>"recruit.allow": key = clan StringId, answer = whom that clan allows (<see cref="RecruitAllowTable.Serialize"/>).</summary>
        internal static string HandleAllowQuery(SnsRequest request) => Allowed.Serialize(request.Key);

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
            Table.Set(clan.StringId, settlementId, closed, DefaultClosed(clan));
            SnsNet.Query(Topic, clan.StringId);
        }

        /// <summary>Middle-earth: the player allows (or stops allowing) a realm, clan or lord in all their fiefs.</summary>
        internal static void ChooseAllowed(Clan clan, AllowKind kind, string id, bool allowed)
        {
            if (clan == null || id == null) return;
            var problem = SnsNet.Send(AllowTopic, RecruitAllowTable.Key(kind, id), allowed ? Allow : Deny);
            if (problem != null)
            {
                InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel: who recruits in your fiefs stays as it was: " + problem + ".", Colors.Red));
                return;
            }

            if (!NetworkRole.IsCoopClient) return;
            Allowed.Set(clan.StringId, kind, id, allowed);
            SnsNet.Query(AllowTopic, clan.StringId);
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
            if (GameWorld.MiddleEarth) SnsNet.Query(AllowTopic, clan.StringId);
        }

        internal static void OnStateReceived(string topic, string key)
        {
            if ((topic != Topic && topic != AllowTopic) || NetworkRole.IsAuthority) return;
            try
            {
                if (topic == AllowTopic)
                {
                    var allowed = RecruitAllowTable.Parse(SnsNet.Cached(topic, key), out var trouble);
                    if (trouble != null) Log.Warn("[" + FiefRecruitingFeature.FeatureId + "] the host's answer about whom a clan allows: " + trouble + ".");
                    else if (Allowed.ReplaceOwner(key, allowed)) _refreshMenu = true;
                    return;
                }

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
