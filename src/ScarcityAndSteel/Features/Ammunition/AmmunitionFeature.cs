using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Ammunition
{
    /// <summary>
    /// Spec 3, arrow logistics. A lord's party (and the player's) carries "Ammunition Supplies"; one supply fills one
    /// soldier's quivers (ammo.soldiers_per_supply), and the resulting percentage sets how much ammunition its ranged
    /// troops carry into battle. Supplies cost 1 denar (ammo.supply_price) in towns, are spent in battle, partly
    /// recovered after a won battle and not at all after any other end. The heroes of a player's party draw on the
    /// same supplies, before the troops (ammo.heroes.*), and a town menu option restocks just what is missing at
    /// exactly that price (<see cref="AmmunitionRestock"/>).
    /// </summary>
    public sealed class AmmunitionFeature : Feature
    {
        internal const string FeatureId = "ammo.logistics";

        public override string Id => FeatureId;

        public override string ToggleKey => K.Ammo;

        public override void OnLoad(Harmony harmony)
        {
            Settings.Changed += OnSettingsChanged;
        }

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddBehavior(new AmmunitionCampaignBehavior());
            starter.AddModel(new SnsSupplyPriceModel());
            AmmunitionRestock.Register();
        }

        public override void OnGameInitializationFinished(Game game)
        {
            SupplyItem.Attach(game);
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            mission.AddMissionBehavior(new AmmunitionMissionLogic());
        }

        public override void OnGameEnd(Game game)
        {
            SupplyItem.Detach();
            AmmoLedger.Clear();
        }

        public override string Describe()
        {
            if (Campaign.Current == null) return "Ammunition: no campaign running";
            return "Ammunition: " + (Enabled ? "on" : "off") + "; your party " + PartySupply.Summary(MobileParty.MainParty);
        }

        private static void OnSettingsChanged()
        {
            try
            {
                SupplyItem.ApplyStats();
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "settings changed");
            }
        }
    }
}
