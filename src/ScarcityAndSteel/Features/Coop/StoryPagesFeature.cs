using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Coop;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Tales from the Age of Men tells the War of the Ring in pages: on certain days one opens over the map, with a picture
    /// and what changes in the world. TAOM opens them only in the game that runs the campaign, and only while that game's own
    /// party walks the map. In a co-op session that game is the server, which has no party and nobody in front of it, so no
    /// player ever saw one (DECISIONS ME15). Here the server hands over every page TAOM makes; each player's game asks for
    /// new ones an hour after midnight and opens them in TAOM's own window once its map is free. The campaign runs on
    /// behind a page, as behind every window in co-op.
    /// </summary>
    public sealed class StoryPagesFeature : Feature
    {
        public override string Id => StoryPages.FeatureId;

        public override void OnLoad(Harmony harmony)
        {
            if (!GameWorld.MiddleEarth || !NetworkRole.CoopEnabled) return;
            SnsNet.OnQuery(StoryPages.Topic, StoryPages.Answer);
            SnsNet.StateReceived -= StoryPages.OnStateReceived;
            SnsNet.StateReceived += StoryPages.OnStateReceived;
        }

        public override void OnApplicationTick(float dt)
        {
            if (GameWorld.MiddleEarth && NetworkRole.IsCoopClient && CampaignState.Started) StoryPages.PlayerTick();
        }

        public override void OnGameEnd(Game game) => StoryPages.Forget();

        public override string Describe() => !GameWorld.MiddleEarth ? "Middle-earth only" : StoryPages.Describe();
    }

    internal static class StoryPages
    {
        internal const string FeatureId = "coop.story_pages";
        internal const string Topic = "story.pages";

        private const int QuerySpacingMs = 2000;

        private static readonly StoryPageLog Made = new StoryPageLog();
        private static readonly StoryPageReader Reader = new StoryPageReader();
        private static readonly Queue<StoryPage> Waiting = new Queue<StoryPage>();

        /// <summary>A page that waits longer than this for the map is told in the log, once, with what holds the map.</summary>
        private const double TellWaitSeconds = 60;

        private static int _askedDay = int.MinValue;
        private static int _askedTick;
        private static int _shown;
        private static DateTime _waitingSince;
        private static bool _toldWaiting;

        // ------------------------------------------------------------------ the server's game

        /// <summary>A page TAOM would open here.</summary>
        internal static void HandOver(object window)
        {
            try
            {
                HandOver(TaomPages.Read(window));
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "taking over a story page");
            }
        }

        /// <summary>A plain notice that belongs to the story (<see cref="WarWonNoticePatch"/>).</summary>
        internal static void HandOver(InquiryData notice, bool pause, bool prioritize)
            => HandOver(new StoryPage { Heading = notice.TitleText, Text = notice.Text, Button = notice.AffirmativeText });

        private static void HandOver(StoryPage page)
        {
            Made.Add(page);
            Log.Info("[" + FeatureId + "] story page " + Made.Last + " for the players: " + page.Heading + " (day " + (int)CampaignTime.Now.ToDays + ").");
        }

        internal static string Answer(SnsRequest request) => Made.Answer(request.Key);

        // ------------------------------------------------------------------ a player's game

        internal static int WaitingCount => Waiting.Count;

        internal static void PlayerTick()
        {
            AskForNew();
            if (Waiting.Count == 0) return;
            if (IsMapFree() && !TaomPages.IsOpen)
            {
                _waitingSince = default;
                _toldWaiting = false;
                Show(Waiting.Dequeue());
                return;
            }

            if (_waitingSince == default) _waitingSince = DateTime.UtcNow;
            else if (!_toldWaiting && (DateTime.UtcNow - _waitingSince).TotalSeconds > TellWaitSeconds)
            {
                _toldWaiting = true;
                Log.Info("[" + FeatureId + "] " + Waiting.Count + " story page(s) from the host wait until the map is free: " + Busy() + ".");
            }
        }

        /// <summary>
        /// TAOM turns its pages at midnight. An hour later is soon enough, and the server is through with its day by then. The
        /// first question, right after joining, only tells where the story stands.
        /// </summary>
        private static void AskForNew()
        {
            var day = (int)Math.Floor((CampaignTime.Now.ToHours - 1) / CampaignTime.HoursInDay);
            if (day == _askedDay || !SnsNet.Available) return;
            var tick = Environment.TickCount;
            if (_askedDay != int.MinValue && unchecked(tick - _askedTick) < QuerySpacingMs) return;
            _askedDay = day;
            _askedTick = tick;
            SnsNet.Query(Topic, Reader.Ask);
        }

        internal static void OnStateReceived(string topic, string key)
        {
            if (!string.Equals(topic, Topic, StringComparison.Ordinal) || !NetworkRole.IsCoopClient) return;
            var pages = Reader.Take(SnsNet.Cached(topic, key), out var problem);
            if (pages == null)
            {
                Log.Warn("[" + FeatureId + "] unreadable story pages from the host: " + problem + ".");
                return;
            }

            foreach (var page in pages) Waiting.Enqueue(page);
        }

        /// <summary>Nothing else wants the player: no battle, talk, menu or question. TAOM waits for the same moment in single-player.</summary>
        private static bool IsMapFree()
            => PlayerEncounter.Current == null && Campaign.Current?.MainParty != null && MobileParty.MainParty.MapEvent == null &&
               Game.Current?.GameStateManager?.ActiveState is MapState map && !map.AtMenu && !map.MapConversationActive && !InformationManager.IsAnyInquiryActive();

        /// <summary>What keeps the map from being free, in words for the log.</summary>
        internal static string Busy()
        {
            if (PlayerEncounter.Current != null)
            {
                var menu = Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId;
                return "an encounter" + (menu == null ? string.Empty : " (menu " + menu + ")");
            }

            if (MobileParty.MainParty?.MapEvent != null) return "a battle";
            var state = Game.Current?.GameStateManager?.ActiveState;
            if (!(state is MapState map)) return state == null ? "no game state" : "the " + state.GetType().Name;
            if (map.AtMenu) return "the menu " + (Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId ?? map.GameMenuId);
            if (map.MapConversationActive) return "a conversation";
            if (InformationManager.IsAnyInquiryActive()) return "a pop-up";
            return TaomPages.IsOpen ? "TAOM's own window" : "nothing now";
        }

        private static void Show(StoryPage page)
        {
            _shown++;
            try
            {
                if (TaomPages.Open(page))
                {
                    Log.Info("[" + FeatureId + "] the host's story page opens: " + page.Heading + " (day " + (int)CampaignTime.Now.ToDays + ").");
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "opening a story page");
            }

            InformationManager.ShowInquiry(new InquiryData(page.Heading ?? string.Empty, page.Text ?? string.Empty, true, false, page.Button ?? "OK", string.Empty, null, null));
        }

        internal static void Forget()
        {
            Made.Clear();
            Reader.Clear();
            Waiting.Clear();
            _askedDay = int.MinValue;
            _shown = 0;
            _waitingSince = default;
            _toldWaiting = false;
        }

        internal static string Describe()
        {
            if (TaomPages.OpenMethod == null) return "off: TAOM's window for story pages was not found";
            if (NetworkRole.IsCoopServer) return Made.Last + " story page(s) handed to the players";
            return NetworkRole.IsCoopClient ? _shown + " story page(s) from the host" + (Waiting.Count > 0 ? ", " + Waiting.Count + " waiting for the map" : string.Empty) : "TAOM opens its story pages itself";
        }
    }

    /// <summary>Nobody reads TAOM's pages on the server's screen; there they only pass through, so its map counts as free for them.</summary>
    [HarmonyPatch]
    internal static class ServerStoryPagesPatch
    {
        private static MethodBase _target;

        private static bool Prepare()
        {
            if (!GameWorld.MiddleEarth || TaomPages.OpenMethod == null) return false;
            if (_target == null)
                _target = TaomMethods.Find("TAOM.Features.WarChronicle.Events.ChroniclePresenter", "IsMapFree", "co-op players don't see its story pages");
            return _target != null;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Postfix(ref bool __result)
        {
            if (!__result && NetworkRole.IsCoopServer) __result = true;
        }
    }

    /// <summary>On the server a page goes to the players instead of onto the screen, where it would wait for a click forever.</summary>
    [HarmonyPatch]
    internal static class StoryWindowPatch
    {
        private static bool Prepare() => GameWorld.MiddleEarth && TaomPages.OpenMethod != null;

        private static MethodBase TargetMethod() => TaomPages.OpenMethod;

        private static bool Prefix(object __0)
        {
            if (!NetworkRole.IsCoopServer) return true;
            StoryPages.HandOver(__0);
            return false;
        }
    }

    /// <summary>
    /// "End of the War": with its option that the War of the Ring can be won, TAOM tells the end in a plain notice, again only
    /// in the game that runs the campaign.
    /// </summary>
    [HarmonyPatch]
    internal static class WarWonNoticePatch
    {
        private static MethodBase _target;

        private static bool Prepare()
        {
            if (!GameWorld.MiddleEarth) return false;
            if (_target == null)
            {
                _target = TaomMethods.Find("TAOM.Features.WarOfTheRingMomentum.WarOfTheRingMomentumBehavior", "ShowVictoryInquiry",
                    "co-op players aren't told when the War of the Ring is won");
            }

            return _target != null;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Prefix()
        {
            if (NetworkRole.IsCoopServer) InformationManager.OnShowInquiry += StoryPages.HandOver;
        }

        private static void Finalizer()
        {
            if (!NetworkRole.IsCoopServer) return;
            InformationManager.OnShowInquiry -= StoryPages.HandOver;
            InformationManager.HideInquiry();
        }
    }
}
