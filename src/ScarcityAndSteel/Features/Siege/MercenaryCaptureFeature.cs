using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using SandBox.CampaignBehaviors;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// A castle or town that players take on their own while serving a kingdom as mercenaries is theirs (DECISIONS SG10).
    /// The game gives every capture to the captor's kingdom and lets its lords vote on an owner, a vote that leaves
    /// mercenaries out; only a clan without a kingdom keeps what it takes. With siege.mercenary_capture.enabled the
    /// clan that led the siege becomes the owner at once and no vote opens, provided that every party among the
    /// attackers belongs to a player's clan (<see cref="MercenaryCapture"/>). If a lord of the kingdom helped, the
    /// game's rule stands. The game lets a mercenary clan keep its castles and towns when the contract ends.
    ///
    /// The owner is chosen where the campaign runs (<see cref="NetworkRole.IsAuthority"/>), before the game changes
    /// it, so Coop's server sends every player the right owner and its sack/pillage/mercy choice stays tied to it.
    /// Captures from before this rule whose vote was still open go to the captor once (<see cref="EarlierCaptures"/>).
    /// </summary>
    public sealed class MercenaryCaptureFeature : Feature
    {
        internal const string FeatureId = "siege.mercenary_capture";

        public override string Id => FeatureId;

        public override string ToggleKey => K.SiegeMercenaryCapture;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            MercenaryCaptures.Reset();
            EarlierCaptures.Reset();
            starter.AddBehavior(new MercenaryCaptureBehavior());
        }

        public override void OnGameLoaded(Game game) => EarlierCaptures.CampaignLoaded();

        public override void OnApplicationTick(float dt) => EarlierCaptures.Tick(dt);

        public override void OnGameEnd(Game game)
        {
            MercenaryCaptures.Reset();
            EarlierCaptures.Reset();
        }

        public override string Describe()
        {
            if (!Enabled) return "off: a mercenary's captures go to the kingdom, as in the game";
            return NetworkRole.IsCoopClient
                ? "mercenary players keep what they take on their own (decided on the host)"
                : "mercenary players keep what they take on their own (" +
                  MercenaryCaptures.Kept.ToString(CultureInfo.InvariantCulture) + " kept in this session)";
        }
    }

    /// <summary>The capture being settled, kept apart from the Harmony plumbing.</summary>
    internal static class MercenaryCaptures
    {
        private static Settlement _settlement;
        private static Hero _keeper;

        /// <summary>Captures the rule gave to their captor since the campaign was loaded.</summary>
        internal static int Kept { get; private set; }

        internal static void Reset()
        {
            _settlement = null;
            _keeper = null;
            Kept = 0;
        }

        /// <summary>
        /// The siege of <paramref name="settlement"/> is won by <paramref name="captor"/>'s side. Called while the besiegers
        /// are still in their camp: the game empties it before it changes the owner.
        /// </summary>
        internal static void Begin(Settlement settlement, MobileParty captor)
        {
            End();
            if (!NetworkRole.IsAuthority || !Settings.On(K.SiegeMercenaryCapture) || settlement == null) return;
            var clan = ClanOf(captor?.Party);
            if (clan?.Leader == null || !clan.IsUnderMercenaryService || !IsPlayers(clan)) return;
            var attackers = Attackers(settlement, captor);
            if (MercenaryCapture.CaptorKeepsIt(true, true, attackers.Select(p => IsPlayers(ClanOf(p)))))
            {
                _settlement = settlement;
                _keeper = clan.Leader;
                return;
            }

            Log.Info("[" + MercenaryCaptureFeature.FeatureId + "] " + settlement.Name + ": " + clan.Name + " led the siege, but " +
                     string.Join(", ", attackers.Where(p => !IsPlayers(ClanOf(p))).Select(p => p.Name?.ToString())) +
                     " took part; " + clan.Kingdom?.Name + " decides who gets it, as in the game.");
        }

        internal static void End()
        {
            _settlement = null;
            _keeper = null;
        }

        /// <summary>The hero who keeps <paramref name="settlement"/>, or null when the game's rule stands.</summary>
        internal static Hero KeeperOf(Settlement settlement) => settlement != null && settlement == _settlement ? _keeper : null;

        /// <summary>The captor is the owner now: no vote (the game opens one for every capture by a kingdom's clan).</summary>
        internal static void Keep(Settlement settlement, Hero keeper)
        {
            if (settlement?.Town == null) return;
            if (settlement.Town.IsOwnerUnassigned) settlement.Town.IsOwnerUnassigned = false;
            Kept++;
            Log.Info("[" + MercenaryCaptureFeature.FeatureId + "] " + settlement.Name + " was taken by players alone: it belongs to " +
                     settlement.OwnerClan?.Name + " (" + keeper?.Name + "), a mercenary clan of " + keeper?.Clan?.Kingdom?.Name + ".");
        }

        /// <summary>A castle or town that a player's clan owns while it serves the kingdom as a mercenary.</summary>
        internal static bool IsPlayersMercenaryFief(Town town)
        {
            var clan = town?.OwnerClan;
            return clan != null && clan.IsUnderMercenaryService && IsPlayers(clan);
        }

        internal static bool IsPlayers(Clan clan) => clan?.Leader != null && PlayerHeroes.IsPlayerLike(clan.Leader);

        private static Clan ClanOf(PartyBase party) => party == null ? null : party.Owner?.Clan ?? party.MobileParty?.ActualClan;

        /// <summary>Everyone in the siege camp and everyone on the captor's side of the battle.</summary>
        private static HashSet<PartyBase> Attackers(Settlement settlement, MobileParty captor)
        {
            var attackers = new HashSet<PartyBase>();
            var camp = settlement.SiegeEvent?.BesiegerCamp?.GetInvolvedPartiesForEventType(MapEvent.BattleTypes.Siege);
            if (camp != null)
                foreach (var party in camp)
                    if (party != null)
                        attackers.Add(party);
            var side = captor.Party.MapEventSide?.Parties;
            if (side != null)
                foreach (var party in side)
                    if (party?.Party != null)
                        attackers.Add(party.Party);
            return attackers;
        }
    }

    /// <summary>
    /// Captures from before the rule (a campaign last saved by 1.7.4 or older, or with the rule off): a castle or town
    /// that a player's clan took last while in mercenary service, held by its kingdom with the vote on an owner still
    /// open, goes to that clan. Done once per campaign, where the campaign runs, as soon as it is loaded and (in
    /// co-op) Coop has restored its list of players, so a player who joins already gets the new owner.
    /// </summary>
    internal static class EarlierCaptures
    {
        private static bool _loaded;
        private static bool _settled;
        private static float _wait;

        /// <summary>A loaded campaign whose earlier captures have not been gone through yet.</summary>
        internal static bool Pending => _loaded && !_settled;

        internal static void Reset()
        {
            _loaded = false;
            _settled = false;
            _wait = 0;
        }

        /// <summary>
        /// A saved campaign is loaded. The game doesn't ask a behaviour for its data when the save has none of it, so the
        /// behaviour only hears of a save that has been settled (<see cref="SettledInSave"/>).
        /// </summary>
        internal static void CampaignLoaded() => _loaded = true;

        internal static void SettledInSave() => _settled = true;

        internal static void Tick(float dt)
        {
            if (!Pending) return;
            _wait -= dt;
            if (_wait > 0) return;
            _wait = 1;
            try
            {
                if (Campaign.Current?.GameStarted != true || !NetworkRole.IsAuthority || !Settings.On(K.SiegeMercenaryCapture)) return;
                if (!Clan.All.Any(MercenaryCaptures.IsPlayers)) return;
                _settled = true;
                Settle();
            }
            catch (Exception ex)
            {
                _settled = true;
                Log.Error(MercenaryCaptureFeature.FeatureId, ex, "captures from before the rule");
            }
        }

        private static void Settle()
        {
            foreach (var town in Town.AllFiefs.ToList())
            {
                var captor = town.LastCapturedBy;
                if (!MercenaryCaptures.IsPlayers(captor)) continue;
                var open = town.IsOwnerUnassigned;
                Log.Info("[" + MercenaryCaptureFeature.FeatureId + "] " + town.Name + " (" + town.Settlement.StringId + "): last taken by " +
                         captor.Name + (captor.IsUnderMercenaryService ? ", mercenaries of " + captor.Kingdom?.Name : string.Empty) +
                         "; held by " + town.OwnerClan?.Name + " of " + town.MapFaction?.Name +
                         (open ? ", owner not decided yet." : "."));
                if (!open || town.OwnerClan == captor || !captor.IsUnderMercenaryService || captor.Kingdom != town.MapFaction) continue;
                Give(town.Settlement, captor.Leader);
            }
        }

        private static void Give(Settlement settlement, Hero newOwner)
        {
            var before = settlement.OwnerClan;
            ChangeOwnerOfSettlementAction.ApplyByGift(settlement, newOwner);
            Log.Info("[" + MercenaryCaptureFeature.FeatureId + "] " + settlement.Name + " went from " + before?.Name + " to " +
                     settlement.OwnerClan?.Name + " (" + newOwner.Name + "), who took it.");
            if (!NetworkRole.HasLocalPlayer) return;
            InformationManager.DisplayMessage(new InformationMessage(
                settlement.Name + " is yours: you took it on your own as a mercenary.", Colors.Green));
        }
    }

    /// <summary>Remembers in the save that the campaign's earlier captures have been gone through.</summary>
    internal sealed class MercenaryCaptureBehavior : CampaignBehaviorBase
    {
        private const string SaveKey = "sns_mercenary_capture_v1";
        private const string Done = "done";

        public override void RegisterEvents()
        {
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                var done = dataStore.IsSaving && Settings.On(K.SiegeMercenaryCapture) && !EarlierCaptures.Pending ? Done : null;
                SavedTextStore.Sync(dataStore, SaveKey, ref done);
                if (dataStore.IsLoading && done == Done) EarlierCaptures.SettledInSave();
            }
            catch (Exception ex)
            {
                Log.Error(MercenaryCaptureFeature.FeatureId, ex, "SyncData");
            }
        }
    }

    /// <summary>
    /// The owner of a capture. Patch classes are applied in the order of their names, so this one comes before
    /// <see cref="MercenaryCaptureSiegePatch"/>: the game's method is short, and once its caller has been compiled again by
    /// that patch it could be inlined there, unseen by this one.
    /// </summary>
    [HarmonyPatch(typeof(ChangeOwnerOfSettlementAction), nameof(ChangeOwnerOfSettlementAction.ApplyBySiege))]
    internal static class MercenaryCaptureOwnerPatch
    {
        private static void Prefix(ref Hero newOwner, Settlement settlement, out bool __state)
        {
            var keeper = MercenaryCaptures.KeeperOf(settlement);
            __state = keeper != null;
            if (__state) newOwner = keeper;
        }

        private static void Postfix(Hero newOwner, Settlement settlement, bool __state)
        {
            if (!__state) return;
            try
            {
                MercenaryCaptures.Keep(settlement, newOwner);
            }
            catch (Exception ex)
            {
                Log.Error(MercenaryCaptureFeature.FeatureId, ex, "keeping a capture");
            }
        }
    }

    /// <summary>The end of a won siege: who took part is known only until the game empties the siege camp.</summary>
    [HarmonyPatch(typeof(KingdomManager), nameof(KingdomManager.SiegeCompleted))]
    internal static class MercenaryCaptureSiegePatch
    {
        private static void Prefix(Settlement settlement, MobileParty capturerParty, bool isWin)
        {
            try
            {
                if (isWin) MercenaryCaptures.Begin(settlement, capturerParty);
            }
            catch (Exception ex)
            {
                MercenaryCaptures.End();
                Log.Error(MercenaryCaptureFeature.FeatureId, ex, "who took part in the siege");
            }
        }

        private static void Finalizer() => MercenaryCaptures.End();
    }

    /// <summary>
    /// The game's message for a capture by the player's kingdom says that an election has started. With a captor who
    /// keeps the castle it says whose it is instead.
    /// </summary>
    [HarmonyPatch(typeof(DefaultNotificationsCampaignBehavior), "OnSettlementOwnerChanged")]
    internal static class MercenaryCaptureNoticePatch
    {
        private static bool Prefix(Settlement settlement, Hero newOwner, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            try
            {
                if (detail != ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege || !NetworkRole.HasLocalPlayer) return true;
                var main = Hero.MainHero;
                if (main == null || settlement == null || !settlement.IsFortification || !(settlement.MapFaction is Kingdom kingdom) ||
                    main.MapFaction != kingdom) return true;
                // The game hands a kingdom's captures to its ruler until the vote: any other owner is a captor who keeps it.
                var clan = newOwner?.Clan;
                if (clan == null || clan == kingdom.RulingClan) return true;
                var text = clan == main.Clan
                    ? new TextObject("{=2VRTPyZY}{SETTLEMENT} is yours.")
                    : new TextObject("{=!}{SETTLEMENT} is taken. It belongs to {CLAN}.").SetTextVariable("CLAN", clan.Name);
                MBInformationManager.AddQuickInformation(text.SetTextVariable("SETTLEMENT", settlement.Name));
                return false;
            }
            catch (Exception ex)
            {
                Log.Error(MercenaryCaptureFeature.FeatureId, ex, "capture message");
                return true;
            }
        }
    }

    /// <summary>
    /// The kingdom's lords don't propose to annex a castle or town that a mercenary player owns. (In single-player a clan
    /// that dislikes its owner could; Coop leaves annexation out of the lords' proposals.)
    /// </summary>
    [HarmonyPatch(typeof(KingdomDecisionProposalBehavior), "ConsiderAnnex")]
    internal static class MercenaryCaptureAnnexPatch
    {
        private static void Postfix(Town targetSettlement, ref bool __result)
        {
            if (!__result) return;
            try
            {
                if (Settings.On(K.SiegeMercenaryCapture) && MercenaryCaptures.IsPlayersMercenaryFief(targetSettlement)) __result = false;
            }
            catch (Exception ex)
            {
                Log.Error(MercenaryCaptureFeature.FeatureId, ex, "annexation proposal");
            }
        }
    }
}
