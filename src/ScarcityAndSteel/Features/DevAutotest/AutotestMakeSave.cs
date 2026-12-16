using System;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_makesave:NAME: after its days the run saves the campaign as NAME, the one save a test run may write to
    /// the save folder (the script takes it out again). Co-op campaigns start this way: Coop's Host button opens a campaign
    /// that was begun in single-player, so a hosted test of a world without a co-op campaign yet needs such a save first.
    /// </summary>
    internal static class AutotestMakeSave
    {
        private const double LimitSeconds = 300;

        private static readonly string Name = DevFlags.Autotest ? DevFlags.Value("/sns_autotest_makesave:") : null;

        private static DateTime _since;
        private static bool _over;

        internal static bool Requested => Name != null;

        /// <summary>True for this save's own calls, which carry its name (SaveHandler.SaveAs and Game.Save).</summary>
        internal static bool Allows(object[] args) => Requested && _since != default && !_over && args != null && args.Contains(Name);

        /// <summary>Every step once the days are over. True when the campaign is saved, or could not be.</summary>
        internal static bool Tick(Campaign campaign)
        {
            if (!Requested || _over) return true;
            if (_since == default)
            {
                if (NetworkRole.CoopActive)
                {
                    _over = true;
                    Log.Error("dev.autotest", "a co-op session's campaign is saved by Coop's server; nothing saved.");
                    return true;
                }

                _since = DateTime.UtcNow;
                campaign.TimeControlMode = CampaignTimeControlMode.Stop;
                CampaignEvents.OnSaveOverEvent.AddNonSerializedListener(typeof(AutotestMakeSave), OnSaveOver);
                campaign.SaveHandler.SaveAs(Name);
                return false;
            }

            campaign.TimeControlMode = CampaignTimeControlMode.Stop;
            if ((DateTime.UtcNow - _since).TotalSeconds <= LimitSeconds * AutotestFeature.Patience) return false;
            _over = true;
            Log.Error("dev.autotest", "the campaign was not saved in time.");
            return true;
        }

        private static void OnSaveOver(bool saved, string name)
        {
            if (_over || name != Name) return;
            _over = true;
            var seconds = (DateTime.UtcNow - _since).TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            if (saved) Log.Info("[autotest] campaign saved as " + name + " on day " + CampaignTime.Now.ToDays.ToString("0.0", CultureInfo.InvariantCulture) + " in " + seconds + " s.");
            else Log.Error("dev.autotest", "the game could not save the campaign as " + name + ".");
        }
    }
}
