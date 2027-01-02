using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Economy;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// Garrisons go to the front (ai.muster.*, DECISIONS CA25). While a realm is at war, its AI lords fetch the men they have
    /// room for from towns and castles that lie far behind the front with no enemy near, and leave some where the front is
    /// weakly held. It takes the place of the game's own sharing between a lord and a garrison, which compares the lord's party
    /// with the game's small party sizes and so sent every man above them back behind walls. Fiefs of players' clans and
    /// players' parties keep the game's rules. Authority only; nothing is saved.
    /// </summary>
    internal sealed class Muster
    {
        /// <summary>Fewer men than this aren't worth a journey.</summary>
        private const int LeastGain = 40;

        /// <summary>A lord on his way for men keeps his claim on them this long (hours).</summary>
        private const double ClaimHours = 48;

        /// <summary>Days of food the men bring along from the stores of the place they leave.</summary>
        private const int FoodDays = 12;

        /// <summary>Days for which a lord must be able to feed everybody when he takes men.</summary>
        private const float FedDays = 2;

        /// <summary>A lord who takes another clan's men must have their pay for so many days.</summary>
        private const int PaidDays = 30;

        /// <summary>Most of his men a lord leaves in one weak place.</summary>
        private const double ShareLeft = 0.25;

        private const double WantedKeptHours = 24;

        /// <summary>An army goes for men once this part of its lords has arrived.</summary>
        private const double LeastGathered = 0.6;

        private sealed class Claim
        {
            public Settlement Place;
            public int Men;
            public double Until;
        }

        private readonly AiThreats _threats;
        private readonly Dictionary<MobileParty, Claim> _claims = new Dictionary<MobileParty, Claim>();
        private readonly List<MobileParty> _done = new List<MobileParty>();
        private readonly Dictionary<Settlement, KeyValuePair<double, int>> _wanted = new Dictionary<Settlement, KeyValuePair<double, int>>();
        private Func<GarrisonTroopsCampaignBehavior, Settlement, int> _idealGarrison;
        private Action<GarrisonTroopsCampaignBehavior, MobileParty, Settlement, int, bool> _leave;
        private AccessTools.FieldRef<GarrisonTroopsCampaignBehavior, Settlement> _newlyTaken;
        private bool _bound;
        private long _trips;
        private long _taken;
        private long _left;
        private long _exchanges;

        internal Muster(AiThreats threats) => _threats = threats;

        internal string Describe()
            => "journeys for men " + _trips + ", men fetched " + _taken + ", men left in weak places " + _left + ", exchanges with garrisons " + _exchanges + ", on their way now " + _claims.Count;

        /// <summary>Where the men of the realms at war stand, for sns.status: garrisons far behind the front, near it, and lords' parties.</summary>
        internal string Tally(AiSnapshot snap, AiTuning t)
        {
            if (snap == null) return string.Empty;
            int safe = 0, safeMen = 0, spare = 0, front = 0, frontMen = 0, lords = 0, lordMen = 0, room = 0;
            for (var i = 0; i < snap.Settlements.Count; i++)
            {
                var place = snap.SettlementAt(i);
                if (place?.Town == null || !snap.AtWarWithKingdom(snap.Settlements.Group[i]) || !IsAiPlace(place)) continue;
                var men = place.Town.GarrisonParty?.Party.NumberOfRegularMembers ?? 0;
                if (place.Town.GarrisonParty != null && IsSafe(place, snap, i, t.MusterDeepDays * snap.DayDistance))
                {
                    safe++;
                    safeMen += men;
                    spare += Math.Max(0, men - Keep(place, t));
                }
                else
                {
                    front++;
                    frontMen += men;
                }
            }

            foreach (var realm in Kingdom.All)
            {
                if (realm.IsEliminated || !snap.AtWarWithKingdom(snap.GroupOf(realm))) continue;
                foreach (var component in realm.WarPartyComponents)
                {
                    var party = component?.MobileParty;
                    if (party == null || !party.IsLordParty || !party.IsActive || party.LeaderHero == null || PlayerHeroes.IsPlayerLike(party.LeaderHero)) continue;
                    lords++;
                    lordMen += party.Party.NumberOfRegularMembers;
                    room += Math.Max(0, party.Party.PartySizeLimit - party.Party.NumberOfRegularMembers);
                }
            }

            return "; realms at war: " + safe + " safe places with " + safeMen + " men (" + spare + " to spare), " + front + " others with " + frontMen + "; " + lords + " lords with " + lordMen + " men and room for " + room;
        }

        internal bool IsFetching(MobileParty party) => _claims.ContainsKey(party);

        internal void Update()
        {
            if (_claims.Count == 0) return;
            var now = CampaignTime.Now.ToHours;
            _done.Clear();
            foreach (var pair in _claims)
                if (now > pair.Value.Until || !pair.Key.IsActive || pair.Key.Army != null && pair.Key.Army.LeaderParty != pair.Key || pair.Key.TargetSettlement != pair.Value.Place && now > pair.Value.Until - ClaimHours + 1)
                    _done.Add(pair.Key);
            foreach (var party in _done) _claims.Remove(party);
            _done.Clear();
        }

        /// <summary>Adds the journey to the best garrison to a lord's options; returns whether there is one.</summary>
        internal void AddOption(MobileParty party, PartyThinkParams p, AiSnapshot snap, int group, AiTuning t)
        {
            if (t.MusterPriority <= 0 || party.BesiegedSettlement != null) return;
            var army = party.Army;
            if (army != null && (army.LeaderParty != party || party.AttachedParties.Count + 1 < army.Parties.Count * LeastGathered)) return;
            var men = party.Party.NumberOfRegularMembers;
            var room = MusterRules.Room(men, party.Party.PartySizeLimit, t.MusterFillPercent, CanPay(party));
            var hire = CanHire(party);
            if (army != null)
            {
                // The whole army takes men where it goes in, each lord as many as he has room for.
                foreach (var member in party.AttachedParties)
                {
                    if (member?.LeaderHero == null || PlayerHeroes.IsPlayerLike(member.LeaderHero)) continue;
                    var his = member.Party.NumberOfRegularMembers;
                    var space = MusterRules.Room(his, member.Party.PartySizeLimit, t.MusterFillPercent, CanPay(member));
                    men += his;
                    room += space;
                    hire = (int)Math.Min(int.MaxValue, (long)hire + Math.Min(space, CanHire(member)));
                }
            }

            if (room < LeastGain) return;
            var clan = party.LeaderHero.Clan;
            var places = snap.Settlements;
            var most = t.MusterMaxDays * snap.DayDistance;
            var deep = t.MusterDeepDays * snap.DayDistance;
            Settlement best = null;
            var bestGain = 0;
            double bestValue = 0;
            for (var i = 0; i < places.Count; i++)
            {
                if (places.Group[i] != group || places.Flags[i] != 1) continue;
                var distance = Math.Sqrt(Proximity.DistanceSq(places.X[i], places.Y[i], party.Position.X, party.Position.Y));
                if (distance > most) continue;
                var place = snap.SettlementAt(i);
                var garrison = place.Town?.GarrisonParty;
                if (garrison == null || place == party.CurrentSettlement || place.IsUnderSiege || place.OwnerClan == null || !IsAiPlace(place)) continue;
                var surplus = Surplus(place, snap, i, deep, t) - Claimed(place, party);
                if (surplus < LeastGain) continue;
                var gain = Math.Min(surplus, Math.Min(room, place.OwnerClan == clan ? Math.Max(hire, army == null ? room : 0) : hire));
                if (gain < LeastGain || gain < men / 10) continue;
                var value = gain / (1 + distance / Math.Max(1f, snap.DayDistance)) * (place.OwnerClan == clan ? 1.5 : 1);
                if (value <= bestValue || !LandRoute.Reaches(party, place)) continue;
                bestValue = value;
                bestGain = gain;
                best = place;
            }

            if (best == null) return;
            List<(AIBehaviorData, float)> scores = p.AIBehaviorScores;
            float top = 0, defend = 0;
            for (var i = 0; i < scores.Count; i++)
            {
                if (scores[i].Item2 > top) top = scores[i].Item2;
                if (scores[i].Item1.AiBehavior == AiBehavior.DefendSettlement && scores[i].Item2 > defend) defend = scores[i].Item2;
            }

            var score = (top > 0 ? top : AiRules.NeutralScore) * MusterRules.FetchWeight(bestGain, men, t.MusterPriority);
            if (defend > 0) score = Math.Min(score, defend * 0.95f); // a place that can be saved comes first
            Caution.Visit(p, best, score);
            if (score < top) return;
            _claims[party] = new Claim { Place = best, Men = bestGain, Until = CampaignTime.Now.ToHours + ClaimHours };
            _trips++;
        }

        /// <summary>
        /// A lord (or every lord of an army) of a realm at war has entered a place of his realm: men change hands by the rules
        /// above. False: the game's own rules apply.
        /// </summary>
        internal bool Exchange(GarrisonTroopsCampaignBehavior behavior, MobileParty leader, Settlement place, AiSnapshot snap, AiTuning t, Func<MobileParty, bool> isAiDriven)
        {
            if (!t.Muster || !Bind() || place?.Town == null || leader?.LeaderHero == null || !isAiDriven(leader) || PlayerHeroes.IsPlayerLike(leader.LeaderHero) || !IsAiPlace(place)) return false;
            var group = snap.GroupOf(leader.MapFaction);
            var si = snap.SettlementIndexOf(place);
            if (si < 0 || !snap.AtWarWithKingdom(group) || !(leader.MapFaction is Kingdom)) return false;
            ExchangeOne(behavior, leader, place, snap, si, t);
            if (leader.Army != null && leader.Army.LeaderParty == leader)
            {
                foreach (var member in leader.AttachedParties)
                    if (member?.LeaderHero != null && !member.IsMainParty && !PlayerHeroes.IsPlayerLike(member.LeaderHero) && !PlayerHeroes.IsPlayerParty(member)) ExchangeOne(behavior, member, place, snap, si, t);
            }

            // As the game does at the end of its own exchange.
            if (_newlyTaken != null && _newlyTaken(behavior) == place) _newlyTaken(behavior) = null;
            return true;
        }

        private void ExchangeOne(GarrisonTroopsCampaignBehavior behavior, MobileParty party, Settlement place, AiSnapshot snap, int si, AiTuning t)
        {
            _claims.Remove(party);
            var men = party.Party.NumberOfRegularMembers;
            var garrison = place.Town.GarrisonParty;
            var there = garrison?.Party.NumberOfRegularMembers ?? 0;
            var surplus = garrison == null ? 0 : Surplus(place, snap, si, t.MusterDeepDays * snap.DayDistance, t);
            _exchanges++;
            if (surplus > 0)
            {
                var others = place.OwnerClan != party.LeaderHero.Clan;
                var fed = (int)(Campaign.Current.Models.MobilePartyFoodConsumptionModel.NumberOfMenOnMapToEatOneFood * party.Food / FedDays);
                // They bring food along, so what he has is only a bound when the stores are empty.
                var stores = (int)(place.Town.FoodStocks * Campaign.Current.Models.MobilePartyFoodConsumptionModel.NumberOfMenOnMapToEatOneFood / FoodDays / 2);
                var room = MusterRules.Room(men, party.Party.PartySizeLimit, t.MusterFillPercent, Math.Min(CanPay(party), Math.Max(fed, men + stores)));
                var take = Math.Min(surplus, others ? Math.Min(room, CanHire(party)) : room);
                if (take <= 0) return;
                var taken = Take(party, garrison, take);
                if (taken <= 0) return;
                BringFood(party, place, taken);
                _taken += taken;
                Log.Info("[ai.muster] " + party.StringId + " takes " + taken.ToString(CultureInfo.InvariantCulture) + " men from " + place.StringId + " (" +
                         there.ToString(CultureInfo.InvariantCulture) + " there) and has " + party.Party.NumberOfRegularMembers.ToString(CultureInfo.InvariantCulture) + " now.");
                return;
            }

            if (!party.LeaderHero.CanDonateTroopsToGarrison || garrison != null && garrison.IsWageLimitExceeded()) return;
            var own = AiPartyStrength.TryGetLimits(party, out _, out var gameLimit) ? gameLimit : party.Party.PartySizeLimit;
            var wanted = Wanted(place);
            if (_newlyTaken != null && _newlyTaken(behavior) == place) wanted = wanted * 3 / 2;
            if (IsSafe(place, snap, si, t.MusterDeepDays * snap.DayDistance)) wanted = Math.Min(wanted, Keep(place, t));
            var leave = MusterRules.LeaveBehind(there, wanted, men, own, ShareLeft);
            if (leave <= 0) return;
            _leave(behavior, party, place, leave, true);
            _left += leave;
        }

        /// <summary>
        /// The game sends a lord to a castle the more, the fuller his party (by the game's small sizes) and the weaker the garrison:
        /// up to 250 times as much as anything else. Lords who had just fetched men from the rear were drawn back to refill it, and
        /// never raised an army. While these rules share out the men, only a place where he would leave some counts, and a full
        /// party counts as full, not as three times full.
        /// </summary>
        internal void WeighVisit(MobileParty party, Settlement place, float ratio, AiSnapshot snap, AiTuning t, ref (float, float, float, float) scores)
        {
            if (scores.Item2 <= 1f && scores.Item4 <= 1f) return;
            if (place?.Town == null || !(party?.MapFaction is Kingdom) || party.LeaderHero == null || !IsAiPlace(place)) return;
            var si = snap.SettlementIndexOf(place);
            if (si < 0 || !snap.AtWarWithKingdom(snap.GroupOf(party.MapFaction))) return;
            scores.Item2 = 1f; // AddOption weighs the men there are to fetch
            if (scores.Item4 <= 1f) return;
            var own = AiPartyStrength.TryGetLimits(party, out _, out var gameLimit) ? gameLimit : party.Party.PartySizeLimit;
            var there = place.Town.GarrisonParty?.Party.NumberOfRegularMembers ?? 0;
            var leaves = !IsSafe(place, snap, si, t.MusterDeepDays * snap.DayDistance) && MusterRules.LeaveBehind(there, Wanted(place), party.Party.NumberOfRegularMembers, own, ShareLeft) > 0;
            scores.Item4 = leaves ? MusterRules.VisitToLeave(scores.Item4, ratio) : 1f;
        }

        /// <summary>The best healthy soldiers first; the wounded stay.</summary>
        private static int Take(MobileParty party, MobileParty garrison, int count)
        {
            var from = garrison.MemberRoster;
            var stacks = new List<TroopRosterElement>(from.GetTroopRoster());
            stacks.RemoveAll(s => s.Character == null || s.Character.IsHero || s.Number - s.WoundedNumber <= 0);
            stacks.Sort((a, b) => b.Character.Tier != a.Character.Tier ? b.Character.Tier.CompareTo(a.Character.Tier) : string.CompareOrdinal(a.Character.StringId, b.Character.StringId));
            var taken = 0;
            foreach (var stack in stacks)
            {
                var number = Math.Min(count - taken, stack.Number - stack.WoundedNumber);
                if (number <= 0) break;
                party.MemberRoster.AddToCounts(stack.Character, number);
                from.AddToCounts(stack.Character, -number);
                taken += number;
            }

            return taken;
        }

        private static void BringFood(MobileParty party, Settlement place, int men)
        {
            var eaters = Math.Max(1, Campaign.Current.Models.MobilePartyFoodConsumptionModel.NumberOfMenOnMapToEatOneFood);
            var food = (int)Math.Min(place.Town.FoodStocks / 2, men * FoodDays / (float)eaters);
            if (food <= 0) return;
            place.Town.FoodStocks -= food;
            party.ItemRoster.AddToCounts(DefaultItems.Grain, food);
        }

        private int Surplus(Settlement place, AiSnapshot snap, int si, float deep, AiTuning t)
        {
            var garrison = place.Town.GarrisonParty.Party.NumberOfRegularMembers;
            var keep = Keep(place, t);
            if (garrison <= keep) return 0;
            return IsSafe(place, snap, si, deep) ? MusterRules.Surplus(garrison, keep, 0, true) : MusterRules.Surplus(garrison, keep, Wanted(place), false);
        }

        private static int Keep(Settlement place, AiTuning t) => place.IsTown ? t.MusterKeepTown : t.MusterKeepCastle;

        private bool IsSafe(Settlement place, AiSnapshot snap, int si, float deep)
            => MusterRules.IsSafe(snap.FrontDistance(si), deep, _threats.EnemiesWithin(snap.Settlements.Group[si], place.Position.X, place.Position.Y, CampaignTime.HoursInDay),
                place.Town.GarrisonParty?.Party.EstimatedStrength ?? 0f);

        /// <summary>The garrison the game wants in this place, within the bounds the game itself uses.</summary>
        private int Wanted(Settlement place)
        {
            var now = CampaignTime.Now.ToHours;
            if (_wanted.TryGetValue(place, out var known) && now - known.Key < WantedKeptHours && now >= known.Key) return known.Value;
            var behavior = Campaign.Current.GetCampaignBehavior<GarrisonTroopsCampaignBehavior>();
            var wanted = behavior == null || !Bind() ? int.MaxValue : _idealGarrison(behavior, place);
            wanted = place.IsTown ? Math.Max(125, Math.Min(750, wanted)) : Math.Max(75, Math.Min(500, wanted));
            _wanted[place] = new KeyValuePair<double, int>(now, wanted);
            return wanted;
        }

        private int Claimed(Settlement place, MobileParty except)
        {
            var sum = 0;
            foreach (var pair in _claims)
                if (pair.Key != except && pair.Value.Place == place) sum += pair.Value.Men;
            return sum;
        }

        private static bool IsAiPlace(Settlement place) => place.OwnerClan?.Leader != null && !PlayerHeroes.IsPlayerLike(place.OwnerClan.Leader);

        private static int CanPay(MobileParty party)
            => party.HasLimitedWage() ? (int)(party.PaymentLimit / Math.Max(1f, Campaign.Current.AverageWage)) : int.MaxValue;

        private static int CanHire(MobileParty party)
            => (int)Math.Min(int.MaxValue, Math.Max(0, party.LeaderHero.Clan.Gold) / (PaidDays * Math.Max(1f, Campaign.Current.AverageWage)));

        private bool Bind()
        {
            if (_bound) return _idealGarrison != null && _leave != null;
            _bound = true;
            try
            {
                _idealGarrison = AccessTools.MethodDelegate<Func<GarrisonTroopsCampaignBehavior, Settlement, int>>(
                    AccessTools.Method(typeof(GarrisonTroopsCampaignBehavior), "CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage"));
                _leave = AccessTools.MethodDelegate<Action<GarrisonTroopsCampaignBehavior, MobileParty, Settlement, int, bool>>(
                    AccessTools.Method(typeof(GarrisonTroopsCampaignBehavior), "LeaveTroopsToGarrison"));
                _newlyTaken = AccessTools.FieldRefAccess<GarrisonTroopsCampaignBehavior, Settlement>("_newlyConqueredFortification");
            }
            catch (Exception ex)
            {
                Log.Error("ai.muster", ex, "binding the game's garrison code; lords and garrisons share men as the game decides");
            }

            return _idealGarrison != null && _leave != null;
        }

        internal void Release()
        {
            _claims.Clear();
            _wanted.Clear();
        }
    }

    /// <summary>A lord on his own enters a place of his realm.</summary>
    [HarmonyPatch(typeof(GarrisonTroopsCampaignBehavior), "ManageGarrisonForParty")]
    internal static class MusterPartyPatch
    {
        private static bool Prefix(GarrisonTroopsCampaignBehavior __instance, MobileParty mobileParty, Settlement settlement)
            => CampaignAiReceiver.Current == null || !CampaignAiReceiver.Current.ExchangeWithGarrison(__instance, mobileParty, settlement);
    }

    /// <summary>How much a lord wants to go to a place because of its garrison.</summary>
    [HarmonyPatch(typeof(AiVisitSettlementBehavior), "CalculateBeingSettlementOwnerScores")]
    internal static class MusterVisitPatch
    {
        private static void Postfix(MobileParty mobileParty, Settlement settlement, float averagePartySizeRatioToMaximumSize, ref (float, float, float, float) __result)
            => CampaignAiReceiver.Current?.WeighVisit(mobileParty, settlement, averagePartySizeRatioToMaximumSize, ref __result);
    }

    /// <summary>An army enters one.</summary>
    [HarmonyPatch(typeof(GarrisonTroopsCampaignBehavior), "ManageGarrisonForArmy")]
    internal static class MusterArmyPatch
    {
        private static bool Prefix(GarrisonTroopsCampaignBehavior __instance, MobileParty armyLeaderParty, Settlement settlement)
            => CampaignAiReceiver.Current == null || !CampaignAiReceiver.Current.ExchangeWithGarrison(__instance, armyLeaderParty, settlement);
    }
}
