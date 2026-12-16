using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Diplomacy;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ScarcityAndSteel.Features.Diplomacy
{
    /// <summary>
    /// Wars that can't end in peace (DECISIONS ME7): in Tales from the Age of Men's War of the Ring the Free Peoples and
    /// the Shadow fight to the end, and its diplomacy model says so (the game's "constant war"). In a co-op session only
    /// the host's game knows those rules; in the players' games TAOM stands back, the game's own answer is "no", and the
    /// kingdom screen would offer a peace the host then refuses. So the host's war ledger names those wars
    /// (<see cref="WarRecord.Endless"/>), and a player's game reads them here.
    /// </summary>
    internal static class EndlessWars
    {
        private static readonly HashSet<ValueTuple<IFaction, IFaction>> NoPairs = new HashSet<ValueTuple<IFaction, IFaction>>();

        private static HashSet<ValueTuple<IFaction, IFaction>> _told = NoPairs;

        /// <summary>The answer of the whole model chain, on any machine.</summary>
        internal static bool Between(IFaction a, IFaction b)
            => a != null && b != null && !ReferenceEquals(a, b) && Campaign.Current?.Models?.DiplomacyModel?.IsAtConstantWar(a, b) == true;

        /// <summary>A co-op player's game: the host named this war as one without end.</summary>
        internal static bool HostSaysSo(IFaction a, IFaction b) => _told.Count > 0 && _told.Contains(new ValueTuple<IFaction, IFaction>(a, b));

        /// <summary>A co-op player's game: takes over the host's ledger (the one in the joined save, then each answer).</summary>
        internal static void Follow(WarLedger ledger)
        {
            if (!GameWorld.MiddleEarth || !NetworkRole.IsCoopClient || ledger == null) return;
            var pairs = new HashSet<ValueTuple<IFaction, IFaction>>();
            foreach (var war in ledger.Wars)
            {
                if (!war.IsActive || !war.Endless) continue;
                var a = WarState.FindKingdom(war.Declarer);
                var b = WarState.FindKingdom(war.Defender);
                if (a == null || b == null) continue;
                pairs.Add(new ValueTuple<IFaction, IFaction>(a, b));
                pairs.Add(new ValueTuple<IFaction, IFaction>(b, a));
            }

            var before = _told;
            _told = pairs.Count > 0 ? pairs : NoPairs;
            foreach (var pair in before)
                if (!pairs.Contains(pair)) pair.Item1.UpdateFactionsAtWarWith();
        }

        /// <summary>
        /// The host ended such a war after all (TAOM's final victory): until its ledger arrives, it counts as ended. The game
        /// made its lists of who fights whom while the war still counted as one without end, so they are made again.
        /// </summary>
        internal static void Ended(IFaction a, IFaction b)
        {
            if (!HostSaysSo(a, b)) return;
            _told.Remove(new ValueTuple<IFaction, IFaction>(a, b));
            _told.Remove(new ValueTuple<IFaction, IFaction>(b, a));
            a.UpdateFactionsAtWarWith();
            b.UpdateFactionsAtWarWith();
        }

        internal static void Forget() => _told = NoPairs;
    }

    /// <summary>
    /// A kingdom's vote for peace in a war without end changes nothing. TAOM stops that peace inside the game's action, but
    /// Coop tells every player about a peace after that action, whether it went through or not: their games would show a
    /// peace until they join again while the war goes on at the host. Such a proposal can only come from a moment in which
    /// a player's game didn't know better (see <see cref="EndlessWars"/>).
    /// </summary>
    [HarmonyPatch(typeof(MakePeaceKingdomDecision), "ApplyChosenOutcome")]
    internal static class EndlessWarVotePatch
    {
        private static bool Prepare() => GameWorld.MiddleEarth;

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(MakePeaceKingdomDecision __instance)
        {
            try
            {
                if (!NetworkRole.IsAuthority || !EndlessWars.Between(__instance.Kingdom, __instance.FactionToMakePeaceWith)) return true;
                Log.Info("[" + WarState.FeatureId + "] " + __instance.Kingdom.StringId + " voted on peace with " + __instance.FactionToMakePeaceWith.StringId +
                         ", but that war can't end in peace; nothing changes.");
                return false;
            }
            catch (Exception ex)
            {
                Log.Error(WarState.FeatureId, ex, "a vote on peace");
                return true;
            }
        }
    }
}
