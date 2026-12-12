using System;
using System.Linq;
using ScarcityAndSteel.Features.Retired;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Arrow logistics was removed in 1.4.0 (DECISIONS AT31). At the start of a run the old Ammunition Supplies item must
    /// still be defined (older saves hold it) and not be merchandise; some put into the main party, a town's market and
    /// stash and a lord's party, as an older save would hold them, must all leave the world again through the same
    /// sweep a load runs. At the end of the run no market, caravan or party may hold any. A failure is logged as an
    /// error, which fails the run.
    /// </summary>
    internal static class AutotestRetiredAmmo
    {
        private const int MainParty = 7;
        private const int Market = 5;
        private const int Stash = 2;
        private const int Lord = 3;

        public static void CheckAtStart()
        {
            if (!NetworkRole.IsAuthority) return;
            try
            {
                var item = RetiredAmmunitionBehavior.Item;
                if (item == null)
                {
                    Log.Error("dev.autotest", "retired ammunition check FAILED: the old item is not defined, so a save holding it would not load");
                    return;
                }

                if (!item.NotMerchandise)
                {
                    Log.Error("dev.autotest", "retired ammunition check FAILED: the old item is merchandise again (markets and traders would deal in it)");
                    return;
                }

                var before = RetiredAmmunitionBehavior.CountEverywhere();
                var main = MobileParty.MainParty;
                // A Coop server's own main party is a placeholder outside MobileParty.All: no player uses it and no sweep visits it.
                if (main != null && !MobileParty.All.Contains(main)) main = null;
                var town = Town.AllTowns.FirstOrDefault(t => t?.Settlement != null)?.Settlement;
                var lord = MobileParty.AllLordParties.FirstOrDefault(p => p != null && p != main && p.IsActive && p.ItemRoster != null);
                var put = 0;
                var mine = 0;
                if (main?.ItemRoster != null)
                {
                    main.ItemRoster.AddToCounts(item, MainParty);
                    put += MainParty;
                    mine = MainParty;
                }

                if (town != null)
                {
                    town.ItemRoster?.AddToCounts(item, Market);
                    town.Stash?.AddToCounts(item, Stash);
                    put += Market + Stash;
                }

                if (lord != null)
                {
                    lord.ItemRoster.AddToCounts(item, Lord);
                    put += Lord;
                }

                var result = RetiredAmmunitionBehavior.RemoveEverywhere();
                var left = RetiredAmmunitionBehavior.CountEverywhere();
                var detail = before + " in the world at the start, " + put + " put into the main party (" + mine + "), " +
                             (town?.Name?.ToString() ?? "no town") + "'s market and stash and " + (lord?.Name?.ToString() ?? "no lord's party") +
                             "; the sweep took " + result.Supplies + " out of " + result.Parties + " part(ies) and " + result.Settlements +
                             " settlement(s), " + result.Players + " the main party's; " + left + " left";
                if (before == 0 && result.Supplies == put && result.Players == mine && left == 0 && put > 0)
                    Log.Info("[autotest] retired ammunition: PASS (" + detail + ").");
                else
                    Log.Error("dev.autotest", "retired ammunition check FAILED (" + detail + ")");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "retired ammunition check");
            }
        }

        public static void CheckAtEnd()
        {
            if (!NetworkRole.IsAuthority) return;
            try
            {
                var count = RetiredAmmunitionBehavior.CountEverywhere();
                if (count == 0) Log.Info("[autotest] retired ammunition: no Ammunition Supplies anywhere at the end of the run.");
                else Log.Error("dev.autotest", "retired ammunition check FAILED: " + count + " Ammunition Supplies in the world at the end of the run");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "retired ammunition check at the end");
            }
        }
    }
}
