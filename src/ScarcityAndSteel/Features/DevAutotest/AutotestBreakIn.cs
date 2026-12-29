using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Features.Coop;
using ScarcityAndSteel.Features.Towns;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The last part of /sns_autotest_join: the player breaks into a besieged town (DECISIONS CO32). The server
    /// (<see cref="AutotestBesieger"/>) puts an enemy lord before a town or castle of the player's realm; the player's party
    /// is moved beside the gate the way Coop's own cheat does it, walks there and gets in by the menu options that a player
    /// clicks. Coop then opens the encounter with the besiegers' leader again and would hold him for as long as the player
    /// waits inside; the server must have left him free.
    /// </summary>
    internal static class AutotestBreakIn
    {
        private enum Step
        {
            Asking,
            Arriving,
            BreakingIn,
            Inside,
            Lifting,
            GoingOut
        }

        internal static readonly Dictionary<string, string> Clicks = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "join_siege_event", "join_siege_event_break_in" },
            { "break_in_menu", "break_in_menu_accept" },
            { "break_in_debrief_menu", "break_in_debrief_continue" }
        };

        private static Step _step = Step.Asking;
        private static Settlement _place;
        private static int _orders;
        private static int _battles;
        private static int _clicked = -1;
        private static string _menu;

        /// <summary>The town or castle of the siege.</summary>
        internal static Settlement Place => _place;

        /// <summary>Every half second. True when this part is over, whatever came out.</summary>
        internal static bool Tick(Campaign campaign, MobileParty party)
        {
            var seconds = AutotestJoin.Seconds;
            var menu = campaign.CurrentMenuContext?.GameMenu?.StringId;
            switch (_step)
            {
                case Step.Asking:
                    if (!AutotestJoin.Asked(AutotestBesieger.Topic, AutotestBesieger.Start)) return false;
                    var siege = AutotestServe.Read(AutotestBesieger.Topic, AutotestBesieger.Start);
                    _place = siege.TryGetValue("settlement", out var id) ? Settlement.Find(id) : null;
                    if (_place == null)
                    {
                        AutotestJoin.Check("the server started a siege to break into", false, siege.TryGetValue("problem", out var problem) ? problem : "no settlement came back");
                        return true;
                    }

                    var moved = AutotestMove.Teleport(party, LooterRules.FindPointAround(_place.GatePosition, 3f, 1.5f), true);
                    if (moved != null)
                    {
                        AutotestJoin.Check("the party was moved beside " + _place.Name, false, moved);
                        return true;
                    }

                    Next(Step.Arriving, "an enemy lord with " + (siege.TryGetValue("besiegers", out var men) ? men : "?") + " men besieges " + _place.Name + "; the party goes there");
                    return false;

                case Step.Arriving:
                    if (seconds < 3) return false;
                    if (menu != null)
                    {
                        Next(Step.BreakingIn, "at the gate after " + Number(seconds) + " s");
                        return false;
                    }

                    if (_orders == 0)
                    {
                        AutotestJoin.Check("the siege of " + _place.Name + " is known here", _place.SiegeEvent != null, "it isn't");
                        AutotestJoin.SetSpeed(campaign, 1);
                    }

                    // Again every ten seconds, as a player clicks again when nothing happens.
                    if (seconds >= 10 * _orders)
                    {
                        _orders++;
                        party.SetMoveGoToSettlement(_place, MobileParty.NavigationType.Default, false);
                    }

                    if (seconds > 60) return Lift("the party reached the gate", "it is " + Number(party.Position.Distance(_place.GatePosition)) + " units away (" + AutotestMove.Describe(party) + ")");
                    return false;

                case Step.BreakingIn:
                    Note(campaign, menu);
                    if (party.CurrentSettlement == _place && menu != null && !Clicks.ContainsKey(menu))
                    {
                        AutotestJoin.Check("the party broke into " + _place.Name + " in " + Number(seconds) + " s, as a player does it", true, null);
                        Next(Step.Inside, null);
                        return false;
                    }

                    if (menu == "join_encounter" && _battles < 3)
                    {
                        // Somebody fights the besiegers at their camp, which hides the way in: wait for the end of it.
                        _battles++;
                        _orders = 0;
                        Log.Info("[autotest] join check: a battle at the siege camp; coming back later.");
                        Click(campaign, "join_encounter_leave");
                        Next(Step.Arriving, null);
                        return false;
                    }

                    if (seconds > 60) return Lift("the party broke into " + _place.Name, "it is at the menu " + (menu ?? "(none)") + (party.CurrentSettlement == null ? ", outside" : ", inside"));
                    if (menu != null && (int)seconds / 2 != _clicked && Clicks.TryGetValue(menu, out var option))
                    {
                        _clicked = (int)seconds / 2;
                        Click(campaign, option);
                    }

                    return false;

                case Step.Inside:
                    if (seconds < 6 || !AutotestJoin.Asked(AutotestBesieger.Topic, AutotestBesieger.Look)) return false;
                    var look = AutotestServe.Read(AutotestBesieger.Topic, AutotestBesieger.Look);
                    AutotestJoin.Check("the server has the party inside the besieged walls", Says(look, "inside") && Says(look, "besieged"), Describe(look));
                    var rule = Settings.On(K.CoopSiegeFreeBesiegers);
                    var released = look.TryGetValue("released", out var times) && times != "0";
                    AutotestJoin.Check(rule ? "the besiegers stay free while a player waits inside (CO32)" : "the besiegers are held, as the setting is off",
                        rule ? !Says(look, "held") && released : Says(look, "held") && !released, Describe(look));
                    Log.Info("[autotest] join check: the siege on the server: " + Describe(look) + ".");
                    Next(Step.Lifting, null);
                    return false;

                case Step.Lifting:
                    if (!AutotestJoin.Asked(AutotestBesieger.Topic, AutotestBesieger.End)) return false;
                    if (_place.SiegeEvent != null && seconds < 30) return false;
                    AutotestJoin.Check("the siege is over in the player's game too", _place.SiegeEvent == null, "it isn't after " + Number(seconds) + " s");
                    Next(Step.GoingOut, null);
                    return false;

                default:
                    Note(campaign, menu);
                    if (menu == null && party.CurrentSettlement == null && PlayerEncounter.Current == null)
                    {
                        AutotestJoin.Check("the party is out on the map again", true, null);
                        return true;
                    }

                    if (seconds > 40)
                    {
                        AutotestJoin.Check("the party left " + _place.Name, false, "it is at the menu " + (menu ?? "(none)"));
                        return true;
                    }

                    AutotestJoin.LeaveMenu(campaign);
                    return false;
            }
        }

        /// <summary>A failed check; the siege is lifted all the same, so that the rest of the run isn't spoiled.</summary>
        private static bool Lift(string what, string wrong)
        {
            AutotestJoin.Check(what, false, wrong);
            Next(Step.Lifting, null);
            return false;
        }

        private static void Next(Step step, string what)
        {
            _step = step;
            AutotestJoin.Begin(what);
        }

        /// <summary>Clicks a menu option the way a player can: only when it is shown and not grey.</summary>
        internal static void Click(Campaign campaign, string id)
        {
            var context = campaign.CurrentMenuContext;
            var option = context?.GameMenu?.MenuOptions.FirstOrDefault(o => o.IdString == id);
            if (option == null || !option.GetConditionsHold(Game.Current, context) || !option.IsEnabled)
            {
                Log.Info("[autotest] join check: " + id + " can't be clicked (" + (option == null ? "not in the menu" : "hidden or grey: " + option.Tooltip) + ").");
                return;
            }

            Log.Info("[autotest] join check: clicking " + id + ".");
            option.RunConsequence(context);
        }

        /// <summary>Each menu once, with what it offers.</summary>
        internal static void Note(Campaign campaign, string menu)
        {
            if (menu == _menu) return;
            _menu = menu;
            if (menu == null) return;
            var context = campaign.CurrentMenuContext;
            Log.Info("[autotest] join check: menu " + menu + ": " + string.Join(", ", context.GameMenu.MenuOptions
                .Where(o => o.GetConditionsHold(Game.Current, context)).Select(o => o.IdString + (o.IsEnabled ? string.Empty : " (grey)"))) + ".");
        }

        private static bool Says(Dictionary<string, string> answer, string key) => answer.TryGetValue(key, out var value) && value == "yes";

        private static string Describe(Dictionary<string, string> answer) => answer.Count == 0 ? "no answer" : string.Join(", ", answer.Select(p => p.Key + " " + p.Value));

        private static string Number(double value) => value.ToString("0.0#", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// After the siege the player visits the nearest town with a tournament and signs up in Coop's own menu, which names the
    /// prize: with the mod all three of them (TW14). Then they sign out again and leave.
    /// </summary>
    internal static class AutotestPrizes
    {
        private enum Step
        {
            Choosing,
            Arriving,
            SigningUp,
            Leaving
        }

        private const string Preparation = "coop_tournament_preparation";

        internal static readonly Dictionary<string, string> Clicks = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "town_outside", "approach_gates" },
            { "town", "town_arena" },
            { "town_arena", "coop_join_tournament" }
        };

        private static Step _step = Step.Choosing;
        private static Settlement _town;
        private static int _orders;
        private static int _clicked = -1;

        /// <summary>Every half second. True when this part is over, whatever came out.</summary>
        internal static bool Tick(Campaign campaign, MobileParty party)
        {
            var seconds = AutotestJoin.Seconds;
            var menu = campaign.CurrentMenuContext?.GameMenu?.StringId;
            switch (_step)
            {
                case Step.Choosing:
                    if (!Settings.On(K.TownsTournamentPrizes))
                    {
                        Log.Info("[autotest] join check: three prizes are off, so Coop's tournament menu isn't read.");
                        return true;
                    }

                    var tournaments = campaign.TournamentManager;
                    // Not the town of the siege before this: a siege ends its tournament on the server.
                    _town = Settlement.All.Where(s => s.IsTown && s != AutotestBreakIn.Place && s.SiegeEvent == null && tournaments?.GetTournamentGame(s.Town) != null &&
                                                      !FactionManager.IsAtWarAgainstFaction(s.MapFaction, party.MapFaction))
                        .OrderBy(s => s.GatePosition.DistanceSquared(party.Position)).FirstOrDefault();
                    if (_town == null)
                    {
                        Log.Info("[autotest] join check: no town at peace has a tournament, so Coop's tournament menu isn't read.");
                        return true;
                    }

                    var moved = AutotestMove.Teleport(party, LooterRules.FindPointAround(_town.GatePosition, 3f, 1.5f), true);
                    if (moved != null)
                    {
                        AutotestJoin.Check("the party was moved beside " + _town.Name, false, moved);
                        return true;
                    }

                    Next(Step.Arriving, "the party visits the tournament of " + _town.Name);
                    return false;

                case Step.Arriving:
                    if (seconds < 3) return false;
                    if (menu != null)
                    {
                        Next(Step.SigningUp, null);
                        return false;
                    }

                    if (seconds > 60)
                    {
                        AutotestJoin.Check("the party reached " + _town.Name, false, AutotestMove.Describe(party));
                        return true;
                    }

                    if (_orders == 0) AutotestJoin.SetSpeed(campaign, 1);
                    if (seconds < 10 * _orders) return false;
                    _orders++;
                    party.SetMoveGoToSettlement(_town, MobileParty.NavigationType.Default, false);
                    return false;

                case Step.SigningUp:
                    AutotestBreakIn.Note(campaign, menu);
                    if (menu == Preparation && seconds > 1)
                    {
                        var tournament = campaign.TournamentManager?.GetTournamentGame(_town.Town);
                        var names = TournamentPrizeSet.Names(tournament, out var count);
                        var line = new TextObject("{=!}{TOURNAMENT_PRIZE}").ToString();
                        AutotestJoin.Check("Coop's tournament menu names " + count + " prizes: " + line, count > 1 && line == names, "it names \"" + line + "\" instead of \"" + names + "\"");
                        Next(Step.Leaving, null);
                        return false;
                    }

                    if (seconds > 40)
                    {
                        AutotestJoin.Check("the player signed up for the tournament of " + _town.Name, false, "at the menu " + (menu ?? "(none)"));
                        Next(Step.Leaving, null);
                        return false;
                    }

                    if (menu != null && (int)seconds / 2 != _clicked && Clicks.TryGetValue(menu, out var option))
                    {
                        _clicked = (int)seconds / 2;
                        AutotestBreakIn.Click(campaign, option);
                    }

                    return false;

                default:
                    AutotestBreakIn.Note(campaign, menu);
                    if (menu == null && party.CurrentSettlement == null && PlayerEncounter.Current == null)
                    {
                        AutotestJoin.Check("the party left " + _town.Name + " again", true, null);
                        return true;
                    }

                    if (seconds > 40)
                    {
                        AutotestJoin.Check("the party left " + _town.Name, false, "it is at the menu " + (menu ?? "(none)"));
                        return true;
                    }

                    AutotestJoin.LeaveMenu(campaign);
                    return false;
            }
        }

        private static void Next(Step step, string what)
        {
            _step = step;
            AutotestJoin.Begin(what);
        }
    }

    /// <summary>The server's part of <see cref="AutotestBreakIn"/>: starts the siege, tells how it stands, ends it.</summary>
    internal static class AutotestBesieger
    {
        internal const string Topic = "autotest.siege";
        internal const string Start = "start";
        internal const string Look = "look";
        internal const string End = "end";
        internal const string Near = "near";
        internal const string Alone = "alone";

        private static Settlement _place;
        private static MobileParty _lord;
        private static CampaignVec2 _home;
        private static CharacterObject _men;
        private static int _added;
        private static int _released;

        internal static string Answer(SnsRequest request)
        {
            var party = request.Sender?.PartyBelongedTo;
            if (party == null) return "problem=the player has no party";
            if (request.Key == Start) return Besiege(party);
            if (request.Key == Near) return WhoIsNear(party);
            if (request.Key == Alone) return LeaveAlone(party);
            if (_lord == null) return "problem=no siege was started";
            return request.Key == End ? Lift() : Describe(party);
        }

        /// <summary>The nearest town or castle of the player's realm (or the one /sns_autotest_siege_at: names); the strongest free enemy lord besieges it.</summary>
        private static string Besiege(MobileParty party)
        {
            Hire(party);
            var realm = party.MapFaction;
            var wanted = DevFlags.Value("/sns_autotest_siege_at:");
            _place = Settlement.All.Where(s => s.IsFortification && s.MapFaction == realm && s.SiegeEvent == null && s.Party?.MapEvent == null)
                .OrderByDescending(s => s.StringId == wanted).ThenBy(s => s.GatePosition.DistanceSquared(party.Position)).FirstOrDefault();
            if (_place == null) return "problem=the player's realm has no town or castle";
            _lord = MobileParty.All.Where(p => p.IsLordParty && p.IsActive && p.LeaderHero != null && p.Army == null && p.MapEvent == null && p.BesiegerCamp == null &&
                                               p.CurrentSettlement == null && !p.IsCurrentlyAtSea && FactionManager.IsAtWarAgainstFaction(p.MapFaction, realm))
                .OrderByDescending(p => p.MemberRoster.TotalManCount)
                .FirstOrDefault();
            if (_lord == null) return "problem=no enemy lord is free to besiege " + _place.Name;

            // The town's men come out against a besieger half as strong as they are (the game asks every four hours), and a
            // battle at the camp hides the way in: he gets enough of his best men to keep them, and the player's men, inside.
            var needed = 1.5f * (_place.Parties.Sum(p => p.Party.EstimatedStrength) + party.Party.EstimatedStrength);
            var best = _lord.MemberRoster.GetTroopRoster().Where(e => !e.Character.IsHero).Select(e => e.Character).OrderByDescending(c => c.Tier).FirstOrDefault()
                       ?? _lord.LeaderHero.Culture.EliteBasicTroop;
            _home = _lord.Position;
            _men = best;
            _added = 0;
            for (; _added < 3000 && _lord.Party.EstimatedStrength < needed; _added += 50) _lord.MemberRoster.AddToCounts(best, 50);

            // He stays for the test whatever he thinks of his chances; Coop's hold is the other switch (IsDisabled).
            _released = CoopSiege.HoldsSkipped;
            _lord.Ai.SetDoNotMakeNewDecisions(true);
            _lord.Position = _place.GatePosition;
            Campaign.Current.SiegeEventManager.StartSiegeEvent(_place, _lord);
            _lord.SetMoveBesiegeSettlement(_place, MobileParty.NavigationType.Default);
            var problem = AutotestMove.Teleport(_lord, _place.GatePosition, false);
            Log.Info("[autotest] siege for the player: " + _lord.Name + " (" + _lord.MemberRoster.TotalManCount + " men) before " + _place.Name + " (" + _place.StringId + ")" +
                     ", strength " + _lord.Party.EstimatedStrength.ToString("0", CultureInfo.InvariantCulture) + " of the " + needed.ToString("0", CultureInfo.InvariantCulture) + " wanted" +
                     (problem == null ? string.Empty : "; the players' games may show him elsewhere: " + problem) + ".");
            return "settlement=" + _place.StringId + ";besiegers=" + _lord.MemberRoster.TotalManCount.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A new character serves nobody: the nearest kingdom at war takes their clan on as mercenaries. They also walk alone,
        /// and the game lets nobody break in who has too few men: they get recruits, and the AI leaves the party alone for a
        /// day, or the besiegers would catch it before the gate. Middle-earth begins at peace, and TAOM refuses every war in its
        /// first weeks: there the nearest kingdom takes them, and an outlaw clan's lord does the besieging.
        /// </summary>
        private static void Hire(MobileParty party)
        {
            var clan = party.ActualClan;
            if (clan == null || clan.Kingdom != null) return;
            var realms = Kingdom.All.Where(k => !k.IsEliminated && k.Settlements.Any(s => s.IsFortification))
                .OrderBy(k => k.Settlements.Where(s => s.IsFortification).Min(s => s.GatePosition.DistanceSquared(party.Position))).ToList();
            var realm = realms.FirstOrDefault(k => realms.Any(e => e != k && k.IsAtWarWith(e))) ?? realms.FirstOrDefault();
            if (realm == null) return;
            ChangeKingdomAction.ApplyByJoinFactionAsMercenary(clan, realm, CampaignTime.Now, 50, false);
            party.IgnoreByOtherPartiesTill(CampaignTime.HoursFromNow(24f));
            if (party.MemberRoster.TotalManCount < 60) party.MemberRoster.AddToCounts(realm.Culture.BasicTroop, 60);
            Log.Info("[autotest] the player's clan had no realm and now fights for " + realm.Name + " as mercenaries.");
        }

        /// <summary>For the server's log: who stands around a player that another party has met, and what each of them is after.</summary>
        /// <summary>The test's days: the AI leaves the player's party alone, as the single-player test does with its own.</summary>
        private static string LeaveAlone(MobileParty party)
        {
            party.IgnoreByOtherPartiesTill(CampaignTime.DaysFromNow(400));
            Log.Info("[autotest] the AI leaves the player's party alone in the test's days, as in a single-player run.");
            return "alone=yes";
        }

        private static string WhoIsNear(MobileParty party)
        {
            var near = MobileParty.All.Where(p => p != party && p.IsActive && p.CurrentSettlement == null && p.Position.Distance(party.Position) < 10f)
                .OrderByDescending(p => p.ShortTermTargetParty == party).ThenBy(p => p.Position.Distance(party.Position)).Take(8).ToList();
            Log.Info("[autotest] near the player, who is at " + party.Position.X.ToString("0.0", CultureInfo.InvariantCulture) + " " + party.Position.Y.ToString("0.0", CultureInfo.InvariantCulture) +
                     " (left alone by the AI: " + YesNo(party.ShouldBeIgnored) + "): " + (near.Count == 0 ? "nobody" : string.Join("; ", near.Select(p =>
                         p.Name + (FactionManager.IsAtWarAgainstFaction(p.MapFaction, party.MapFaction) ? ", an enemy" : string.Empty) + ", " + p.MemberRoster.TotalManCount + " men, " +
                         p.Position.Distance(party.Position).ToString("0.0", CultureInfo.InvariantCulture) + " away, " + p.DefaultBehavior + " / " + p.ShortTermBehavior +
                         (p.ShortTermTargetParty == null ? string.Empty : p.ShortTermTargetParty == party ? " the player" : " " + p.ShortTermTargetParty.Name)))) + ".");
            return "near=" + near.Count.ToString(CultureInfo.InvariantCulture);
        }

        private static string Describe(MobileParty party)
            => string.Join(";", new[]
            {
                "inside=" + YesNo(party.CurrentSettlement == _place),
                "besieged=" + YesNo(_place.SiegeEvent != null && _lord.BesiegerCamp != null),
                "held=" + YesNo(_lord.Ai.IsDisabled),
                "released=" + (CoopSiege.HoldsSkipped - _released).ToString(CultureInfo.InvariantCulture),
                "leader=" + _lord.DefaultBehavior + " / " + _lord.ShortTermBehavior,
                // Never the id itself: a player's may say who they are.
                "coop calls the party by its StringId=" + YesNo(CoopSiegeHoldPatch.CoopIdOf(party) == party.StringId)
            });

        private static string Lift()
        {
            if (_lord.BesiegerCamp != null) _lord.BesiegerCamp = null;
            _lord.Ai.SetDoNotMakeNewDecisions(false);
            if (_lord.IsActive && _lord.MapEvent == null)
            {
                // Back where he came from with his own men, or he meets the player in front of the gate.
                _lord.MemberRoster.AddToCounts(_men, -Math.Min(_added, _lord.MemberRoster.GetTroopCount(_men)));
                _lord.SetMoveModeHold();
                AutotestMove.Teleport(_lord, _home, true);
            }

            var over = _place.SiegeEvent == null;
            Log.Info("[autotest] siege of " + _place.Name + " " + (over ? "lifted." : "NOT lifted."));
            return "over=" + YesNo(over);
        }

        private static string YesNo(bool value) => value ? "yes" : "no";
    }

    /// <summary>How a party moves, for the co-op test: what its orders are, and Coop's own way to put it somewhere else at once.</summary>
    internal static class AutotestMove
    {
        private static readonly string[] PartyMembers =
        {
            "DefaultBehavior", "ShortTermBehavior", "PartyMoveMode", "IsMoving", "Speed", "TargetPosition", "MoveTargetPoint", "NextTargetPosition",
            "DesiredAiNavigationType", "ForceAiNoPathMode", "IsActive", "IsTransitionInProgress", "IsCurrentlyAtSea"
        };

        private static readonly string[] AiMembers = { "IsDisabled", "DoNotMakeNewDecisions", "BehaviorTarget", "DefaultBehaviorNeedsUpdate" };

        internal static string Describe(MobileParty party)
        {
            var parts = new List<string> { "at " + Text(party.Position) };
            parts.AddRange(PartyMembers.Select(name => name + " " + Read(party, name)));
            parts.AddRange(AiMembers.Select(name => "Ai." + name + " " + Read(party.Ai, name)));
            parts.Add(party.Army == null ? "no army" : party.Army.LeaderParty == party ? "leads an army of " + party.Army.Parties.Count : party.AttachedTo != null ? "attached to an army" : "in an army");
            return string.Join(", ", parts);
        }

        private static string Read(object from, string name)
        {
            try
            {
                var type = from.GetType();
                var property = AccessTools.Property(type, name);
                return Text(property != null ? property.GetValue(from) : AccessTools.Field(type, name).GetValue(from));
            }
            catch (Exception ex)
            {
                return "? (" + ex.GetType().Name + ")";
            }
        }

        private static string Text(object value)
            => value is CampaignVec2 point ? "(" + point.X.ToString("0.0", CultureInfo.InvariantCulture) + " " + point.Y.ToString("0.0", CultureInfo.InvariantCulture) + ")"
                : value is float number ? number.ToString("0.00", CultureInfo.InvariantCulture)
                : value?.ToString() ?? "none";

        /// <summary>
        /// Puts a party somewhere else in every game of the session: what Coop does for its own teleport cheat (the position,
        /// then its message that the party's place is forced). Null, or why it didn't work.
        /// </summary>
        internal static string Teleport(MobileParty party, CampaignVec2 to, bool hold)
        {
            try
            {
                var message = AccessTools.TypeByName("GameInterface.Services.MobileParties.Messages.Behavior.PartyBehaviorChangeAttempted");
                var broker = AccessTools.TypeByName("Common.Messaging.MessageBroker");
                var publish = broker?.GetMethods().FirstOrDefault(m => m.Name == "Publish" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2);
                if (message == null || publish == null) return "Coop's message for a forced position was not found";
                party.Position = to;
                publish.MakeGenericMethod(message).Invoke(broker.GetProperty("Instance").GetValue(null), new[] { party, Activator.CreateInstance(message, party, true, false, hold) });
                return null;
            }
            catch (Exception ex)
            {
                return (ex.InnerException ?? ex).Message;
            }
        }
    }
}
