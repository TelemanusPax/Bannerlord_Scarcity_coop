using System;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Spec 1, slow replenishment: an empty volunteer slot refills in <c>recruit.slow_refill.days_per_slot</c> days on
    /// average (84, one in-game year) instead of a few days. Every slot counts on its own, so with the extra slots of
    /// <see cref="RecruitSlotsFeature"/> a notable regains about 30 recruits a year. Model decorator; the only consumer
    /// (RecruitmentCampaignBehavior.UpdateVolunteersOfNotablesInSettlement) runs on the authority, and Coop replicates
    /// the resulting volunteer slots to clients. It wraps the slots decorator, so it sees the real slot index.
    /// </summary>
    public sealed class SlowRefillFeature : Feature
    {
        public override string Id => "recruit.slow_refill";
        public override string ToggleKey => K.RecruitSlowRefill;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsVolunteerRefillModel());

        public override string Describe()
        {
            var days = Settings.Double(K.RecruitDaysPerSlot);
            return "refill " + days.ToString("0") + " days/slot (vanilla "
                   + VolunteerRefill.MeanExpectedRefillDays(VolunteerRefill.BaseNum).ToString("0.0") + " in a large realm)";
        }
    }

    /// <summary>VolunteerModel decorator: scales the daily fill chance of empty slots once the campaign has started.</summary>
    public sealed class SnsVolunteerRefillModel : VolunteerModel
    {
        private const string FeatureId = "recruit.slow_refill";

        public override int MaxVolunteerTier => BaseModel.MaxVolunteerTier;

        public override int MaximumIndexHeroCanRecruitFromHero(Hero buyerHero, Hero sellerHero, int useValueAsRelation = -101)
            => BaseModel.MaximumIndexHeroCanRecruitFromHero(buyerHero, sellerHero, useValueAsRelation);

        public override int MaximumIndexGarrisonCanRecruitFromHero(Settlement settlement, Hero sellerHero)
            => BaseModel.MaximumIndexGarrisonCanRecruitFromHero(settlement, sellerHero);

        public override CharacterObject GetBasicVolunteer(Hero hero) => BaseModel.GetBasicVolunteer(hero);

        public override bool CanHaveRecruits(Hero hero) => BaseModel.CanHaveRecruits(hero);

        public override float GetDailyVolunteerProductionProbability(Hero hero, int index, Settlement settlement)
        {
            var probability = BaseModel.GetDailyVolunteerProductionProbability(hero, index, settlement);
            try
            {
                if (!Settings.On(K.RecruitSlowRefill) || !CampaignState.Started || hero == null) return probability;
                var slots = hero.VolunteerTypes;
                // A filled slot rolls for an upgrade with the same chance: keep that vanilla.
                if (slots == null || index < 0 || index >= slots.Length || slots[index] != null) return probability;
                var num = VolunteerRefill.RealmNum(RealmScore(hero), hero.CurrentSettlement != null);
                var factor = VolunteerRefill.FillFactor(num, Settings.Double(K.RecruitDaysPerSlot));
                return VolunteerRefill.ScaleFillProbability(probability, factor);
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "GetDailyVolunteerProductionProbability");
                return probability;
            }
        }

        /// <summary>The vanilla realm score (see <see cref="VolunteerRefill"/>).</summary>
        private static int RealmScore(Hero hero)
        {
            var faction = hero.CurrentSettlement?.MapFaction;
            if (faction == null) return 0;
            var score = 0;
            foreach (var fief in faction.Fiefs)
            {
                if (fief == null) continue;
                var villages = fief.Villages?.Count ?? 0;
                score += fief.IsTown ? VolunteerRefill.TownScore(fief.Prosperity, villages) : VolunteerRefill.CastleScore(villages);
            }
            return score;
        }
    }
}
