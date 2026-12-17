using System;
using System.Globalization;
using ScarcityAndSteel.Core.Coop;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Fast-forward on a co-op player's map runs at the pace the server has (DECISIONS CO40, <see cref="PaceKeeper"/>).
    /// With many parties a server falls behind fast-forward, above all in Middle-earth with its 3,500. The player's map used
    /// to run ahead and stand still by turns, every two seconds. Only the player's own speed is changed; what time it is
    /// stays the server's word.
    /// </summary>
    public sealed class PaceFeature : Feature
    {
        /// <summary>Campaign hours in a real second at the normal speed (the game's Campaign.TickMapTime).</summary>
        private const double NormalPace = 0.3;

        private static Campaign _campaign;
        private static PaceKeeper _keeper;

        /// <summary>The calendar at the last frame of fast-forward, in hours; below zero when there was none just before.</summary>
        private static double _hours = -1;

        public override string Id => "coop.pace";

        /// <summary>
        /// Runs after the campaign's own tick of the same frame. How far the frame brought the calendar is read from the
        /// calendar itself: the campaign's own step (<c>CampaignDt</c>) is set to zero at the end of a tick while a menu is
        /// open, and in a session time goes on behind menus.
        /// </summary>
        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.IsCoopClient) return;
            var campaign = Campaign.Current;
            if (campaign == null || !FastForward(campaign))
            {
                _hours = -1;
                return;
            }

            var before = _hours;
            _hours = CampaignTime.Now.ToHours;
            if (before < 0) return;
            var speed = campaign.SpeedUpMultiplier;

            // A new campaign, or somebody else changed the speed: that is what was asked for from now on.
            if (_keeper == null || _campaign != campaign || Math.Abs(speed - _keeper.Speed) > 0.001f)
            {
                _campaign = campaign;
                _keeper = new PaceKeeper(speed);
            }

            campaign.SpeedUpMultiplier = (float)_keeper.Frame(dt, NormalPace * speed * dt, _hours - before);
        }

        /// <summary>The server's fast-forward has another speed from now on (<see cref="ExtraFastForward"/>); the map goes there from the pace it has.</summary>
        internal static void Aim(double speed)
        {
            var campaign = Campaign.Current;
            if (campaign == null) return;
            _campaign = campaign;
            _keeper = new PaceKeeper(speed, campaign.SpeedUpMultiplier);
            campaign.SpeedUpMultiplier = (float)_keeper.Speed;
        }

        /// <summary>The campaign runs at fast-forward. In a session the clock doesn't stop for a party that waits.</summary>
        internal static bool FastForward(Campaign campaign)
        {
            if (!(GameStateManager.Current?.ActiveState is MapState)) return false;
            switch (campaign.TimeControlMode)
            {
                case CampaignTimeControlMode.StoppableFastForward: // the one Coop uses
                case CampaignTimeControlMode.UnstoppableFastForward:
                case CampaignTimeControlMode.UnstoppableFastForwardForPartyWaitTime:
                    return true;
                default:
                    return false;
            }
        }

        public override void OnGameEnd(Game game)
        {
            _campaign = null;
            _keeper = null;
            _hours = -1;
        }

        public override string Describe() => _keeper == null
            ? "fast-forward follows the server's pace; none yet"
            : "fast-forward runs at " + Number(_keeper.Speed) + " of " + Number(_keeper.Full) + " times the normal speed, the server's pace";

        private static string Number(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
