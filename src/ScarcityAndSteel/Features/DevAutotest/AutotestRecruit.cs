using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Features.CultureArmies;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Features.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_recruit: whether a player's "Recruiting by lords" choice (recruit.lord_access, DECISIONS RE45) decides who
    /// recruits in their fiefs, checked in a running campaign that is never saved. A player's clan without a town is given one.
    /// Middle-earth checks its own rule instead (AutotestRecruitMiddleEarth.cs); both worlds check the forced recruits.
    /// <list type="number">
    /// <item>At once: an AI lord of the player's realm, one of another realm and another clan's caravan recruit through the
    ///   game's own RecruitmentCampaignBehavior.CheckRecruiting, with money, room and volunteers for it, while allowed,
    ///   denied everywhere, allowed in one village, and allowed again. The choice goes in as a player's game sends it.</item>
    /// <item>Over the run's days: the campaign carries on by itself, the first half with everybody allowed and the second
    ///   with everybody denied, counting visits and recruits of other clans in the player's fiefs.</item>
    /// </list>
    /// A wrong answer is an error, which fails the run.
    /// </summary>
    internal static partial class AutotestRecruit
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_recruit");

        private const string Feature = "dev.autotest";
        private const int Visits = 10;
        private const int Money = 300000;

        private static readonly object Listener = new object();
        private static readonly Dictionary<string, int> TakenBy = new Dictionary<string, int>(StringComparer.Ordinal);

        private static bool _started;
        private static Clan _clan;
        private static int _wrong;
        private static bool _denied;
        private static double _changeDay;
        private static double _startDay;
        private static int _visits;
        private static int _recruits;
        private static int _ownRecruits;

        /// <summary>Called a few times a second while the days run, with the days passed and the days the run has.</summary>
        public static void Tick(double elapsed, double days)
        {
            if (!Requested || !NetworkRole.IsAuthority) return;
            try
            {
                if (!_started)
                {
                    if (elapsed < 0.1 || !Clan.All.Any(MercenaryCaptures.IsPlayers)) return;
                    _started = true;
                    Begin();
                    _startDay = elapsed;
                    _changeDay = elapsed + Math.Max(0.1, (days - elapsed) / 2);
                }

                if (GameWorld.MiddleEarth) WatchConquest();
                if (_clan == null || _denied || elapsed < _changeDay) return;
                Report("allowed", elapsed);
                _denied = true;
                _startDay = elapsed;
                Ask(_clan.Leader, FiefRecruitingTable.AllFiefs, true, null);
            }
            catch (Exception ex)
            {
                _clan = null;
                Log.Error(Feature, ex, "recruiting check");
            }
        }

        public static void CheckAtEnd(double elapsed)
        {
            if (!Requested) return;
            if (_clan == null || !_denied)
            {
                Log.Error(Feature, "recruiting check: it didn't get to the days with everybody denied.");
                return;
            }

            Report("denied", elapsed);
            if (GameWorld.MiddleEarth) EndMiddleEarth();
            if (_recruits > 0) Log.Error(Feature, "recruiting check: other clans got " + _recruits + " men in fiefs that were closed to them.");
            else if (_wrong == 0) Log.Info("[autotest] recruiting check: every answer as it should be.");
        }

        private static void Begin()
        {
            CheckForced();
            var clan = Clan.All.Where(MercenaryCaptures.IsPlayers).OrderByDescending(c => c.Settlements.Count).First();
            var town = clan.Settlements.FirstOrDefault(s => s.IsTown) ?? GiveTown(clan);
            var village = clan.Settlements.FirstOrDefault(IsOpenVillage);
            if (town == null || village == null)
            {
                Log.Error(Feature, "recruiting check: " + clan.Name + " has no town and village to check (" + town?.Name + ", " + village?.Name + ").");
                return;
            }

            _clan = clan;
            CampaignEvents.OnTroopRecruitedEvent.AddNonSerializedListener(Listener, OnRecruited);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(Listener, OnEntered);
            var behavior = Campaign.Current.GetCampaignBehavior<RecruitmentCampaignBehavior>();
            Log.Info("[autotest] recruiting check: fiefs of " + clan.Name + " (" + clan.MapFaction?.Name + "): " +
                     string.Join(", ", clan.Settlements.Where(PartnerRights.IsFief).Select(s => s.Name)) + "; checked at " + village.Name + " and " + town.Name + ".");
            if (GameWorld.MiddleEarth)
            {
                BeginMiddleEarth(clan, town, village, behavior);
                Clear();
                return;
            }

            var realm = FindLord(clan, village, town, true);
            var foreign = FindLord(clan, village, town, false);
            var caravan = MobileParty.All.FirstOrDefault(p => p.IsCaravan && p.IsActive && p.MapEvent == null && (p.ActualClan ?? p.Owner?.Clan) != clan);
            if (realm == null && foreign == null) Wrong("no lord of another clan may recruit in " + village.Name + " and " + town.Name + " while they are open");

            foreach (var lord in new[] { realm, foreign }.Where(p => p != null))
            {
                Ask(clan.Leader, FiefRecruitingTable.AllFiefs, false, null);
                Expect(behavior, "allowed", lord, village, true);
                Expect(behavior, "allowed", lord, town, true);
                Ask(clan.Leader, FiefRecruitingTable.AllFiefs, true, null);
                Expect(behavior, "denied", lord, village, false);
                Expect(behavior, "denied", lord, town, false);
                Ask(clan.Leader, village.StringId, false, null);
                Expect(behavior, "allowed in this village only", lord, village, true);
                Expect(behavior, "allowed in a village only", lord, town, false);
                Ask(clan.Leader, FiefRecruitingTable.AllFiefs, false, null);
                Expect(behavior, "allowed again", lord, village, true);
                Expect(behavior, "allowed again", lord, town, true);
            }

            if (caravan != null)
            {
                Expect(behavior, "allowed", caravan, town, true);
                Ask(clan.Leader, FiefRecruitingTable.AllFiefs, true, null);
                Expect(behavior, "denied", caravan, town, false);
            }

            // The owner's clan keeps recruiting in a closed fief; strangers can't change the choice; a save carries it.
            Ask(clan.Leader, FiefRecruitingTable.AllFiefs, true, null);
            if (!RightsService.Check(clan.Leader, village, true).CanRecruit) Wrong("the owner may not recruit in their own closed village");
            var closedSlots = Slots(clan.Leader, village);
            Ask(clan.Leader, FiefRecruitingTable.AllFiefs, false, null);
            var openSlots = Slots(clan.Leader, village);
            Ask(clan.Leader, FiefRecruitingTable.AllFiefs, true, null);
            if (closedSlots != openSlots) Wrong("the owner's own recruits in " + village.Name + " change with the choice: slots " + openSlots + " open, " + closedSlots + " closed");
            else Log.Info("[autotest] recruiting check: the owner may take volunteers up to slots " + closedSlots + " in " + village.Name + ", open or closed.");
            var members = clan.Heroes.Where(h => h.IsAlive && h != clan.Leader).Take(3).ToList();
            if (members.Any(h => !RightsService.Check(h, village, false).CanRecruit)) Wrong("a member of the owner's clan may not recruit in the closed village");
            var other = Clan.All.FirstOrDefault(c => c != clan && MercenaryCaptures.IsPlayers(c));
            if (other != null)
            {
                var decision = RightsService.Check(other.Leader, village, true);
                Log.Info("[autotest] recruiting check: the other player in the closed village: " + (decision.CanRecruit ? "may recruit" : "refused (" + decision.Refusal + ")") +
                         "; their answer from the owner: " + PartnerRights.Table.Get(clan.Leader.StringId, other.Leader.StringId, village.StringId) + ".");
            }

            var stranger = (realm ?? foreign)?.LeaderHero;
            Ask(stranger, FiefRecruitingTable.AllFiefs, false, "");
            Ask(clan.Leader, Settlement.All.First(s => s.IsTown && s.OwnerClan != clan).StringId, true, "");
            Ask(clan.Leader, "no_such_place", true, "");
            if (!FiefRecruiting.IsClosed(village)) Wrong("somebody else's request opened " + village.Name);
            var copy = FiefRecruitingTable.Parse(FiefRecruiting.Table.Serialize(), out var problem);
            if (problem != null || !copy.IsClosed(clan.StringId, village.StringId)) Wrong("the saved choice reads back differently: " + problem);

            Ask(clan.Leader, FiefRecruitingTable.AllFiefs, false, null);
            Clear();
        }

        // ------------------------------------------------------------------ the check at once

        /// <summary>The choice as a player's game sends it; <paramref name="refusal"/> null = it must be accepted, empty = refused.</summary>
        private static void Ask(Hero sender, string key, bool closed, string refusal)
        {
            var answer = FiefRecruiting.HandleRequest(new SnsRequest(FiefRecruiting.Topic, key, closed ? FiefRecruiting.Closed : FiefRecruiting.Open, sender, false));
            if (refusal == null && answer != null) Wrong("the owner's request for '" + key + "' was refused: " + answer);
            if (refusal == null) return;
            if (answer == null) Wrong("a request of " + sender?.Name + " for '" + key + "' was accepted");
            else Log.Info("[autotest] recruiting check: a request of " + sender?.Name + " for '" + key + "' is refused: " + answer + ".");
        }

        /// <summary>Lets the party recruit a few times through the game's own method and checks whether it got anybody.</summary>
        private static void Expect(RecruitmentCampaignBehavior behavior, string what, MobileParty party, Settlement place, bool allowed)
        {
            var kept = place.Notables.Where(n => n.VolunteerTypes != null).ToDictionary(n => n, n => (CharacterObject[])n.VolunteerTypes.Clone());
            var data = place.IsTown ? behavior.GetMercenaryData(place.Town) : null;
            var mercenary = data?.TroopType;
            var mercenaries = data?.Number ?? 0;
            var check = AccessTools.Method(typeof(RecruitmentCampaignBehavior), "CheckRecruiting");
            var rough = AccessTools.Method(typeof(AiVisitSettlementBehavior), "GetApproximateVolunteersCanBeRecruitedDataFromSettlement");
            var visit = Campaign.Current.GetCampaignBehavior<AiVisitSettlementBehavior>();
            var volunteers = 0;
            var hired = 0;
            var seen = -1;
            var passedOver = 0;
            // Each check gets the party as it came: an AI lord passes over troops his army template has enough of.
            var roster = party.MemberRoster.GetTroopRoster().Where(t => t.Character != null && !t.Character.IsHero).ToDictionary(t => t.Character, t => t.Number);
            try
            {
                for (var i = 0; i < Visits; i++)
                {
                    foreach (var notable in kept.Keys)
                        for (var slot = 0; slot < notable.VolunteerTypes.Length; slot++) notable.VolunteerTypes[slot] = notable.Culture.BasicTroop;
                    var hire = mercenary ?? place.Culture.BasicMercenaryTroops?.FirstOrDefault();
                    if (hire != null) data?.ChangeMercenaryType(hire, 40);
                    MakeReady(party);
                    if (i == 0 && party.LeaderHero != null && visit != null)
                        seen = ((ValueTuple<int, float>)rough.Invoke(visit, new object[] { party.LeaderHero, place })).Item1;
                    if (party.LeaderHero != null) passedOver += TemplateRecruiting.FindUnwanted(party, place)?.Count ?? 0;
                    var before = kept.Keys.Sum(n => n.VolunteerTypes.Count(t => t != null));
                    var men = party.MemberRoster.TotalManCount;
                    check.Invoke(behavior, new object[] { party, place });
                    var fromNotables = before - kept.Keys.Sum(n => n.VolunteerTypes.Count(t => t != null));
                    volunteers += fromNotables;
                    hired += party.MemberRoster.TotalManCount - men - fromNotables;
                }
            }
            finally
            {
                foreach (var pair in kept) Array.Copy(pair.Value, pair.Key.VolunteerTypes, pair.Value.Length);
                if (data != null && mercenary != null) data.ChangeMercenaryType(mercenary, mercenaries);
                foreach (var troop in party.MemberRoster.GetTroopRoster().Where(t => t.Character != null && !t.Character.IsHero).ToList())
                    if (!roster.ContainsKey(troop.Character)) party.MemberRoster.AddToCounts(troop.Character, -troop.Number);
                foreach (var pair in roster)
                {
                    var now = party.MemberRoster.GetTroopCount(pair.Key);
                    if (now != pair.Value) party.MemberRoster.AddToCounts(pair.Key, pair.Value - now);
                }
            }

            // A caravan takes only tavern mercenaries, a village has only volunteers; a lord in a town takes both. A lord whose
            // army template passes over every troop there takes none though the rights let him: his own count when planning a
            // visit, which the rights cut to 0 where they refuse, says what they allow.
            var declined = allowed && volunteers + hired == 0 && seen > 0 && passedOver > 0;
            var right = allowed ? volunteers + hired > 0 || declined : volunteers + hired == 0;
            if (party.LeaderHero != null && seen >= 0 && seen > 0 != allowed) right = false;
            var text = what + ", " + party.Name + (party.IsCaravan ? string.Empty : " (" + party.ActualClan?.Name + " of " + party.MapFaction?.Name + ")") + " at " + place.Name +
                       ": " + volunteers + " volunteers and " + hired + " tavern mercenaries in " + Visits + " visits" +
                       (seen >= 0 ? ", expects " + seen + " volunteers when planning a visit" : string.Empty) +
                       (declined ? "; the rights let him, but his army template passes over these troops (" + passedOver + " in all visits)" : string.Empty);
            if (right) Log.Info("[autotest] recruiting check, " + text + ". As it should be.");
            else Wrong(text + "; he should have got " + (allowed ? "some" : "nobody") + " (" + Standing(party, place) + ", volunteers his army template passes over: " + passedOver + " in all visits)");
        }

        /// <summary>What the game's recruiting looks at before it looks at the rules, for a wrong answer.</summary>
        private static string Standing(MobileParty party, Settlement place)
        {
            var hero = party.LeaderHero;
            var text = "men " + party.Party.NumberOfAllMembers + " of " + party.Party.PartySizeLimit + ", trade gold " + party.PartyTradeGold + ", wage " + party.TotalWage + " of " +
                       party.PaymentLimit + ", over the wage limit " + party.IsWageLimitExceeded() + ", starving " + party.Party.IsStarving + ", disbanding " + party.IsDisbanding;
            if (hero == null) return text;
            return text + ", own gold " + hero.Gold + ", needs " + Helpers.HeroHelper.StartRecruitingMoneyLimit(hero) + ", leads the clan " + (hero == hero.Clan?.Leader) + ", clan gold " +
                   hero.Clan?.Gold + ", clan needs " + Helpers.HeroHelper.StartRecruitingMoneyLimitForClanLeader(hero) + ", slots " +
                   Slots(hero, place);
        }

        /// <summary>Money, half a party's room and no wage limit, so only the rules decide.</summary>
        private static void MakeReady(MobileParty party)
        {
            var room = party.Party.PartySizeLimit / 2;
            if (party.MemberRoster.TotalManCount > room)
            {
                foreach (var troop in party.MemberRoster.GetTroopRoster().Where(t => t.Character != null && !t.Character.IsHero && t.Number > 0).ToList())
                {
                    var surplus = Math.Min(troop.Number, party.MemberRoster.TotalManCount - room);
                    if (surplus <= 0) break;
                    party.MemberRoster.AddToCounts(troop.Character, -surplus);
                }
            }

            party.SetWagePaymentLimit(100000);
            if (party.PartyTradeGold >= Money) return;
            if (party.LeaderHero != null && !party.IsCaravan) party.LeaderHero.ChangeHeroGold(Money);
            else party.PartyTradeGold = Money;
        }

        private static string Slots(Hero hero, Settlement place)
            => string.Join("/", place.Notables.Select(n => Campaign.Current.Models.VolunteerModel.MaximumIndexHeroCanRecruitFromHero(hero, n, -101)));

        private static MobileParty FindLord(Clan clan, Settlement village, Settlement town, bool sameRealm)
            => MobileParty.AllLordParties
                .Where(p => p.IsActive && p.LeaderHero != null && p.ActualClan != null && p.ActualClan != clan && !MercenaryCaptures.IsPlayers(p.ActualClan) &&
                            p.MapEvent == null && p.Army == null && p.BesiegerCamp == null && !p.IsDisbanding && !p.Party.IsStarving &&
                            p.MapFaction == clan.MapFaction == sameRealm && !FactionManager.IsAtWarAgainstFaction(p.MapFaction, clan.MapFaction) &&
                            RightsService.Check(p.LeaderHero, village, false).CanRecruit && RightsService.Check(p.LeaderHero, town, false).CanRecruit)
                .OrderBy(p => p.Position.DistanceSquared(village.GatePosition))
                .FirstOrDefault();

        private static bool IsOpenVillage(Settlement settlement)
            => settlement.IsVillage && settlement.Village.VillageState == Village.VillageStates.Normal && settlement.Notables.Any(n => n.IsAlive && n.VolunteerTypes != null);

        /// <summary>The nearest town of the player's realm (or of anybody) becomes the clan's, for this run only.</summary>
        private static Settlement GiveTown(Clan clan)
        {
            var near = clan.Settlements.FirstOrDefault()?.GatePosition ?? clan.Leader.PartyBelongedTo?.Position ?? clan.Leader.HomeSettlement?.GatePosition;
            var town = Town.AllTowns.Select(t => t.Settlement)
                .Where(s => s.SiegeEvent == null && s.Party?.MapEvent == null && !MercenaryCaptures.IsPlayers(s.OwnerClan) && s.BoundVillages.Any(v => IsOpenVillage(v.Settlement)))
                .OrderBy(s => s.MapFaction == clan.MapFaction ? 0 : 1)
                .ThenBy(s => near == null ? 0 : s.GatePosition.DistanceSquared(near.Value))
                .FirstOrDefault();
            if (town == null) return null;
            Log.Info("[autotest] recruiting check: " + clan.Name + " gets " + town.Name + " for this run (it was " + town.OwnerClan?.Name + "'s).");
            ChangeOwnerOfSettlementAction.ApplyByGift(town, clan.Leader);
            return town.OwnerClan == clan ? town : null;
        }

        private static void Wrong(string what)
        {
            _wrong++;
            Log.Error(Feature, "recruiting check: " + what + ".");
        }

        // ------------------------------------------------------------------ the campaign by itself

        private static void OnEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            if (_clan == null || party == null || !party.IsLordParty || !IsWatched(settlement) || party.ActualClan == _clan) return;
            _visits++;
        }

        /// <summary>A man without a leader or a notable came from the tavern to a caravan; without a leader but from a notable, to the garrison.</summary>
        private static void OnRecruited(Hero recruiter, Settlement settlement, Hero source, CharacterObject troop, int count)
        {
            if (GameWorld.MiddleEarth) Comply(recruiter, settlement, source, count);
            if (_clan == null || !IsWatched(settlement)) return;
            var clan = recruiter?.Clan;
            if (clan == _clan || recruiter == null && source != null)
            {
                _ownRecruits += count;
                return;
            }

            _recruits += count;
            var who = clan?.Name?.ToString() ?? "caravans";
            TakenBy.TryGetValue(who, out var had);
            TakenBy[who] = had + count;
        }

        private static bool IsWatched(Settlement settlement) => PartnerRights.IsFief(settlement) && settlement.OwnerClan == _clan;

        private static void Clear()
        {
            _visits = _recruits = _ownRecruits = 0;
            TakenBy.Clear();
        }

        private static void Report(string state, double elapsed)
        {
            Log.Info("[autotest] recruiting check, the campaign by itself with everybody " + (GameWorld.MiddleEarth && state == "allowed" ? "under the rule" : state) + " for " + (elapsed - _startDay).ToString("0.0", CultureInfo.InvariantCulture) +
                     " days: " + _visits + " visits of other clans' lords to " + _clan.Name + "'s towns and villages, " + _recruits + " men recruited there by other clans" +
                     (TakenBy.Count == 0 ? string.Empty : " (" + string.Join(", ", TakenBy.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value)) + ")") +
                     ", " + _ownRecruits + " by the clan itself.");
            if (state == "allowed") Clear();
        }
    }
}
