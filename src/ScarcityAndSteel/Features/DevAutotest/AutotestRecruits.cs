using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using SandBox.View.Map;
using SandBox.View.Menu;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Recruitment;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The recruits in the co-op test (<see cref="AutotestJoin"/>): do the player's game and the server show the same ones
    /// in every place of the world, and does a purchase arrive? The player goes to the nearest place at peace that has
    /// recruits for them (in Middle-earth a castle, whose recruits this mod sends to the guests itself), opens them from the
    /// menu, puts up to three men in the cart and presses Done. Both games must then agree on the men, the money and the
    /// emptied slots. Who waits where is written beside the log (sns_recruits_*.txt), so that a difference can be looked up.
    /// </summary>
    internal static class AutotestRecruits
    {
        internal const string Topic = "autotest.recruits";
        private const string World = "world";
        private const string Prepare = "prepare";
        private const string Refused = "menu_castle_entry_denied";
        private const int Men = 3;
        private const int Looks = 3;
        private const int Gold = 20000;

        private enum Step
        {
            Preparing,
            Comparing,
            Arriving,
            WalkingIn,
            Choosing,
            Paid,
            Leaving
        }

        private static readonly Dictionary<string, string> Clicks = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "castle_outside", "approach_gates" },
            { "town_outside", "approach_gates" },
            { "castle_guard", "request_shelter" }, // another realm's castle; its guard may want money from a small clan
            { "castle_enter_bribe", "castle_bribe_pay" },
            { "menu_castle_entry_granted", "str_continue" },
            { Refused, "str_continue" },
            { "castle", "taom_castle_recruit_volunteers" },
            { "town", "recruit_volunteers" },
            { "village", "recruit_volunteers" }
        };

        private static Step _step = Step.Preparing;
        private static Settlement _place;
        private static int _orders;
        private static int _clicked = -1;
        private static int _men;
        private static int _gold;
        private static int _cost;
        private static List<(Hero Notable, int Slot)> _taken;
        private static int _looks;

        /// <summary>Every half second, after the visit to the tournament. True when this part is over, whatever came out.</summary>
        internal static bool Tick(Campaign campaign, MobileParty party)
        {
            var seconds = AutotestJoin.Seconds;
            var menu = campaign.CurrentMenuContext?.GameMenu?.StringId;
            switch (_step)
            {
                case Step.Preparing:
                    if (!AutotestJoin.Asked(Topic, Prepare)) return false;
                    Log.Info("[autotest] join check: the server says about this player: " + string.Join(", ", AutotestServe.Read(Topic, Prepare).Select(p => p.Key + " " + p.Value)) + ".");
                    Next(Step.Comparing, null);
                    return false;

                case Step.Comparing:
                    if (seconds < 4 + 4 * _looks || !AutotestJoin.Asked(Topic, World) || !CompareWorld()) return false;
                    AutotestJoin.Check("the player's clan has the same tier in both games", Get(AutotestServe.Read(Topic, Prepare), "tier") == Text(Hero.MainHero.Clan?.Tier ?? -1),
                        "it has tier " + (Hero.MainHero.Clan?.Tier ?? -1) + " here");
                    _place = Choose(party);
                    if (_place == null)
                    {
                        Log.Warn("[autotest] join check: no place at peace has recruits for this player, so none are bought.");
                        return true;
                    }

                    var moved = AutotestMove.Teleport(party, LooterRules.FindPointAround(_place.GatePosition, 3f, 1.5f), true);
                    if (moved != null)
                    {
                        AutotestJoin.Check("the party was moved beside " + _place.Name, false, moved);
                        return true;
                    }

                    Next(Step.Arriving, "the party goes to " + _place.Name + " (" + _place.StringId + ", " + _place.MapFaction?.Name + ") for recruits: " + Count(_place) + " wait there, " +
                                        Open(_place) + " of them for this player");
                    return false;

                case Step.Arriving:
                    if (seconds < 3) return false;
                    if (menu != null)
                    {
                        Next(Step.WalkingIn, null);
                        return false;
                    }

                    if (seconds > 60)
                    {
                        AutotestJoin.Check("the party reached " + _place.Name, false, AutotestMove.Describe(party));
                        return true;
                    }

                    if (_orders == 0) AutotestJoin.SetSpeed(campaign, 1);
                    if (seconds < 10 * _orders) return false;
                    _orders++;
                    party.SetMoveGoToSettlement(_place, MobileParty.NavigationType.Default, false);
                    return false;

                case Step.WalkingIn:
                    AutotestBreakIn.Note(campaign, menu);
                    if (Window() != null)
                    {
                        AutotestJoin.SetSpeed(campaign, 0);
                        Next(Step.Choosing, null);
                        return false;
                    }

                    if (seconds > 40)
                    {
                        AutotestJoin.Check("the player opened the recruits of " + _place.Name, false, "at the menu " + (menu ?? "(none)"));
                        Next(Step.Leaving, null);
                        return false;
                    }

                    if (menu != null && (int)seconds / 2 != _clicked && Clicks.TryGetValue(menu, out var option))
                    {
                        _clicked = (int)seconds / 2;
                        AutotestBreakIn.Click(campaign, option);
                    }

                    return false;

                case Step.Choosing:
                    if (seconds < 2) return false;
                    Next(Buy(party) ? Step.Paid : Step.Leaving, null);
                    return false;

                case Step.Paid:
                    if (seconds < 4 || !AutotestJoin.Asked(Topic, _place.StringId)) return false;
                    ComparePurchase(party);
                    Next(Step.Leaving, null);
                    return false;

                default:
                    AutotestBreakIn.Note(campaign, menu);
                    if (menu == null && party.CurrentSettlement == null && PlayerEncounter.Current == null)
                    {
                        AutotestJoin.Check("the party left " + _place.Name + " again", true, null);
                        return true;
                    }

                    if (seconds > 40)
                    {
                        AutotestJoin.Check("the party left " + _place.Name, false, "it is at the menu " + (menu ?? "(none)"));
                        return true;
                    }

                    if (menu == Refused) AutotestBreakIn.Click(campaign, Clicks[Refused]);
                    else AutotestJoin.LeaveMenu(campaign);
                    return false;
            }
        }

        /// <summary>The server's answer: the recruits of the whole world, or of one place with the player's men and money.</summary>
        internal static string Answer(SnsRequest request)
        {
            if (request.Key == Prepare) return Raise(request.Sender);
            if (request.Key == World)
            {
                var mark = Mark(Settlement.All, "server", out var all);
                return "recruits=" + Text(all) + ";mark=" + mark;
            }

            var place = Settlement.Find(request.Key);
            var party = request.Sender?.PartyBelongedTo;
            if (place == null || party == null) return "problem=" + (place == null ? "no such place" : "the player has no party");
            var here = Mark(new[] { place }, null, out var count);
            return "recruits=" + Text(count) + ";mark=" + here + ";men=" + Text(party.MemberRoster.TotalManCount) + ";gold=" + Text(request.Sender.Gold);
        }

        /// <summary>A new player may not recruit yet (recruit.rights.player_min_tier) and has little money: the server gives both, through the game's own calls.</summary>
        private static string Raise(Hero player)
        {
            var clan = player?.Clan;
            if (clan == null) return "problem=the player has no clan";
            var tiers = Campaign.Current.Models.ClanTierModel;
            var tier = Math.Max(clan.Tier, Settings.Int(K.RecruitRightsPlayerMinTier));
            var renown = tiers.GetRequiredRenownForTier(tier) - clan.Renown;
            if (renown > 0f) GainRenownAction.Apply(player, renown + 1f, true);
            if (player.Gold < Gold) GiveGoldAction.ApplyBetweenCharacters(null, player, Gold - player.Gold, true);
            return "tier=" + Text(clan.Tier) + ";renown=" + Text((int)clan.Renown) + ";gold=" + Text(player.Gold);
        }

        /// <summary>
        /// False to look once more: the campaign runs on between the two looks, and a lord may take a recruit in that moment. Only
        /// a difference that is still there at the third look counts.
        /// </summary>
        private static bool CompareWorld()
        {
            var mine = Mark(Settlement.All, "player", out var count);
            var there = AutotestServe.Read(Topic, World);
            var same = there.TryGetValue("mark", out var theirs) && theirs == mine;
            _looks++;
            if (!same && _looks < Looks)
            {
                AutotestJoin.AskAgain();
                return false;
            }

            AutotestJoin.Check("the same " + count + " recruits wait in both games (look " + _looks + ")", same,
                (there.TryGetValue("recruits", out var other) ? other : "?") + " on the server, and not the same ones everywhere: compare sns_recruits_server.txt and sns_recruits_player.txt");
            return true;
        }

        private static bool Buy(MobileParty party)
        {
            var window = Window();
            if (window == null)
            {
                AutotestJoin.Check("the recruits' window of " + _place.Name + " stayed open", false, "it closed");
                return false;
            }

            var slots = window.VolunteerList.Sum(v => v.Troops.Count);
            _men = party.MemberRoster.TotalManCount;
            _gold = Hero.MainHero.Gold;
            foreach (var troop in window.VolunteerList.SelectMany(v => v.Troops).Where(t => !t.IsTroopEmpty && t.CanBeRecruited).OrderBy(t => t.Cost).Take(Men).ToList())
            {
                if (window.TroopsInCart.Sum(t => t.Cost) + troop.Cost > _gold) break;
                troop.ExecuteRecruit();
            }

            _taken = window.TroopsInCart.Select(t => (t.Owner.OwnerHero, t.Index)).ToList();
            _cost = window.TroopsInCart.Sum(t => t.Cost);
            AutotestJoin.Check("the window shows " + slots + " slots of " + window.VolunteerList.Count + " notables, and " + _taken.Count + " men for " + _cost + " of " + _gold + " are in the cart: " +
                               string.Join(", ", window.TroopsInCart.Select(t => t.Character?.Name + " (" + t.Cost + ")")), _taken.Count > 0, "nobody can be recruited");
            if (_taken.Count == 0)
            {
                Close();
                return false;
            }

            // Done asks first when the party gets too big; a player then clicks Yes, which is this method.
            if (window.CurrentPartySize > window.PartyCapacity) AccessTools.Method(typeof(RecruitmentVM), "OnDone").Invoke(window, null);
            else window.ExecuteDone();
            return true;
        }

        private static void ComparePurchase(MobileParty party)
        {
            var there = AutotestServe.Read(Topic, _place.StringId);
            var mark = Mark(new[] { _place }, null, out var count);
            var men = party.MemberRoster.TotalManCount;
            var gold = Hero.MainHero.Gold;
            AutotestJoin.Check(_taken.Count + " recruits joined the party: " + men + " men in both games", men == _men + _taken.Count && Is(there, "men", men), "from " + _men + " to " + men + " here, " + Get(there, "men") + " on the server");
            AutotestJoin.Check("they cost " + _cost + ": " + gold + " left in both games", gold == _gold - _cost && Is(there, "gold", gold), "from " + _gold + " to " + gold + " here, " + Get(there, "gold") + " on the server");
            AutotestJoin.Check("their slots in " + _place.Name + " are empty, and the other " + count + " recruits are the same in both games",
                _taken.All(t => t.Notable.VolunteerTypes[t.Slot] == null) && Get(there, "mark") == mark,
                _taken.Count(t => t.Notable.VolunteerTypes[t.Slot] != null) + " slot(s) still full here; " + count + " recruits here, " + Get(there, "recruits") + " on the server");
        }

        /// <summary>The nearest place at peace with recruits this player may take: in Middle-earth a castle if one has any.</summary>
        private static Settlement Choose(MobileParty party)
            => Settlement.All.Where(s => (s.IsVillage || s.IsFortification) && s.SiegeEvent == null && s.Party?.MapEvent == null && (!s.IsVillage || s.Village.VillageState == Village.VillageStates.Normal) &&
                                         s.MapFaction != null && !FactionManager.IsAtWarAgainstFaction(s.MapFaction, party.MapFaction) && Open(s) >= Men && LetsIn(s))
                .OrderBy(s => s.IsCastle ? 0 : 1).ThenBy(s => s.GatePosition.DistanceSquared(party.Position)).FirstOrDefault();

        /// <summary>Whether the guards let this player in, for money if they must. A castle's go by the rule for its hall.</summary>
        private static bool LetsIn(Settlement place)
        {
            if (!place.IsFortification) return true;
            var rule = Campaign.Current.Models.SettlementAccessModel;
            SettlementAccessModel.AccessDetails access;
            if (place.IsCastle) rule.CanMainHeroEnterLordsHall(place, out access);
            else rule.CanMainHeroEnterSettlement(place, out access);
            return access.AccessLevel == SettlementAccessModel.AccessLevel.FullAccess ||
                   (access.AccessLevel == SettlementAccessModel.AccessLevel.LimitedAccess && access.LimitedAccessSolution == SettlementAccessModel.LimitedAccessSolution.Bribe);
        }

        private static int Count(Settlement place) => place.Notables.Where(CastleRecruits.CanHoldRecruits).Sum(n => n.VolunteerTypes.Count(t => t != null));

        /// <summary>How many of a place's recruits this player may take, by the rule the window uses.</summary>
        private static int Open(Settlement place)
        {
            var open = 0;
            foreach (var notable in place.Notables.Where(CastleRecruits.CanHoldRecruits))
                for (var i = 0; i < notable.VolunteerTypes.Length; i++)
                    if (notable.VolunteerTypes[i] != null && Helpers.HeroHelper.HeroCanRecruitFromHero(Hero.MainHero, notable, i)) open++;
            return open;
        }

        private static MenuViewContext Menus() => AccessTools.Field(typeof(MapScreen), "_menuViewContext")?.GetValue(MapScreen.Instance) as MenuViewContext;

        /// <summary>The window's contents while it is open, or null.</summary>
        private static RecruitmentVM Window()
        {
            var menus = Menus();
            var view = menus == null ? null : AccessTools.Field(typeof(MenuViewContext), "_menuRecruitVolunteers")?.GetValue(menus);
            return view == null ? null : AccessTools.Field(view.GetType(), "_dataSource")?.GetValue(view) as RecruitmentVM;
        }

        private static void Close() => Menus()?.CloseRecruitVolunteers();

        /// <summary>A short mark of who waits where, the same in two games only when all the recruits are.</summary>
        private static string Mark(IEnumerable<Settlement> places, string file, out int count)
        {
            count = 0;
            var text = new StringBuilder();
            foreach (var place in places.Where(p => p.Notables.Count > 0).OrderBy(p => p.StringId, StringComparer.Ordinal))
            {
                foreach (var notable in place.Notables.Where(n => n.VolunteerTypes != null).OrderBy(n => n.StringId, StringComparer.Ordinal))
                {
                    var troops = notable.VolunteerTypes.Select(t => t?.StringId ?? string.Empty).ToArray();
                    count += troops.Count(t => t.Length > 0);
                    text.Append(place.StringId).Append(' ').Append(notable.StringId).Append(": ").Append(string.Join(",", troops).TrimEnd(',')).Append('\n');
                }
            }

            if (file != null) File.WriteAllText(Path.Combine(Path.GetDirectoryName(Log.FilePath) ?? ".", "sns_recruits_" + file + ".txt"), text.ToString());
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())), 0, 6).Replace("-", string.Empty);
        }

        private static bool Is(Dictionary<string, string> answer, string key, int value) => Get(answer, key) == Text(value);

        private static string Get(Dictionary<string, string> answer, string key) => answer.TryGetValue(key, out var value) ? value : "?";

        private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static void Next(Step step, string what)
        {
            _step = step;
            AutotestJoin.Begin(what);
        }
    }
}
