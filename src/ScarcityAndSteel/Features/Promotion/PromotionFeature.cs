using System;
using System.Collections.Generic;
using System.Linq;
using SandBox.View.Map;
using ScarcityAndSteel.Core.Characters;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Promotion
{
    /// <summary>
    /// Exceptional soldiers become companions (DECISIONS PR1-PR6). Each player's own game counts what the soldiers of their
    /// own party do in a battle and asks when the player is back on the map; the authority makes the companion, and the
    /// co-op mod carries the new hero to every player.
    /// </summary>
    public sealed class PromotionFeature : Feature
    {
        internal const string FeatureId = "characters.promotion";
        internal const string Topic = "characters.promote";

        public override string Id => FeatureId;

        public override string ToggleKey => K.CharactersPromotion;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            PromotionQueue.Reset();
            SnsNet.OnRequest(Topic, Promotions.OnPromote);
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            if (Campaign.Current != null && NetworkRole.HasLocalPlayer) mission.AddMissionBehavior(new VeteranCountLogic());
        }

        public override void OnApplicationTick(float dt) => PromotionQueue.Tick();

        public override void OnGameEnd(Game game) => PromotionQueue.Reset();

        public override string Describe()
            => Settings.On(K.CharactersPromotion)
                ? Settings.Int(K.CharactersPromotionKills) + " kills, tier " + Settings.Int(K.CharactersPromotionTier) + "+; " + (VeteranCountLogic.LastSummary ?? "no battle yet")
                : "off";
    }

    /// <summary>Counts, soldier by soldier, what the player's own party does in a battle of the campaign.</summary>
    internal sealed class VeteranCountLogic : MissionLogic
    {
        internal static string LastSummary;

        private readonly Dictionary<Agent, Veteran> _soldiers = new Dictionary<Agent, Veteran>();
        private bool _done;
        private bool _failed;

        private static bool Counts => Settings.On(K.CharactersPromotion) && MobileParty.MainParty?.MapEvent != null;

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            if (_failed || _done || affectedAgent == null || affectedAgent.IsMount) return;
            try
            {
                if (_soldiers.TryGetValue(affectedAgent, out var fallen))
                {
                    fallen.Dead = agentState == AgentState.Killed;
                    fallen.Wounded = agentState == AgentState.Unconscious;
                }

                if (agentState != AgentState.Killed && agentState != AgentState.Unconscious) return;
                var killer = affectorAgent != null && affectorAgent.IsMount ? affectorAgent.RiderAgent : affectorAgent;
                if (killer == null || killer == affectedAgent || killer.Team == null || !killer.IsEnemyOf(affectedAgent) || !Counts) return;
                if (_soldiers.TryGetValue(killer, out var veteran))
                {
                    veteran.Kills++;
                    return;
                }

                if (!(killer.Character is CharacterObject troop) || troop.IsHero || !IsOwn(killer)) return;
                _soldiers[killer] = new Veteran
                {
                    TroopId = troop.StringId, Tier = troop.Tier, Kills = 1,
                    // Someone who fell before their last arrow landed.
                    Dead = killer.State == AgentState.Killed, Wounded = killer.State == AgentState.Unconscious,
                };
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(PromotionFeature.FeatureId, ex, "counting");
            }
        }

        public override void OnEndMissionInternal()
        {
            base.OnEndMissionInternal();
            if (_done || _failed) return;
            _done = true;
            if (_soldiers.Count == 0 || !Counts) return;
            var eligible = VeteranRules.Eligible(_soldiers.Values, Settings.Int(K.CharactersPromotionKills), Settings.Int(K.CharactersPromotionTier),
                Settings.On(K.CharactersPromotionWounded));
            LastSummary = _soldiers.Count + " of the party's soldiers had kills, most " + _soldiers.Values.Max(each => each.Kills) + "; " +
                          eligible.Count + " can be promoted";
            Log.Info("[" + PromotionFeature.FeatureId + "] " + LastSummary + ".");
            PromotionQueue.Set(eligible);
            _soldiers.Clear();
        }

        private static bool IsOwn(Agent agent)
            => PartyBase.MainParty != null && agent.Origin != null && ReferenceEquals(agent.Origin.BattleCombatant, PartyBase.MainParty);
    }

    /// <summary>Holds the last battle's soldiers until the player is back on the map, past the loot and prisoners, and asks once.</summary>
    internal static class PromotionQueue
    {
        /// <summary>How long the map must have been in front: the game (and co-op's host) opens its own screens one after another.</summary>
        private const double SettleSeconds = 1.5;

        private static List<Veteran> _waiting;
        private static DateTime? _settledSince;

        internal static IReadOnlyList<Veteran> Waiting => _waiting;

        internal static void Reset()
        {
            _waiting = null;
            _settledSince = null;
        }

        internal static void Set(List<Veteran> eligible)
        {
            _waiting = eligible.Count > 0 ? eligible : null;
            _settledSince = null;
        }

        internal static void Tick()
        {
            if (_waiting == null) return;
            try
            {
                if (!IsQuiet())
                {
                    _settledSince = null;
                    return;
                }

                var now = DateTime.UtcNow;
                _settledSince = _settledSince ?? now;
                if ((now - _settledSince.Value).TotalSeconds < SettleSeconds) return;
                var soldiers = _waiting;
                Reset();
                if (!Settings.On(K.CharactersPromotion) || Hero.MainHero.IsPrisoner || !MobileParty.MainParty.IsActive) return;
                // Upgraded, dismissed or lost since the battle: nobody to promote.
                soldiers.RemoveAll(each => Promotions.CountOf(MobileParty.MainParty, each.TroopId) <= 0);
                if (soldiers.Count > 0) OverlayHost.Open(PromotionVM.MovieName, new PromotionVM(soldiers));
            }
            catch (Exception ex)
            {
                Reset();
                Log.Error(PromotionFeature.FeatureId, ex, "opening the window");
            }
        }

        internal static bool IsQuiet()
            => Mission.Current == null && Campaign.Current != null && Hero.MainHero != null && MobileParty.MainParty != null &&
               MobileParty.MainParty.MapEvent == null && Game.Current?.GameStateManager?.ActiveState is MapState &&
               ScreenManager.TopScreen is MapScreen && (PlayerEncounter.Current == null || MobileParty.MainParty.CurrentSettlement != null) && !LoadingWindowActive &&
               OverlayHost.Current == null && !InformationManager.IsAnyInquiryActive() &&
               !MBCommon.IsPaused; // one of the game's random events, which can open after a battle too

        private static bool LoadingWindowActive => TaleWorlds.Engine.LoadingWindow.IsLoadingWindowActive;
    }

    /// <summary>The promotion itself (authority).</summary>
    internal static class Promotions
    {
        private const int MinAge = 24;
        private const int MaxAge = 38;

        internal static int CountOf(MobileParty party, string troopId)
        {
            var troop = TroopOf(troopId);
            return troop == null || party?.MemberRoster == null ? 0 : party.MemberRoster.GetTroopCount(troop);
        }

        internal static CharacterObject TroopOf(string id)
        {
            var troop = string.IsNullOrEmpty(id) ? null : Game.Current?.ObjectManager.GetObject<CharacterObject>(id);
            return troop == null || troop.IsHero ? null : troop;
        }

        internal static int FreePlaces(Clan clan)
            => clan == null ? 0 : Settings.On(K.CharactersPromotionOverLimit) ? int.MaxValue : Math.Max(0, clan.CompanionLimit - clan.Companions.Count);

        internal static SkillObject[] CombatSkills => new[]
        {
            DefaultSkills.OneHanded, DefaultSkills.TwoHanded, DefaultSkills.Polearm, DefaultSkills.Bow, DefaultSkills.Crossbow,
            DefaultSkills.Throwing, DefaultSkills.Riding, DefaultSkills.Athletics,
        };

        internal static string OnPromote(SnsRequest request)
        {
            if (!Settings.On(K.CharactersPromotion)) return Text("sns_promo_off", "Promoting soldiers is switched off.");
            var player = request.Sender;
            var party = player?.PartyBelongedTo;
            if (player?.Clan == null || party == null || party.LeaderHero != player) return Text("sns_promo_no_party", "You need to lead your party to promote its soldiers.");
            if (!VeteranRules.Read(request.Body, out var kills, out var wounded)) return Text("sns_promo_unread", "The request didn't arrive in one piece.");
            var troop = TroopOf(request.Key);
            var at = troop == null ? -1 : party.MemberRoster.FindIndexOfTroop(troop);
            if (at < 0 || party.MemberRoster.GetElementNumber(at) <= 0) return Text("sns_promo_gone", "That soldier is no longer in your party.");
            if (troop.Tier < Settings.Int(K.CharactersPromotionTier) || kills < Settings.Int(K.CharactersPromotionKills))
                return Text("sns_promo_not_enough", "That soldier doesn't qualify.");
            if (wounded && !Settings.On(K.CharactersPromotionWounded)) return Text("sns_promo_wounded_off", "Wounded soldiers can't be promoted.");
            if (FreePlaces(player.Clan) <= 0) return Text("sns_promo_limit", "Your clan has no place for another companion.");

            // The roster decides who is hurt: the host's count of the wounded is the one that is kept.
            var hurt = party.MemberRoster.GetElementWoundedNumber(at);
            if (hurt <= 0) wounded = false;
            else if (hurt >= party.MemberRoster.GetElementNumber(at)) wounded = true;

            var hero = Create(troop);
            party.MemberRoster.AddToCounts(troop, -1, false, wounded ? -1 : 0);
            if (wounded) hero.HitPoints = Math.Max(1, Math.Min(hero.HitPoints, hero.WoundedHealthLimit));
            AddCompanionAction.Apply(player.Clan, hero);
            AddHeroToPartyAction.Apply(hero, party, false);
            Log.Info("[" + PromotionFeature.FeatureId + "] " + player.StringId + " promoted a " + troop.StringId + " with " + kills + " kills: " + hero.StringId +
                     (wounded ? ", wounded" : "") + ", " + player.Clan.Companions.Count + " of " + player.Clan.CompanionLimit + " companions.");
            return null;
        }

        /// <summary>A hero made from a troop type: its culture's names, its face range, gear and skills, and a little more.</summary>
        internal static Hero Create(CharacterObject troop)
        {
            var home = Town.AllTowns.Where(town => town.Culture == troop.Culture).ToList();
            var born = (home.Count > 0 ? home : Town.AllTowns.ToList()).GetRandomElement()?.Settlement;
            var hero = HeroCreator.CreateSpecialHero(troop, born, null, null, MBRandom.RandomInt(MinAge, MaxAge + 1));
            hero.SetNewOccupation(Occupation.Wanderer); // what every companion is; a soldier's occupation has no place in a clan

            var combat = CombatSkills;
            var bonus = Settings.Int(K.CharactersPromotionSkillBonus);
            foreach (var skill in TaleWorlds.CampaignSystem.Extensions.Skills.All)
                hero.HeroDeveloper.SetInitialSkillLevel(skill, VeteranRules.Skill(troop.GetSkillValue(skill), combat.Contains(skill), bonus));
            hero.HeroDeveloper.InitializeHeroDeveloper(); // level, attributes and focus that go with these skills
            foreach (var attribute in new[] { DefaultCharacterAttributes.Vigor, DefaultCharacterAttributes.Control, DefaultCharacterAttributes.Endurance })
            {
                var value = hero.GetAttributeValue(attribute);
                var more = VeteranRules.Attribute(value, Settings.Int(K.CharactersPromotionAttributeBonus)) - value;
                if (more > 0) hero.HeroDeveloper.AddAttribute(attribute, more, false);
            }

            Dress(hero, troop);
            hero.SetHasMet();
            hero.ChangeState(Hero.CharacterStates.Active);
            hero.HitPoints = hero.MaxHitPoints;
            return hero;
        }

        /// <summary>Most soldiers have no clothes for town: they get their people's.</summary>
        private static void Dress(Hero hero, CharacterObject troop)
        {
            var clothes = hero.CivilianEquipment;
            if (clothes[EquipmentIndex.Body].Item != null) return;
            var model = (hero.IsFemale ? troop.Culture?.Townswoman : troop.Culture?.Townsman)?.FirstCivilianEquipment;
            if (model == null) return;
            for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumEquipmentSetSlots; slot++)
                if (clothes[slot].Item == null && model[slot].Item != null) clothes[slot] = new EquipmentElement(model[slot].Item);
        }

        private static string Text(string id, string text) => new TextObject("{=" + id + "}" + text).ToString();
    }
}
