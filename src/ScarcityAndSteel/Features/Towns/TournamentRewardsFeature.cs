using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using SandBox.Tournaments.MissionLogics;
using SandBox.ViewModelCollection;
using SandBox.ViewModelCollection.Tournament;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Towns;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// Tournament bets: the game's maximum bet per round (150 denars, 300 with Deep Pockets) times
    /// towns.tournament_bets.mult (DECISIONS TW15). The bet screen, its description and Coop's server-side bet check
    /// all read the same method (<see cref="TournamentMaximumBetPatch"/>), so it runs on every machine. The stake is
    /// the total bet over the tournament's rounds, so it grows by the same factor.
    /// </summary>
    public sealed class TournamentBetsFeature : Feature
    {
        internal const string FeatureId = "towns.tournament_bets";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TownsTournamentBets;

        public override string Describe()
            => "maximum bet per round x" + Settings.Double(K.TownsTournamentBetMult).ToString("0.##", CultureInfo.InvariantCulture) + " (" +
               TournamentBets.MaximumBet(150, Settings.Double(K.TownsTournamentBetMult)).ToString(CultureInfo.InvariantCulture) +
               " denars before perks)";
    }

    [HarmonyPatch(typeof(TournamentBehavior), nameof(TournamentBehavior.GetMaximumBet))]
    internal static class TournamentMaximumBetPatch
    {
        private static void Postfix(ref int __result)
        {
            try
            {
                if (Settings.On(K.TownsTournamentBets)) __result = TournamentBets.MaximumBet(__result, Settings.Double(K.TownsTournamentBetMult));
            }
            catch (Exception ex)
            {
                Log.Error(TournamentBetsFeature.FeatureId, ex, "GetMaximumBet");
            }
        }
    }

    /// <summary>
    /// Three prizes per tournament (DECISIONS TW14): an armour piece, a weapon and a standard from the pool the game drew
    /// its prize from, at the same relative value (<see cref="TournamentPrizes"/>). The game's own prize is one of the
    /// three (a horse is swapped for armour or a weapon when the game draws it, <see cref="TournamentPrizeDrawPatch"/>);
    /// the authority adds the other two to the winner's party when a human player's party wins
    /// (<see cref="TournamentPrizesBehavior"/>; Coop sends roster changes made on its server to the players). Menus,
    /// the arena panel and the tournament screen name all three. Nothing is saved: the set follows from the town and
    /// the game's prize, so every machine computes the same items.
    /// </summary>
    public sealed class TournamentPrizesFeature : Feature
    {
        internal const string FeatureId = "towns.tournament_prizes";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TownsTournamentPrizes;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter) => starter.AddBehavior(new TournamentPrizesBehavior());

        public override void OnGameEnd(Game game) => TournamentPrizeSet.Clear();

        public override string Describe()
        {
            var text = "armour, weapon and standard for each tournament";
            try
            {
                var tournament = Campaign.Current?.TournamentManager == null
                    ? null
                    : Town.AllTowns?.Select(t => Campaign.Current.TournamentManager.GetTournamentGame(t)).FirstOrDefault(t => t?.Prize != null);
                if (tournament != null)
                {
                    text += "; e.g. " + tournament.Town.Name + ": " + TournamentPrizeSet.Names(tournament, out _) + " (the game drew " +
                            tournament.Prize.Name + ")";
                }
            }
            catch (Exception ex)
            {
                Log.Warn("tournament prizes: no example (" + ex.Message + ").");
            }

            return text;
        }
    }

    /// <summary>The prize set of a tournament: the game's prize and the two extras, in armour, weapon, standard order.</summary>
    internal static class TournamentPrizeSet
    {
        // FightTournamentGame's own value bounds for the regular pool (private constants in the game).
        private const int RegularMinValue = 1600;
        private const int RegularMaxValue = 5000;

        private static readonly Dictionary<string, ItemObject[]> Cache = new Dictionary<string, ItemObject[]>(StringComparer.Ordinal);

        public static void Clear() => Cache.Clear();

        public static PrizeClass ClassOf(ItemObject item)
        {
            if (item == null) return PrizeClass.Other;
            if (item.IsBannerItem) return PrizeClass.Standard;
            switch (item.ItemType)
            {
                case ItemObject.ItemTypeEnum.HeadArmor:
                case ItemObject.ItemTypeEnum.BodyArmor:
                case ItemObject.ItemTypeEnum.LegArmor:
                case ItemObject.ItemTypeEnum.HandArmor:
                case ItemObject.ItemTypeEnum.Cape:
                    return PrizeClass.Armour;
            }

            return item.WeaponComponent != null && !item.IsMountable && item.ArmorComponent == null ? PrizeClass.Weapon : PrizeClass.Other;
        }

        /// <summary>
        /// Tales from the Age of Men lets a single player choose one of three prizes on joining: that stands there, and this mod's
        /// two more stay out (DECISIONS ME9). In a co-op session TAOM leaves the choice out, so the three prizes are won.
        /// </summary>
        private static bool ChosenBeforehand => GameWorld.MiddleEarth && !NetworkRole.CoopActive;

        /// <summary>The set for the game's prize in this town (the prize alone when the feature is off or nothing fits).</summary>
        public static IReadOnlyList<ItemObject> For(Town town, ItemObject prize)
        {
            if (prize == null) return Array.Empty<ItemObject>();
            if (town?.Settlement == null || !Settings.On(K.TownsTournamentPrizes) || ChosenBeforehand) return new[] { prize };
            var key = town.Settlement.StringId + "|" + prize.StringId + "|" + (town.Culture?.StringId ?? string.Empty);
            if (Cache.TryGetValue(key, out var set)) return set;
            set = Compute(town, prize);
            if (Cache.Count > 1000) Cache.Clear();
            Cache[key] = set;
            return set;
        }

        /// <summary>The set's two items besides the game's prize.</summary>
        public static List<ItemObject> Extras(Town town, ItemObject prize) => For(town, prize).Where(i => i != prize).ToList();

        /// <summary>"A, B and C" for a tournament's set, and how many prizes that is; null when it has no prize.</summary>
        public static string Names(TournamentGame tournament, out int count)
        {
            count = 0;
            if (tournament?.Prize == null) return null;
            var set = For(tournament.Town, tournament.Prize);
            count = set.Count;
            return TournamentPrizes.JoinNames(set.Select(i => i.Name?.ToString()).ToList());
        }

        /// <summary>
        /// The item a drawn prize of the wrong kind (a horse) is replaced by: armour or a weapon at the same relative
        /// value; null if it is already armour, a weapon or a standard, or nothing fits.
        /// </summary>
        public static ItemObject Replacement(Town town, ItemObject prize)
        {
            if (town?.Settlement == null || prize == null || ClassOf(prize) != PrizeClass.Other) return null;
            var pool = PoolOf(town, prize, out _);
            var candidates = Candidates(pool);
            var seed = TournamentPrizes.Seed(town.Settlement.StringId, prize.StringId);
            var percentile = TournamentPrizes.Percentile(candidates, prize.StringId, prize.Value);
            var first = TournamentPrizes.ReplacementClass(seed);
            var second = first == PrizeClass.Armour ? PrizeClass.Weapon : PrizeClass.Armour;
            var id = TournamentPrizes.Pick(candidates, first, percentile, seed) ?? TournamentPrizes.Pick(candidates, second, percentile, seed);
            return Item(id);
        }

        private static ItemObject[] Compute(Town town, ItemObject prize)
        {
            var pool = PoolOf(town, prize, out var regular);
            var candidates = Candidates(pool);
            var seed = TournamentPrizes.Seed(town.Settlement.StringId, prize.StringId);
            var percentile = TournamentPrizes.Percentile(candidates, prize.StringId, prize.Value);
            var prizeClass = ClassOf(prize);
            // A prize of the wrong kind (left from before, or drawn while the feature was off) keeps the slot it would
            // have been swapped into, so the winner still gets three items.
            var slot = prizeClass == PrizeClass.Other ? TournamentPrizes.ReplacementClass(seed) : prizeClass;
            var set = new List<ItemObject>(3);
            foreach (var awarded in TournamentPrizes.Awarded)
            {
                if (awarded == slot)
                {
                    set.Add(prize);
                    continue;
                }

                var source = candidates;
                var at = percentile;
                if (awarded == PrizeClass.Standard && candidates.All(c => c.Class != PrizeClass.Standard) && regular != pool)
                {
                    // The elite pool (big tournaments) holds no standards: the regular pool's, from its upper half.
                    source = Candidates(regular);
                    at = 0.5 + 0.5 * percentile;
                }

                if (awarded == PrizeClass.Standard && source.All(c => c.Class != PrizeClass.Standard)) source = Candidates(Standards(town));

                var item = Item(TournamentPrizes.Pick(source, awarded, at, seed));
                if (item != null && item != prize) set.Add(item);
            }

            return set.ToArray();
        }

        /// <summary>The pool the game drew this prize from: the elite pool if it holds the prize, else the regular one.</summary>
        private static MBList<ItemObject> PoolOf(Town town, ItemObject prize, out MBList<ItemObject> regular)
        {
            var model = Campaign.Current?.Models?.TournamentModel;
            regular = model?.GetRegularRewardItems(town, RegularMinValue, RegularMaxValue) ?? new MBList<ItemObject>();
            var elite = model?.GetEliteRewardItems(town, RegularMinValue, RegularMaxValue) ?? new MBList<ItemObject>();
            return elite.Contains(prize) && !regular.Contains(prize) ? elite : regular;
        }

        /// <summary>
        /// The standards the game itself would put among a tournament's prizes (TAOM's prizes are only goods that traders
        /// sell, and no standard is): the town's people's own, if there are any.
        /// </summary>
        private static List<ItemObject> Standards(Town town)
        {
            var all = (Campaign.Current?.Models?.BannerItemModel?.GetPossibleRewardBannerItems() ?? Enumerable.Empty<ItemObject>())
                .Where(i => i?.BannerComponent != null && (i.BannerComponent.BannerLevel == 1 || i.BannerComponent.BannerLevel == 2)).ToList();
            var own = all.Where(i => i.Culture == null || i.Culture == town.Culture).ToList();
            return own.Count > 0 ? own : all;
        }

        private static List<PrizeCandidate> Candidates(IEnumerable<ItemObject> pool)
        {
            var list = new List<PrizeCandidate>();
            if (pool == null) return list;
            foreach (var item in pool)
            {
                if (item?.StringId == null) continue;
                list.Add(new PrizeCandidate(item.StringId, item.Value, ClassOf(item)));
            }

            return list;
        }

        private static ItemObject Item(string id) => id == null ? null : MBObjectManager.Instance?.GetObject<ItemObject>(id);
    }

    /// <summary>
    /// Gives the winner's party the two extra prizes. The authority only (single player, or the Coop server, which adds
    /// the game's prize itself before raising the event); the game's prize is already in the roster by then. Only a
    /// party led by a human player gets them (a companion who wins in your party counts); AI winners keep the game's
    /// single prize.
    /// </summary>
    internal sealed class TournamentPrizesBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.TournamentFinished.AddNonSerializedListener(this, OnTournamentFinished);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnTournamentFinished(CharacterObject winner, MBReadOnlyList<CharacterObject> participants, Town town, ItemObject prize)
        {
            try
            {
                if (!Settings.On(K.TownsTournamentPrizes) || !NetworkRole.IsAuthority || prize == null || town == null) return;
                var party = winner?.HeroObject?.PartyBelongedTo;
                var leader = party?.LeaderHero;
                if (leader == null || !PlayerHeroes.IsHumanPlayer(leader)) return;
                var extras = TournamentPrizeSet.Extras(town, prize);
                if (extras.Count == 0) return;
                foreach (var item in extras) party.ItemRoster.AddToCounts(item, 1);
                var names = TournamentPrizes.JoinNames(extras.Select(i => i.Name?.ToString()).ToList());
                Log.Info("Tournament prizes: " + winner.Name + " won at " + town.Name + "; besides " + prize.Name + ", " + party.Name +
                         " receives " + names + ".");
                if (party == MobileParty.MainParty && NetworkRole.HasLocalPlayer)
                {
                    InformationManager.DisplayMessage(new InformationMessage("Tournament prizes: you also receive " + names + ".", Colors.Green));
                }
            }
            catch (Exception ex)
            {
                Log.Error(TournamentPrizesFeature.FeatureId, ex, "TournamentFinished");
            }
        }
    }

    /// <summary>
    /// When the game draws a prize that is none of the three kinds (a horse), it becomes armour or a weapon of the same
    /// relative value from the same pool. Runs where the game draws prizes (the authority's tournament behaviour, and
    /// the game's own refresh when a menu opens), with the same answer on every machine.
    /// </summary>
    [HarmonyPatch(typeof(FightTournamentGame), "GetTournamentPrize")]
    internal static class TournamentPrizeDrawPatch
    {
        private static void Postfix(FightTournamentGame __instance, ref ItemObject __result)
        {
            try
            {
                if (__result == null || !Settings.On(K.TownsTournamentPrizes)) return;
                var replacement = TournamentPrizeSet.Replacement(__instance?.Town, __result);
                if (replacement != null) __result = replacement;
            }
            catch (Exception ex)
            {
                Log.Error(TournamentPrizesFeature.FeatureId, ex, "GetTournamentPrize");
            }
        }
    }

    /// <summary>The arena's tournament menu names all three prizes.</summary>
    [HarmonyPatch(typeof(FightTournamentGame), nameof(FightTournamentGame.GetMenuText))]
    internal static class TournamentPrizeMenuTextPatch
    {
        private static void Postfix(FightTournamentGame __instance, TextObject __result)
        {
            try
            {
                if (__result == null || !Settings.On(K.TownsTournamentPrizes)) return;
                var names = TournamentPrizeSet.Names(__instance, out var count);
                if (count > 1) __result.SetTextVariable("TOURNAMENT_PRIZE", names);
            }
            catch (Exception ex)
            {
                Log.Error(TournamentPrizesFeature.FeatureId, ex, "GetMenuText");
            }
        }
    }

    /// <summary>The tournament screen's prize line names all three (the picture stays the game's prize).</summary>
    [HarmonyPatch(typeof(TournamentVM), nameof(TournamentVM.RefreshValues))]
    internal static class TournamentPrizeScreenPatch
    {
        private static void Postfix(TournamentVM __instance)
        {
            try
            {
                if (!Settings.On(K.TownsTournamentPrizes)) return;
                var names = TournamentPrizeSet.Names(__instance?.Tournament?.TournamentGame, out var count);
                if (count > 1) __instance.PrizeItemName = names;
            }
            catch (Exception ex)
            {
                Log.Error(TournamentPrizesFeature.FeatureId, ex, "TournamentVM.RefreshValues");
            }
        }
    }

    /// <summary>The end-of-tournament rewards list shows the two extra prizes under the game's prize when you win.</summary>
    [HarmonyPatch(typeof(TournamentVM), "OnTournamentEnd")]
    internal static class TournamentPrizeRewardsPatch
    {
        private static void Postfix(TournamentVM __instance)
        {
            try
            {
                if (!Settings.On(K.TownsTournamentPrizes)) return;
                var game = __instance?.Tournament?.TournamentGame;
                var rewards = __instance?.BattleRewards;
                if (game?.Prize == null || rewards == null) return;
                var index = -1;
                for (var i = 0; i < rewards.Count; i++)
                {
                    if (rewards[i] != null && rewards[i].GotImageIdentifier)
                    {
                        index = i; // the game's prize: shown only when you won
                        break;
                    }
                }

                if (index < 0) return;
                foreach (var extra in TournamentPrizeSet.Extras(game.Town, game.Prize))
                {
                    GameTexts.SetVariable("REWARD", extra.Name?.ToString() ?? extra.StringId);
                    var text = GameTexts.FindText("str_tournament_reward").ToString();
                    rewards.Insert(++index, new TournamentRewardVM(text, new ItemImageIdentifierVM(extra, string.Empty)));
                }
            }
            catch (Exception ex)
            {
                Log.Error(TournamentPrizesFeature.FeatureId, ex, "TournamentVM.OnTournamentEnd");
            }
        }
    }
}

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// Co-op: Coop's tournament preparation menu names the session's prize through its own
    /// TournamentUIController.GetPreparationPrizeName (v0.1.8 and v0.1.9, found by reflection); when that is the prize of the
    /// tournament in the town the player is in, the menu names all three. (Its townId is Coop's own id, "Town_" and the
    /// town's StringId. Until 1.8.0 a settlement was looked up by it, which found none, so the menu named one prize.)
    /// When the method can't be found the menu names one prize, and the log says so.
    /// </summary>
    [HarmonyPatch]
    internal static class CoopTournamentPrizeNamePatch
    {
        private const string TypeName = "GameInterface.Services.Tournaments.UI.TournamentUIController";

        private static bool _resolved;
        private static System.Reflection.MethodInfo _target;

        /// <summary>Coop's method, or null (also used by tools/dev/check-coop.ps1).</summary>
        internal static System.Reflection.MethodInfo Resolve()
        {
            if (_resolved) return _target;
            _resolved = true;
            try
            {
                var type = AccessTools.TypeByName(TypeName);
                _target = type == null ? null : AccessTools.Method(type, "GetPreparationPrizeName", new[] { typeof(string) });
            }
            catch (Exception ex)
            {
                _target = null;
                Log.Warn("towns: looking up Coop's " + TypeName + " failed (" + ex.Message + ").");
            }

            if (_target == null) Log.Warn("towns: Coop's TournamentUIController.GetPreparationPrizeName not found; Coop's tournament menu names one prize.");
            return _target;
        }

        private static bool Prepare() => NetworkRole.CoopEnabled && Resolve() != null;

        private static System.Reflection.MethodBase TargetMethod() => _target;

        private static void Postfix(ref string __result)
        {
            try
            {
                if (!Settings.On(K.TownsTournamentPrizes) || string.IsNullOrEmpty(__result)) return;
                var town = Settlement.CurrentSettlement?.Town;
                var tournament = town == null ? null : Campaign.Current?.TournamentManager?.GetTournamentGame(town);
                if (tournament?.Prize == null || tournament.Prize.Name?.ToString() != __result) return;
                var names = TournamentPrizeSet.Names(tournament, out var count);
                if (count > 1) __result = names;
            }
            catch (Exception ex)
            {
                Log.Error(TournamentPrizesFeature.FeatureId, ex, "Coop GetPreparationPrizeName");
            }
        }
    }
}
