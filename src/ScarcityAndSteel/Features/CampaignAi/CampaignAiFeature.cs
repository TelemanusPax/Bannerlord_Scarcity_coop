using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// Campaign-map strategy AI (spec section 2): wartime cohesion, village defence along the front line, small
    /// parties that stay out of enemy land and follow armies, and war goals (claimed towns are the targets, deep
    /// unclaimed ones are held back, claimed own towns are defended first). One receiver serves all four rules; each
    /// rule has its own toggle (ai.cohesion.enabled, ai.frontline.enabled, ai.small_party.enabled, ai.goals.enabled),
    /// read at run time.
    ///
    /// The receiver is registered on every machine (so module lists and behaviour stay identical) but only acts on
    /// the authority. Nothing is saved: removing the mod leaves saves untouched.
    /// </summary>
    public sealed class CampaignAiFeature : Feature
    {
        private CampaignAiReceiver _receiver;

        public override string Id => "campaign_ai";

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            _receiver?.Release();
            _receiver = null;
            if (!(game?.GameType is Campaign campaign)) return;

            // The campaign's event dispatcher is created in Campaign.OnInitialize before modules' OnGameStart, and
            // a fresh one is made for every new or loaded campaign, so registering here once per campaign is right.
            var receiver = new CampaignAiReceiver(Id);
            campaign.AddCampaignEventReceiver(receiver);
            _receiver = receiver;
            Log.Info("[" + Id + "] AI score receiver registered (acts only where campaign state may change; role " +
                     NetworkRole.Name + ").");
        }

        public override void OnGameEnd(Game game)
        {
            _receiver?.Release();
            _receiver = null;
        }

        public override string Describe() => _receiver != null ? _receiver.Describe() : "no campaign running";
    }
}
