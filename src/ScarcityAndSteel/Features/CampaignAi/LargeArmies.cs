using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Economy;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// Few large armies (ai.armies.*, DECISIONS CA26). A realm at war raises one army, and another only for each further serious
    /// enemy on its border; its AI lords are called to it from further off and with less food than in the game, and lords on
    /// their own join it later. The game asks by the strength of a party for the influence a call costs, with a bound its own
    /// small parties seldom reach; AI leaders pay for a party of the game's size. Players' armies are left alone. Authority only.
    /// </summary>
    internal sealed class LargeArmies
    {
        /// <summary>An enemy realm is on the border when one of its places is this near to one of ours (days of travel).</summary>
        private const float BorderDays = 1.5f;

        /// <summary>Food for this many days is enough to be called (the game wants 15).</summary>
        private const int LeastFoodDays = 5;

        /// <summary>A party this full (by the game's sizes) is worth calling.</summary>
        private const float LeastFull = 0.4f;

        /// <summary>The part of his clan's influence an AI leader spends on calling lords.</summary>
        private const float InfluenceShare = 0.8f;

        /// <summary>Lords who join a realm's armies in one hour.</summary>
        private const int JoinsPerHour = 2;

        private readonly List<MobileParty> _lords = new List<MobileParty>(128);
        private readonly Dictionary<Kingdom, int> _wanted = new Dictionary<Kingdom, int>();
        private double[] _enemies = new double[16];
        private long _joined;
        private long _called;
        private long _possible;
        private readonly Dictionary<Kingdom, int> _possibleBy = new Dictionary<Kingdom, int>();
        private long _refused;

        internal string Describe()
            => "armies possible " + _possible + " time(s) with " + (_possible == 0 ? 0 : _called / _possible) + " lord(s) on average, lords joined later " + _joined + ", armies too many not raised " + _refused;

        /// <summary>For the end of a session's log: each realm's armies, and whether anybody could raise another.</summary>
        internal string Tally()
        {
            var text = new System.Text.StringBuilder();
            foreach (var realm in Kingdom.All)
            {
                if (realm == null || realm.IsEliminated || !_wanted.TryGetValue(realm, out var wanted)) continue;
                int lords = 0, ready = 0, leaders = 0;
                foreach (var component in realm.WarPartyComponents)
                {
                    var party = component?.MobileParty;
                    if (party == null || !party.IsLordParty || !party.IsActive || party.LeaderHero == null || PlayerHeroes.IsPlayerLike(party.LeaderHero)) continue;
                    lords++;
                    if (party.Army != null) continue;
                    if (CanCome(party)) ready++;
                    if (CanLead(party)) leaders++;
                }

                _possibleBy.TryGetValue(realm, out var possible);
                text.Append("; ").Append(realm.StringId).Append(" wants ").Append(wanted).Append(", has");
                foreach (var army in realm.Armies)
                    if (army?.LeaderParty != null) text.Append(' ').Append(army.Parties.Count).Append(" lords with ").Append(army.TotalManCount).Append(" men,");
                text.Append(realm.Armies.Count == 0 ? " none," : string.Empty).Append(" of ").Append(lords).Append(" lords ").Append(ready).Append(" could come and ").Append(leaders).Append(" lead (possible ").Append(possible).Append(" time(s))");
            }

            return text.ToString();
        }

        internal void Release()
        {
            _lords.Clear();
            _wanted.Clear();
            _possibleBy.Clear();
        }

        /// <summary>Once an hour: how many armies each realm wants, and who joins the ones there are.</summary>
        internal void Update(AiSnapshot snap, AiTuning t, Func<MobileParty, bool> isAiDriven, Func<MobileParty, bool> busy)
        {
            _wanted.Clear();
            if (!t.Armies) return;
            foreach (var realm in Kingdom.All)
            {
                if (realm == null || realm.IsEliminated) continue;
                var group = snap.GroupOf(realm);
                if (!snap.AtWarWithKingdom(group)) continue;
                _wanted[realm] = ArmiesWanted(realm, group, snap, t);
                Join(realm, snap, t, isAiDriven, busy);
            }
        }

        private int ArmiesWanted(Kingdom realm, int group, AiSnapshot snap, AiTuning t)
        {
            var count = 0;
            var border = BorderDays * snap.DayDistance;
            foreach (var enemy in Kingdom.All)
            {
                if (enemy == null || enemy.IsEliminated || enemy == realm || !realm.IsAtWarWith(enemy)) continue;
                if (snap.DistanceBetween(group, snap.GroupOf(enemy)) > border) continue;
                if (count == _enemies.Length) Array.Resize(ref _enemies, count * 2);
                _enemies[count++] = enemy.CurrentTotalStrength;
            }

            return MusterRules.ArmiesWanted(_enemies, count, t.ArmiesFrontShare, t.ArmiesMost);
        }

        private static int Armies(Kingdom realm)
        {
            var count = 0;
            foreach (var army in realm.Armies)
                if (army != null && !army.IsDispersing && army.LeaderParty != null && army.LeaderParty.IsActive) count++;
            return count;
        }

        /// <summary>The realm's AI lords, and how many of them may still be called.</summary>
        private int Free(Kingdom realm, AiTuning t)
        {
            _lords.Clear();
            int all = 0, inArmies = 0;
            foreach (var component in realm.WarPartyComponents)
            {
                var party = component?.MobileParty;
                if (party == null || !party.IsLordParty || !party.IsActive || party.LeaderHero == null || PlayerHeroes.IsPlayerLike(party.LeaderHero)) continue;
                all++;
                if (party.Army != null) inArmies++;
                else _lords.Add(party);
            }

            return MusterRules.LordsForArmies(all, t.ArmiesLordsPercent) - inArmies;
        }

        private static bool CanCome(MobileParty party)
        {
            var lord = party.LeaderHero;
            return party.Army == null && party.MapEvent == null && party.BesiegedSettlement == null && !party.IsDisbanding && !party.IsCurrentlyAtSea && !party.IsCurrentlyUsedByAQuest &&
                   !party.Ai.DoNotMakeNewDecisions && party.CurrentSettlement?.SiegeEvent == null && lord != lord.MapFaction?.Leader && lord.CanJoinArmy && lord.CanLeadParty() &&
                   party.PartySizeRatio >= LeastFull && party.GetNumDaysForFoodToLast() >= LeastFoodDays;
        }

        private void Join(Kingdom realm, AiSnapshot snap, AiTuning t, Func<MobileParty, bool> isAiDriven, Func<MobileParty, bool> busy)
        {
            if (realm.Armies.Count == 0) return;
            var free = Math.Min(JoinsPerHour, Free(realm, t));
            if (free <= 0) return;
            var range = t.ArmiesJoinDays * snap.DayDistance;
            foreach (var lord in _lords)
            {
                if (free <= 0) return;
                if (!isAiDriven(lord) || busy(lord) || !CanCome(lord)) continue;
                Army nearest = null;
                var best = range;
                foreach (var army in realm.Armies)
                {
                    var leader = army?.LeaderParty;
                    if (leader == null || army.IsDispersing || !leader.IsActive || leader.MapEvent != null || leader.IsCurrentlyAtSea || leader.LeaderHero == null ||
                        PlayerHeroes.IsPlayerLike(leader.LeaderHero) || !isAiDriven(leader)) continue;
                    var distance = leader.Position.Distance(lord.Position);
                    if (distance >= best) continue;
                    if (Campaign.Current.Models.ArmyManagementCalculationModel.CalculatePartyInfluenceCost(leader, lord) > InfluenceShare * leader.LeaderHero.Clan.Influence) continue;
                    best = distance;
                    nearest = army;
                }

                if (nearest == null) continue;
                lord.Army = nearest; // as the game does when an army gathers; Coop sends it on
                free--;
                _joined++;
            }
        }

        /// <summary>After the game has decided whether a lord can raise an army, and with whom.</summary>
        internal void CallMore(MobileParty leader, ref MBList<MobileParty> members, ref bool can, AiSnapshot snap, AiTuning t, Func<MobileParty, bool> isAiDriven)
        {
            if (!t.Armies || leader?.LeaderHero == null || !(leader.MapFaction is Kingdom realm) || PlayerHeroes.IsPlayerLike(leader.LeaderHero) || !isAiDriven(leader)) return;
            if (!_wanted.TryGetValue(realm, out var wanted)) return;
            if (Armies(realm) >= wanted)
            {
                if (can) _refused++;
                can = false;
                members?.Clear();
                return;
            }

            if (can)
            {
                _possible++;
                _possibleBy.TryGetValue(realm, out var times);
                _possibleBy[realm] = times + 1;
            }

            if (!can && !CanLead(leader)) return;
            var free = Free(realm, t) - 1; // the leader himself
            if (free <= 0) return;
            var range = t.ArmiesJoinDays * snap.DayDistance;
            _lords.RemoveAll(lord => lord == leader || !isAiDriven(lord) || lord.Position.Distance(leader.Position) > range || !CanCome(lord));
            _lords.Sort((a, b) => Worth(b, leader, snap).CompareTo(Worth(a, leader, snap)));
            var model = Campaign.Current.Models.ArmyManagementCalculationModel;
            var influence = InfluenceShare * leader.LeaderHero.Clan.Influence;
            var strength = leader.Party.EstimatedStrength;
            var called = new MBList<MobileParty>();
            foreach (var lord in _lords)
            {
                if (called.Count >= free) break;
                var cost = model.CalculatePartyInfluenceCost(leader, lord);
                if (cost > influence) continue;
                influence -= cost;
                strength += lord.Party.EstimatedStrength;
                called.Add(lord);
            }

            if (can && members != null && called.Count <= members.Count || called.Count == 0) return;
            if (!can && realm.Settlements.Count > 0 && strength < 1000f) return; // the game's own bound
            if (!can)
            {
                _possible++;
                _possibleBy.TryGetValue(realm, out var times);
                _possibleBy[realm] = times + 1;
            }

            members = called;
            can = true;
            _called += called.Count;
        }

        private static float Worth(MobileParty lord, MobileParty leader, AiSnapshot snap)
            => lord.Party.EstimatedStrength / (1 + lord.Position.Distance(leader.Position) / Math.Max(1f, snap.DayDistance));

        /// <summary>The game's conditions for raising an army, with less food.</summary>
        private static bool CanLead(MobileParty party)
        {
            var clan = party.LeaderHero.Clan;
            if (party.IsCurrentlyAtSea || clan == null || clan.Influence <= 100f || clan.IsUnderMercenaryService || party.GetNumDaysForFoodToLast() < LeastFoodDays) return false;
            if (party.PartySizeRatio <= Campaign.Current.Models.ArmyManagementCalculationModel.AIMobilePartySizeRatioToCallToArmy) return false;
            return clan.Leader == party.LeaderHero || clan.Leader?.PartyBelongedTo == null && clan.WarPartyComponents.Count > 0 && clan.WarPartyComponents[0].MobileParty == party;
        }

        /// <summary>What a call costs an AI leader: as much as for the same party at the game's own size.</summary>
        internal static int FairCost(MobileParty leader, MobileParty party, int cost)
        {
            if (cost <= 0 || leader?.LeaderHero == null || party == null || !Settings.On(K.AiArmies) || PlayerHeroes.IsPlayerLike(leader.LeaderHero)) return cost;
            var men = party.Party.NumberOfAllMembers;
            if (men <= 0 || !AiPartyStrength.TryGetLimits(party, out _, out var gameLimit) || men <= gameLimit) return cost;
            var strength = party.Party.EstimatedStrength;
            return Math.Max(1, (int)(cost * (Part(strength * gameLimit / men) / Part(strength))));
        }

        private static float Part(float strength) => 0.5f + Math.Min(1000f, strength) / 100f; // the game's formula
    }

    [HarmonyPatch(typeof(DefaultArmyManagementCalculationModel), nameof(DefaultArmyManagementCalculationModel.CanLordCreateArmy))]
    internal static class CallMoreLordsPatch
    {
        private static void Postfix(MobileParty __0, ref MBList<MobileParty> __1, ref bool __result) => CampaignAiReceiver.Current?.CallMoreLords(__0, ref __1, ref __result);
    }

    [HarmonyPatch(typeof(DefaultArmyManagementCalculationModel), nameof(DefaultArmyManagementCalculationModel.CalculatePartyInfluenceCost))]
    internal static class FairCallCostPatch
    {
        private static void Postfix(MobileParty armyLeaderParty, MobileParty party, ref int __result)
        {
            try
            {
                __result = LargeArmies.FairCost(armyLeaderParty, party, __result);
            }
            catch
            {
                // the game's own cost stands
            }
        }
    }
}
