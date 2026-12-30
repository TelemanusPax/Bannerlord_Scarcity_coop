using System;
using System.Linq;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>
    /// The title card of a large battle, or of any battle against a rival, once the armies are placed: its name, both
    /// commanders and their numbers, and what the rival has to say. Only drawn; it changes nothing and takes no input.
    /// </summary>
    internal sealed class BattleCardLogic : MissionLogic
    {
        internal const string MovieName = "SnsBattleCard";
        private const float Seconds = 9f;
        private const float LongestWait = 4f;

        private PassiveLayer _layer;
        private float _wait = 1.5f;
        private bool _done;

        /// <summary>What the last card said, for the automated test.</summary>
        internal static BattleCardVM Last { get; private set; }

        private static DateTime _until;

        /// <summary>Whether the title card is on screen: whatever else goes at the top waits for it.</summary>
        internal static bool IsShown => DateTime.UtcNow < _until;

        /// <summary>Set by the automated test only, whose enemies have no lord: who speaks for them.</summary>
        internal static Hero StandIn;

        public override void AfterStart()
        {
            base.AfterStart();
            if (Settings.On(K.Legends) && SnsNet.Available) LegendsClient.AskIndex();
        }

        public override void OnMissionTick(float dt)
        {
            if (_layer != null)
            {
                _layer.Tick();
                if (_layer.IsOver) _layer = null;
                return;
            }

            if (_done || !Mission.IsDeploymentFinished) return;
            _wait -= dt;
            if (_wait > 0 || LegendsClient.Index == null && _wait > -LongestWait) return; // a co-op player's first answer may still be on its way
            _done = true;
            try
            {
                Show();
            }
            catch (Exception ex)
            {
                Log.Error(LegendsFeature.FeatureId, ex, "the battle's title card");
            }
        }

        public override void OnEndMissionInternal()
        {
            base.OnEndMissionInternal();
            _layer?.Remove();
            _layer = null;
        }

        private void Show()
        {
            var battle = MobileParty.MainParty?.MapEvent;
            if (battle == null || battle.IsHideoutBattle || !Settings.On(K.Legends) || !SettingsService.LocalDefaults.GetBool(K.UiBattleCard)) return;
            if (!(ScreenManager.TopScreen is MissionScreen screen)) return;
            var own = MobileParty.MainParty.Party.Side == TaleWorlds.Core.BattleSideEnum.Attacker ? battle.AttackerSide : battle.DefenderSide;
            var enemy = LegendTexts.Commander(own.OtherSide) ?? StandIn;
            var index = LegendsClient.Index;
            var rival = enemy == null || !Settings.On(K.LegendsRivals) ? null : index?.RivalryOf(enemy.StringId, Hero.MainHero.StringId);
            var words = RivalWords.Before(rival, LegendsClient.Today);
            var numbers = new BattleFacts { Attackers = Men(battle.AttackerSide), Defenders = Men(battle.DefenderSide) };
            var total = numbers.Total;
            if (words == null && !numbers.IsWorthAName(Settings.Int(K.LegendsMinBattle) / 3)) return;
            Last = new BattleCardVM(battle, index, words == null ? "" : enemy == null ? "" : rival.Title, words, enemy);
            _layer = PassiveLayer.Show(screen, MovieName, Last, Seconds);
            _until = DateTime.UtcNow.AddSeconds(Seconds);
            FireworkSounds.Play("event:/ui/mission/horns/attack");
            Log.Info("[" + LegendsFeature.FeatureId + "] title card: " + total + " soldiers" + (words == null ? "" : ", against a rival (level " + rival.Level + ")") + ".");
        }

        internal static int Men(MapEventSide side) => side == null ? 0 : side.Parties.Sum(each => each?.Party?.NumberOfHealthyMembers ?? 0);
    }

    internal sealed class BattleCardVM : ViewModel
    {
        internal BattleCardVM(MapEvent battle, Chronicle index, string rivalTitle, string words, Hero speaker)
        {
            var sort = LegendTexts.Sort(battle);
            var place = LegendTexts.Place(battle);
            var facts = new BattleFacts { Sort = sort, Place = place, Attackers = BattleCardLogic.Men(battle.AttackerSide), Defenders = BattleCardLogic.Men(battle.DefenderSide) };
            Title = place.Length == 0 ? "Battle" : sort == BattleSort.Storm ? "The Storming of " + place
                : BattleProse.Capital(BattleProse.Name(facts, index == null ? Enumerable.Empty<string>() : index.Battles.Select(each => each.Name)));
            DateText = ChronicleDate.Long(LegendsClient.Today);
            var attacker = LegendTexts.Commander(battle.AttackerSide) ?? speaker;
            var defender = LegendTexts.Commander(battle.DefenderSide) ?? speaker;
            AttackerRealm = BattleProse.Capital(LegendTexts.Realm(battle.AttackerSide.MapFaction));
            DefenderRealm = BattleProse.Capital(LegendTexts.Realm(battle.DefenderSide.MapFaction));
            AttackerName = attacker != null ? LegendTexts.Name(attacker) : AttackerRealm;
            DefenderName = defender != null ? LegendTexts.Name(defender) : sort == BattleSort.Storm ? "The garrison" : DefenderRealm;
            if (AttackerName == AttackerRealm) AttackerRealm = "";
            if (DefenderName == DefenderRealm) DefenderRealm = "";
            AttackerCount = BattleProse.Number(facts.Attackers);
            DefenderCount = BattleProse.Number(facts.Defenders);
            AttackerImage = Image(attacker);
            DefenderImage = Image(defender);
            AttackerColor = ColorOf(battle.AttackerSide.MapFaction);
            DefenderColor = ColorOf(battle.DefenderSide.MapFaction);
            WordsText = words == null ? "" : "\"" + words + "\"";
            SpeakerText = words == null ? "" : LegendTexts.Name(speaker) + ", your " + rivalTitle.ToLowerInvariant();
            HasWords = words != null;
        }

        private static CharacterImageIdentifierVM Image(Hero hero)
            => hero?.CharacterObject == null ? new CharacterImageIdentifierVM(null) : new CharacterImageIdentifierVM(CampaignUIHelper.GetCharacterCode(hero.CharacterObject));

        private static Color ColorOf(IFaction faction) => Color.FromUint((faction?.Color ?? 0xFF8C6E43) | 0xFF000000);

        [DataSourceProperty]
        public string Title { get; }

        [DataSourceProperty]
        public string DateText { get; }

        [DataSourceProperty]
        public string AttackerName { get; }

        [DataSourceProperty]
        public string DefenderName { get; }

        [DataSourceProperty]
        public string AttackerRealm { get; }

        [DataSourceProperty]
        public string DefenderRealm { get; }

        [DataSourceProperty]
        public string AttackerCount { get; }

        [DataSourceProperty]
        public string DefenderCount { get; }

        [DataSourceProperty]
        public CharacterImageIdentifierVM AttackerImage { get; }

        [DataSourceProperty]
        public CharacterImageIdentifierVM DefenderImage { get; }

        [DataSourceProperty]
        public Color AttackerColor { get; }

        [DataSourceProperty]
        public Color DefenderColor { get; }

        [DataSourceProperty]
        public string WordsText { get; }

        [DataSourceProperty]
        public string SpeakerText { get; }

        [DataSourceProperty]
        public bool HasWords { get; }

        [DataSourceProperty]
        public float BandHeight => HasWords ? 350f : 264f;

        [DataSourceProperty]
        public float BandEnd => 108f + BandHeight;
    }
}
