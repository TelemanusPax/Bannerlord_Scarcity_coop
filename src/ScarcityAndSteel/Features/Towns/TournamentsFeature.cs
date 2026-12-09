using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// "There should be an Arena in every Town, running constantly": every town keeps a tournament going. Vanilla's
    /// TournamentCampaignBehavior.ConsiderStartOrEndTournament (daily, per town, the authority only: Coop removes the
    /// behaviour from players' games) ends a tournament at random from day 10 and always at day 15
    /// (FightTournamentGame.RemoveTournamentAfterDays), and starts one by chance once 15 days have passed since the
    /// last one began. This decorator makes the start chance 1 (setting) and the early end chance 0, so a tournament
    /// runs its full 15 days and the next starts the following day. Besieged towns and towns in revolt keep vanilla's
    /// chances (none). Deterministic: constants and settings only.
    /// </summary>
    public sealed class TournamentsFeature : Feature
    {
        internal const string FeatureId = "towns.tournaments";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TownsTournaments;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsTournamentModel());

        public override string Describe()
            => "a tournament in every town (start chance " + Settings.Double(K.TownsTournamentStartChance).ToString("0.##") + ")";
    }

    public sealed class SnsTournamentModel : TournamentModel
    {
        public override float GetTournamentStartChance(Town town)
        {
            var chance = BaseModel.GetTournamentStartChance(town);
            try
            {
                if (!Settings.On(K.TownsTournaments) || town?.Settlement == null) return chance;
                if (town.Settlement.SiegeEvent != null || town.InRebelliousState) return chance;
                return Math.Max(chance, (float)Settings.Double(K.TownsTournamentStartChance));
            }
            catch (Exception ex)
            {
                Log.Error(TournamentsFeature.FeatureId, ex, "GetTournamentStartChance");
                return chance;
            }
        }

        public override float GetTournamentEndChance(TournamentGame tournament)
            => Settings.On(K.TownsTournaments) ? 0f : BaseModel.GetTournamentEndChance(tournament);

        public override TournamentGame CreateTournament(Town town) => BaseModel.CreateTournament(town);

        public override int GetNumLeaderboardVictoriesAtGameStart() => BaseModel.GetNumLeaderboardVictoriesAtGameStart();

        public override float GetTournamentSimulationScore(CharacterObject character) => BaseModel.GetTournamentSimulationScore(character);

        public override int GetRenownReward(Hero winner, Town town) => BaseModel.GetRenownReward(winner, town);

        public override int GetInfluenceReward(Hero winner, Town town) => BaseModel.GetInfluenceReward(winner, town);

        public override (SkillObject skill, int xp) GetSkillXpGainFromTournament(Town town) => BaseModel.GetSkillXpGainFromTournament(town);

        public override Equipment GetParticipantArmor(CharacterObject participant) => BaseModel.GetParticipantArmor(participant);

        public override MBList<ItemObject> GetRegularRewardItems(Town town, int regularRewardMinValue, int regularRewardMaxValue)
            => BaseModel.GetRegularRewardItems(town, regularRewardMinValue, regularRewardMaxValue);

        public override MBList<ItemObject> GetEliteRewardItems(Town town, int regularRewardMinValue, int regularRewardMaxValue)
            => BaseModel.GetEliteRewardItems(town, regularRewardMinValue, regularRewardMaxValue);
    }
}
