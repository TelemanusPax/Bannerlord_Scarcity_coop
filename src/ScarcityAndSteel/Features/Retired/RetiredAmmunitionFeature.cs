using System;
using ScarcityAndSteel.Core.Retired;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.Retired
{
    /// <summary>
    /// Arrow logistics was removed in 1.4.0 (DECISIONS AT31): ammunition works as in the base game. Saves from earlier
    /// versions may still hold its Ammunition Supplies item in parties', towns' and stashes' inventories. The item stays
    /// defined (sns_items.xml, not merchandise) so those saves load, and <see cref="RetiredAmmunitionBehavior"/> takes
    /// every copy out of the world once the campaign has loaded. No toggle: it only clears what the removed feature left.
    /// </summary>
    public sealed class RetiredAmmunitionFeature : Feature
    {
        internal const string FeatureId = "retired.ammo";

        public override string Id => FeatureId;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddBehavior(new RetiredAmmunitionBehavior());
    }

    /// <summary>
    /// Removes the old Ammunition Supplies from every party, settlement market and stash when a session starts. Runs on
    /// the authority only (single player, or Coop's server before any player joins, so players get the cleared world).
    /// Saves nothing: the old feature's own saved values (sns_ammo_*) are read by nothing any more and the game drops
    /// them on the next save.
    /// </summary>
    internal sealed class RetiredAmmunitionBehavior : CampaignBehaviorBase
    {
        /// <summary>What one sweep took out of the world.</summary>
        internal struct Result
        {
            public int Supplies;
            public int Parties;
            public int Settlements;
            public int Players;
        }

        public override void RegisterEvents()
            => CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (!NetworkRole.IsAuthority) return;
            try
            {
                var result = RemoveEverywhere();
                var line = RetiredAmmunition.LogLine(result.Supplies, result.Parties, result.Settlements, result.Players);
                if (line == null) return;
                Log.Info(line);
                var message = NetworkRole.HasLocalPlayer ? RetiredAmmunition.PlayerMessage(result.Players) : null;
                if (message != null) InformationManager.DisplayMessage(new InformationMessage(message, Colors.Yellow));
            }
            catch (Exception ex)
            {
                Log.Error(RetiredAmmunitionFeature.FeatureId, ex, "removing the old Ammunition Supplies");
            }
        }

        /// <summary>The old item, or null when the module data no longer defines it.</summary>
        internal static ItemObject Item => MBObjectManager.Instance?.GetObject<ItemObject>(RetiredAmmunition.ItemId);

        /// <summary>Takes every copy of the old item out of every party, settlement market and stash.</summary>
        internal static Result RemoveEverywhere()
        {
            var result = new Result();
            var item = Item;
            if (item == null) return result;
            var main = MobileParty.MainParty;
            foreach (var party in MobileParty.All)
            {
                var removed = RemoveFrom(party?.ItemRoster, item);
                if (removed <= 0) continue;
                result.Supplies += removed;
                result.Parties++;
                if (party == main) result.Players += removed;
            }

            foreach (var settlement in Settlement.All)
            {
                if (settlement == null) continue;
                var removed = RemoveFrom(settlement.ItemRoster, item) + RemoveFrom(settlement.Stash, item);
                if (removed <= 0) continue;
                result.Supplies += removed;
                result.Settlements++;
            }

            return result;
        }

        /// <summary>How many copies of the old item are anywhere in the world (for the autotest; 0 when it is not defined).</summary>
        internal static int CountEverywhere()
        {
            var item = Item;
            if (item == null) return 0;
            var count = 0;
            foreach (var party in MobileParty.All) count += CountIn(party?.ItemRoster, item);
            foreach (var settlement in Settlement.All)
            {
                if (settlement == null) continue;
                count += CountIn(settlement.ItemRoster, item) + CountIn(settlement.Stash, item);
            }

            return count;
        }

        /// <summary>How many copies of <paramref name="item"/> a roster holds (for the autotest).</summary>
        internal static int CountIn(ItemRoster roster, ItemObject item)
        {
            if (roster == null || item == null) return 0;
            var count = 0;
            for (var i = 0; i < roster.Count; i++)
            {
                var element = roster.GetElementCopyAtIndex(i);
                if (element.EquipmentElement.Item == item && element.Amount > 0) count += element.Amount;
            }

            return count;
        }

        private static int RemoveFrom(ItemRoster roster, ItemObject item)
        {
            if (roster == null) return 0;
            var removed = 0;
            for (var i = roster.Count - 1; i >= 0; i--)
            {
                var element = roster.GetElementCopyAtIndex(i);
                if (element.EquipmentElement.Item != item || element.Amount <= 0) continue;
                roster.AddToCounts(element.EquipmentElement, -element.Amount);
                removed += element.Amount;
            }

            return removed;
        }
    }
}
