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
        /// <summary>Campaign seconds in a real second at the normal speed (the game's Campaign.TickMapTime).</summary>
        private const float NormalPace = 0.25f;

        private static Campaign _campaign;
        private static PaceKeeper _keeper;

        public override string Id => "coop.pace";

        /// <summary>Runs after the campaign's own tick of the same frame.</summary>
        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.IsCoopClient) return;
            var campaign = Campaign.Current;
            if (campaign == null || !FastForward(campaign)) return;
            var speed = campaign.SpeedUpMultiplier;

            // A new campaign, or somebody else changed the speed: that is what was asked for from now on.
            if (_keeper == null || _campaign != campaign || Math.Abs(speed - _keeper.Speed) > 0.001f)
            {
                _campaign = campaign;
                _keeper = new PaceKeeper(speed);
            }

            campaign.SpeedUpMultiplier = (float)_keeper.Frame(dt, NormalPace * speed * dt, campaign.CampaignDt);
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
        }

        public override string Describe() => _keeper == null
            ? "fast-forward follows the server's pace; none yet"
            : "fast-forward runs at " + Number(_keeper.Speed) + " of " + Number(_keeper.Full) + " times the normal speed, the server's pace";

        private static string Number(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
