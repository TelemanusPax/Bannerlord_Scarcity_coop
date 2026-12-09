using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>Ids, settings readers and small game-side helpers of the government area.</summary>
    internal static class Gov
    {
        public const string AreaId = "governance";
        public const string TaxTopic = "gov.tax";
        public const string NobleTaxTopic = "gov.noble_tax";
        public const string StateTopic = GovStateText.Topic;

        public static ApprovalParams ApprovalParams() => new ApprovalParams
        {
            RateUp = Settings.Double(K.GovApprovalRateUp),
            RateDown = Settings.Double(K.GovApprovalRateDown),
            MaxDailyMove = Settings.Double(K.GovApprovalMaxDailyMove),
            LivingPoor = Settings.Double(K.GovApprovalLivingPoor),
            LivingRich = Settings.Double(K.GovApprovalLivingRich),
            TownPoorProsperity = Settings.Double(K.GovApprovalTownPoor),
            TownRichProsperity = Settings.Double(K.GovApprovalTownRich),
            CastlePoorProsperity = Settings.Double(K.GovApprovalCastlePoor),
            CastleRichProsperity = Settings.Double(K.GovApprovalCastleRich),
            LowFoodDays = Settings.Double(K.GovApprovalLowFoodDays),
            LowFoodShare = Settings.Double(K.GovApprovalLowFoodShare),
            StarvingShare = Settings.Double(K.GovApprovalStarvingShare),
            SecurityPivot = Settings.Double(K.GovApprovalSecurityPivot),
            SecurityLow = Settings.Double(K.GovApprovalSecurityLow),
            SecurityHigh = Settings.Double(K.GovApprovalSecurityHigh),
            PolicyStrength = Settings.Double(K.GovApprovalPolicyStrength),
            OtherStrength = Settings.Double(K.GovApprovalOtherStrength),
            PovertyHardship = Settings.Double(K.GovApprovalPovertyHardship),
            ForeignRule = Settings.Double(K.GovApprovalForeignRule),
            TaxHighWeight = Settings.Double(K.GovTaxHighWeight),
            TaxMinHardship = Settings.Double(K.GovTaxMinHardship),
            TaxLowWeight = Settings.Double(K.GovTaxLowWeight),
            TaxLowBaseShare = Settings.Double(K.GovTaxLowBaseShare),
        };

        public static AiTaxParams AiTaxParams() => new AiTaxParams
        {
            LowApproval = Settings.Double(K.GovTaxAiLowApproval),
            HighApproval = Settings.Double(K.GovTaxAiHighApproval),
            LowRate = Settings.Int(K.GovTaxAiLowRate),
            HighRate = Settings.Int(K.GovTaxAiHighRate),
            Normal = DefaultRate(),
            Step = RateStep(),
            Max = MaxRate(),
        };

        // ------------------------------------------------------------------ tax rates

        public static int MaxRate() => Math.Max(0, Settings.Int(K.GovTaxMaxRate));

        public static int RateStep() => Math.Max(1, Settings.Int(K.GovTaxStep));

        public static int DefaultRate() => TaxRates.Normalize(Settings.Int(K.GovTaxDefaultRate), MaxRate(), RateStep());

        /// <summary>The fief's rate in percent of the game's tax (100 when the tax feature is off).</summary>
        public static int TaxRate(Settlement settlement)
        {
            if (settlement == null || !Settings.On(K.GovTax)) return 100;
            var state = GovernanceBehavior.CurrentState;
            var stored = state?.TaxRate(settlement.StringId, int.MinValue) ?? int.MinValue;
            return stored == int.MinValue ? DefaultRate() : TaxRates.Normalize(stored, MaxRate(), RateStep());
        }

        public static string Percent(int rate) => rate.ToString(CultureInfo.InvariantCulture) + "%";

        // ------------------------------------------------------------------ noble tax

        public static int MaxNobleRate() => Math.Max(0, Settings.Int(K.GovNobleTaxMax));

        public static int DefaultNobleRate() => NobleTax.Normalize(Settings.Int(K.GovNobleTaxDefault), MaxNobleRate());

        /// <summary>
        /// The realm's noble tax: the rate its ruler decreed when the ruler is a player, else the default (AI rulers
        /// keep the default). 0 when the feature is off.
        /// </summary>
        public static int NobleRate(Kingdom kingdom)
        {
            if (kingdom == null || !Settings.On(K.GovNobleTax)) return 0;
            var ruler = kingdom.RulingClan?.Leader;
            var state = GovernanceBehavior.CurrentState;
            if (ruler != null && state != null && state.HasNobleRate(kingdom.StringId) && GovPlayers.IsHumanPlayer(ruler))
                return NobleTax.Normalize(state.NobleRate(kingdom.StringId, DefaultNobleRate()), MaxNobleRate());
            return DefaultNobleRate();
        }

        /// <summary>A clan that pays the noble tax: a vassal of a realm, not its ruling clan, not a mercenary.</summary>
        public static bool IsTaxedVassal(Clan clan)
        {
            var kingdom = clan?.Kingdom;
            return kingdom != null && !kingdom.IsEliminated && !clan.IsEliminated && clan != kingdom.RulingClan
                   && !clan.IsUnderMercenaryService && clan.Leader != null;
        }

        // ------------------------------------------------------------------ rebellion lines

        public static bool HighRebellion()
        {
            try
            {
                return Campaign.Current?.Options?.IsHighRebellionEnabled == true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Approval at or below which a town is in unrest (the game's rebellious state).</summary>
        public static int UnrestLine()
            => Settings.Int(HighRebellion() ? K.GovRebellionHighUnrestLine : K.GovRebellionUnrestLine);

        /// <summary>Approval at or below which a town counts days toward a possible rebellion.</summary>
        public static int RebellionLine()
            => Settings.Int(HighRebellion() ? K.GovRebellionHighLine : K.GovRebellionLine);

        public static int ContentFrom() => Settings.Int(K.GovApprovalContentFrom);

        /// <summary>The unrest line the game uses now: the loyalty model's (the area's line while rebellion is on).</summary>
        public static int GameUnrestLine()
        {
            var model = Campaign.Current?.Models?.SettlementLoyaltyModel;
            return model != null ? model.RebelliousStateStartLoyaltyThreshold : UnrestLine();
        }

        /// <summary>The rebellion line the game uses now: the loyalty model's (the area's line while rebellion is on).</summary>
        public static int GameRebellionLine()
        {
            var model = Campaign.Current?.Models?.SettlementLoyaltyModel;
            return model != null ? model.RebellionStartLoyaltyThreshold : RebellionLine();
        }

        /// <summary>The zone of an approval value against the lines the game uses now.</summary>
        public static ApprovalZone Zone(double approval) => Approval.Zone(approval, GameRebellionLine(), GameUnrestLine(), ContentFrom());

        /// <summary>Castles never get the game's rebellious state or rebellions: their low zones are only unhappiness.</summary>
        public static string ZoneName(ApprovalZone zone, bool castle)
        {
            switch (zone)
            {
                case ApprovalZone.RebellionRisk: return castle ? "very unhappy" : "rebellion risk";
                case ApprovalZone.Unrest: return castle ? "unhappy" : "unrest";
                case ApprovalZone.Content: return "content";
                default: return "steady";
            }
        }

        public static PanelTone ZoneTone(ApprovalZone zone)
        {
            switch (zone)
            {
                case ApprovalZone.RebellionRisk: return PanelTone.Bad;
                case ApprovalZone.Unrest: return PanelTone.Warning;
                case ApprovalZone.Content: return PanelTone.Good;
                default: return PanelTone.Neutral;
            }
        }

        // ------------------------------------------------------------------ lookups

        /// <summary>The town or castle whose approval a settlement shows: itself, or a village's bound fortification.</summary>
        public static Town ApprovalTown(Settlement settlement)
        {
            if (settlement == null) return null;
            if (settlement.Town != null) return settlement.Town;
            return settlement.Village?.Bound?.Town;
        }

        public static bool IsFief(Settlement settlement)
            => settlement != null && (settlement.Town != null || settlement.Village != null);

        public static Kingdom FindKingdom(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var kingdom in Kingdom.All)
            {
                if (kingdom != null && kingdom.StringId == id) return kingdom;
            }

            return null;
        }

        public static Settlement FindSettlement(string id) => string.IsNullOrEmpty(id) ? null : Settlement.Find(id);

        /// <summary>The leader of the clan that owns the fief, who sets its tax rate.</summary>
        public static Hero FiefLord(Settlement settlement) => settlement?.OwnerClan?.Leader;

        public static string Name(Settlement settlement) => settlement?.Name?.ToString() ?? "?";

        public static string Name(Kingdom kingdom) => kingdom?.Name?.ToString() ?? "?";

        public static string Name(Clan clan) => clan?.Name?.ToString() ?? "?";

        public static string Signed(double value, string format = "0.#")
        {
            var text = value.ToString(format, CultureInfo.InvariantCulture);
            if (text == "0" || text == "-0") return "0";
            return value > 0 ? "+" + text : text;
        }

        public static string Number(double value, string format = "0") => value.ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Who is a human player. Single-player: the main hero. Co-op: also the heroes in Coop's player registry, read by
    /// reflection (Coop's HeroExtensions.IsPlayerHero; no compile-time dependency). The area's own copy, so it stays
    /// independent of the recruitment and skills areas' helpers.
    /// </summary>
    internal static class GovPlayers
    {
        private static Func<Hero, bool> _coopIsPlayerHero;
        private static bool _resolved;

        public static bool IsHumanPlayer(Hero hero)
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
                Log.Error(Gov.AreaId, ex, "Coop IsPlayerHero");
                return false;
            }
        }

        /// <summary>The fief's owner clan is led by a human player (whose rates never change by themselves).</summary>
        public static bool OwnedByPlayer(Settlement settlement) => IsHumanPlayer(settlement?.OwnerClan?.Leader);

        /// <summary>The clan of this machine's player, or null (the co-op server has none).</summary>
        public static Clan LocalClan() => NetworkRole.HasLocalPlayer ? Hero.MainHero?.Clan : null;

        private static Func<Hero, bool> Resolve()
        {
            if (_resolved) return _coopIsPlayerHero;
            _resolved = true;
            try
            {
                var type = AccessTools.TypeByName("GameInterface.Services.Heroes.Extensions.HeroExtensions");
                var method = type?.GetMethod("IsPlayerHero", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Hero) }, null);
                if (method != null && method.ReturnType == typeof(bool))
                    _coopIsPlayerHero = (Func<Hero, bool>)Delegate.CreateDelegate(typeof(Func<Hero, bool>), method);
                else
                    Log.Warn("[" + Gov.AreaId + "] Coop's IsPlayerHero not found: in co-op only this machine's own hero counts as a player.");
            }
            catch (Exception ex)
            {
                Log.Error(Gov.AreaId, ex, "resolve Coop IsPlayerHero");
            }

            return _coopIsPlayerHero;
        }
    }
}
