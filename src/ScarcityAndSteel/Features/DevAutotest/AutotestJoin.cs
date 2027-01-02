using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Features.Coop;
using ScarcityAndSteel.Features.Diplomacy;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Engine;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_join: this game is a co-op player's. It joins the test server on this PC the way Coop's Host button does
    /// (unlisted, without invitations), as the hero the campaign's session has for this account (or, when it has none, a new
    /// one from the character creation that Coop opens), and checks what a player depends on: the host's settings apply, the mod's own messages reach the server and come back, a choice about the
    /// clan's fiefs arrives there, the party walks where it is sent and time runs for both. With /sns_autotest_battles:N it
    /// also fights N real co-op battles (<see cref="AutotestBattles"/>). After the days it breaks into a besieged town
    /// (<see cref="AutotestBreakIn"/>), visits a tournament and buys recruits (<see cref="AutotestRecruits"/>). Then it quits
    /// as a player does.
    /// The server (/sns_autotest_serve, <see cref="AutotestServe"/>) must see it come and go in Coop's own list of players,
    /// save and close.
    /// </summary>
    internal static class AutotestJoin
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_join");

        /// <summary>The server loads the campaign first, and a joining game loads it again.</summary>
        internal const double JoinLimitSeconds = 1200;

        private const string Feature = "dev.autotest";
        private const double AnswerLimitSeconds = 30;
        private const double SettleSeconds = 15;
        private const double WalkLimitSeconds = 60;
        private const float WalkDistance = 8f;

        /// <summary>
        /// What the two clocks may differ by: an hour and a half of campaign time. Coop lets a player's clock run up to a second
        /// ahead of a busy server's, at fast-forward half an hour, and only puts it right while time runs.
        /// </summary>
        private const double DayTolerance = 0.06;

        /// <summary>How long the player's clock may take to come level with the server's after a battle.</summary>
        private const double CatchUpSeconds = 25;

        /// <summary>So often the party walks on after somebody met it on its way.</summary>
        private const int MostMeetings = 6;

        private enum Step
        {
            Joining,
            Settling,
            AskingWars,
            Comparing,
            Closing,
            Opening,
            Leaving,
            Walking,
            Arrived,
            Additions,
            Windows,
            Battles,
            Fought,
            Days,
            ExtraSpeed,
            Comparing2,
            ComparingWorld,
            BreakingIn,
            Visiting,
            Recruiting,
            Comparing3,
            Tournament,
            Done
        }

        private static Step _step = Step.Joining;
        private static DateTime _since;
        private static bool _asked;
        private static bool _listening;
        private static double? _gap;
        private static int _slowed;
        private static string _answer;
        private static CampaignVec2 _from;
        private static CampaignVec2 _to;
        private static double _startDay;
        private static int _loggedDay;
        private static int _loggedWalk;
        private static int _clicks;
        private static int _meetings;
        private static int _failed;
        private static MethodInfo _allow;
        private static MethodInfo _revoke;

        private static readonly int BattleCount = DevFlags.Int("/sns_autotest_battles:", 0);
        private static AutotestUiShots _windows;

        /// <summary>The battles this player fights, once they have begun.</summary>
        internal static AutotestBattles Battles { get; private set; }

        internal static double Seconds => (DateTime.UtcNow - _since).TotalSeconds;

        /// <summary>How often the player's game may start joining: Coop can end a join before the campaign arrives.</summary>
        internal const int MostAttempts = 3;

        /// <summary>How often the player's game started joining.</summary>
        internal static int Attempts { get; private set; }

        /// <summary>
        /// Whether Coop has ended the session that <see cref="Start"/> began: it then holds no session at all. Coop does so when
        /// a join fails before the campaign is sent, and says why only in a pop-up (<see cref="AutotestPopups"/> logs it).
        /// </summary>
        internal static bool SessionEnded()
        {
            try
            {
                var coop = AccessTools.TypeByName("Coop.CoopMod")?.GetField("Coop", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                return coop != null && AccessTools.Field(coop.GetType(), "container")?.GetValue(coop) == null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>At the main menu: what Coop's Host button does once the server process is started. Null, or what went wrong.</summary>
        internal static string Start()
        {
            Attempts++;
            try
            {
                var coop = AccessTools.TypeByName("Coop.CoopMod")?.GetField("Coop", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                var start = coop?.GetType().GetMethod("StartAsClient", BindingFlags.Public | BindingFlags.Instance);
                var parameters = start?.GetParameters();
                if (parameters == null || parameters.Length != 3) return "Coop's StartAsClient was not found";
                var address = Activator.CreateInstance(AccessTools.TypeByName("Coop.Core.Common.Configuration.NetworkConfig"));
                address.GetType().GetProperty("Address").SetValue(address, "127.0.0.1");
                // Never listed, and nobody is invited: the test's session is nobody else's business.
                var advertisement = Activator.CreateInstance(parameters[1].ParameterType);
                advertisement.GetType().GetProperty("EnableSteamInvites").SetValue(advertisement, false);
                var visibility = advertisement.GetType().GetProperty("Visibility");
                visibility.SetValue(advertisement, Enum.Parse(visibility.PropertyType, "None"));
                var intent = Enum.Parse(parameters[2].ParameterType, "HostLoopback");
                if (!(bool)start.Invoke(coop, new[] { address, advertisement, intent })) return "Coop refused to start as a player's game";
                var signal = DevFlags.Value("/sns_autotest_join_signal:");
                if (!string.IsNullOrEmpty(signal)) File.WriteAllText(signal, "joining");
                if (_listening) return null;
                _listening = true;
                SnsNet.StateReceived += (topic, key) =>
                {
                    if (topic == AutotestServe.StateTopic || topic == AutotestBesieger.Topic || topic == AutotestRecruits.Topic || topic == WarState.QueryTopic ||
                        (topic == AutotestSync.Topic && key == AutotestSync.End)) _answer = topic;
                };
                SnsNet.StateReceived += AutotestSync.OnStateReceived;
                return null;
            }
            catch (Exception ex)
            {
                Log.Error(Feature, ex, "joining the test server");
                return "could not start as a player's game: " + (ex.InnerException ?? ex).Message;
            }
        }

        /// <summary>
        /// The player's party, or null. The game's own getter throws for a moment while Coop replaces the campaign in which a new
        /// player made their character with the host's.
        /// </summary>
        private static MobileParty OwnParty()
        {
            try
            {
                return MobileParty.MainParty;
            }
            catch (NullReferenceException)
            {
                return null;
            }
        }

        /// <summary>Every half second from when the campaign is on the map. True when the game may quit.</summary>
        internal static bool Tick(GameState state, int days)
        {
            if (_since == default) _since = DateTime.UtcNow;
            var campaign = Campaign.Current;
            var party = OwnParty();
            if (campaign == null || party == null || Hero.MainHero == null)
            {
                if (_step > Step.Joining && Seconds > 60 && _step != Step.Battles) return Give("the campaign is gone (" + AutotestFeature.DescribeState(state) + ")");
                return false;
            }

            switch (_step)
            {
                case Step.Joining:
                    if (!(state is MapState) || LoadingWindow.IsLoadingWindowActive || !NetworkRole.IsCoopClient || !(SnsNet.Available || DevFlags.Vanilla))
                    {
                        if (Seconds > 300 * AutotestFeature.Patience)
                            return Give("the campaign was loaded but the player never got in (role " + NetworkRole.Name + ", the mod's messages " +
                                        (SnsNet.Available ? "ready" : "not ready") + ", " + AutotestFeature.DescribeState(state) + ")");
                        return false;
                    }

                    Next(Step.Settling, "in the campaign as a player, day " + Number(CampaignTime.Now.ToDays) + ", party of " + party.MemberRoster.TotalManCount +
                                        ", settings from " + SettingsService.Source);
                    return false;

                case Step.Settling:
                    if (Seconds < SettleSeconds) return false;
                    // Without the mod's features (-Vanilla) there are no messages of its own and nothing to compare: a walk and the days' pace are all.
                    Next(DevFlags.Vanilla ? Step.Leaving : Step.AskingWars, null);
                    return false;

                case Step.AskingWars:
                    if (!Asked(WarState.QueryTopic, WarState.QueryKey)) return false;
                    Check("the war ledger came back over the mod's own messages after " + Number(Seconds) + " s",
                        SnsNet.Cached(WarState.QueryTopic, WarState.QueryKey) != null, "it is empty");
                    Next(Step.Comparing, null);
                    return false;

                case Step.Comparing:
                    if (!Described("before")) return false;
                    Compare("before", party);
                    if (Hero.MainHero.Clan?.Leader != Hero.MainHero)
                    {
                        Log.Warn("[autotest] join check: this hero doesn't lead a clan, so who recruits in its fiefs can't be checked.");
                        Next(Step.Leaving, null);
                        return false;
                    }

                    FiefRecruiting.Choose(Hero.MainHero.Clan, FiefRecruitingTable.AllFiefs, true);
                    Next(Step.Closing, "sent: nobody else recruits in this clan's fiefs");
                    return false;

                case Step.Closing:
                    if (Seconds < 3 || !Asked(AutotestServe.StateTopic, "closed")) return false;
                    Check("the server keeps the clan's fiefs to its own recruiters", AutotestServe.Read(AutotestServe.StateTopic, "closed").TryGetValue("closed", out var closed) && closed == "yes", "it doesn't");
                    FiefRecruiting.Choose(Hero.MainHero.Clan, FiefRecruitingTable.AllFiefs, false);
                    Next(Step.Opening, "sent: everybody may recruit there");
                    return false;

                case Step.Opening:
                    if (Seconds < 3 || !Asked(AutotestServe.StateTopic, "open")) return false;
                    Check("the server has opened them again", AutotestServe.Read(AutotestServe.StateTopic, "open").TryGetValue("closed", out var open) && open == "no", "it hasn't");
                    Next(Step.Leaving, null);
                    return false;

                case Step.Leaving:
                    if (campaign.CurrentMenuContext != null || party.CurrentSettlement != null || PlayerEncounter.Current != null)
                    {
                        if (Seconds > 40) return Give("the party can't leave where it is (" + AutotestFeature.DescribeState(state) + ")");
                        LeaveMenu(campaign);
                        return false;
                    }

                    _from = party.Position;
                    if (!FindWay(party, out _to))
                    {
                        Log.Warn("[autotest] join check: no open ground around the party, so it doesn't walk.");
                        Next(Step.Days, null);
                        return false;
                    }

                    Walk(state);
                    SetSpeed(campaign, 1);
                    Next(Step.Walking, "the party walks " + Number(_from.Distance(_to)) + " units to (" + Number(_to.X) + " " + Number(_to.Y) + "); " + AutotestMove.Describe(party));
                    return false;

                case Step.Walking:
                    var left = party.Position.Distance(_to);
                    if (left > 1f && Seconds < WalkLimitSeconds)
                    {
                        if (Seconds > 5 * _clicks && _clicks < 5 && party.Position.Distance(_from) < 0.05f)
                        {
                            Log.Info("[autotest] join check: the party stands still; clicking again.");
                            Walk(state);
                        }

                        if ((int)(Seconds / 10) <= _loggedWalk) return false;
                        _loggedWalk++;
                        Log.Info("[autotest] join check: after " + Number(Seconds) + " s " + Number(left) + " units are left, day " + Number(CampaignTime.Now.ToDays) + "; here: " +
                                 AutotestMove.Describe(party) + "; on the server a while ago: " + AutotestServe.Read(AutotestServe.StateTopic, "walk" + (_loggedWalk - 1)).GetValueOrEmpty("move") + ".");
                        SnsNet.Query(AutotestServe.StateTopic, "walk" + _loggedWalk);
                        return false;
                    }

                    Check("the party walked there in " + Number(Seconds) + " s with " + _clicks + " click(s) (time " + campaign.TimeControlMode + ")", left <= 1f,
                        Number(left) + " of " + Number(_from.Distance(_to)) + " units are left; " + AutotestMove.Describe(party));
                    SetSpeed(campaign, 0);
                    if (DevFlags.Vanilla) StartDays(campaign, days);
                    else Next(Step.Arrived, null);
                    return false;

                case Step.Arrived:
                    if (Seconds < 3 || !Described("arrived")) return false;
                    Compare("arrived", party);
                    Next(Step.Additions, null);
                    return false;

                case Step.Additions:
                    if (!AutotestAdditions.Tick()) return false;
                    if (!AutotestFeature.UiShotsRequested && !AutotestLegends.Requested && !AutotestAshen.Requested)
                    {
                        Continue(campaign, days);
                        return false;
                    }

                    var folder = System.IO.Path.GetDirectoryName(Log.FilePath);
                    _windows = AutotestFeature.UiShotsRequested ? AutotestUiShots.OfPlayer(folder) : AutotestAshen.Requested ? AutotestUiShots.OfAshen(folder) : AutotestUiShots.OfLegends(folder);
                    Next(Step.Windows, "the mod's windows as a co-op player");
                    return false;

                case Step.Windows:
                    _windows.Tick();
                    if (!_windows.IsDone) return false;
                    Log.Info("[autotest] join check: " + _windows.Summary + ".");
                    Continue(campaign, days);
                    return false;

                case Step.Battles:
                    Battles.Tick(state);
                    if (Battles.Fatal != null) return Give("battles: " + Battles.Fatal);
                    if (!Battles.IsDone) return false;
                    Check("battles: " + Battles.Summary, Battles.Failed == 0 && Battles.ChecksFailed == 0, "see the battle lines");
                    Next(Step.Fought, null);
                    return false;

                case Step.Fought:
                    if (Seconds < 5 || !Described("fought")) return false;
                    Compare("fought", party);
                    StartDays(campaign, days);
                    return false;

                case Step.Days:
                    var passed = CampaignTime.Now.ToDays - _startDay;
                    if ((int)passed > _loggedDay)
                    {
                        _loggedDay = (int)passed;
                        Log.Info("[autotest] join check: day " + _loggedDay + " after " + Number(Seconds) + " s; " + campaign.MobileParties.Count + " parties, " + AutotestPace.Day() +
                                 "; errors so far " + Log.ErrorCount + ".");
                        if (!DevFlags.Vanilla) AutotestSync.Ask(_loggedDay);
                    }

                    if (passed >= days)
                    {
                        Check(days + " days passed in " + Number(Seconds) + " s", true, null);
                        if (_slowed > 0) Log.Warn("[autotest] join check: the campaign left fast-forward " + _slowed + " time(s) without this test: something in one of the games changed the speed (the server names it in its log).");
                        if (DevFlags.Vanilla)
                        {
                            _step = Step.Done;
                            return true;
                        }

                        if (GameWorld.MiddleEarth)
                        {
                            Check("the host's story pages opened here (" + AutotestPages.Seen + ") and the campaign ran on behind them", AutotestPages.Seen > 0 && AutotestPages.Frozen == 0,
                                AutotestPages.Seen > 0 ? "it stood still behind " + AutotestPages.Frozen :
                                StoryPages.WaitingCount > 0 ? StoryPages.WaitingCount + " came and wait for the map, held by " + StoryPages.Busy() : "none came");
                        }

                        if (AutotestExtraSpeed.Wanted)
                        {
                            Next(Step.ExtraSpeed, "a day at Extra Fast Forward, by the button on the map bar");
                            return false;
                        }

                        SetSpeed(campaign, 0);
                        Next(Step.Comparing2, null);
                        return false;
                    }

                    if (Seconds > 60 + 120 * days) return Give("campaign time hardly moves: " + Number(passed) + " days in " + Number(Seconds) + " s (" + AutotestFeature.DescribeState(state) + ")");
                    // The AI leaves the party alone in these days (StartDays); a menu is left as a player would.
                    if (campaign.CurrentMenuContext != null) LeaveMenu(campaign);
                    else if (Seconds > 5 && campaign.TimeControlMode != CampaignTimeControlMode.StoppableFastForward && (int)(Seconds * 2) % 10 == 0)
                    {
                        _slowed++;
                        SetSpeed(campaign, 2);
                    }

                    return false;

                case Step.ExtraSpeed:
                    if (!AutotestExtraSpeed.Tick(campaign)) return false;
                    SetSpeed(campaign, 0);
                    Next(Step.Comparing2, null);
                    return false;

                case Step.Comparing2:
                    if (Seconds < 5 || !Described("after")) return false;
                    Compare("after", party);
                    Next(Step.ComparingWorld, null);
                    return false;

                case Step.ComparingWorld:
                    // The answer makes the game ask for every list that differs; those come within a few seconds.
                    if (!Asked(AutotestSync.Topic, AutotestSync.End) || Seconds < 8) return false;
                    AutotestSync.Verdict();
                    Next(Step.BreakingIn, null);
                    return false;

                case Step.BreakingIn:
                    if (LeaveMeeting(campaign) || !AutotestBreakIn.Tick(campaign, party)) return false;
                    SetSpeed(campaign, 0);
                    Next(Step.Visiting, null);
                    return false;

                case Step.Visiting:
                    if (LeaveMeeting(campaign) || !AutotestPrizes.Tick(campaign, party)) return false;
                    SetSpeed(campaign, 0);
                    Next(Step.Recruiting, null);
                    return false;

                case Step.Recruiting:
                    if (LeaveMeeting(campaign) || !AutotestRecruits.Tick(campaign, party)) return false;
                    SetSpeed(campaign, 0);
                    Next(Step.Comparing3, null);
                    return false;

                case Step.Comparing3:
                    if (Seconds < 3 || !Described("siege")) return false;
                    Compare("siege", party);
                    _step = Step.Done;
                    return true;

                case Step.Tournament:
                    if (LeaveMeeting(campaign) || !AutotestTournament.Tick(campaign, party)) return false;
                    SetSpeed(campaign, 0);
                    _step = Step.Done;
                    return true;

                default:
                    return true;
            }
        }

        /// <summary>
        /// What a click on the map does. The game may drop the first one: after a siege it switches the steering of every party
        /// but the main one off for ten hours, on Coop's server also a player's, and the order that comes after that time only
        /// switches it back on (MobilePartyAi.TickInternal). A player clicks again.
        /// </summary>
        private static void Walk(GameState state)
        {
            _clicks++;
            ((MapState)state).ProcessTravel(_to);
        }

        /// <summary>The test battles, if there are any, then the days.</summary>
        private static void Continue(Campaign campaign, int days)
        {
            if (AutotestTournament.Requested)
            {
                Next(Step.Tournament, "a tournament as a co-op player");
                return;
            }

            if (BattleCount <= 0)
            {
                StartDays(campaign, days);
                return;
            }

            Next(Step.Battles, BattleCount + " battle(s) as a co-op player");
            Battles = new AutotestBattles(BattleCount, 0, false, true);
        }

        private static void StartDays(Campaign campaign, int days)
        {
            SetSpeed(campaign, 2);
            if (GameWorld.MiddleEarth && !DevFlags.Vanilla) SnsNet.Query(AutotestPages.Topic, AutotestPages.Make);
            // As in a single-player run, the AI leaves the party alone in these days. A party of one met bandits every few
            // seconds, each a battle for which Coop stops the time for everybody, and a test can't fight them all.
            if (!DevFlags.Vanilla) SnsNet.Query(AutotestBesieger.Topic, AutotestBesieger.Alone);
            _startDay = CampaignTime.Now.ToDays;
            AutotestPace.Day(); // the first day counts from here
            Next(Step.Days, days + " days at fast-forward");
        }

        /// <summary>
        /// Asks the server what it has, again and again until both clocks agree. Coop lets the player's clock run up to twice as
        /// fast after a battle or a long loading, so it needs some seconds to come level. One that never does fails in
        /// <see cref="Compare"/>.
        /// </summary>
        private static bool Described(string when)
        {
            if (!Asked(AutotestServe.StateTopic, when)) return false;
            var gap = Parse(AutotestServe.Read(AutotestServe.StateTopic, when), "day") - CampaignTime.Now.ToDays;
            if (_gap == null) _gap = gap;
            if (Math.Abs(gap) > DayTolerance && Seconds < CatchUpSeconds)
            {
                _asked = false;
                return false;
            }

            if (Math.Abs(_gap.Value) > DayTolerance)
                Log.Info("[autotest] join check: the server's clock was " + _gap.Value.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture) + " days ahead at first (" + when + "); after " + Number(Seconds) +
                         " s it is " + gap.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture) + ".");
            _gap = null;
            return true;
        }

        /// <summary>What the player's game must have in common with the server.</summary>
        private static void Compare(string when, MobileParty party)
        {
            var server = AutotestServe.Read(AutotestServe.StateTopic, when);
            if (server.Count == 0)
            {
                Check("the server described itself (" + when + ")", false, "nothing came back");
                return;
            }

            var settings = AutotestServe.SettingsMark();
            Check("the host's settings apply here (" + when + ")", server.TryGetValue("settings", out var theirs) && theirs == settings, "here " + settings + ", there " + theirs);
            var men = party.MemberRoster.TotalManCount.ToString(CultureInfo.InvariantCulture);
            Check("the party has " + men + " men on both sides (" + when + ")", server.TryGetValue("men", out var theirMen) && theirMen == men, theirMen + " there");
            var days = Parse(server, "day") - CampaignTime.Now.ToDays;
            Check("both clocks agree (" + when + "; the server's is " + days.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture) + " days ahead)", Math.Abs(days) <= DayTolerance, "too much");
            var away = new TaleWorlds.Library.Vec2((float)Parse(server, "x"), (float)Parse(server, "y")).Distance(party.Position.ToVec2());
            Check("the party is in the same place (" + when + ")", away <= 1.5f, Number(away) + " units apart");
            Log.Info("[autotest] join check: the server has " + server.GetValueOrEmpty("parties") + " parties and " + server.GetValueOrEmpty("players") + " player(s), this game " +
                     Campaign.Current.MobileParties.Count + " parties (" + when + ").");
            Log.Info("[autotest] join check: the party's heroes (" + when + ") here: " + AutotestServe.PartyHeroes(party, Hero.MainHero) + "; on the server: " +
                     server.GetValueOrEmpty("heroes") + ".");
        }

        private static double Parse(Dictionary<string, string> values, string key)
            => values.TryGetValue(key, out var text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : double.NaN;

        /// <summary>Asks once and waits for the answer; an answer that doesn't come counts as a failure, and the check goes on.</summary>
        internal static bool Asked(string topic, string key)
        {
            if (!_asked)
            {
                _asked = true;
                _answer = null;
                SnsNet.Query(topic, key);
                return false;
            }

            if (_answer == topic) return true;
            if (Seconds < AnswerLimitSeconds) return false;
            Check("the server answered " + topic, false, "nothing came back in " + Number(Seconds) + " s");
            return true;
        }

        internal static void Check(string what, bool right, string wrong)
        {
            if (right)
            {
                Log.Info("[autotest] join check ok: " + what + ".");
                return;
            }

            _failed++;
            Log.Error(Feature, "join check FAILED: " + what + ": " + wrong + ".");
        }

        private static bool Give(string why)
        {
            Check("the run", false, why);
            _step = Step.Done;
            return true;
        }

        private static void Next(Step step, string what)
        {
            _step = step;
            Begin(what);
        }

        /// <summary>The same question once more, with the step's clock running on.</summary>
        internal static void AskAgain() => _asked = false;

        /// <summary>The clock and the question of the next step start anew.</summary>
        internal static void Begin(string what)
        {
            _since = DateTime.UtcNow;
            _asked = false;
            if (what != null) Log.Info("[autotest] join check: " + what + ".");
        }

        /// <summary>
        /// Another party met the player's on its way: the game opens a talk with its leader. The logs of both games say who it
        /// is and what it was after, then the party walks on. True while the meeting is open.
        /// </summary>
        private static bool LeaveMeeting(Campaign campaign)
        {
            if (campaign.CurrentMenuContext?.GameMenu?.StringId != "encounter_meeting" || PlayerEncounter.Current == null || _meetings >= MostMeetings) return false;
            _meetings++;
            var met = PlayerEncounter.EncounteredParty;
            SnsNet.Query(AutotestBesieger.Topic, AutotestBesieger.Near);
            Log.Info("[autotest] join check: meeting " + _meetings + ": " + (met?.Name?.ToString() ?? "nobody") + " (" + met?.MapFaction?.Name + ", " + (met?.NumberOfAllMembers ?? 0) + " men" +
                     (met?.MapFaction != null && FactionManager.IsAtWarAgainstFaction(met.MapFaction, Hero.MainHero.MapFaction) ? ", an enemy" : string.Empty) + "), begun by " +
                     (PlayerEncounter.PlayerIsAttacker ? "the player" : "them") + "; the party walks on.");
            if (campaign.ConversationManager.IsConversationInProgress) campaign.ConversationManager.EndConversation();
            if (PlayerEncounter.Current != null) PlayerEncounter.Finish(true);
            return true;
        }

        /// <summary>The first option of the menu that leads away, as a player clicks it.</summary>
        internal static void LeaveMenu(Campaign campaign)
        {
            var context = campaign.CurrentMenuContext;
            var menu = context?.GameMenu;
            var option = menu?.MenuOptions.FirstOrDefault(o => o.IsLeave && o.GetConditionsHold(Game.Current, context) && o.IsEnabled);
            if (option == null || (int)(Seconds * 2) % 6 != 0) return;
            Log.Info("[autotest] join check: leaving the menu " + menu.StringId + " by " + option.IdString + ".");
            option.RunConsequence(context);
        }

        private static bool FindWay(MobileParty party, out CampaignVec2 point)
        {
            for (var i = 0; i < 40; i++)
            {
                point = LooterRules.FindPointAround(party.Position, WalkDistance, WalkDistance * 0.6f);
                if (LooterRules.Usable(point) && point.Distance(party.Position) > WalkDistance * 0.5f) return true;
            }

            point = default;
            return false;
        }

        /// <summary>The map bar's buttons: 0 stops, 1 plays, 2 is fast-forward. Coop takes them only from a player's click, which is declared here.</summary>
        internal static void SetSpeed(Campaign campaign, int speed)
        {
            if (_allow == null)
            {
                var gate = AccessTools.TypeByName("Common.Util.AllowedThread") ?? AccessTools.TypeByName("Common.AllowedThread");
                _allow = gate == null ? null : AccessTools.Method(gate, "AllowThisThread");
                _revoke = gate == null ? null : AccessTools.Method(gate, "RevokeThisThread");
                if (_allow == null || _revoke == null)
                {
                    Check("Coop's gate for a player's time controls", false, "not found");
                    return;
                }
            }

            _allow.Invoke(null, null);
            try
            {
                campaign.SetTimeSpeed(speed);
            }
            finally
            {
                _revoke.Invoke(null, null);
            }
        }

        private static string Number(double value) => value.ToString("0.0#", CultureInfo.InvariantCulture);

        private static string GetValueOrEmpty(this Dictionary<string, string> values, string key) => values.TryGetValue(key, out var value) ? value : "?";

        internal static string Summary => (AutotestAdditions.Requested ? AutotestAdditions.Summary + "; " : string.Empty) + (_failed == 0 ? "every join check passed" : _failed + " join check(s) FAILED");
    }

    /// <summary>
    /// /sns_autotest_serve: the Coop server for <see cref="AutotestJoin"/>. It leaves time to the player, answers the player's
    /// questions about the campaign, and must then save and close by itself when that game, which plays the host's, has quit.
    /// </summary>
    internal static class AutotestServe
    {
        internal const string StateTopic = "autotest.state";
        internal const string BattleTopic = "autotest.battle";
        internal const string StartBattle = "start";
        internal const string EndBattle = "over";
        internal const string Engage = "engage";
        internal const string Defend = "defend";

        /// <summary>A "defend" battle: as many opponents as attacked the player in the case it repeats.</summary>
        private const int DefendOpponents = 11;
        private const float DefendDistance = 2.5f;

        private static AutotestArmy _army;
        private static RosterSnapshot _before;
        private static MobileParty _opponents;

        /// <summary>Coop's name for the copy of the campaign that a joining player gets; it is written to memory only.</summary>
        internal const string TransferSave = "TransferSave";

        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_serve");

        internal static void Prepare()
        {
            if (!Requested) return;
            SnsNet.OnQuery(StateTopic, Describe);
            SnsNet.OnQuery(BattleTopic, PrepareBattle);
            SnsNet.OnQuery(AutotestBesieger.Topic, AutotestBesieger.Answer);
            SnsNet.OnQuery(AutotestRecruits.Topic, AutotestRecruits.Answer);
            SnsNet.OnQuery(AutotestPages.Topic, AutotestPages.Answer);
            SnsNet.OnQuery(AutotestSync.Topic, AutotestSync.Answer);
        }

        /// <summary>The answer this game has had to a question, split into its values; empty when none came yet.</summary>
        internal static Dictionary<string, string> Read(string topic, string key)
        {
            var read = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var part in (SnsNet.Cached(topic, key) ?? string.Empty).Split(';'))
            {
                var at = part.IndexOf('=');
                if (at > 0) read[part.Substring(0, at)] = part.Substring(at + 1);
            }

            return read;
        }

        /// <summary>
        /// "start:N:share": the player's party gets the test army and a hostile party appears beside it, through the game's
        /// own calls, which Coop passes on to the player. "over:N" takes both away again.
        /// </summary>
        private static string PrepareBattle(SnsRequest request)
        {
            var party = request.Sender?.PartyBelongedTo;
            if (party == null) return "problem=the player has no party";
            var parts = request.Key.Split(':');
            if (parts[0] == EndBattle) return CleanUp(party, parts[1]);
            if (parts[0] == Engage) return AttackPlayer(party);
            if (party.MapEvent != null) return "problem=the player is in a battle already";
            if (parts.Length > 3 && parts[3] == Defend) return PrepareDefence(party, parts[1], request.Sender);
            if (_army == null)
            {
                _army = AutotestArmy.Pick();
                Log.Info("[autotest] battle army (opponents get " + (int)(AutotestArmy.EnemyShare * 100) + "%): " + _army.Describe() + ".");
            }

            if (_army.IsEmpty) return "problem=no troops for the test army";
            var share = float.Parse(parts[2], CultureInfo.InvariantCulture);
            if (_before == null) _before = RosterSnapshot.Take(party);
            Log.Info("[autotest] battle " + parts[1] + ": the player's party on the server before the test army and healing: " + PartyHeroes(party, request.Sender) + ".");
            request.Sender.HitPoints = request.Sender.MaxHitPoints;
            _army.AddTo(party.MemberRoster, share);
            var roster = TroopRoster.CreateDummyTroopRoster();
            _army.AddTo(roster, AutotestArmy.EnemyShare * share);
            _opponents = AutotestArmy.SpawnOpponents(party, roster, out var clan);
            if (_opponents == null) return "problem=no opponents (bandit clan " + clan + ")";
            AutotestNobles.Join(_opponents, party);
            if (AutotestSea.Enabled && AutotestSea.SetSail(party, _opponents) is string problem) return "problem=" + problem;
            Log.Info("[autotest] battle " + parts[1] + " for the player: " + party.MemberRoster.TotalManCount + " men against " +
                     _opponents.MemberRoster.TotalManCount + " (" + _opponents.StringId + ").");
            return "enemy=" + _opponents.StringId + ";clan=" + clan + ";men=" + party.MemberRoster.TotalManCount.ToString(CultureInfo.InvariantCulture) +
                   ";enemies=" + _opponents.MemberRoster.TotalManCount.ToString(CultureInfo.InvariantCulture) + (AutotestSea.Enabled ? AutotestSea.Where(party) : string.Empty);
        }

        /// <summary>
        /// "start:N:share:defend": the player's party stays as it is, without test men or healing, and a small band of
        /// bandits appears beside it; "engage:N" then has them attack it, as the map's AI does (see <see cref="AttackPlayer"/>).
        /// </summary>
        private static string PrepareDefence(MobileParty party, string number, Hero player)
        {
            if (_before == null) _before = RosterSnapshot.Take(party);
            var clan = Clan.BanditFactions.FirstOrDefault(c => c.StringId == "looters") ?? Clan.BanditFactions.FirstOrDefault(c => !c.IsEliminated);
            var troop = clan?.BasicTroop;
            if (troop == null) return "problem=no bandit troop to attack with";
            var roster = TroopRoster.CreateDummyTroopRoster();
            roster.AddToCounts(troop, DefendOpponents);
            Log.Info("[autotest] battle " + number + " (defending): the player's party on the server: " + PartyHeroes(party, player) + ".");
            _opponents = AutotestArmy.SpawnOpponents(party, roster, out var clanId);
            if (_opponents == null) return "problem=no opponents (bandit clan " + clanId + ")";
            // A short walk away, so that they come up to the party and attack it as the map's AI does, with the time running.
            for (var i = 0; i < 16; i++)
            {
                var point = LooterRules.FindPointAround(party.Position, DefendDistance + 0.5f, DefendDistance - 0.5f);
                if (!LooterRules.Usable(point)) continue;
                _opponents.Position = point;
                break;
            }

            Log.Info("[autotest] battle " + number + " for the player: " + party.MemberRoster.TotalManCount + " men, attacked by " + _opponents.MemberRoster.TotalManCount +
                     " " + troop.StringId + " (" + _opponents.StringId + "), " + Distance(party, _opponents) + " units away.");
            return "enemy=" + _opponents.StringId + ";clan=" + clanId + ";men=" + party.MemberRoster.TotalManCount.ToString(CultureInfo.InvariantCulture) +
                   ";enemies=" + _opponents.MemberRoster.TotalManCount.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The opponents attack the player's party through the game's own call, as bandits on the map do: on a Coop server
        /// that becomes Coop's request for the player's encounter, whose menu the player's game then answers.
        /// </summary>
        private static string AttackPlayer(MobileParty party)
        {
            if (_opponents == null || !_opponents.IsActive) return "problem=no opponents to attack with";
            if (party.MapEvent != null) return "done=already in " + party.MapEvent.StringId;
            if (_opponents.TargetParty == party) return "done=on their way";
            Log.Info("[autotest] battle: the opponents set out to attack the player's party, " + Distance(party, _opponents) + " units away, at the time speed " +
                     Campaign.Current.TimeControlMode + ".");
            _opponents.SetMoveEngageParty(party, MobileParty.NavigationType.Default);
            return "done=yes";
        }

        private static string Distance(MobileParty a, MobileParty b) =>
            a.Position.ToVec2().Distance(b.Position.ToVec2()).ToString("0.0", CultureInfo.InvariantCulture);

        private static string CleanUp(MobileParty party, string number)
        {
            var left = _opponents != null && _opponents.IsActive ? _opponents.MemberRoster.TotalManCount : 0;
            var men = party.MemberRoster;
            var line = "[autotest] battle " + number + " is over for the player: " + men.TotalManCount + " men, " + men.TotalWounded + " of them wounded; opponents " +
                       (left > 0 ? left + " men left, removed" : "gone") + "; battle of the player's party " + (party.MapEvent == null ? "closed" : "STILL OPEN");
            if (left > 0 && _opponents.MapEvent == null) DestroyPartyAction.Apply(null, _opponents);
            _opponents = null;
            if (party.MapEvent == null && AutotestSea.ComeAshore(party) is string ashore) line += "; " + ashore;
            if (_before != null && party.MapEvent == null) line += "; " + _before.Restore(party) + " test men taken away";
            if (party.LeaderHero != null) party.LeaderHero.HitPoints = party.LeaderHero.MaxHitPoints;
            Log.Info(line + ".");
            AutotestNobles.LogJoined();
            return "done=yes";
        }

        /// <summary>What this machine's settings for the campaign are, as a short mark that can be compared.</summary>
        internal static string SettingsMark()
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(SettingsService.SerializeForSave())), 0, 6).Replace("-", string.Empty);
        }

        private static string Describe(SnsRequest request)
        {
            var hero = request.Sender;
            var party = hero?.PartyBelongedTo;
            var closed = hero?.Clan != null && FiefRecruiting.IsClosedByDefault(hero.Clan);
            return string.Join(";", new[]
            {
                "settings=" + SettingsMark(),
                "day=" + CampaignTime.Now.ToDays.ToString("0.00000", CultureInfo.InvariantCulture),
                "men=" + (party?.MemberRoster.TotalManCount ?? -1).ToString(CultureInfo.InvariantCulture),
                "x=" + (party?.Position.X ?? 0f).ToString("0.000", CultureInfo.InvariantCulture),
                "y=" + (party?.Position.Y ?? 0f).ToString("0.000", CultureInfo.InvariantCulture),
                "closed=" + (closed ? "yes" : "no"),
                "parties=" + Campaign.Current.MobileParties.Count.ToString(CultureInfo.InvariantCulture),
                "players=" + PlayerParties.Of(Campaign.Current).Count(p => p.IsActive).ToString(CultureInfo.InvariantCulture),
                "move=" + (party == null ? "no party" : AutotestMove.Describe(party)),
                "heroes=" + PartyHeroes(party, hero)
            });
        }

        /// <summary>
        /// The heroes in a party's roster, each with its health and the party it counts itself in, and whether the player's own
        /// hero is among them: a joined player whose own hero is missing from the server's roster can't fight a battle.
        /// No ";" or "=" in it, so that it fits into an answer.
        /// </summary>
        internal static string PartyHeroes(MobileParty party, Hero player)
        {
            if (party == null) return "no party";
            var heroes = new List<string>();
            foreach (var element in party.MemberRoster.GetTroopRoster())
            {
                var hero = element.Character?.HeroObject;
                if (hero == null) continue;
                heroes.Add(hero.StringId + " (" + hero.Name + " " + hero.HitPoints + "/" + hero.MaxHitPoints + " hp" + (hero.IsWounded ? " wounded" : string.Empty) + " " +
                           hero.HeroState + " in " + (hero.PartyBelongedTo == null ? "no party" : hero.PartyBelongedTo == party ? "this party" : hero.PartyBelongedTo.StringId) + ")");
            }

            var text = party.StringId + ": " + (heroes.Count == 0 ? "no hero" : string.Join(", ", heroes)) + " and " + party.MemberRoster.TotalRegulars + " other men, the player " +
                       (player == null ? "unknown" : player.StringId + (party.MemberRoster.Contains(player.CharacterObject) ? " among them" : " NOT among them") + " (in " +
                                                     (player.PartyBelongedTo?.StringId ?? "no party") + ")");
            return text.Replace(';', ',').Replace('=', '-');
        }
    }
}
