using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>
    /// The noble tax: each vassal clan of a realm pays its ruling clan a share of its positive daily income. The
    /// outermost clan finance decorator (its feature's Order is 1000), so the taxed income includes every other
    /// area's lines.
    /// <list type="bullet">
    /// <item>The real payment happens in the game's daily clan tick (CalculateClanGoldChange with applyWithdrawals,
    /// on the authority only): a vassal's change gets a "Crown tax" line and the amount goes into the realm's ledger
    /// (saved); the ruling clan's own tick adds everything in the ledger as "Taxes from nobles" and empties it. Clans
    /// tick at different moments of the day, so this way exactly what the vassals paid reaches the ruler, without
    /// creating or losing gold; the rounding of the game's tick is kept exact as well.</item>
    /// <item>Everywhere else (clan screen, tooltips, other machines) the lines are estimates: a vassal's charge on its
    /// current income, and for the ruler the sum of the vassals' charges.</item>
    /// </list>
    /// In co-op the ledger waits while a player ruler can't receive gold (in a settlement or a battle, as Coop pauses a
    /// player's daily gold there), and a player vassal whose daily gold Coop pauses pays nothing that day.
    /// </summary>
    internal sealed class SnsNobleTaxFinanceModel : ClanFinanceModel
    {
        private static readonly TextObject CrownTaxText = new TextObject("{=sns_gov_crown_tax}Crown tax");
        private static readonly TextObject NobleTaxesText = new TextObject("{=sns_gov_noble_taxes}Taxes from nobles");
        private static readonly Dictionary<string, Estimate> Estimates = new Dictionary<string, Estimate>(StringComparer.Ordinal);
        private static readonly object Gate = new object();
        private static bool _errorLogged;

        [ThreadStatic]
        private static int _depth;

        private struct Estimate
        {
            public long Hour;
            public int Rate;
            public int Amount;
        }

        public SnsNobleTaxFinanceModel()
        {
            Current = this;
        }

        /// <summary>The model of the running campaign (the window's Noble tax section reads its estimates).</summary>
        internal static SnsNobleTaxFinanceModel Current { get; private set; }

        public override int PartyGoldLowerThreshold => BaseModel.PartyGoldLowerThreshold;

        public override ExplainedNumber CalculateClanGoldChange(Clan clan, bool includeDescriptions = false,
            bool applyWithdrawals = false, bool includeDetails = false)
        {
            var result = BaseModel.CalculateClanGoldChange(clan, includeDescriptions, applyWithdrawals, includeDetails);
            if (_depth > 0) return result;
            _depth++;
            try
            {
                ApplyNobleTax(clan, ref result, applyWithdrawals && NetworkRole.IsAuthority, includeDescriptions);
            }
            catch (Exception ex)
            {
                LogOnce(ex, "noble tax of " + Gov.Name(clan));
            }
            finally
            {
                _depth--;
            }

            return result;
        }

        public override ExplainedNumber CalculateClanIncome(Clan clan, bool includeDescriptions = false,
            bool applyWithdrawals = false, bool includeDetails = false)
        {
            var result = BaseModel.CalculateClanIncome(clan, includeDescriptions, applyWithdrawals, includeDetails);
            if (_depth > 0) return result;
            _depth++;
            try
            {
                var kingdom = clan?.Kingdom;
                if (Settings.On(K.GovNobleTax) && kingdom != null && !kingdom.IsEliminated && clan == kingdom.RulingClan)
                {
                    var amount = EstimateForRuler(kingdom);
                    if (amount > 0) GovNumbers.AddToResult(ref result, amount, NobleTaxesText);
                }
            }
            catch (Exception ex)
            {
                LogOnce(ex, "noble tax income of " + Gov.Name(clan));
            }
            finally
            {
                _depth--;
            }

            return result;
        }

        public override ExplainedNumber CalculateClanExpenses(Clan clan, bool includeDescriptions = false,
            bool applyWithdrawals = false, bool includeDetails = false)
        {
            var result = BaseModel.CalculateClanExpenses(clan, includeDescriptions, applyWithdrawals, includeDetails);
            if (_depth > 0) return result;
            _depth++;
            try
            {
                if (Settings.On(K.GovNobleTax) && Gov.IsTaxedVassal(clan))
                {
                    var due = EstimateForVassal(clan);
                    if (due > 0) GovNumbers.AddToResult(ref result, -due, CrownTaxText);
                }
            }
            catch (Exception ex)
            {
                LogOnce(ex, "noble tax expense of " + Gov.Name(clan));
            }
            finally
            {
                _depth--;
            }

            return result;
        }

        public override ExplainedNumber CalculateTownIncomeFromTariffs(Clan clan, Town town, bool applyWithdrawals = false)
            => BaseModel.CalculateTownIncomeFromTariffs(clan, town, applyWithdrawals);

        public override int CalculateTownIncomeFromProjects(Town town) => BaseModel.CalculateTownIncomeFromProjects(town);

        public override int CalculateNotableDailyGoldChange(Hero hero, bool applyWithdrawals)
            => BaseModel.CalculateNotableDailyGoldChange(hero, applyWithdrawals);

        public override int CalculateVillageIncome(Clan clan, Village village, bool applyWithdrawals = false)
            => BaseModel.CalculateVillageIncome(clan, village, applyWithdrawals);

        public override int CalculateOwnerIncomeFromCaravan(MobileParty caravan) => BaseModel.CalculateOwnerIncomeFromCaravan(caravan);

        public override int CalculateOwnerIncomeFromWorkshop(Workshop workshop) => BaseModel.CalculateOwnerIncomeFromWorkshop(workshop);

        public override float RevenueSmoothenFraction() => BaseModel.RevenueSmoothenFraction();

        /// <summary>What a vassal clan pays today on its current income (an estimate; the window lists it).</summary>
        internal int EstimateForVassal(Clan clan)
        {
            var kingdom = clan?.Kingdom;
            if (kingdom == null || !Gov.IsTaxedVassal(clan)) return 0;
            var rate = Gov.NobleRate(kingdom);
            return rate <= 0 ? 0 : NobleTax.Charge(rate, IncomeBeforeTax(clan));
        }

        /// <summary>A clan's daily gold change without the noble tax (every inner decorator included; no side effects).</summary>
        internal float IncomeBeforeTax(Clan clan)
        {
            if (clan == null) return 0f;
            var depth = _depth;
            _depth = depth + 1;
            try
            {
                return BaseModel.CalculateClanGoldChange(clan, false, false, false).ResultNumber;
            }
            finally
            {
                _depth = depth;
            }
        }

        /// <summary>The sum of the realm's vassals' charges (cached for an in-game hour).</summary>
        internal int EstimateForRuler(Kingdom kingdom)
        {
            if (kingdom == null || kingdom.IsEliminated) return 0;
            var rate = Gov.NobleRate(kingdom);
            if (rate <= 0) return 0;
            var hour = (long)Math.Floor(CampaignTime.Now.ToHours);
            lock (Gate)
            {
                if (Estimates.TryGetValue(kingdom.StringId, out var cached) && cached.Hour == hour && cached.Rate == rate)
                    return cached.Amount;
            }

            long sum = 0;
            foreach (var clan in kingdom.Clans)
            {
                if (!Gov.IsTaxedVassal(clan) || clan.Kingdom != kingdom) continue;
                sum += EstimateForVassal(clan);
            }

            var amount = sum > int.MaxValue ? int.MaxValue : (int)sum;
            lock (Gate) Estimates[kingdom.StringId] = new Estimate { Hour = hour, Rate = rate, Amount = amount };
            return amount;
        }

        private void ApplyNobleTax(Clan clan, ref ExplainedNumber result, bool real, bool includeDescriptions)
        {
            if (clan == null) return;
            var kingdom = clan.Kingdom;
            if (kingdom == null || kingdom.IsEliminated) return;
            var state = GovernanceBehavior.CurrentState;
            var on = Settings.On(K.GovNobleTax);

            if (Gov.IsTaxedVassal(clan))
            {
                if (!on) return;
                var due = NobleTax.Charge(Gov.NobleRate(kingdom), result.ResultNumber);
                if (due <= 0) return;
                if (real && state == null) return; // nowhere to keep it for the ruler: charge nothing
                AddExact(ref result, -due, CrownTaxText, real && !includeDescriptions);
                if (real) state.AddToLedger(kingdom.StringId, due);
                return;
            }

            if (clan != kingdom.RulingClan) return;
            int amount;
            if (real)
            {
                // What the vassals already paid is delivered even if the tax was switched off since.
                if (state == null || state.Owed(kingdom.StringId) <= 0 || !RulerCanReceive(clan.Leader)) return;
                amount = state.TakeFromLedger(kingdom.StringId);
            }
            else
            {
                if (!on) return;
                amount = EstimateForRuler(kingdom);
            }

            if (amount > 0) AddExact(ref result, amount, NobleTaxesText, real && !includeDescriptions);
        }

        /// <summary>
        /// Adds a whole amount so that the game's rounded daily change (MathF.Round, ties to even) moves by exactly that
        /// amount: on an exact .5 tie the plain sum could round one gold the other way.
        /// </summary>
        private static void AddExact(ref ExplainedNumber result, int amount, TextObject description, bool keepRoundingExact)
        {
            var before = MathF.Round(result.ResultNumber);
            GovNumbers.AddToResult(ref result, amount, description);
            if (!keepRoundingExact) return;
            var miss = before + amount - MathF.Round(result.ResultNumber);
            if (miss != 0) GovNumbers.AddToResult(ref result, miss > 0 ? 0.25f : -0.25f, null);
        }

        /// <summary>
        /// Coop pauses a player's daily gold while they are in a settlement or a battle; the realm's ledger waits for
        /// a player ruler in the same way (nothing is lost, it is paid on a later day).
        /// </summary>
        private static bool RulerCanReceive(Hero leader)
        {
            if (leader == null || !leader.IsAlive) return false;
            if (!NetworkRole.CoopActive || !GovPlayers.IsHumanPlayer(leader)) return true;
            if (leader.CurrentSettlement != null) return false;
            return leader.PartyBelongedTo?.MapEvent == null;
        }

        private static void LogOnce(Exception ex, string where)
        {
            if (_errorLogged) return;
            _errorLogged = true;
            Log.Error(NobleTaxFeature.FeatureId, ex, where);
        }
    }
}
