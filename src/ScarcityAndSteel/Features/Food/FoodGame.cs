using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Food;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>The food settings, read when needed (so changes apply at once and alike on every machine).</summary>
    internal static class FoodConfig
    {
        public static FoodRules Read() => new FoodRules
        {
            Villages = Settings.On(K.FoodVillages),
            RaidRecovery = Settings.On(K.FoodRaidRecovery),
            Refugees = Settings.On(K.FoodRefugees),
            Hoarding = Settings.On(K.FoodHoarding),
            Requisition = Settings.On(K.FoodRequisition),
            Livestock = Settings.On(K.FoodLivestock),
            Slaughter = Settings.On(K.FoodSlaughter),
            AiDecisions = Settings.On(K.FoodAiDecisions),

            VillageBase = Settings.Double(K.FoodVillageBase),
            VillagePerHearth = Settings.Double(K.FoodVillagePer100Hearth) / 100,
            VillageOtherFactor = Settings.Double(K.FoodVillageOtherPercent) / 100,
            VillageMinShare = Settings.Double(K.FoodVillageMinShare) / 100,
            LandsMult = Settings.Double(K.FoodLandsMult),
            MarketMult = Settings.Double(K.FoodMarketMult),

            RaidPenalty = Settings.Double(K.FoodRaidPenalty) / 100,
            RaidRecoveryDays = Settings.Int(K.FoodRaidRecoveryDays),

            RefugeeShare = Settings.Double(K.FoodRefugeeShare) / 100,
            PeoplePerHearth = Settings.Double(K.FoodRefugeePeoplePerHearth),
            RefugeeFoodPer100 = Settings.Double(K.FoodRefugeeFoodPer100),
            RefugeeSettleRate = Settings.Double(K.FoodRefugeeSettleRate) / 100,
            RefugeeHomeShare = Settings.Double(K.FoodRefugeeHomeShare) / 100,
            RefugeeCapPerProsperity = Settings.Double(K.FoodRefugeeCapPer100) / 100,

            HoardStartApproval = Settings.Double(K.FoodHoardStartApproval),
            HoardMaxRate = Settings.Double(K.FoodHoardMaxRate) / 100,
            HoardReturnApproval = Settings.Double(K.FoodHoardReturnApproval),
            HoardReturnRate = Settings.Double(K.FoodHoardReturnRate) / 100,
            RequisitionShare = Settings.Double(K.FoodRequisitionShare) / 100,
            RequisitionCost = Settings.Double(K.FoodRequisitionCost),
            RequisitionCooldownDays = Settings.Int(K.FoodRequisitionCooldown),

            HerdCapPerProsperity = Settings.Double(K.FoodLivestockCapPer100) / 100,
            HerdFillPerHearth = Settings.Double(K.FoodLivestockFillPer100Hearth) / 100,
            HerdMinorFactor = Settings.Double(K.FoodLivestockMinorPercent) / 100,
            HerdStartShare = Settings.Double(K.FoodLivestockStartShare) / 100,
            FodderPerHead = Settings.Double(K.FoodLivestockFodder),
            HerdStarveLoss = Settings.Double(K.FoodLivestockStarveLoss) / 100,
            MeatPerHead = Settings.Double(K.FoodMeatPerHead),
            MeatSpoilRate = Settings.Double(K.FoodMeatSpoilRate) / 100,
            ShortageDays = Settings.Double(K.FoodShortageDays),

            AiSlaughterDays = Settings.Double(K.FoodAiSlaughterDays),
            AiSlaughterShare = Settings.Double(K.FoodAiSlaughterShare) / 100,
            AiRequisitionMinHoard = Settings.Double(K.FoodAiRequisitionMinHoard),
            AiRequisitionMinApproval = Settings.Double(K.FoodAiRequisitionMinApproval),

            Donation = Settings.On(K.FoodDonation),
            MarketFeed = Settings.On(K.FoodMarketFeed),
            MarketFeedCastles = Settings.On(K.FoodMarketFeedCastles),
            FoodPerItem = Settings.Double(K.FoodPerItem),
            MarketFeedBelowDays = Settings.Double(K.FoodMarketFeedBelowDays),
            MarketFeedKeepDays = Settings.Double(K.FoodMarketFeedKeepDays),
            MarketFeedPrice = Settings.Double(K.FoodMarketFeedPrice) / 100,
            ReliefCalmDays = Settings.Double(K.FoodReliefCalmDays),
        };
    }

    /// <summary>Small helpers on game objects shared by the food area.</summary>
    internal static class FoodGame
    {
        public const string FeatureId = "food";
        public const string TopicState = "food.state";
        public const string TopicRequisition = "food.requisition";
        public const string TopicSlaughter = "food.slaughter";
        public const string TopicDonate = "food.donate";

        private static readonly Dictionary<string, (VillageFoodKind Food, HerdKind Herd)> Kinds =
            new Dictionary<string, (VillageFoodKind, HerdKind)>(StringComparer.Ordinal);

        /// <summary>The campaign day (whole days since the campaign's start of time).</summary>
        public static long Today() => (long)Math.Floor(CampaignTime.Now.ToDays + 0.01);

        /// <summary>The campaign time in days, with the fraction.</summary>
        public static double Now() => CampaignTime.Now.ToDays;

        public static void Forget()
        {
            lock (Kinds) Kinds.Clear();
        }

        /// <summary>
        /// A village's kind, from its village type's productions: farming when the main product (the game's
        /// PrimaryProduction) is food or livestock; herding major when that product is livestock, minor when the
        /// village raises some livestock besides.
        /// </summary>
        public static (VillageFoodKind Food, HerdKind Herd) KindOf(Village village)
        {
            var type = village?.VillageType;
            if (type == null) return (VillageFoodKind.Other, HerdKind.None);
            var key = type.StringId ?? "";
            lock (Kinds)
            {
                if (Kinds.TryGetValue(key, out var known)) return known;
            }

            var kind = Classify(type);
            lock (Kinds) Kinds[key] = kind;
            return kind;
        }

        private static (VillageFoodKind, HerdKind) Classify(VillageType type)
        {
            var productions = type.Productions;
            if (productions == null || productions.Count == 0) return (VillageFoodKind.Other, HerdKind.None);
            ItemObject primary = null;
            var best = float.MinValue;
            var anyLivestock = false;
            foreach (var (item, amount) in productions)
            {
                if (item == null) continue;
                if (IsLivestock(item)) anyLivestock = true;
                var worth = amount * item.Value;
                if (worth > best)
                {
                    best = worth;
                    primary = item;
                }
            }

            if (primary == null) return (VillageFoodKind.Other, HerdKind.None);
            var primaryLivestock = IsLivestock(primary);
            var food = primary.IsFood || primaryLivestock ? VillageFoodKind.Farming : VillageFoodKind.Other;
            var herd = primaryLivestock ? HerdKind.Major : anyLivestock ? HerdKind.Minor : HerdKind.None;
            return (food, herd);
        }

        private static bool IsLivestock(ItemObject item) => item?.HorseComponent != null && item.HorseComponent.IsLiveStock;

        /// <summary>Food the game itself gives for a bound village (v1.5.7: (hearth level + 1) × 6 while working).</summary>
        public static double VanillaVillageFood(Village village)
            => village.VillageState == Village.VillageStates.Normal ? WorldFood.Village(village) : 0;

        /// <summary>Food a day the people, the garrison and the refugees eat (for "meat is eaten first").</summary>
        public static double DailyEating(Town town, double refugees, FoodRules r)
        {
            var model = Campaign.Current?.Models?.SettlementFoodModel;
            var perProsperity = model != null && model.NumberOfProsperityToEatOneFood > 0 ? model.NumberOfProsperityToEatOneFood : 40;
            var perMen = model != null && model.NumberOfMenOnGarrisonToEatOneFood > 0 ? model.NumberOfMenOnGarrisonToEatOneFood : 20;
            var garrison = town.GarrisonParty?.Party?.NumberOfAllMembers ?? 0;
            return town.Prosperity / perProsperity + garrison / (double)perMen + FoodMath.RefugeeFood(refugees, r);
        }

        public static int ProsperityPerFood()
        {
            var model = Campaign.Current?.Models?.SettlementFoodModel;
            return model != null && model.NumberOfProsperityToEatOneFood > 0 ? model.NumberOfProsperityToEatOneFood : 40;
        }

        public static Town FindFief(string stringId)
        {
            if (string.IsNullOrEmpty(stringId)) return null;
            var settlement = Settlement.Find(stringId);
            return settlement?.Town;
        }

        public static Village FindVillage(string stringId)
        {
            if (string.IsNullOrEmpty(stringId)) return null;
            var settlement = Settlement.Find(stringId);
            return settlement?.Village;
        }

        public static string NameOf(string settlementId)
        {
            var settlement = string.IsNullOrEmpty(settlementId) ? null : Settlement.Find(settlementId);
            return settlement?.Name?.ToString() ?? settlementId ?? "";
        }

        /// <summary>The leader of the clan that owns the fief.</summary>
        public static bool IsOwnerLeader(Town town, Hero hero)
            => hero != null && town?.Settlement?.OwnerClan != null && town.Settlement.OwnerClan.Leader == hero;

        /// <summary>May order a slaughter: the owner clan's leader, the governor, or the leader of the governor's clan.</summary>
        public static bool MaySlaughter(Town town, Hero hero)
        {
            if (hero == null || town == null) return false;
            if (IsOwnerLeader(town, hero)) return true;
            var governor = town.Governor;
            return governor != null && (governor == hero || governor.Clan?.Leader == hero);
        }

        /// <summary>The text of a Core <see cref="Txt"/>, as a translatable TextObject.</summary>
        public static string Show(Txt txt)
        {
            if (txt == null) return null;
            if (txt.Id == null) return txt.Render();
            var text = new TextObject("{=" + txt.Id + "}" + txt.Text);
            foreach (var kv in txt.Vars) text.SetTextVariable(kv.Key, kv.Value);
            return text.ToString();
        }

        public static string Show(IEnumerable<Txt> lines)
        {
            if (lines == null) return null;
            var shown = new List<string>();
            foreach (var line in lines) shown.Add(Show(line));
            var text = Fmt.Lines(shown);
            return text.Length == 0 ? null : text;
        }
    }

    /// <summary>
    /// Which heroes are human players. Single-player: the main hero. Co-op: Coop's own registry, looked up by
    /// reflection (GameInterface.Services.Heroes.Extensions.HeroExtensions.IsPlayerHero) so the mod doesn't depend on
    /// Coop at compile time. When that lookup isn't available <see cref="Known"/> is false and AI owners don't act.
    /// </summary>
    internal static class FoodPlayers
    {
        private static Func<Hero, bool> _isPlayerHero;
        private static bool _resolved;
        private static bool _warned;

        /// <summary>False in co-op when the players can't be told apart (then AI owners leave food alone).</summary>
        public static bool Known => !NetworkRole.CoopActive || Resolve() != null;

        public static bool IsHuman(Hero hero)
        {
            if (hero == null) return false;
            if (NetworkRole.HasLocalPlayer && hero == Hero.MainHero) return true;
            if (!NetworkRole.CoopActive) return false;
            var check = Resolve();
            if (check == null) return false;
            try
            {
                return check(hero);
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "Coop IsPlayerHero");
                return false;
            }
        }

        private static Func<Hero, bool> Resolve()
        {
            if (_resolved) return _isPlayerHero;
            _resolved = true;
            try
            {
                var type = AccessTools.TypeByName("GameInterface.Services.Heroes.Extensions.HeroExtensions");
                var method = type?.GetMethod("IsPlayerHero", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Hero) }, null);
                if (method != null && method.ReturnType == typeof(bool))
                    _isPlayerHero = (Func<Hero, bool>)Delegate.CreateDelegate(typeof(Func<Hero, bool>), method);
            }
            catch (Exception ex)
            {
                Log.Error(FoodGame.FeatureId, ex, "resolve Coop IsPlayerHero");
            }

            if (_isPlayerHero == null && !_warned)
            {
                _warned = true;
                Log.Warn("[" + FoodGame.FeatureId + "] Coop's IsPlayerHero not found; AI owners won't requisition or slaughter in this session.");
            }

            return _isPlayerHero;
        }
    }
}
