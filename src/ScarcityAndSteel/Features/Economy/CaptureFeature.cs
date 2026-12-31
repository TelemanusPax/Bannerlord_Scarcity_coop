using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Economy
{
    /// <summary>
    /// The winners of a battle capture the whole beaten army (DECISIONS RE47). The game lets three of four unwounded lords and
    /// soldiers slip away: the lords' parties are gone, but they turn up in a town a few days later and raise new ones.
    /// The game's battle results and the co-op mod's both ask the same model for the chances and the same method for the
    /// party that takes each prisoner, so the rule sits there and neither is changed.
    /// </summary>
    public sealed class CaptureFeature : Feature
    {
        internal const string FeatureId = "captivity.capture";

        public override string Id => FeatureId;
        public override string ToggleKey => K.CaptivityCapture;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsBattleRewardModel());
            starter.AddBehavior(new CaptureBehavior());
        }

        public override void OnGameEnd(Game game) => Captures.Reset();

        public override void OnApplicationTick(float dt) => CaptureBehavior.Watch();

        public override string Describe()
            => "every noble, " + Settings.Double(K.CaptivityCaptureSoldiers).ToString("0") + "% of unwounded soldiers, players " +
               (Settings.On(K.CaptivityCaptureShare) ? "share nobles evenly" : "by what each did") + "; " + (Captures.LastSummary ?? "no battle yet");
    }

    /// <summary>The battle whose prisoners are being shared out, and the nobles players still have to decide about.</summary>
    internal static class Captures
    {
        /// <summary>How long a player has to talk to a captured lord before the host's game puts them with the player's prisoners.</summary>
        private const double DecideSeconds = 120;

        /// <summary>After a player has left the battle's screens: time for their last answer to come in.</summary>
        private const double DoneSeconds = 4;

        private sealed class Promised
        {
            public Hero Noble;
            public PartyBase Captor;
            public DateTime Since;
            public DateTime? Done;
        }

        private static readonly List<Promised> Waiting = new List<Promised>();
        private static MapEvent _battle;
        private static MapEventParty[] _winners;
        private static NobleShares _shares;
        private static int[] _taken;
        private static Hero _next;

        internal static string LastSummary { get; private set; }

        internal static void Reset()
        {
            Waiting.Clear();
            Forget();
        }

        internal static void Forget()
        {
            _battle = null;
            _winners = null;
            _shares = null;
            _next = null;
        }

        /// <summary>The game is about to share out a beaten army.</summary>
        internal static void Begin(MapEvent battle, IEnumerable<MapEventParty> winners)
        {
            Forget();
            if (battle == null || winners == null) return;
            _winners = winners.Where(MayTake).ToArray();
            var players = _winners.Select(w => IsPlayers(w.Party)).ToArray();
            _shares = new NobleShares(_winners.Select(w => (double)w.ContributionToBattle).ToArray(), players, Settings.On(K.CaptivityCaptureShare));
            _taken = new int[_winners.Length];
            _battle = battle;
        }

        /// <summary>The parties the game lets take prisoners; a player's also when the game counted nothing for it.</summary>
        private static bool MayTake(MapEventParty winner)
        {
            var party = winner?.Party;
            if (party == null || party.MemberRoster.Count <= 0) return false;
            var mobile = party.MobileParty;
            if (mobile == null) return true;
            if (mobile.IsVillager || mobile.IsCaravan || mobile.IsPatrolParty) return false;
            return !(mobile.IsGarrison || mobile.IsMilitia) || mobile.CurrentSettlement?.IsVillage != true;
        }

        private static bool IsPlayers(PartyBase party) => party?.LeaderHero != null && PlayerHeroes.IsHumanPlayer(party.LeaderHero) ||
                                                          party?.MobileParty != null && party.MobileParty == MobileParty.MainParty && NetworkRole.HasLocalPlayer;

        /// <summary>The game asks whether a hero can be captured, right before it picks who takes them.</summary>
        internal static void Asked(Hero hero, bool possible)
        {
            _next = null;
            if (_battle == null || !possible || hero == null || !hero.IsLord || PlayerHeroes.IsHumanPlayer(hero)) return;
            var party = hero.PartyBelongedTo?.Party;
            if (party == null || party.MapEventSide == null || party.MapEventSide.MapEvent != _battle || party.Side != _battle.DefeatedSide) return;
            _next = hero;
        }

        /// <summary>The game picks a winner for its next prisoner. False: not a noble of the battle at hand, so its own dice decide.</summary>
        internal static bool Take(out MapEventParty taker)
        {
            taker = null;
            var noble = _next;
            _next = null;
            if (noble == null || _shares == null || noble.PartyBelongedTo == null || noble.IsFugitive) return false;
            var index = _shares.Next();
            if (index < 0) return false;
            taker = _winners[index];
            _taken[index]++;
            var side = _battle.DefeatedSide;
            LastSummary = "last battle: " + _taken.Sum() + " noble(s) captured, " +
                          string.Join(" + ", _winners.Select((w, i) => _taken[i] + (IsPlayers(w.Party) ? " by a player" : " by an ally")).Where(t => !t.StartsWith("0 ", StringComparison.Ordinal))) +
                          " (" + side.ToString().ToLowerInvariant() + "s beaten)";
            if (NetworkRole.IsCoopServer && IsPlayers(taker.Party))
                Waiting.Add(new Promised { Noble = noble, Captor = taker.Party, Since = DateTime.UtcNow });
            return true;
        }

        /// <summary>
        /// In co-op a player's game shows them each captured lord to talk to, and until they have answered the lord counts as
        /// on the run. One they never got to see, because their game had left the battle's screens, is captured all the same.
        /// </summary>
        internal static void Tick()
        {
            if (Waiting.Count == 0) return;
            var now = DateTime.UtcNow;
            for (var i = Waiting.Count - 1; i >= 0; i--)
            {
                var promised = Waiting[i];
                var noble = promised.Noble;
                var waited = (now - promised.Since).TotalSeconds;
                if (waited < 5) continue; // the battle's results are still being written
                if (!noble.IsAlive || noble.IsPrisoner || noble.PartyBelongedTo != null)
                {
                    Waiting.RemoveAt(i);
                    continue;
                }

                if (waited < DecideSeconds && !(promised.Done is DateTime done && (now - done).TotalSeconds >= DoneSeconds)) continue;
                Waiting.RemoveAt(i);
                var captor = promised.Captor;
                if (captor?.MobileParty == null || !captor.MobileParty.IsActive || captor.LeaderHero == null || captor.LeaderHero.IsPrisoner) continue;
                TakePrisonerAction.Apply(captor, noble);
                Log.Info("[" + CaptureFeature.FeatureId + "] a captured noble a player never got to answer is now, after " + (int)waited + " s, among that player's prisoners.");
            }
        }

        /// <summary>A player is back on the map: whoever they didn't answer won't be asked about any more.</summary>
        internal static void Done(PartyBase captor)
        {
            foreach (var promised in Waiting)
                if (promised.Captor == captor && promised.Done == null) promised.Done = DateTime.UtcNow;
        }

        /// <summary>A lord becomes a fugitive: a second time means the player let them go.</summary>
        internal static void Fugitive(Hero hero)
        {
            for (var i = Waiting.Count - 1; i >= 0; i--)
                if (Waiting[i].Noble == hero && hero.IsFugitive && (DateTime.UtcNow - Waiting[i].Since).TotalSeconds >= 1) Waiting.RemoveAt(i);
        }

        internal static void LogLast()
        {
            if (_battle != null && _taken != null && _taken.Sum() > 0) Log.Info("[" + CaptureFeature.FeatureId + "] " + LastSummary + ".");
        }
    }

    internal sealed class CaptureBehavior : CampaignBehaviorBase
    {
        private const string Topic = "captivity.done";

        private static bool _fought;

        public override void RegisterEvents()
        {
            SnsNet.OnRequest(Topic, request =>
            {
                Captures.Done(request.Sender?.PartyBelongedTo?.Party);
                return null;
            });
            CampaignEvents.TickEvent.AddNonSerializedListener(this, _ => Safely(Captures.Tick));
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, battle => Safely(() =>
            {
                Captures.LogLast();
                Captures.Forget();
            }));
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        /// <summary>A co-op player's game tells the host when the player has left a battle's screens. Called every frame: the campaign's own tick rests while a battle's menus are open.</summary>
        internal static void Watch()
        {
            if (!NetworkRole.IsCoopClient || Campaign.Current == null || MobileParty.MainParty == null) return;
            if (MobileParty.MainParty.MapEvent != null) _fought = true;
            else if (_fought && PlayerEncounter.Current == null && Campaign.Current.ConversationManager?.IsConversationInProgress != true)
            {
                _fought = false;
                SnsNet.Send(Topic, "battle", string.Empty);
            }
        }

        private static void Safely(Action action)
        {
            if (!NetworkRole.IsAuthority) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Captures.Reset();
                Log.Error(CaptureFeature.FeatureId, ex, "tick");
            }
        }
    }

    /// <summary>Marks the noble the battle's results are about to share out.</summary>
    [HarmonyPatch(typeof(Hero), nameof(Hero.CanBecomePrisoner))]
    internal static class CapturedNoblePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Hero __instance, bool __result)
        {
            if (NetworkRole.IsAuthority && Settings.On(K.CaptivityCapture)) Captures.Asked(__instance, __result);
        }
    }

    /// <summary>The party that takes that noble. For everybody and everything else the game's own dice.</summary>
    [HarmonyPatch(typeof(MapEvent), "FindWinnerPartyToGetCurrentLootObjectBasedOnChances")]
    internal static class NobleTakerPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(ref MapEventParty __result)
        {
            try
            {
                if (!Captures.Take(out var taker)) return true;
                __result = taker;
                return false;
            }
            catch (Exception ex)
            {
                Captures.Forget();
                Log.Error(CaptureFeature.FeatureId, ex, "sharing out nobles");
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(MakeHeroFugitiveAction), nameof(MakeHeroFugitiveAction.Apply))]
    internal static class ReleasedNoblePatch
    {
        [HarmonyPrefix]
        private static void Prefix(Hero fugitive) => Captures.Fugitive(fugitive);
    }

    /// <summary>The chances of capture; everything else passes on to the previous model.</summary>
    public sealed class SnsBattleRewardModel : BattleRewardModel
    {
        public override void GetCaptureMemberChancesForWinnerParties(MapEvent endedMapEvent, MBReadOnlyList<MapEventParty> winnerParties,
            out MBList<KeyValuePair<MapEventParty, float>> woundedMemberChances, out MBList<KeyValuePair<MapEventParty, float>> healthyMemberChances)
        {
            BaseModel.GetCaptureMemberChancesForWinnerParties(endedMapEvent, winnerParties, out woundedMemberChances, out healthyMemberChances);
            if (!NetworkRole.IsAuthority || !Settings.On(K.CaptivityCapture)) return;
            try
            {
                Captures.Begin(endedMapEvent, winnerParties);
                // An army that surrendered is captured whole in the game, too.
                if (woundedMemberChances.Count != healthyMemberChances.Count || healthyMemberChances.Sum(c => c.Value) >= 0.99f * woundedMemberChances.Sum(c => c.Value)) return;
                var percent = Settings.Double(K.CaptivityCaptureSoldiers);
                for (var i = 0; i < healthyMemberChances.Count; i++)
                    healthyMemberChances[i] = new KeyValuePair<MapEventParty, float>(healthyMemberChances[i].Key,
                        NobleShares.SoldierChance(woundedMemberChances[i].Value, percent, healthyMemberChances[i].Value));
            }
            catch (Exception ex)
            {
                Captures.Forget();
                Log.Error(CaptureFeature.FeatureId, ex, "chances of capture");
            }
        }

        public override float GetBannerLootChanceFromDefeatedHero(Hero defeatedHero) => BaseModel.GetBannerLootChanceFromDefeatedHero(defeatedHero);

        public override ItemObject GetBannerRewardForWinningMapEvent(MapEvent mapEvent) => BaseModel.GetBannerRewardForWinningMapEvent(mapEvent);

        public override int GetPlayerGainedRelationAmount(MapEvent mapEvent, Hero hero) => BaseModel.GetPlayerGainedRelationAmount(mapEvent, hero);

        public override ExplainedNumber CalculateRenownGain(PartyBase winnerParty, float renownValueOfBattleForWinnerSide, float contributionShareOfWinnerParty, float renownMultiplierForWinnerSide, bool includeDescriptions)
            => BaseModel.CalculateRenownGain(winnerParty, renownValueOfBattleForWinnerSide, contributionShareOfWinnerParty, renownMultiplierForWinnerSide, includeDescriptions);

        public override ExplainedNumber CalculateInfluenceGain(PartyBase winnerParty, float influenceValueOfBattleForWinnerSide, float contributionShareOfWinnerParty, float influenceMultiplierForWinnerSide, bool includeDescriptions)
            => BaseModel.CalculateInfluenceGain(winnerParty, influenceValueOfBattleForWinnerSide, contributionShareOfWinnerParty, influenceMultiplierForWinnerSide, includeDescriptions);

        public override ExplainedNumber CalculateMoraleGainVictory(PartyBase winnerParty, float renownValueOfBattleForWinnerSide, float contributionShareOfWinnerParty, bool includeDescriptions)
            => BaseModel.CalculateMoraleGainVictory(winnerParty, renownValueOfBattleForWinnerSide, contributionShareOfWinnerParty, includeDescriptions);

        public override float CalculateMoraleChangeOnRoundVictory(PartyBase party, MapEventSide partySide, BattleSideEnum roundWinner)
            => BaseModel.CalculateMoraleChangeOnRoundVictory(party, partySide, roundWinner);

        public override int CalculateGoldLossAfterDefeat(Hero partyLeaderHero) => BaseModel.CalculateGoldLossAfterDefeat(partyLeaderHero);

        public override EquipmentElement GetLootedItemFromTroop(CharacterObject character, float targetValue) => BaseModel.GetLootedItemFromTroop(character, targetValue);

        public override float GetExpectedLootedItemValueFromCasualty(Hero winnerPartyLeaderHero, CharacterObject casualtyCharacter)
            => BaseModel.GetExpectedLootedItemValueFromCasualty(winnerPartyLeaderHero, casualtyCharacter);

        public override int CalculatePlunderedGoldAmountFromDefeatedParty(PartyBase defeatedParty) => BaseModel.CalculatePlunderedGoldAmountFromDefeatedParty(defeatedParty);

        public override MBReadOnlyList<KeyValuePair<MapEventParty, float>> GetLootGoldChances(MBReadOnlyList<MapEventParty> winnerParties) => BaseModel.GetLootGoldChances(winnerParties);

        public override float GetMainPartyMemberScatterChance() => BaseModel.GetMainPartyMemberScatterChance();

        public override float GetAITradePenalty() => BaseModel.GetAITradePenalty();

        public override MBReadOnlyList<KeyValuePair<MapEventParty, float>> GetLootPrisonerChances(MBReadOnlyList<MapEventParty> winnerParties, TroopRosterElement prisonerElement)
            => BaseModel.GetLootPrisonerChances(winnerParties, prisonerElement);

        public override MBList<KeyValuePair<MapEventParty, float>> GetLootItemChancesForWinnerParties(MBReadOnlyList<MapEventParty> winnerParties, PartyBase defeatedParty)
            => BaseModel.GetLootItemChancesForWinnerParties(winnerParties, defeatedParty);

        public override MBReadOnlyList<KeyValuePair<MapEventParty, float>> GetLootCasualtyChances(MBReadOnlyList<MapEventParty> winnerParties, PartyBase defeatedParty)
            => BaseModel.GetLootCasualtyChances(winnerParties, defeatedParty);

        public override float CalculateShipDamageAfterDefeat(Ship ship) => BaseModel.CalculateShipDamageAfterDefeat(ship);

        public override MBReadOnlyList<KeyValuePair<Ship, MapEventParty>> DistributeDefeatedPartyShipsAmongWinners(MapEvent mapEvent, MBReadOnlyList<Ship> shipsToLoot, MBReadOnlyList<MapEventParty> winnerParties)
            => BaseModel.DistributeDefeatedPartyShipsAmongWinners(mapEvent, shipsToLoot, winnerParties);

        public override float GetSunkenShipMoraleEffect(PartyBase shipOwner, Ship ship) => BaseModel.GetSunkenShipMoraleEffect(shipOwner, ship);

        public override float GetShipSiegeEngineHitMoraleEffect(Ship ship, SiegeEngineType siegeEngineType) => BaseModel.GetShipSiegeEngineHitMoraleEffect(ship, siegeEngineType);

        public override Figurehead GetFigureheadLoot(MBReadOnlyList<MapEventParty> defeatedParties, PartyBase defeatedSideLeaderParty) => BaseModel.GetFigureheadLoot(defeatedParties, defeatedSideLeaderParty);

        public override MBReadOnlyList<MapEventParty> GetWinnerPartiesThatCanPlunderGoldFromShips(MBReadOnlyList<MapEventParty> winnerParties) => BaseModel.GetWinnerPartiesThatCanPlunderGoldFromShips(winnerParties);

        public override bool CanTroopBeTakenPrisoner(CharacterObject troop) => BaseModel.CanTroopBeTakenPrisoner(troop);
    }
}
