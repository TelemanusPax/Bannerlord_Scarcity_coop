using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Skill XP for winning (skills.awards.*) for the player clans' heroes, given on the authority only:
    ///  * Battles (field battles, sieges, raids, hideouts, any map event with a winner): MapEventEnded fires in
    ///    MapEvent.FinalizeEventAux before the sides release their parties, so the winning side's parties and the
    ///    defeated side's casualty strength (vanilla's troop power of every enemy killed or wounded, a tenth for the
    ///    routed) are still there. Every alive hero of a player clan in a winning party gets the full award. Coop doesn't
    ///    keep that total for battles players fight themselves, only each party's losses; then those are added up
    ///    (<see cref="DefeatedStrength"/>, DECISIONS SK42).
    ///  * Tournaments: the winner, if a hero of a player clan.
    ///  * Quests: a successful quest's hero, Hero.MainHero at that moment. Single-player that is the player; on the Coop
    ///    server Coop completes a player's quest with its main hero swapped for that player's hero, so it is the owner.
    /// The XP goes in through <see cref="SkillPoolService.Give"/>: into the pool, or straight into the skills without one.
    /// Both write what Coop replicates (HeroDeveloper's skill XP, levels and total XP). Nothing is stored here.
    /// </summary>
    internal sealed class SkillAwardBehavior : CampaignBehaviorBase
    {
        private const int NamesShown = 4;

        private static AccessTools.FieldRef<MapEventSide, float> _leaderModifier;
        private static bool _leaderModifierSearched;

        public override void RegisterEvents()
        {
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnMapEventEnded);
            CampaignEvents.TournamentFinished.AddNonSerializedListener(this, OnTournamentFinished);
            CampaignEvents.OnQuestCompletedEvent.AddNonSerializedListener(this, OnQuestCompleted);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static bool AwardsOn => NetworkRole.IsAuthority && Settings.On(K.SkillsAwards);

        private static void OnMapEventEnded(MapEvent mapEvent)
        {
            if (mapEvent == null || !AwardsOn) return;
            try
            {
                if (!mapEvent.HasWinner || mapEvent.DiplomaticallyFinished) return;
                var strength = DefeatedStrength(mapEvent, mapEvent.GetMapEventSide(mapEvent.DefeatedSide));
                var xp = SkillAwards.BattleXp(strength, Settings.Double(K.SkillsAwardXpPerStrength));
                if (xp <= 0) return;

                var heroes = new List<Hero>();
                foreach (var party in mapEvent.PartiesOnSide(mapEvent.WinningSide))
                {
                    var roster = party?.Party?.MemberRoster;
                    if (roster == null) continue;
                    for (var i = 0; i < roster.Count; i++)
                    {
                        var hero = roster.GetElementCopyAtIndex(i).Character?.HeroObject;
                        if (hero != null && !heroes.Contains(hero) && Eligible(hero)) heroes.Add(hero);
                    }
                }

                if (heroes.Count == 0) return;
                var given = new List<Hero>();
                var full = new List<Hero>();
                var share = new List<Hero>(); // companions and family who take their perks by themselves (SK45)
                long less = 0;
                var most = SkillXpRules.ClanAward(xp, Settings.Int(K.SkillsClanXpPercent)); // what a player's character gets (SK48)
                foreach (var hero in heroes)
                {
                    var own = AutoPerks.Award(hero, xp);
                    if (SkillPoolService.Give(hero, own) <= 0) continue;
                    given.Add(hero);
                    if (own == most)
                    {
                        full.Add(hero);
                        continue;
                    }

                    share.Add(hero);
                    less = own;
                }

                if (given.Count == 0) return;
                var parts = new List<string>();
                var ids = new List<string>();
                foreach (var part in new[] { new KeyValuePair<long, List<Hero>>(most, full), new KeyValuePair<long, List<Hero>>(less, share) })
                {
                    if (part.Value.Count == 0) continue;
                    parts.Add("+" + Number(part.Key) + " skill XP" + (part.Value.Count > 1 ? " each" : string.Empty) + " for " + Names(part.Value));
                    ids.Add(part.Key.ToString(CultureInfo.InvariantCulture) + " skill XP each for " + Ids(part.Value));
                }

                Log.Info("Skills: battle won (" + mapEvent.EventType + ", enemy strength "
                         + strength.ToString("0.#", CultureInfo.InvariantCulture) + "): " + string.Join("; ", ids) + ".");
                Tell("Victory: " + string.Join("; ", parts) + ".", given);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "battle award");
            }
        }

        /// <summary>
        /// The strength of the enemies defeated: the game's running total, or the losses recorded for the beaten parties
        /// when that is more (<see cref="SkillAwards.DefeatedStrength"/>). The same troop power as the total uses.
        /// </summary>
        private static double DefeatedStrength(MapEvent mapEvent, MapEventSide defeated)
        {
            if (defeated == null) return 0;
            double lost = 0, routed = 0;
            var leader = LeaderModifier(defeated);
            foreach (var party in defeated.Parties)
            {
                if (party == null) continue;
                lost += Power(party.DiedInBattle, mapEvent, defeated, leader) + Power(party.WoundedInBattle, mapEvent, defeated, leader);
                routed += Power(party.RoutedInBattle, mapEvent, defeated, leader);
            }

            return SkillAwards.DefeatedStrength(defeated.CasualtyStrength, lost, routed);
        }

        private static double Power(TroopRoster losses, MapEvent mapEvent, MapEventSide side, float leader)
        {
            if (losses == null) return 0;
            var model = Campaign.Current.Models.MilitaryPowerModel;
            double power = 0;
            for (var i = 0; i < losses.Count; i++)
            {
                var element = losses.GetElementCopyAtIndex(i);
                if (element.Character != null && element.Number > 0)
                    power += element.Number * (double)model.GetTroopPower(element.Character, side.MissionSide, mapEvent.SimulationContext, leader);
            }

            return power;
        }

        private static float LeaderModifier(MapEventSide side)
        {
            if (!_leaderModifierSearched)
            {
                _leaderModifierSearched = true;
                try
                {
                    _leaderModifier = AccessTools.FieldRefAccess<MapEventSide, float>("LeaderSimulationModifier");
                }
                catch (Exception ex)
                {
                    Log.Error("skills", ex, "finding MapEventSide.LeaderSimulationModifier");
                }
            }

            return _leaderModifier == null ? 0f : _leaderModifier(side);
        }

        private static void OnTournamentFinished(CharacterObject winner, MBReadOnlyList<CharacterObject> participants, Town town, ItemObject prize)
        {
            if (!AwardsOn) return;
            try
            {
                var hero = winner?.HeroObject;
                if (hero == null || !Eligible(hero)) return;
                Award(hero, SkillAwards.Flat(Settings.Int(K.SkillsAwardTournamentXp)), "tournament won");
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "tournament award");
            }
        }

        private static void OnQuestCompleted(QuestBase quest, QuestBase.QuestCompleteDetails detail)
        {
            if (detail != QuestBase.QuestCompleteDetails.Success || !AwardsOn) return;
            try
            {
                var hero = Hero.MainHero;
                if (hero == null || !PlayerHeroes.IsPlayerCharacter(hero) || !Eligible(hero)) return;
                Award(hero, SkillAwards.Flat(Settings.Int(K.SkillsAwardQuestXp)), "quest done (" + (quest?.StringId ?? "?") + ")");
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "quest award");
            }
        }

        private static void Award(Hero hero, int full, string why)
        {
            var xp = AutoPerks.Award(hero, full);
            if (xp <= 0 || SkillPoolService.Give(hero, xp) <= 0) return;
            Log.Info("Skills: " + why + ": " + xp.ToString(CultureInfo.InvariantCulture) + " skill XP for " + hero.StringId + ".");
            var what = why.StartsWith("quest", StringComparison.Ordinal) ? "Quest done" : "Tournament won";
            Tell(what + ": +" + Number(xp) + " skill XP for " + Names(new List<Hero> { hero }) + ".", new List<Hero> { hero });
        }

        /// <summary>A hero of a player clan who can learn.</summary>
        private static bool Eligible(Hero hero) => hero.IsAlive && hero.HeroDeveloper != null && PlayerHeroes.IsPlayerLike(hero);

        /// <summary>A line for the local player when the award is theirs (single-player; the co-op server has no player).</summary>
        private static void Tell(string text, List<Hero> heroes)
        {
            if (!NetworkRole.HasLocalPlayer) return;
            var own = Hero.MainHero?.Clan ?? Clan.PlayerClan; // the current clan, also after Coop's "join clan" (CO23)
            if (own == null || !heroes.Exists(h => h.Clan == own)) return;
            try
            {
                InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel: " + text, Colors.Green));
            }
            catch
            {
                // UI not ready
            }
        }

        private static string Names(List<Hero> heroes)
        {
            var text = new StringBuilder();
            var shown = Math.Min(heroes.Count, NamesShown);
            for (var i = 0; i < shown; i++)
            {
                if (i > 0) text.Append(i == shown - 1 && heroes.Count <= NamesShown ? " and " : ", ");
                text.Append(heroes[i] == Hero.MainHero ? "you" : heroes[i].Name?.ToString() ?? heroes[i].StringId);
            }

            if (heroes.Count > NamesShown) text.Append(" and ").Append(heroes.Count - NamesShown).Append(" more");
            return text.ToString();
        }

        private static string Ids(List<Hero> heroes)
        {
            var ids = new string[heroes.Count];
            for (var i = 0; i < heroes.Count; i++) ids[i] = heroes[i].StringId;
            return string.Join(", ", ids);
        }

        private static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
    }
}
